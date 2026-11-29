namespace Routeables.Avalonia;

/// <summary>A text helper of the Avalonia host.</summary>
internal static class AvaloniaRouteablesExtensions
{
    /// <summary>Splits a text written together, one word per capital letter: <c>"YesNo"</c> gives Yes and No. See <see cref="Routeables.Services.RouteableButtons.Split"/>.</summary>
    public static IEnumerable<string> SplitOnCapitals(this string text) => Routeables.Services.RouteableButtons.Split(text);
}
