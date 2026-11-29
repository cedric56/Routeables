using Routeables.Abstraction.Routing;

namespace Routeables.Abstraction.Initializers;

/// <summary>
/// Carries typed routing data from <c>GoToRouteAsync&lt;TViewModel, TData&gt;</c> to
/// <c>RouterLifecycle.InitializeAsync</c> without reflection (AOT friendly): the generic
/// <see cref="RouteableTypedInitializer{TData}"/> knows <c>TData</c>, the lifecycle only sees this interface.
/// </summary>
internal interface IRouteableTypedInitializer
{
    /// <summary>Gets whether <paramref name="target"/> implements <c>IInitializeAsync&lt;TData&gt;</c>.</summary>
    bool Accepts(object target);

    /// <summary>Calls <c>IInitializeAsync&lt;TData&gt;.InitializeAsync</c> on <paramref name="target"/>.</summary>
    Task InitializeAsync(object target, CancellationToken cancellationToken);
}

internal sealed class RouteableTypedInitializer<TData>(TData data) : IRouteableTypedInitializer
{
    public bool Accepts(object target) => target is IInitializeAsync<TData>;

    public Task InitializeAsync(object target, CancellationToken cancellationToken) =>
        ((IInitializeAsync<TData>)target).InitializeAsync(data, cancellationToken);
}