using Cartenvo.NativeApp.Mobile.Services;
using Cartenvo.Plugin.Misc.NativeApp.Screens;

namespace Cartenvo.NativeApp.Mobile.Pages;

/// <summary>
/// The app's own sign-in screen, in place of the website's login page: the store's sign-in methods (Google, Facebook,
/// any other external authentication plugin) through the phone's browser (<see cref="BrowserSignIn"/>), and email
/// (or username) and password. Forgot password and Register open the website's pages. The store says what to show
/// (GET /app/v1/auth); everything signs in through nopCommerce's own sign-in.
/// </summary>
public sealed class LoginPage : ContentPage
{
    private readonly ScreenClient _client;
    private readonly Func<Task>? _signedIn;
    private readonly VerticalStackLayout _body = new() { Padding = new Thickness(20, 24), Spacing = 14 };
    private readonly Grid _waiting;
    private readonly Label _waitingText = new() { HorizontalTextAlignment = TextAlignment.Center, FontSize = 16 };
    private readonly Button _waitingCancel = new() { BackgroundColor = Colors.Transparent, TextColor = Color.FromArgb("#1F2328"), BorderColor = Color.FromArgb("#D0D7DE"), BorderWidth = 1 };
    private readonly Label _error = new() { TextColor = Color.FromArgb("#C62828"), IsVisible = false, AutomationId = "login-error" };
    private readonly ActivityIndicator _busy = new() { IsRunning = false, IsVisible = false };
    private AuthOptions? _options;
    private Entry? _name;
    private Entry? _password;
    private Button? _submit;
    private CancellationTokenSource? _browser;
    private bool _loaded;

    /// <param name="signedIn">Runs after a sign-in, once this screen is closed (a store page goes to its return URL).</param>
    public LoginPage(ScreenClient client, Func<Task>? signedIn = null)
    {
        _client = client;
        _signedIn = signedIn;
        BackgroundColor = Colors.White;
        _waitingCancel.Clicked += (_, _) => _browser?.Cancel();
        _waiting = new Grid
        {
            IsVisible = false,
            BackgroundColor = Color.FromRgba(255, 255, 255, 0.96),
            Padding = new Thickness(32),
            Children =
            {
                new VerticalStackLayout
                {
                    VerticalOptions = LayoutOptions.Center,
                    Spacing = 20,
                    Children = { new ActivityIndicator { IsRunning = true }, _waitingText, _waitingCancel }
                }
            }
        };
        Content = new Grid { Children = { new ScrollView { Content = _body }, _waiting } };
        _body.Children.Add(_busy);
        _busy.IsRunning = _busy.IsVisible = true;
    }

    /// <summary>The website's login page (/login, or /{language}/login with SEO-friendly language URLs).</summary>
    public static bool IsLoginPage(StoreConfig store, Uri url)
    {
        if (!store.IsStorePage(url))
            return false;
        var segments = url.AbsolutePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length switch
        {
            1 => segments[0].Equals("login", StringComparison.OrdinalIgnoreCase),
            2 => segments[0].Length is 2 or 5 && segments[1].Equals("login", StringComparison.OrdinalIgnoreCase),
            _ => false
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_loaded)
            return;
        _loaded = true;
        try
        {
            _options = await _client.AuthOptionsAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or ScreenException)
        {
            _body.Children.Clear();
            _body.Children.Add(new Label { Text = ex is ScreenException s ? s.Message : "Can't reach the store. Check your connection and try again." });
            _body.Children.Add(OutlineButton("Sign in on the website", OpenWebsiteLoginAsync));
            return;
        }
        Build(_options);
    }

    private string Text(string key, string fallback) =>
        _options?.Texts?.TryGetValue(key, out var text) == true && !string.IsNullOrWhiteSpace(text) ? text : fallback;

