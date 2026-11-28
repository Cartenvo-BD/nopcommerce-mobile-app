using Cartenvo.Plugin.Misc.NativeApp.Screens;

namespace Cartenvo.NativeApp.Mobile.Services;

/// <summary>
/// The top bar drawn like the store website's header: the store's logo on the home tab, the header's background and
/// text colours on every tab, and a thin line in the store's colour under it. The store sends its header with every
/// screen (and the build bakes the one from the manifest into store.json for the first start), so a theme change on
/// the website reaches the app without an update.
/// </summary>
public static class AppHeader
{
    // Dynamic resources the bars, the accent line and the icons follow.
    public const string BackgroundKey = "HeaderBackground";
    public const string ForegroundKey = "HeaderForeground";
    public const string AccentKey = "HeaderAccent";

    public static StoreHeader? Current { get; private set; }

    /// <summary>What tapping the logo does (MainTabs: back to the home tab).</summary>
    public static Action? GoHome { get; set; }

    // The pages showing the logo, redrawn when it changes.
    private static readonly List<WeakReference<Page>> Branded = [];

    /// <summary>The defaults until the store's header is known: white, dark text, the app colour.</summary>
    public static void Init(ResourceDictionary resources, StoreHeader? header)
    {
        resources[BackgroundKey] = Colors.White;
        resources[ForegroundKey] = Color.FromArgb("#222222");
        resources[AccentKey] = resources.TryGetValue("Primary", out var primary) ? primary : Colors.Black;
        // Every page: the accent line on top of its content, right under the bar.
        resources.Add(new Style(typeof(ContentPage))
        {
            ApplyToDerivedTypes = true,
            Setters = { new Setter { Property = TemplatedPage.ControlTemplateProperty, Value = new ControlTemplate(AccentLine) } }
        });
        Apply(header, resources);
    }

    /// <summary>Takes the store's header (null: keep what there is).</summary>
    public static void Apply(StoreHeader? header, ResourceDictionary? resources = null)
    {
        resources ??= Application.Current?.Resources;
        if (header != null && header != Current && resources != null)
            Take(header, resources);
        // Again on each screen: the status bar's view may be new (first start, a re-created activity).
        ShowStatusBar();
    }

    private static void Take(StoreHeader header, ResourceDictionary resources)
    {
        var changed = Current?.LogoUrl != header.LogoUrl || Current?.Name != header.Name;
        Current = header;
        if (Parse(header.Background) is { } background)
            resources[BackgroundKey] = background;
        if (Parse(header.Foreground) is { } foreground)
            resources[ForegroundKey] = foreground;
        if (Parse(header.Accent) is { } accent)
            resources[AccentKey] = accent;
        if (!changed)
            return;
        foreach (var reference in Branded)
        {
            if (reference.TryGetTarget(out var page))
                NavigationPage.SetTitleView(page, Title());
        }
    }

    /// <summary>
    /// The store's logo in a page's bar instead of its name: pages carry their own heading (the website's page title,
    /// a native screen's heading), as on the website. Pages with their own bar content (the search box) keep it.
    /// </summary>
    public static void Brand(Page page)
    {
        if (NavigationPage.GetTitleView(page) != null)
            return;
        NavigationPage.SetTitleView(page, Title());
        Branded.RemoveAll(r => !r.TryGetTarget(out _));
        Branded.Add(new WeakReference<Page>(page));
    }

    /// <summary>A page's name as its heading, like the website's page titles (the bar shows the logo).</summary>
    public static Label Heading(string text) => new()
    {
        Text = text,
        FontSize = 22,
        FontAttributes = FontAttributes.Bold,
        TextColor = Color.FromArgb("#222222"),
        AutomationId = "page-heading"
    };

    /// <summary>The status bar in the header's background (Android; iOS's follows the bar).</summary>
    /// <param name="modal">A modal page: on Android it has its own window, app bar and status bar.</param>
    public static void ShowStatusBar(Page? modal = null)
    {
#if ANDROID
        if (Application.Current?.Resources.TryGetValue(BackgroundKey, out var value) == true && value is Color color)
            Platforms.Android.StatusBar.Set(color, modal?.Handler?.PlatformView as Android.Views.View);
#endif
    }

    /// <summary>The bar colours on a navigation page, and the logo on each of its pages.</summary>
    /// <param name="brand">False for a sheet that keeps its name in the bar (Filter).</param>
    public static void Style(NavigationPage page, bool brand = true)
    {
        page.SetDynamicResource(NavigationPage.BarBackgroundColorProperty, BackgroundKey);
        page.SetDynamicResource(NavigationPage.BarTextColorProperty, ForegroundKey);
        // A modal's own status bar, once it is on screen.
        page.Loaded += (_, _) => page.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(50), () => ShowStatusBar(page));
        if (!brand)
            return;
        if (page.CurrentPage is { } root)
            Brand(root);
        // Before the pushed page is drawn (ChildAdded), and after (Pushed) where the platform adds it late.
        page.ChildAdded += (_, e) => { if (e.Element is Page child) Brand(child); };
        page.Pushed += (_, e) => Brand(e.Page);
    }

    /// <summary>The home tab's title: the store's logo, or its name when it has none.</summary>
    public static View Title()
    {
        var header = Current;
        View view;
        if (header?.LogoUrl is { Length: > 0 } logo && !logo.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
        {
            view = new Image
            {
                Source = DevCertificates.Image(new Uri(logo)),
                Aspect = Aspect.AspectFit,
                HeightRequest = 30,
                MaximumWidthRequest = 180,
                HorizontalOptions = LayoutOptions.Start,
                VerticalOptions = LayoutOptions.Center
            };
        }
        else
        {
            var label = new Label { Text = header?.Name ?? "Shop", FontSize = 20, FontAttributes = FontAttributes.Bold, VerticalOptions = LayoutOptions.Center, MaxLines = 1 };
            label.SetDynamicResource(Label.TextColorProperty, ForegroundKey);
            view = label;
        }
        SemanticProperties.SetDescription(view, header?.Name ?? "Shop");
        view.AutomationId = "store-logo";
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => GoHome?.Invoke();
        view.GestureRecognizers.Add(tap);
        return view;
    }

    private static object AccentLine()
    {
        var line = new BoxView { HeightRequest = 2 };
        line.SetDynamicResource(BoxView.ColorProperty, AccentKey);
        var grid = new Grid { RowSpacing = 0, RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) } };
        grid.Add(line, 0, 0);
        grid.Add(new ContentPresenter(), 0, 1);
        return grid;
    }

    private static Color? Parse(string? value) => value is { Length: > 0 } && Color.TryParse(value, out var color) ? color : null;
}
