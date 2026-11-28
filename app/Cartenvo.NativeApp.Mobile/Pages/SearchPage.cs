using Cartenvo.NativeApp.Mobile.Services;
using Cartenvo.Plugin.Misc.NativeApp.Screens;
using Microsoft.Maui.Controls.Shapes;

namespace Cartenvo.NativeApp.Mobile.Pages;

/// <summary>
/// A native search box. While typing it lists the store's own suggestions; submitting opens the native results
/// screen, with the store's ranking, sort options and paging. When the store has a search panel (Cartenvo Advanced
/// Search) the suggestions come in its sections, as on the website: products with prices, categories, brands and
/// search words, a "Showing results for" line when the words were corrected, and before anything is typed its
/// popular searches and quick-access cards. It opens as a modal over the tab on screen (the Search tab), with the box
/// in the bar; results and anything tapped open on that tab, and the search closes.
/// </summary>
public sealed class SearchPage : ContentPage
{
    private readonly ScreenClient _client;
    private readonly ActionRunner _actions;
    private readonly INavigation? _target;
    private readonly SearchBar _box;
    private readonly ContentView _suggestions = new() { Margin = new Thickness(16, 0, 16, 16) };
    private CancellationTokenSource? _typing;
    private SuggestDocument? _last;

    // The "all results" row's action: not a store link, it runs the search.
    private static readonly OpenWebAction AllResults = new("nopapp:search");

    /// <param name="target">The tab's navigation results open on; null to open them on this page's own.</param>
    public SearchPage(ScreenClient client, ActionRunner actions, INavigation? target = null)
    {
        _client = client;
        _actions = actions;
        _target = target;
        Title = "Search";
        BackgroundColor = Color.FromArgb("#F7F7F7");

        // The box is the bar, like the website's header search.
        _box = new SearchBar { Placeholder = "Search store", AutomationId = "search-box", HorizontalOptions = LayoutOptions.Fill, VerticalOptions = LayoutOptions.Center };
        _box.SearchButtonPressed += async (_, _) => await SearchAsync();
        _box.TextChanged += async (_, e) => await SuggestAsync(e.NewTextValue);
        NavigationPage.SetTitleView(this, _box);
        _suggestions.Margin = new Thickness(16);
        Content = new ScrollView { Content = _suggestions };

        ToolbarItems.Add(new ToolbarItem
        {
            Text = "Scan",
            IconImageSource = "icon_scan.png",
            AutomationId = "search-scan",
            Command = new Command(async () => await GoAsync(n => n.PushAsync(new ScanPage(client, actions))))
        });
        if (target != null)
        {
            ToolbarItems.Add(new ToolbarItem
            {
                Text = "Close",
                IconImageSource = "icon_close.png",
                AutomationId = "search-close",
                Command = new Command(async () => await Navigation.PopModalAsync())
            });
        }
    }

    /// <summary>Closes the search (when it is a modal) and does the step on the tab underneath.</summary>
    private async Task GoAsync(Func<INavigation, Task> step)
    {
        _typing?.Cancel();
        _box.Unfocus();
        if (_target == null)
        {
            await step(Navigation);
            return;
        }
        await Navigation.PopModalAsync(false);
        await step(_target);
    }

