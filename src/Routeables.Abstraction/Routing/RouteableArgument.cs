namespace Routeables.Abstraction.Routing;

/// <summary>
/// Represents a generic entry container holding an optional value, name identifier, and an attribute flag.
/// </summary>
/// <param name="Value">The underlying object value.</param>
/// <param name="Name">The name identifier associated with the entry.</param>
/// <param name="Attribute">A value indicating whether this entry represents an attribute.</param>
public record RouteableArgument(object? Value = null, string? Name = null, bool Attribute = false);
