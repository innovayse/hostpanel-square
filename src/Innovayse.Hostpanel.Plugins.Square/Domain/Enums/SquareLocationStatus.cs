namespace Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

/// <summary>
/// The status of a Square location as the Locations API reports it. Read with <see cref="SquareWire"/>; only the
/// status the plugin acts on is named, every other word (inactive or one added later) reads as <see cref="Unknown"/>.
/// Values start at 1.
/// </summary>
internal enum SquareLocationStatus
{
    /// <summary>A status the plugin does not act on; the location is treated as not able to take payments.</summary>
    Unknown = 1,

    /// <summary>The location is active and can take payments.</summary>
    Active = 2,
}