    private void Build(AuthOptions options)
    {
        Title = Text("title", "Log in");
        _waitingText.Text = Text("waiting", "Finish signing in in the browser, then come back here.");
        _waitingCancel.Text = Text("cancel", "Cancel");
        _body.Children.Clear();

        foreach (var method in options.Methods)
            _body.Children.Add(MethodButton(method));

        if (options.PasswordLogin)
        {
            if (options.Methods.Count > 0)
                _body.Children.Add(Divider(Text("or", "or")));
            _name = new Entry
            {
                Placeholder = Text("email", options.UsernamesEnabled ? "Username" : "Email"),
                Keyboard = options.UsernamesEnabled ? Keyboard.Plain : Keyboard.Email,
                IsSpellCheckEnabled = false,
                IsTextPredictionEnabled = false,
                ReturnType = ReturnType.Next,
                AutomationId = "login-email"
            };
            _password = new Entry { Placeholder = Text("password", "Password"), IsPassword = true, ReturnType = ReturnType.Done, AutomationId = "login-password" };
            _name.Completed += (_, _) => _password.Focus();
            _password.Completed += async (_, _) => await SignInAsync();
            _submit = new Button { Text = Text("signIn", "Log in"), TextColor = Colors.White, CornerRadius = 8, HeightRequest = 48, AutomationId = "login-submit" };
            _submit.SetDynamicResource(BackgroundColorProperty, "Primary");
            _submit.Clicked += async (_, _) => await SignInAsync();
            _body.Children.Add(_name);
            _body.Children.Add(_password);
            _body.Children.Add(_error);
            _body.Children.Add(_submit);
            if (options.ForgotPasswordUrl is { } forgot)
                _body.Children.Add(Link(Text("forgotPassword", "Forgot password?"), () => OpenWebAsync(forgot)));
        }
        else
        {
            _body.Children.Add(_error);
            _body.Children.Add(OutlineButton(Text("website", "Sign in on the website"), OpenWebsiteLoginAsync));
        }

        if (options.RegisterUrl is { } register)
        {
            _body.Children.Add(new BoxView { HeightRequest = 1, Color = Color.FromArgb("#E5E7EB"), Margin = new Thickness(0, 8) });
            _body.Children.Add(new Label { Text = Text("newCustomer", "New customer"), FontAttributes = FontAttributes.Bold });
            _body.Children.Add(OutlineButton(Text("register", "Register"), () => OpenWebAsync(register)));
        }
        _body.Children.Add(_busy);
        _busy.IsRunning = _busy.IsVisible = false;
    }

    /// <summary>A method's button, in its own branding for Google and Facebook.</summary>
    private View MethodButton(AuthMethod method)
    {
        var label = string.Format(Text("continueWith", "Continue with {0}"), method.Name);
        var (background, foreground, stroke, icon) = method.Kind switch
        {
            "google" => (Colors.White, Color.FromArgb("#1F1F1F"), Color.FromArgb("#747775"), (ImageSource)"signin_google.png"),
            "facebook" => (Color.FromArgb("#1877F2"), Colors.White, Color.FromArgb("#1877F2"), (ImageSource)"signin_facebook.png"),
            _ => (Colors.White, Color.FromArgb("#1F2328"), Color.FromArgb("#D0D7DE"),
                Uri.TryCreate(method.IconUrl, UriKind.Absolute, out var logo) ? ImageSource.FromUri(logo) : null)
        };
        if (method.Kind == "google")
            label = string.Format(Text("continueWith", "Continue with {0}"), "Google");
        else if (method.Kind == "facebook")
            label = string.Format(Text("continueWith", "Continue with {0}"), "Facebook");

        var button = new Border
        {
            BackgroundColor = background,
            Stroke = stroke,
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 },
            HeightRequest = 48,
            Padding = new Thickness(14, 0),
            AutomationId = "login-" + (method.Kind ?? method.Id),
            Content = new Grid
            {
                ColumnDefinitions = { new ColumnDefinition(24), new ColumnDefinition(GridLength.Star), new ColumnDefinition(24) },
                Children =
                {
                    new Image { Source = icon, WidthRequest = 22, HeightRequest = 22, VerticalOptions = LayoutOptions.Center },
                    new Label
                    {
                        Text = label,
                        TextColor = foreground,
                        FontSize = 16,
                        FontFamily = "OpenSansSemibold",
                        HorizontalTextAlignment = TextAlignment.Center,
                        VerticalOptions = LayoutOptions.Center
                    }.Column(1)
                }
            }
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await SignInWithAsync(method);
        button.GestureRecognizers.Add(tap);
        return button;
    }

