namespace Routeables.Abstraction.Routing;

/// <summary>
/// Represents the outcome of a routing or routing operation, indicating success, cancellation, or failure.
/// </summary>
public sealed class RouteableResult
{
    private RouteableResult(RouteableOutcome outcome, Exception? exception = null)
    {
        Outcome = outcome;
        Exception = exception;
    }

    /// <summary>How the route change ended: made, refused or cancelled, or failed. The three properties below read it, so they cannot disagree.</summary>
    public RouteableOutcome Outcome { get; }

    /// <summary>
    /// Gets a value indicating whether the routing operation completed successfully.
    /// </summary>
    public bool Success => Outcome == RouteableOutcome.Success;

    /// <summary>
    /// Gets a value indicating whether the routing operation was cancelled.
    /// </summary>
    public bool Cancelled => Outcome == RouteableOutcome.Cancelled;

    /// <summary>
    /// Gets the error of a failed routing operation; <see langword="null"/> when it succeeded or was cancelled.
    /// </summary>
    public Exception? Exception { get; }

    /// <summary>
    /// Creates and returns a successful <see cref="RouteableResult"/> instance.
    /// </summary>
    /// <returns>A new successful routeable result.</returns>
    public static RouteableResult Ok() => new(RouteableOutcome.Success);

    /// <summary>
    /// Creates and returns a cancelled <see cref="RouteableResult"/> instance.
    /// </summary>
    /// <returns>A new cancelled routeable result.</returns>
    public static RouteableResult Cancel() => new(RouteableOutcome.Cancelled);

    /// <summary>
    /// Creates and returns a failed <see cref="RouteableResult"/> instance that carries the specified exception.
    /// </summary>
    /// <param name="ex">The exception that caused the failure.</param>
    /// <returns>A new failed routeable result.</returns>
    public static RouteableResult Fail(Exception ex)
    {
        ArgumentNullException.ThrowIfNull(ex);
        return new(RouteableOutcome.Failed, ex);
    }
}