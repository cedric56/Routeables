# Lifecycle, guards and events

## Lifecycle and guards

Implement any of these on a view model (or a view). `AnimalsViewModel` of the XAnimals sample (`samples/Bases/XAnimals.Common/ViewModels/AnimalsViewModel.cs`) implements `CanLeaveAsync` and `OnEnteredAsync`; the full list of members:

```csharp
public class AnimalsViewModel : IRouteable, IInitializeAsync, IAsyncDisposable
{
    // Return false to block leaving this page.
    public Task<bool> CanLeaveAsync(CancellationToken ct = default)
        => Task.FromResult(!HasUnsavedChanges);

    public Task OnEnteringAsync(IRouteableArgs context, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task OnLeavingAsync(IRouteableArgs context, CancellationToken ct = default)
        => Task.CompletedTask;

    // Async loading after construction, with the navigation arguments.
    public Task InitializeAsync(IRouteableArgs args, CancellationToken ct = default)
        => Task.CompletedTask;

    // Called once the entry has left the history for good.
    public ValueTask DisposeAsync()
        => ValueTask.CompletedTask;
}
```

Every member of `IRouteable` has a default implementation, so implement only what you need.

Order of events for a route change from page A to page B:

1. `CanLeaveAsync` on A (view model, then view). If one returns `false`, the route change is cancelled and `result.Cancelled` is `true`.
2. `InitializeAsync` on B (view model, then view). Nothing has been torn down yet, so a failure leaves A in place.
3. `OnLeavingAsync` on A, then `OnEnteringAsync` on B.
4. The history is updated, and entries removed by this change are disposed.

When a step fails, the route change fails with that exception (`result.Exception`) and A stays the current page:

| Where it fails | What the router does |
|----------------|----------------------|
| `OnLeavingAsync` of A (view model or view) | Stops there. B is not touched. If the **view model** of A fails, nothing of A was left and A's `OnEnteringAsync` is **not** called again. If the **view** fails after the view model of A ran its `OnLeavingAsync`, the router calls `OnEnteringAsync` of the view model of A again (the view never left, so it is not entered a second time): A is still the current page. What the callbacks of A that already ran did is not undone, so keep `OnLeavingAsync` free of effects that cannot be repeated or must not be half done. |
| `OnEnteringAsync` of B | A already ran `OnLeavingAsync`, so the router calls A's `OnEnteringAsync` again to make it current again. If that fails too, the second exception goes to the `IRouteableErrorSink` and the first one is the result. |

```mermaid
flowchart TB
    S["GoToAsync to page B"] --> C1{"CanLeaveAsync on A, view model then view"}
    C1 -->|false| X1["Cancelled: result.Cancelled, A stays"]
    C1 -->|true| I["InitializeAsync on B"]
    I -->|throws| F1["Failed: result.Exception, A stays, nothing was torn down"]
    I --> L["OnLeavingAsync on A"]
    L -->|throws| F2["Failed: A stays current"]
    L --> E["OnEnteringAsync on B"]
    E -->|throws| R["A.OnEnteringAsync is called again, then failed"]
    E --> H["History updated, removed entries disposed"]
    H --> D["OnEnteredAsync on B, OnLeftAsync on A"]
```

### Routing from a hook

A router makes one route change at a time. A route change started **from a hook of that same router** (`CanLeaveAsync`, `InitializeAsync`, `OnLeavingAsync`, `OnEnteringAsync`, or a `Routing` or `Routed` handler) does not wait for the first one: the router throws an `InvalidOperationException` ("Reentrant route changes are not supported"). The same holds in `OnEnteredAsync` and `OnLeftAsync`, which run before the route change is over: a route change started there is refused too, and as the exception comes from your hook, the route change that ran it has already succeeded, its result says so, and the exception only goes to the error sink (`IRouteableErrorSink`, or the trace output when none is registered). Route from a `Routed` handler that queues the work instead. The history would otherwise change under a route change that has not finished.

Route after the hook has returned: from the command that started the first route change, once it has its result, or from a handler that queues the work (a `RegionFollower` does exactly that for regions). The rule is per router, so a hook can route another router, a region for instance.

If you come from Prism and started another request from `OnNavigatedTo`, move that call out of the hook.

### Cleanup

There is no dedicated cleanup interface: use the standard .NET ones. When an entry leaves the history, the router disposes its view model and its view with `DisposeAsync()` if they implement `IAsyncDisposable`, otherwise with `Dispose()` if they implement `IDisposable`. An exception thrown while disposing is swallowed, so cleanup never fails a route change.