    private Task OpenAsync(Cartenvo.Plugin.Misc.NativeApp.Screens.AppAction? action) => GoAsync(n => _actions.RunAsync(n, action));

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (string.IsNullOrEmpty(_box.Text))
        {
            // The keyboard once the box (in the bar) is on screen.
            Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(350), () => _box.Focus());
            // What the store's panel shows before anything is typed (popular searches, quick access).
            await SuggestAsync("");
        }
    }

    private async Task SearchAsync(string? words = null)
    {
        words = (words ?? _box.Text)?.Trim();
        if (string.IsNullOrEmpty(words))
            return;
        // A merchandising redirect for these exact words goes there instead of the results.
        if (words == _box.Text?.Trim() && _last is { Redirect: { } redirect } && _last.Query == words)
        {
            await OpenAsync(redirect);
            return;
        }
        await GoAsync(n => n.PushAsync(new ScreenPage("search", _client, _actions, "q=" + Uri.EscapeDataString(words), words)));
    }

    private async Task SuggestAsync(string? text)
    {
        _typing?.Cancel();
        var words = text?.Trim() ?? "";
        var typing = _typing = new CancellationTokenSource();
        try
        {
            // Ask once typing pauses, not on every key.
            if (words.Length > 0)
                await Task.Delay(250, typing.Token);
            var found = await _client.SuggestAsync(words, typing.Token);
            if (typing.IsCancellationRequested)
                return;
            _last = found;
            _suggestions.Content = found.Sections != null ? Sections(found, words) : Rows(found, words);
        }
        catch (TaskCanceledException)
        {
            // Typed on; a newer request is coming.
        }
    }

    /// <summary>nopCommerce's own suggestions: products as rows, then the full results when there are more.</summary>
    private View? Rows(SuggestDocument found, string words)
    {
        var rows = found.Items.Select(s => new LinkRow(s.Title, null, s.ImageUrl, s.Action, null)).ToList();
        if (rows.Count == 0)
            return null;
        if (found.More)
            rows.Add(new LinkRow($"“{words}”", null, null, AllResults, null));
        return BlockViews.LinkList(rows, action => action == AllResults ? SearchAsync() : OpenAsync(action), _ => Task.CompletedTask);
    }

    /// <summary>The store's search panel: its sections in order, then "See all results".</summary>
    private View? Sections(SuggestDocument found, string words)
    {
        var body = new VerticalStackLayout { Spacing = 14 };
        if (found.Corrected != null && words.Length > 0)
        {
            var line = new FormattedString();
            line.Spans.Add(new Span { Text = "Showing results for " });
            line.Spans.Add(new Span { Text = found.Corrected, FontAttributes = FontAttributes.Bold });
            body.Add(new Label { FormattedText = line, FontSize = 14, TextColor = Color.FromArgb("#4F5D77") });
        }
        foreach (var section in found.Sections!)
        {
            var view = section.Key switch
            {
                "products" or "trendingProducts" or "recentlyViewed" or "buyAgain" => Products(section.Items),
                "brands" => Chips(section.Items),
                "quickAccess" => Tiles(section.Items),
                _ when section.Items.All(i => i.ImageUrl == null && i.Price == null) => Words(section.Items),
                _ => List(section.Items)
            };
            body.Add(new VerticalStackLayout
            {
                Spacing = 6,
                Children = { Heading(section.Title ?? "", section.Key == "products" && found.Total > 0 ? found.Total.ToString() : null), view }
            });
        }
        if (words.Length > 0 && found.Sections!.Count > 0)
        {
            var all = new Button
            {
                Text = $"See all results for “{found.SearchFor ?? words}”",
                CornerRadius = 10,
                TextColor = Colors.White,
                BackgroundColor = BlockViews.Primary(),
                AutomationId = "search-all"
            };
            all.Clicked += async (_, _) => await SearchAsync(found.SearchFor ?? words);
            body.Add(all);
        }
        if (body.Children.Count == 0)
            return words.Length == 0 ? null : new Label { Text = "No suggestions; press search to look through everything.", TextColor = Colors.Gray };
        return body;
    }

    private static View Heading(string title, string? count)
    {
        var line = new FormattedString();
        line.Spans.Add(new Span { Text = title.ToUpperInvariant(), FontSize = 12, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#6B7380") });
        if (count != null)
            line.Spans.Add(new Span { Text = "  " + count, FontSize = 12, TextColor = Color.FromArgb("#9AA1AC") });
        return new Label { FormattedText = line };
    }

    /// <summary>Products: picture, brand line, name and price (old price struck through).</summary>
    private View Products(IReadOnlyList<Suggestion> items)
    {
        var list = new VerticalStackLayout { Spacing = 8 };
        foreach (var item in items)
        {
            var text = new VerticalStackLayout { Spacing = 1, VerticalOptions = LayoutOptions.Center };
            if (item.Subtitle != null)
                text.Add(new Label { Text = item.Subtitle.ToUpperInvariant(), FontSize = 11, TextColor = Color.FromArgb("#6B7380") });
            text.Add(new Label { Text = item.Title, FontSize = 15, FontAttributes = FontAttributes.Bold, MaxLines = 2, LineBreakMode = LineBreakMode.TailTruncation });
            if (item.Price != null)
            {
                var prices = new HorizontalStackLayout { Spacing = 6 };
                prices.Add(new Label { Text = item.Price, FontSize = 14 });
                if (item.OldPrice != null)
                    prices.Add(new Label { Text = item.OldPrice, FontSize = 13, TextColor = Colors.Gray, TextDecorations = TextDecorations.Strikethrough });
                text.Add(prices);
            }
            var row = new Grid { ColumnSpacing = 12, ColumnDefinitions = { new ColumnDefinition(56), new ColumnDefinition(GridLength.Star) } };
            row.Add(new Border
            {
                WidthRequest = 56, HeightRequest = 56, StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 8 },
                BackgroundColor = Color.FromArgb("#EEF1F4"),
                Content = new Image { Source = BlockViews.Picture(item.ImageUrl), Aspect = Aspect.AspectFill }
            }, 0);
            row.Add(text, 1);
            SemanticProperties.SetDescription(row, item.Price == null ? item.Title : $"{item.Title}, {item.Price}");
            BlockViews.OnTap(row, () => OpenAsync(item.Action));
            list.Add(row);
        }
        return list;
    }

    /// <summary>Brands as rounded chips in one row that scrolls sideways.</summary>
    private View Chips(IReadOnlyList<Suggestion> items)
    {
        var row = new HorizontalStackLayout { Spacing = 8 };
        foreach (var item in items)
        {
            var chip = new Border
            {
                Padding = new Thickness(14, 8), StrokeThickness = 1, Stroke = Color.FromArgb("#D5DCE3"),
                StrokeShape = new RoundRectangle { CornerRadius = 18 }, BackgroundColor = Colors.White,
                Content = new Label { Text = item.Title, FontSize = 14 }
            };
            SemanticProperties.SetDescription(chip, item.Title);
            BlockViews.OnTap(chip, () => OpenAsync(item.Action));
            row.Add(chip);
        }
        return new ScrollView { Orientation = ScrollOrientation.Horizontal, HorizontalScrollBarVisibility = ScrollBarVisibility.Never, Content = row };
    }

    /// <summary>Search words (popular, suggested): one per row, each runs its search.</summary>
    private View Words(IReadOnlyList<Suggestion> items) =>
        BlockViews.LinkList(items.Select(i => new LinkRow("⌕  " + i.Title, i.Subtitle, null, i.Action, null)).ToList(),
            action => OpenAsync(action), _ => Task.CompletedTask);

    /// <summary>Categories, pages and the like: rows with their picture and line.</summary>
    private View List(IReadOnlyList<Suggestion> items) =>
        BlockViews.LinkList(items.Select(i => new LinkRow(i.Title, i.Subtitle ?? i.Price, i.ImageUrl, i.Action, null)).ToList(),
            action => OpenAsync(action), _ => Task.CompletedTask);

    /// <summary>Quick-access cards: picture with its title and line, two per row.</summary>
    private View Tiles(IReadOnlyList<Suggestion> items)
    {
        var grid = new Grid { ColumnSpacing = 10, RowSpacing = 10, ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) } };
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (i % 2 == 0)
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var words = new VerticalStackLayout { Padding = new Thickness(10, 8), VerticalOptions = LayoutOptions.End, BackgroundColor = Color.FromRgba(0, 0, 0, 0.45) };
            words.Add(new Label { Text = item.Title, FontSize = 15, FontAttributes = FontAttributes.Bold, TextColor = Colors.White });
            if (item.Subtitle != null)
                words.Add(new Label { Text = item.Subtitle, FontSize = 12, TextColor = Colors.White });
            var tile = new Border
            {
                HeightRequest = 130, StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 10 }, BackgroundColor = BlockViews.Primary(),
                Content = new Grid { Children = { new Image { Source = BlockViews.Picture(item.ImageUrl), Aspect = Aspect.AspectFill }, words } }
            };
            SemanticProperties.SetDescription(tile, item.Title);
            BlockViews.OnTap(tile, () => OpenAsync(item.Action));
            grid.Add(tile, i % 2, i / 2);
        }
        return grid;
    }
}
