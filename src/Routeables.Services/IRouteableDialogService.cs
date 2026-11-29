namespace Routeables.Services;

/// <summary>
/// Displays common, platform-agnostic dialog prompts (errors, confirmations,
/// and modal ViewModel-backed dialogs) without the caller needing to know
/// whether the app is running on Avalonia, MAUI, or Blazor.
/// </summary>
public interface IRouteableDialogService
{
    /// <summary>
    /// Begins an asynchronous operation to show the dialog.
    /// </summary>
    /// <param name="params">The content, buttons, and callbacks to show.</param>
    /// <returns>
    /// A task that completes with the <see cref="RouteableContentDialogResult"/>
    /// corresponding to whichever button the user tapped (or
    /// <see cref="RouteableContentDialogResult.None"/> if the dialog was dismissed
    /// without tapping a button, e.g. by pressing Escape or tapping outside).
    /// </returns>
    Task<RouteableContentDialogResult> ShowContentDialogAsync(RouteableContentDialog @params);

    /// <summary>
    /// Shows the dialog and awaits the user's response.
    /// </summary>
    /// <param name="params">The content, header, icon, and callbacks to show.</param>
    /// <param name="results">
    /// The set of standard results (e.g. OK/Cancel, Yes/No) the dialog
    /// should offer as buttons. The platform adapter renders one button
    /// per value supplied here.
    /// </param>
    /// <returns>
    /// The <see cref="RouteableTaskDialogResult"/> corresponding to
    /// whichever button the user tapped, or
    /// <see cref="RouteableTaskDialogResult.None"/> if the dialog was
    /// dismissed without tapping a button.
    /// </returns>
    Task<RouteableTaskDialogResult> ShowTaskDialogAsync(RouteableTaskDialog @params, params RouteableTaskDialogResult[] results);

    /// <summary>
    /// Shows an error dialog presenting the given exception's message
    /// (and, depending on the platform adapter, optionally its stack trace)
    /// with a single acknowledgement button.
    /// </summary>
    /// <param name="ex">The exception to display.</param>
    /// <param name="title">The dialog title; <see langword="null"/> for the word <c>Error</c>, as <see cref="Routeables.Abstraction.RouteableTexts.Button"/> writes it.</param>
    Task ShowErrorAsync(Exception ex, string? title = null);

    /// <summary>
    /// Shows an informational dialog with a single "OK" button.
    /// </summary>
    /// <param name="message">The message to display.</param>
    /// <param name="title">The dialog title; <see langword="null"/> for <see cref="Routeables.Abstraction.RouteableTexts.ApplicationTitle"/>.</param>
    Task ShowOkAsync(string message, string? title = null);

    /// <summary>
    /// Shows a confirmation dialog with "Yes" and "No" buttons.
    /// </summary>
    /// <param name="message">The message to display.</param>
    /// <param name="title">The dialog title; <see langword="null"/> for <see cref="Routeables.Abstraction.RouteableTexts.ApplicationTitle"/>.</param>
    /// <returns><see langword="true"/> if "Yes" was chosen; otherwise <see langword="false"/>.</returns>
    Task<bool> ShowYesNoAsync(string message, string? title = null);

    /// <summary>
    /// Shows a confirmation dialog with "OK" and "Cancel" buttons.
    /// </summary>
    /// <param name="message">The message to display.</param>
    /// <param name="title">The dialog title; <see langword="null"/> for <see cref="Routeables.Abstraction.RouteableTexts.ApplicationTitle"/>.</param>
    /// <returns><see langword="true"/> if "OK" was chosen; otherwise <see langword="false"/>.</returns>
    Task<bool> ShowOkCancelAsync(string message, string? title = null);

    /// <summary>
    /// Shows a confirmation dialog with "OK" and "Abort" buttons.
    /// </summary>
    /// <param name="message">The message to display.</param>
    /// <param name="title">The dialog title; <see langword="null"/> for <see cref="Routeables.Abstraction.RouteableTexts.ApplicationTitle"/>.</param>
    /// <returns><see langword="true"/> if "OK" was chosen; otherwise <see langword="false"/>.</returns>
    Task<bool> ShowOkAbortAsync(string message, string? title = null);

    /// <summary>
    /// Shows a confirmation dialog with "Yes", "No", and "Cancel" buttons.
    /// </summary>
    /// <param name="message">The message to display.</param>
    /// <param name="title">The dialog title; <see langword="null"/> for <see cref="Routeables.Abstraction.RouteableTexts.ApplicationTitle"/>.</param>
    /// <returns>The button chosen; <see cref="RouteableDialogAnswer.Cancel"/> for Cancel and for a dialog closed without a button.</returns>
    Task<RouteableDialogAnswer> ShowYesNoCancelAsync(string message, string? title = null);

    /// <summary>
    /// Shows a confirmation dialog with "Yes", "No", and "Abort" buttons.
    /// </summary>
    /// <param name="message">The message to display.</param>
    /// <param name="title">The dialog title; <see langword="null"/> for <see cref="Routeables.Abstraction.RouteableTexts.ApplicationTitle"/>.</param>
    /// <returns>The button chosen; <see cref="RouteableDialogAnswer.Cancel"/> for Abort and for a dialog closed without a button.</returns>
    Task<RouteableDialogAnswer> ShowYesNoAbortAsync(string message, string? title = null);
}

/// <summary>The answer to a dialog of three buttons (<see cref="IRouteableDialogService.ShowYesNoCancelAsync"/>, <see cref="IRouteableDialogService.ShowYesNoAbortAsync"/>).</summary>
public enum RouteableDialogAnswer
{
    /// <summary>Yes, the first button.</summary>
    Yes = 0,
    /// <summary>No, the second button.</summary>
    No = 1,
    /// <summary>Cancel or Abort, the third button, and a dialog closed without a button.</summary>
    Cancel = 2
}