Entries leave the history on `PopAsync`, when a new route cuts off the forward entries, and on `EraseHistoryAsync` (the history has no limit unless you set one, see [History](history.md)). `GoBackAsync`, `GoForwardAsync` and `MoveToAsync` only move the cursor, so they dispose nothing.

A view and a view model that are the same object, or an instance shared with an entry that stays in the history, are initialized and disposed once and are never disposed while still in use.

`Singleton` and `Scoped` views and view models belong to the cache that builds them: they are disposed with the provider or the scope, never by the router when they leave the history, since the next route change to the same route shows the same instance.

A menu entry (`IRouteableMenuEntry`) remembers the view and view model it showed last and gives them back on its next click. If the router has disposed them since (the entry left the history), the entry gets new ones instead of a disposed page.

> [!NOTE]
> When a scope or provider is disposed **synchronously** (`Dispose`, not `DisposeAsync`), a view or view model that only implements `IAsyncDisposable` has its `DisposeAsync()` started and not awaited: a synchronous call cannot wait for it, on a UI thread it would risk a deadlock, and on Blazor WebAssembly (one thread) it is impossible. The disposal finishes afterwards and an error goes to the error sink. Dispose the scope with `DisposeAsync` when you can await.
>
> The DI container also disposes the transient `IDisposable` objects it created when its scope ends, so a view model can be disposed twice. Make `Dispose` idempotent. Blazor does the same for components it renders, so a Razor component must be safe to dispose twice.

### Services injected into a page

A service that a view or a view model receives (constructor argument or `[Inject]`) and that implements `IDisposable` or `IAsyncDisposable` must be registered `Scoped` or `Singleton`, not `Transient`.

Pages are built from the host's provider: the root provider on Avalonia and MAUI, the circuit's scope on Blazor Server. The .NET container keeps every `Transient` disposable object it creates until that provider or scope is disposed. The router disposes the page, not what the container created for it, so a transient disposable dependency stays in memory after each route change. Measured with a page that takes one: 200 route changes leave 200 instances alive, where a `Scoped` or `Singleton` registration leaves one.

```csharp
services.AddSingleton<IPriceService, PriceService>();   // disposable, shared: fine
services.AddTransient<IFormatter, Formatter>();         // not disposable: fine
// services.AddTransient<IPriceService, PriceService>(); // disposable and transient: kept until the app ends
```

If a page needs its own instance of a disposable service, create it inside the page and dispose it in the page's `Dispose`, which the router calls when the page leaves the history.

### Tabs and regions: active and inactive

