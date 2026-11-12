namespace Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

/// <summary>
/// Which Square environment the plugin talks to, the <c>mode</c> setting. Square keeps the two environments on separate
/// hosts with separate access tokens and locations, so a mode never borrows anything from the other. Values start at 1;
/// 0 is not a mode.
/// </summary>
internal enum SquareMode
{
    /// <summary>The sandbox: payments are simulated and no real money moves.</summary>
    Sandbox = 1,

    /// <summary>The production environment: payments are real and money moves.</summary>
    Production = 2,
}
