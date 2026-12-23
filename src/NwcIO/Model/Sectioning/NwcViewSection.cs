namespace NwcIO.Model.Sectioning;

/// <summary>What defines the section of a view.</summary>
public enum NwcSectionMode
{
    /// <summary>The enabled section planes.</summary>
    Planes = 0,

    /// <summary>The section box. Inferred from the stored fields; no file with an active box has confirmed it.</summary>
    Box = 1,
}

/// <summary>
/// The section stored with a view. The view shows only what lies on the retained side of every enabled plane, provided
/// that <see cref="IsEnabled"/> is true and <see cref="Mode"/> is <see cref="NwcSectionMode.Planes"/>.
/// The box itself is not exposed, because the meaning of its stored rotation is not confirmed.
/// </summary>
public sealed record NwcViewSection
{
    /// <summary>Whether the view is sectioned at all.</summary>
    public required bool IsEnabled { get; init; }

    /// <summary>Whether the planes or the box are in use.</summary>
    public required NwcSectionMode Mode { get; init; }

    /// <summary>
    /// The six stored planes in document coordinates, also those that are switched off or not in use. Their
    /// <see cref="NwcSectionPlane.Alignment"/> is not decoded and stays <see cref="NwcSectionAlignment.Custom"/>.
    /// </summary>
    public required IReadOnlyList<NwcSectionPlane> Planes { get; init; }
}