A tab bound to a route (`RouteableTabs`, `RegionTabs`) changes page through the router, so `OnLeftAsync` is called on the page of the tab that is left and `OnEnteredAsync` on the page of the tab that is selected, each time, including when you come back to a cached page. Use them as the "active / inactive" notification (Prism's `IActiveAware`); there is nothing more to implement. A tab that holds its own content, with no route, is outside the router and is not told.

### Closing the tab with changes not saved

`CanLeaveAsync` answers when the router is asked to leave a page. A user can also close the browser tab, reload or type another address, which never goes through the router. A view model (or a view) that implements `IRouteableUnsavedChanges` (`HasUnsavedChanges`, and `UnsavedChangesChanged` raised when it changes) makes Blazor ask the browser to confirm (`beforeunload`) while the page shown has unsaved changes. The text of the question is the browser's own. The warning follows the page shown: it ends when the page is left. The script is loaded only once a page reports changes.

### The application goes to sleep or comes back

`IRouteableAppLifecycle` (`OnSleepAsync`, `OnResumeAsync`) is about the application, not the route. `RouteableAppLifecycle` tells the page shown in the main router and in each region, then saves the history, so the `[Persist]` properties a page updates in `OnSleepAsync` are kept even if the system kills the process. Closing the last window is a sleep too (a mobile system gives no other notice).

| Host | What raises it |
|---|---|
| WPF, Avalonia | The window closing (`SleepNow`: waits at most 2 seconds, a page must not await work that needs the UI thread there) |
| MAUI | `Window.UseRouteablesLifecycle(services)` in `CreateWindow`: `Stopped`, `Resumed`, `Destroying` |
| Others | Call `provider.GetRequiredService<RouteableAppLifecycle>().SleepAsync()` / `ResumeAsync()` from the host's own suspend and resume events |

## Events

An observer of `Routing`, `Routed` or `IRouterHistory.Changed` that throws never fails the route change or hides the observers after it: the exception goes to the `IRouteableErrorSink` (a trace without one). `OnEnteredAsync` and `OnLeftAsync` are treated the same way.

```csharp
router.Routing += (_, e) => { /* about to navigate */ };
router.Routed  += (_, e) => { /* navigation finished */ };
```

A handler that throws never fails or masks the route change, and a `Dispose` that throws when an entry leaves the history never fails it either. A coordination (`IRouteCoordinator`) that is rejected or fails is reported the same way, in addition to the result it returns, so an application that ignores that result still sees it. The callbacks you give to dialogs and notifications (`Opened`, `Closing`, `OnClick`...) are run through `RouteableErrors.Guard`, which reports an exception instead of letting it reach the UI; use it for your own callbacks run from an event handler. These errors are not lost: register an `IRouteableErrorSink` (`services.AddSingleton<IRouteableErrorSink, MySink>()`) to log them; without one they go to `System.Diagnostics.Trace`.

Some errors are reported where no container is at hand (the callbacks run by `Guard`, the follower of a region, a view model base). Those reach the sink set on `RouteableErrors.Default`, so one sink can receive everything, for instance to write to Serilog:

```csharp
public sealed class SerilogErrorSink : IRouteableErrorSink
{
    public void Report(string source, Exception exception)
        => Log.Warning(exception, "Routeables: {Source}", source);
}

var sink = new SerilogErrorSink();
RouteableErrors.Default = sink;                                  // errors reported without a container
services.AddSingleton<IRouteableErrorSink>(sink);                // errors reported with one
```

A sink registered in the container wins over `Default` for the errors that have a container.

## Subscribing once in a view

`InitializeAsync` of a view runs again each time its section is shown. Do not register a messenger or an event there: override `OnSubscribe` and `OnUnsubscribe` of `RouteableFor` (Avalonia, WPF, Uno, MAUI), as in Razor. `OnSubscribe` is called once for each view model the view shows (on the first `InitializeAsync`), and `OnUnsubscribe` when the view is disposed or gets another view model.

```csharp
public partial class HomeView : RouteableFor<HomeViewModel>
{
    protected override void OnSubscribe()
        => WeakReferenceMessenger.Default.Register<HomeView, MyMessage>(this, (view, message) => view.Handle(message));

    protected override void OnUnsubscribe()
        => WeakReferenceMessenger.Default.UnregisterAll(this);
}
```

If the view overrides `InitializeAsync`, call `base.InitializeAsync(args, ct)` so the hook runs.

### Subscribing once in a view model

`IRouteable` has the same pair for a view model (or any page that implements it): `OnSubscribe()` is called by the router once for each instance, the first time it enters it, before `OnEnteringAsync` (which runs again on every back and forward); `OnUnsubscribe()` is called when the router disposes the page because it left the history. A page the container owns (a singleton, a scoped page) is not disposed by the router, so `OnUnsubscribe` is not called for it. An exception in `OnSubscribe` fails the route change; one in `OnUnsubscribe` is reported to the `IRouteableErrorSink` and the page is still disposed.

## Work that is not awaited

`_ = Task.Run(...)` in `OnEnteringAsync` loses the exception of the task. Routeables ships no helper for it: catch the exception inside the task and report it where your application reports errors.

## Finding out why a route did not show

`GoToRouteAsync` returns a `RouteableResult` (`Success`, `Cancelled`, `Exception`) when the address does not lead to a page or a guard refuses; an exception of your own code (a guard, the constructor of a view model, `InitializeAsync`, `OnEnteringAsync`) is thrown to the caller, once the page that was shown is current again, so a caller that only tests `result.Success` must also catch. The page that was shown is entered again to put it back: if that `OnEnteringAsync` fails too, the failure goes to the error sink and is not thrown (the exception that started it is the one the caller gets), and the page stays current without having been entered again, so write `OnEnteringAsync` so that it can run twice in a row. A route change that the caller cancelled, or that `RouterConcurrency.CancelCurrent` replaced by a newer one, ends with an `OperationCanceledException`, not with a cancelled result. `RouteableMenuViewModelBase` writes the reason to the debug output when an entry is not shown, and calls the virtual `OnRoutingFailed(entry, result)`: override it to log, or put a breakpoint in it.

```csharp
protected override void OnRoutingFailed(IRouteableMenuEntry entry, RouteableResult result)
{
    base.OnRoutingFailed(entry, result);
    logger.LogWarning(result.Exception, "Route {Route} not shown (cancelled: {Cancelled})", entry.Route, result.Cancelled);
}
```

The `.pdb` files are inside the NuGet packages, with Source Link: in Visual Studio enable *Debug > Options > Enable Source Link support* and disable *Just My Code* to step into Routeables.
