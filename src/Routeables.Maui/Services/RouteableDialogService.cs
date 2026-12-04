using Routeables.Abstraction.Bases;
using Routeables.Abstraction.Errors;
using Routeables.Services;

namespace Routeables.Maui.Services;

/// <summary>Message boxes of .NET MAUI (the dialog of the platform, with up to three buttons), shown over the current page of the window. On Windows one dialog is open at a time.</summary>
/// <param name="provider">The service provider used to create the MAUI context of a view shown in a dialog, when the current page has none.</param>
/// <param name="windowContext">Where the page to show the dialog over is found.</param>
/// <param name="messageBoxService">A message box service of the application that takes over every dialog, or <see langword="null"/> to use the platform's own.</param>
public class RouteableDialogService(
    IServiceProvider provider,
    IRouteableDialogWindowContext windowContext,
    IMessageBoxService? messageBoxService = null) :
    RouteableDialogServiceBase,
    IRouteableDialogService,
    IMessageBoxService
{
    // Null with the constructor that takes no provider.
    private readonly IServiceProvider? provider = provider;

    /// <summary>
    /// The same service without a service provider: a view shown in a dialog then needs the MAUI context of the current page.
    /// Both constructors are in every target of the package, so a library compiled for <c>net10.0</c> finds the one it calls on a device.
    /// </summary>
    /// <param name="windowContext">Where the page to show the dialog over is found.</param>
    /// <param name="messageBoxService">A message box service of the application that takes over every dialog, or <see langword="null"/> to use the platform's own.</param>
    public RouteableDialogService(IRouteableDialogWindowContext windowContext, IMessageBoxService? messageBoxService = null)
        : this(null!, windowContext, messageBoxService)
    {
    }

    // The context of a view shown in a dialog while the current page has none. Called by the platform targets only.
    private MauiContext CreateContext() => new(provider ?? throw new InvalidOperationException(
        "The current page has no MAUI context yet and this service was created without a service provider: the view cannot be shown in a dialog."));

    // The native implementation of IMessageBoxService: the interface's order is (title, message, buttons).
    Task<int> IRouteableMessageBoxBase.ShowMessageAsync(string title, string message, string buttons) => ShowMessageAsync(message, title, buttons);

    /// <summary>
    /// Shows the dialog of the platform (<see cref="DisplayThreeButtonsAsync{T}"/>): one button for one word, two for two, three for three, and the sheet of the platform for more. The confirmations (<see cref="IRouteableDialogService"/>) are written once, in
    /// <see cref="RouteableDialogServiceBase"/>.
    /// </summary>
    /// <param name="message">The message to display.</param>
    /// <param name="title">The dialog title.</param>
    /// <param name="buttonText">The buttons written together, one word per capital letter: <c>"YesNoCancel"</c>.</param>
    /// <returns>The index of the button chosen: 0 for the first.</returns>
    public override async Task<int> ShowMessageAsync(string message, string title, string buttonText)
    {
        if (messageBoxService != null)
            return await messageBoxService.ShowMessageAsync(title, message, buttonText);

        // Fails like the platform's dialog when there is no page to show it over.
        _ = windowContext.CurrentPage ?? throw new InvalidOperationException(
            "No active Page to host the content dialog popup.");

        // Every message box is the platform's dialog with up to three buttons (not DisplayAlert). The answer is the button's index, and a dialog
        // dismissed without a button (Back, Escape) answers with the last one, the cancel of an alert.
        // The buttons show what RouteableTexts.ButtonTranslator makes of the words; the answer is the index, so the language does not change it.
        var words = RouteableButtons.Labels(buttonText);
        switch (words.Count)
        {
            case 0:
            case 1:
                await DisplayThreeButtonsAsync<int>(title, message, words.Count == 0 ? RouteableTexts.Button("Ok") : words[0], null, null, 0, 1, 0);
                return 0;
            case 2:
                return await DisplayThreeButtonsAsync(title, message, words[0], words[1], null, 0, 1, 1);
            case 3:
                return await DisplayThreeButtonsAsync(title, message, words[0], words[1], words[2], 0, 1, 2);
            default:
                // More than three buttons do not fit a platform dialog: they become a sheet (an action sheet), the last button being the way out.
                return await DisplaySheetAsync(title, message, words);
        }
    }

    /// <summary>
    /// Shows the buttons as the sheet of the platform (<see cref="Routeables.Native.NativeDialogs.DisplaySheetAsync"/>, shared with WinUI 3 and Uno), or as MAUI's own action sheet
    /// (<c>DisplayActionSheetAsync</c>) where the platform has none (the plain <c>net10.0</c> target): the last word is the cancel button, the others the choices, and the message is under
    /// the title. Dismissing the sheet without a choice gives the last button, like the dialogs of up to three buttons.
    /// </summary>
    private async Task<int> DisplaySheetAsync(string title, string message, IReadOnlyList<string> words)
    {
        var page = windowContext.CurrentPage ?? throw new InvalidOperationException("No active Page to host the sheet.");
        var choices = words.Take(words.Count - 1).ToArray();
        var cancel = words[words.Count - 1];

        object? owner = null;
        bool? dark = null;
#if WINDOWS
        owner = page.Handler?.PlatformView is Microsoft.UI.Xaml.UIElement element ? element.XamlRoot : null;
        dark = Application.Current?.RequestedTheme == AppTheme.Dark ? true : Application.Current?.RequestedTheme == AppTheme.Light ? false : null;
#endif
        var native = await Routeables.Native.NativeDialogs.DisplaySheetAsync(title, message, choices, cancel, owner, dark);
        if (native.Shown)
            return native.Value;

        var heading = string.IsNullOrEmpty(message) ? title : string.IsNullOrEmpty(title) ? message : $"{title}\n{message}";
        var chosen = await page.DisplayActionSheetAsync(heading, cancel, null, choices);
        var index = chosen is null ? -1 : Array.IndexOf(choices, chosen);
        return index >= 0 ? index : words.Count - 1;
    }

    /// <summary>
    /// Displays a platform-native dialog with up to three buttons, using the appropriate native API
    /// for the current platform (Android alert dialog, WinUI content dialog, or an iOS/Mac Catalyst
    /// alert controller or form-sheet view controller), and awaits the user's selection.
    /// </summary>
    /// <typeparam name="T">The result type associated with each button.</typeparam>
    /// <param name="title">The dialog title.</param>
    /// <param name="content">The dialog content: a message string, or a view/element to embed.</param>
    /// <param name="primaryButtonText">The primary button's text, or <see langword="null"/> to omit it.</param>
    /// <param name="secondaryButtonText">The secondary button's text, or <see langword="null"/> to omit it.</param>
    /// <param name="closeButtonText">The close button's text, or <see langword="null"/> to omit it.</param>
    /// <param name="primaryResult">The result returned if the primary button is selected.</param>
    /// <param name="secondaryResult">The result returned if the secondary button is selected.</param>
    /// <param name="closeResult">The result returned if the close button is selected.</param>
    /// <returns>The result associated with the button the user selected.</returns>
    /// <exception cref="InvalidOperationException">There is no activity, window or page to show the dialog on.</exception>

    public async Task<T?> DisplayThreeButtonsAsync<T>(
         string? title, object? content,
         string? primaryButtonText, string? secondaryButtonText, string? closeButtonText,
         T primaryResult, T secondaryResult, T closeResult)
    {
        // The native platforms show the view as a platform view. The plain net10.0 target has none: the view goes as it is to a popup (see the
        // end of the method), which belongs to the caller, so it is not disconnected below.
        Element? hosted = null;
#if ANDROID || WINDOWS || IOS || MACCATALYST
        hosted = content as Element;
        if (hosted is not null)
        {
            content = Microsoft.Maui.Platform.ElementExtensions.ToPlatform(hosted, windowContext.CurrentPage?.Handler?.MauiContext ?? CreateContext());
        }
#endif

        try
        {
            // The platform dialog is the one from Routeables.Native, shared with WinUI 3 and Uno.
            object? owner = null;
            bool? dark = null;
#if WINDOWS
            owner = (windowContext.CurrentPage
                ?? throw new InvalidOperationException("No active Page to host the content dialog popup.")).Handler?.PlatformView is Microsoft.UI.Xaml.UIElement page ? page.XamlRoot : null;
            dark = Application.Current?.RequestedTheme == AppTheme.Dark ? true : Application.Current?.RequestedTheme == AppTheme.Light ? false : null;
#endif
            var native = await Routeables.Native.NativeDialogs.DisplayThreeButtonsAsync(
                title, content, primaryButtonText, secondaryButtonText, closeButtonText, primaryResult, secondaryResult, closeResult, owner, dark);
            if (native.Shown)
                return native.Value;

            // No native dialog for this content: the plain net10.0 target (a platform with no MAUI backend of its own) or, on Apple platforms,
            // content that is neither text nor a UIView (a MAUI view, say). The content dialog service draws the three buttons with MAUI views.
            var dialog = new RouteableContentDialog
            {
                Title = title,
                Content = content,
                PrimaryButtonText = primaryButtonText,
                SecondaryButtonText = secondaryButtonText,
                CloseButtonText = closeButtonText
            };

            var result = await ShowContentDialogAsync(dialog);
            return result switch
            {
                RouteableContentDialogResult.Primary => primaryResult,
                RouteableContentDialogResult.Secondary => secondaryResult,
                _ => closeResult
            };
        }
        finally
        {
            // The platform view was created for this dialog only: its handler holds it (and the element) until it is disconnected.
            hosted?.Handler?.DisconnectHandler();
        }
    }

    /// <inheritdoc />
    public override async Task<RouteableContentDialogResult> ShowContentDialogAsync(RouteableContentDialog @params)
    {
        ArgumentNullException.ThrowIfNull(@params);

        if (messageBoxService != null)
            return await messageBoxService.ShowContentDialogAsync(@params);

        var page = windowContext.CurrentPage
            ?? throw new InvalidOperationException(
                "No active Page to host the content dialog popup.");

        var popup = new ContentDialogPopup(@params);

        // The popup closes itself on the main thread, whichever thread asks.
        popup.Session.AllowCloseFromCode(close => close());
        popup.FirstAppearing += (_, _) => popup.Session.Opened();

        popup.Session.Opening();
        try
        {
            return await popup.ShowAsync(page);
        }
        finally
        {
            popup.Session.Release();
        }
    }

    private sealed class ContentDialogPopup : RouteablePopupPage<RouteableContentDialogResult>
    {
        public ContentDialogPopup(RouteableContentDialog p)
        {
            // The dialog is closed with the result its session decided.
            Session = new RouteableContentDialogSession(p, () => _ = CloseAsync(Session!.Result));
            Dialog = RouteableDialogContents.ForContentDialog(p, Session);
        }

        public RouteableContentDialogSession Session { get; }
    }

    /// <inheritdoc />
    public override async Task<RouteableTaskDialogResult> ShowTaskDialogAsync(RouteableTaskDialog @params, params RouteableTaskDialogResult[] results)
    {
        ArgumentNullException.ThrowIfNull(@params);

        if (messageBoxService != null)
            return await messageBoxService.ShowTaskDialogAsync(@params, results);

        var page = windowContext.CurrentPage
            ?? throw new InvalidOperationException("No active Page to host the task dialog.");

        var popup = new TaskDialogPopup(@params, results);
        popup.FirstAppearing += (_, _) => popup.Session.Opened();

        popup.Session.Opening();
        try
        {
            return await popup.ShowAsync(page);
        }
        finally
        {
            popup.Session.Release();
        }
    }

    /// <inheritdoc />
    public async Task<TResult?> ShowModalAsync<TViewModel, TResult>(
    TViewModel viewModel,
    Func<View> viewFactory)
    where TViewModel : ICloseableViewModel<TResult>
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(viewFactory);

        if (messageBoxService != null)
            return await messageBoxService.ShowModalAsync<TViewModel, TResult>(viewModel, viewFactory);

        var page = windowContext.CurrentPage
            ?? throw new InvalidOperationException(
                "No active Page to host the modal popup.");

        var view = viewFactory()
            ?? throw new InvalidOperationException(
                "The modal view factory returned null.");

        var popup = new ModalPopup<TResult>(viewModel, view);

        return await popup.ShowAsync(page);
    }

    private sealed class ModalPopup<TResult> : RouteablePopupPage<TResult>
    {
        private readonly ICloseableViewModel<TResult> _viewModel;

        public ModalPopup(ICloseableViewModel<TResult> viewModel, View view)
        {
            _viewModel = viewModel;
            _viewModel.CloseRequested += OnCloseRequested;

            // Styled like the platform's own dialog; the first command is the primary button.
            Dialog = RouteableDialogContents.ForModal(viewModel, view);
        }

        private async void OnCloseRequested(object? sender, TResult? result)
        {
            _viewModel.CloseRequested -= OnCloseRequested;
            try { await CloseAsync(result); }
            catch (Exception ex) { RouteableErrors.Report(null, ex, typeof(RouteableDialogService)); } // async void: an exception would end the application
        }

        // The page went away by other means than the view model closing it: stop listening to the view model.
        protected override void OnHandlerChanging(HandlerChangingEventArgs args)
        {
            base.OnHandlerChanging(args);
            if (args.NewHandler is null)
                _viewModel.CloseRequested -= OnCloseRequested;
        }
    }

    private sealed class TaskDialogPopup : RouteablePopupPage<RouteableTaskDialogResult>
    {
        public TaskDialogPopup(RouteableTaskDialog p, RouteableTaskDialogResult[] results)
        {
            // The dialog is closed with the result its session decided; without results it offers Close.
            Session = new RouteableTaskDialogSession(p, results, () => _ = CloseAsync(Session!.Result));
            Dialog = RouteableDialogContents.ForTaskDialog(p, Session);
        }

        public RouteableTaskDialogSession Session { get; }
    }
}