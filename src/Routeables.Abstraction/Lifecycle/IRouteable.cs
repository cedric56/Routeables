using Routeables.Abstraction.Errors;
using Routeables.Abstraction.Routing;

namespace Routeables.Abstraction.Lifecycle;

/// <summary>
/// The lifecycle of a page, all of it optional: a view model implements the members it needs, and the router calls them around a
/// routing. In order: <see cref="CanLeaveAsync"/> on the page being left (it may refuse), then <see cref="OnLeavingAsync"/>
/// and <see cref="OnEnteringAsync"/> before the change, and <see cref="OnLeftAsync"/> and <see cref="OnEnteredAsync"/>
/// once it is committed to the history. <see cref="OnSubscribe"/> and <see cref="OnUnsubscribe"/> frame the whole life of the page in the history.
/// </summary>
public interface IRouteable
{
    /// <summary>
    /// Called once for each instance of a page, the first time the router enters it (before <see cref="OnEnteringAsync"/>), unlike
    /// <see cref="OnEnteringAsync"/> which runs again each time the page is shown again (back, forward). Register here what must be
    /// registered once: a messenger, an event. An exception here fails the route change.
    /// </summary>
    void OnSubscribe() { }

    /// <summary>
    /// Called once, when the router disposes the page because it left the history: undo what <see cref="OnSubscribe"/> did. A page that
    /// the container owns (a singleton, a scoped page) is not disposed by the router, so this is not called for it. An exception is
    /// reported (<see cref="RouteableErrors"/>), it never fails the route change.
    /// </summary>
    void OnUnsubscribe() { }

    /// <summary>The guard: asked of the page that is being left. Return <see langword="false"/> to refuse, and the route change is cancelled.</summary>
    /// <param name="cancellationToken">A token to observe for cancellation.</param>
    Task<bool> CanLeaveAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);

    /// <summary>Called on the target before the route change is committed; the page can prepare itself. An exception here fails the route change.</summary>
    /// <param name="context">The arguments of the route change.</param>
    /// <param name="cancellationToken">A token to observe for cancellation.</param>
    Task OnEnteringAsync(IRouteableArgs context, CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>Called on the page being left, before the route change is committed. An exception here fails the route change.</summary>
    /// <param name="context">The arguments of the route change.</param>
    /// <param name="cancellationToken">A token to observe for cancellation.</param>
    Task OnLeavingAsync(IRouteableArgs context, CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>
    /// Called on the entry that was left, once the route change is committed to the history (Prism's <c>OnLeft</c>).
    /// Unlike <see cref="OnLeavingAsync"/>, it cannot fail or veto the route change: an exception thrown here is
    /// swallowed, because the history has already moved. It runs before the entries that left the history are disposed.
    /// </summary>
    Task OnLeftAsync(IRouteableArgs context, CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>
    /// Called on the entry that is now current, once the route change is committed to the history (Prism's <c>OnEntered</c>),
    /// after <see cref="OnLeftAsync"/> of the entry that was left. Same rules: no veto, exceptions are swallowed.
    /// The token belongs to the route change, which has ended when the page is shown: it is not cancelled when the user leaves the page later. Work that
    /// goes on in the background is stopped in <see cref="OnLeavingAsync"/> or <see cref="OnLeftAsync"/>, or when the page is disposed.
    /// </summary>
    Task OnEnteredAsync(IRouteableArgs context, CancellationToken cancellationToken = default) => Task.CompletedTask;
}