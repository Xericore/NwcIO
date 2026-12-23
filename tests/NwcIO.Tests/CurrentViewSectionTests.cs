using NwcIO.Model;
using NwcIO.Model.Sectioning;
using Xunit;

namespace NwcIO.Tests;

public class CurrentViewSectionTests
{
    private const string Skipped = "current-view-section-skipped";

    [Fact]
    public void Open_SectionPlanes_ReadsTheKeptSideOfEveryPlane()
    {
        var doc = Open(View(enabled: 1, mode: 0,
            new Plane(1, new(10, 20, 30), new(0, 0, -1), new(1, 0, 0)),
            new Plane(1, new(4, 5, 6), new(0.6, 0.8, 0), new(0, 0, 1))));

        var section = Assert.IsType<NwcViewSection>(doc.CurrentViewSection);
        Assert.True(section.IsEnabled);
        Assert.Equal(NwcSectionMode.Planes, section.Mode);
        Assert.Equal(6, section.Planes.Count);
        Assert.Equal([true, true, false, false, false, false], section.Planes.Select(p => p.IsEnabled));
        Assert.Equal([0, 1, 2, 3, 4, 5], section.Planes.Select(p => p.PlaneIndex));
        Assert.True(section.Planes[0].ContainsPoint(new(0, 0, 29)));
        Assert.False(section.Planes[0].ContainsPoint(new(0, 0, 31)));
        Assert.Equal(0.6 * 4 + 0.8 * 5, section.Planes[1].Distance, 12);
        Assert.Empty(doc.Diagnostics);
    }

    [Theory]
    [InlineData(0, 0, false, NwcSectionMode.Planes)]
    [InlineData(1, 1, true, NwcSectionMode.Box)]
    public void Open_SwitchAndMode_AreRead(int enabled, int mode, bool isEnabled, NwcSectionMode expected)
    {
        var section = Open(View(enabled, mode)).CurrentViewSection!;
        Assert.Equal(isEnabled, section.IsEnabled);
        Assert.Equal(expected, section.Mode);
    }

    [Fact]
    public void Open_ViewFieldsBeforeTheSection_MayHaveAnyLength()
    {
        byte[] view = View(1, 0, new Plane(1, new(0, 0, 5), new(0, 0, 1), new(1, 0, 0)));
        Assert.Equal(5, Open([.. new byte[8], .. view]).CurrentViewSection!.Planes[0].Distance);
    }

    [Fact]
    public void Open_WithoutTheOption_ReadsNoSection()
    {
        using var input = File(View(1, 0));
        var doc = NwcDocument.Open(input);
        Assert.Null(doc.CurrentViewSection);
        Assert.Empty(doc.Diagnostics);
    }

    [Fact]
    public void Open_WithoutACurrentView_HasNoSection()
    {
        var doc = Open(null);
        Assert.Null(doc.CurrentViewSection);
        Assert.Empty(doc.Diagnostics);
    }

    [Theory]
    [InlineData("short")]
    [InlineData("tail")]
    [InlineData("count")]
    [InlineData("flag")]
    [InlineData("normal")]
    [InlineData("position")]
    [InlineData("mode")]
    [InlineData("switch")]
    public void Open_UnexpectedLayout_IsReportedAndNotGuessed(string defect)
    {
        var plane = new Plane(1, new(0, 0, 5), new(0, 0, 1), new(1, 0, 0));
        byte[] view = defect switch
        {
            "short" => View(1, 0, plane)[^624..],
            "tail" => [.. View(1, 0, plane), .. new byte[8]],
            "count" => View(1, 0, 5, plane),
            "flag" => View(1, 0, plane with { Enabled = 2 }),
            "normal" => View(1, 0, plane with { Normal = new(0, 0, 0.5) }),
            "position" => View(1, 0, plane with { Position = new(0, double.NaN, 0) }),
            "mode" => View(1, 2, plane),
            _ => View(7, 0, plane),
        };
        var doc = Open(view);

        Assert.Null(doc.CurrentViewSection);
        var finding = Assert.Single(doc.Diagnostics);
        Assert.Equal(Skipped, finding.Code);
        Assert.Equal(NwcDiagnosticSeverity.Warning, finding.Severity);
    }

    [Fact]
    public void Open_TwoCurrentViews_IsReported()
    {
        using var input = new MemoryStream(SyntheticNwcFile.Build(FormatVectors.H1, null, [], [],
            extraStreams: [("cache\\LcOpCurrentViewElement", View(1, 0)), ("other\\LcOpCurrentViewElement", View(0, 0))]));
        var doc = NwcDocument.Open(input, new NwcReaderOptions { ReadCurrentViewSection = true });
        Assert.Null(doc.CurrentViewSection);
        Assert.Equal(Skipped, Assert.Single(doc.Diagnostics).Code);
    }

    private sealed record Plane(int Enabled, Vector3d Position, Vector3d Normal, Vector3d Across);

    private static NwcDocument Open(byte[]? view)
    {
        using var input = File(view);
        return NwcDocument.Open(input, new NwcReaderOptions { ReadCurrentViewSection = true });
    }

    private static MemoryStream File(byte[]? view) => new(SyntheticNwcFile.Build(FormatVectors.H1, null, [], [],
        extraStreams: view is null ? [] : [("cache\\LcOpCurrentViewElement", view)]));

    private static byte[] View(int enabled, int mode, params Plane[] planes) => View(enabled, mode, 6, planes);

    // Made-up camera fields, then the section. Planes that are not given are switched off, as in a new view.
    private static byte[] View(int enabled, int mode, int count, params Plane[] planes)
    {
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        void Vector(Vector3d v)
        {
            w.Write(v.X);
            w.Write(v.Y);
            w.Write(v.Z);
        }

        for (int i = 0; i < 20; i++) w.Write(1.5 * i);
        w.Write(count);
        for (int i = 0; i < 6; i++)
        {
            var plane = i < planes.Length ? planes[i] : new Plane(0, Vector3d.Zero, new(0, 1, 0), new(0, 0, 1));
            w.Write(plane.Enabled);
            w.Write(i + 2);
            if (stream.Position % 8 != 0) w.Write(0);
            Vector(plane.Position);
            Vector(plane.Normal);
            Vector(plane.Across);
        }

        w.Write(0);
        w.Write(0);
        Vector(new(1, 1, 1));
        Vector(Vector3d.Zero);
        w.Write(mode);
        w.Write(enabled);
        Vector(new(-1, -2, -3));
        Vector(new(1, 2, 3));
        Vector(Vector3d.Zero);
        w.Write(1.0);
        w.Flush();
        return stream.ToArray();
    }
}