    private async Task SignInWithAsync(AuthMethod method)
    {
        if (_browser != null)
            return;
        _error.IsVisible = false;
        _browser = new CancellationTokenSource();
        _waiting.IsVisible = true;
        try
        {
            var (code, verifier) = await BrowserSignIn.RunAsync(_client.Store.StoreUrl, method.Id, _browser.Token);
            await FinishAsync(await _client.ExchangeAsync(code, verifier));
        }
        catch (OperationCanceledException)
        {
            // The shopper cancelled: stay on the sign-in screen.
        }
        catch (SignInFailedException)
        {
            ShowError(Text("failed", "Signing in didn't finish. Please try again."));
        }
        catch (HttpRequestException)
        {
            ShowError("Can't reach the store. Check your connection and try again.");
        }
        finally
        {
            _waiting.IsVisible = false;
            _browser?.Dispose();
            _browser = null;
        }
    }

    private async Task SignInAsync()
    {
        if (_name == null || _password == null || _busy.IsRunning)
            return;
        _error.IsVisible = false;
        if (string.IsNullOrWhiteSpace(_name.Text) || string.IsNullOrEmpty(_password.Text))
        {
            ShowError(Text("email", "Email") + ", " + Text("password", "Password").ToLowerInvariant() + "?");
            return;
        }
        SetBusy(true);
        try
        {
            await FinishAsync(await _client.LoginAsync(_name.Text.Trim(), _password.Text));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            ShowError("Can't reach the store. Check your connection and try again.");
        }
        finally
        {
            _password.Text = "";
            SetBusy(false);
        }
    }

    private async Task FinishAsync(AuthResult result)
    {
        if (!result.Success)
        {
            ShowError(result.Message ?? Text("failed", "Signing in didn't finish. Please try again."));
            // Two-step verification and the like finish on the website's login page.
            if (result.Code == "website")
                await OpenWebsiteLoginAsync();
            return;
        }
        // Signed in: the phone's notifications and the cart badge follow the customer; screens reload for them.
        _ = Push.SyncAsync(_client);
        _ = CartBadge.RefreshAsync();
        await Navigation.PopAsync();
        if (_signedIn != null)
            await _signedIn();
    }

    private Task OpenWebsiteLoginAsync() =>
        Uri.TryCreate(_options?.LoginUrl, UriKind.Absolute, out var login)
            ? Navigation.PushAsync(new WebPage(login, _client, allowLoginPage: true))
            : Navigation.PushAsync(new WebPage(new Uri(_client.Store.StoreUrl, "login"), _client, allowLoginPage: true));

    private Task OpenWebAsync(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) ? Navigation.PushAsync(new WebPage(uri, _client)) : Task.CompletedTask;

    private void ShowError(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
    }

    private void SetBusy(bool busy)
    {
        _busy.IsRunning = _busy.IsVisible = busy;
        if (_submit != null)
            _submit.IsEnabled = !busy;
    }

    private static View Divider(string text) => new Grid
    {
        ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) },
        ColumnSpacing = 12,
        Margin = new Thickness(0, 6),
        Children =
        {
            new BoxView { HeightRequest = 1, Color = Color.FromArgb("#E5E7EB"), VerticalOptions = LayoutOptions.Center },
            new Label { Text = text, TextColor = Color.FromArgb("#6B7280") }.Column(1),
            new BoxView { HeightRequest = 1, Color = Color.FromArgb("#E5E7EB"), VerticalOptions = LayoutOptions.Center }.Column(2)
        }
    };

    private static View Link(string text, Func<Task> open)
    {
        var label = new Label { Text = text, TextDecorations = TextDecorations.Underline, HorizontalOptions = LayoutOptions.Start, Padding = new Thickness(0, 4) };
        label.SetDynamicResource(Label.TextColorProperty, "Primary");
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await open();
        label.GestureRecognizers.Add(tap);
        return label;
    }

    private static Button OutlineButton(string text, Func<Task> open)
    {
        var button = new Button
        {
            Text = text,
            BackgroundColor = Colors.White,
            TextColor = Color.FromArgb("#1F2328"),
            BorderColor = Color.FromArgb("#D0D7DE"),
            BorderWidth = 1,
            CornerRadius = 8,
            HeightRequest = 48
        };
        button.Clicked += async (_, _) => await open();
        return button;
    }
}

internal static class GridExtensions
{
    public static T Column<T>(this T view, int column) where T : BindableObject
    {
        Grid.SetColumn(view, column);
        return view;
    }
}
