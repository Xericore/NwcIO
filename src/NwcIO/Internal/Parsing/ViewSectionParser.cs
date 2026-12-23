using System.Buffers.Binary;
using NwcIO.Model;
using NwcIO.Model.Sectioning;

namespace NwcIO.Internal.Parsing;

/// <summary>Reads the section at the end of a <c>LcOpCurrentViewElement</c> stream (docs/format-notes.md §2.13).</summary>
internal static class ViewSectionParser
{
    private const int PlaneCount = 6;
    private const int Length = 632;

    // From the start of the section to the first plane's position, and from one plane's position to the next.
    private const int FirstPosition = 16;
    private const int PlaneStride = 80;

    /// <exception cref="InvalidDataException">The stream does not end in a section of the known layout.</exception>
    public static NwcViewSection Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length < Length || data.Length % 8 != 0)
        {
            throw new InvalidDataException("the view is too short or not aligned");
        }

        var section = data[^Length..];
        if (Int(section, 0) != PlaneCount)
        {
            throw new InvalidDataException("the view does not end in a section with six planes");
        }

        var planes = new NwcSectionPlane[PlaneCount];
        for (int i = 0; i < PlaneCount; i++)
        {
            // The first plane's alignment is followed by padding, so its switch sits 4 bytes further from its position.
            int position = FirstPosition + (i * PlaneStride);
            bool enabled = Switch(section, position - (i == 0 ? 12 : 8), "a plane switch");
            var point = Vector(section, position);
            var normal = Vector(section, position + 24);
            if (!double.IsFinite(point.LengthSquared) || !(Math.Abs(normal.LengthSquared - 1) < 1e-6))
            {
                throw new InvalidDataException("a section plane has no finite position or no unit normal");
            }

            planes[i] = new NwcSectionPlane(i, normal, Vector3d.Dot(normal.Normalize(), point), enabled);
        }

        int mode = Int(section, 544);
        if (mode is not (0 or 1))
        {
            throw new InvalidDataException($"unknown section mode {mode}");
        }

        return new NwcViewSection
        {
            IsEnabled = Switch(section, 548, "the section switch"),
            Mode = (NwcSectionMode)mode,
            Planes = planes,
        };
    }

    private static bool Switch(ReadOnlySpan<byte> data, int offset, string what) => Int(data, offset) switch
    {
        0 => false,
        1 => true,
        _ => throw new InvalidDataException($"{what} is neither 0 nor 1"),
    };

    private static int Int(ReadOnlySpan<byte> data, int offset) => BinaryPrimitives.ReadInt32LittleEndian(data[offset..]);

    private static Vector3d Vector(ReadOnlySpan<byte> data, int offset) => new(
        BinaryPrimitives.ReadDoubleLittleEndian(data[offset..]),
        BinaryPrimitives.ReadDoubleLittleEndian(data[(offset + 8)..]),
        BinaryPrimitives.ReadDoubleLittleEndian(data[(offset + 16)..]));
}
