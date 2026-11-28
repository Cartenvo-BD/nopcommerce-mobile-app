using Cartenvo.Plugin.Misc.NativeApp.Screens;
using AppAction = Cartenvo.Plugin.Misc.NativeApp.Screens.AppAction;
using Microsoft.Maui.Controls.Shapes;

namespace Cartenvo.NativeApp.Mobile.Pages;

/// <summary>
/// Turns each block of a screen document into native views. A block type with no case here is not drawn (the
/// converter already drops types the schema doesn't know).
/// </summary>
public static class BlockViews
{
    /// <param name="openRow">Opens the sub-list of a <see cref="LinkRow"/> that has children.</param>
    /// <param name="storeUrl">Base URL for <see cref="HtmlZoneBlock"/> content (its relative links and pictures).</param>
    public static View? Create(Block block, Func<AppAction?, Task> run, Func<LinkRow, Task> openRow, Uri storeUrl) => block switch
    {
        BannerCarouselBlock b => Banners(b, run),
        CategoryGridBlock b => b.Layout == "row" ? CategoryRow(b, run) : Categories(b, run),
        ProductCarouselBlock b => Products(b, run),
        LinkListBlock { Layout: "expand" } b => Section(b.Title, MenuViews.ExpandList(b.Items, run)),
        LinkListBlock { Layout: "icons" } b => Section(b.Title, MenuViews.IconRow(b.Items, run)),
        LinkListBlock b => Section(b.Title, LinkList(b.Items, run, openRow)),
        HtmlZoneBlock b => Section(b.Title, HtmlZone(b, run, storeUrl)),
        TextBlock b => Text(b, run),
        CountdownBlock b => Countdown(b, run),
        FeatureGridBlock b => Section(b.Title, Features(b, run)),
        ProductTabsBlock b => ProductTabs(b, run),
        _ => null
    };

    /// <summary>Selling points, two per row: a picture when there is one, the heading and a line of text.</summary>
    private static View Features(FeatureGridBlock block, Func<AppAction?, Task> run)
    {
        const int columns = 2;
        var grid = new Grid { ColumnSpacing = 10, RowSpacing = 10 };
        for (var c = 0; c < columns; c++)
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        for (var i = 0; i < block.Items.Count; i++)
        {
            var feature = block.Items[i];
            if (i % columns == 0)
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var body = new VerticalStackLayout { Spacing = 2 };
            if (Picture(feature.ImageUrl) is { } picture)
                body.Add(new Image { Source = picture, HeightRequest = 28, WidthRequest = 28, HorizontalOptions = LayoutOptions.Start, Margin = new Thickness(0, 0, 0, 4) });
            if (!string.IsNullOrWhiteSpace(feature.Title))
                body.Add(new Label { Text = feature.Title, FontSize = 14, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#253D4E") });
            if (!string.IsNullOrWhiteSpace(feature.Text))
                body.Add(new Label { Text = feature.Text, FontSize = 12, TextColor = Color.FromArgb("#5F6B7A") });
            var card = new Border
            {
                Padding = 12,
                StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = 10 },
                BackgroundColor = Color.FromArgb("#F2F6F5"),
                Content = body
            };
            SemanticProperties.SetDescription(card, $"{feature.Title}. {feature.Text}");
            if (feature.Action != null)
                OnTap(card, () => run(feature.Action));
            grid.Add(card, i % columns, i / columns);
        }
        return grid;
    }

    /// <summary>Tabs of products: a row of tab buttons over the chosen tab's products (first tab at first).</summary>
    private static View? ProductTabs(ProductTabsBlock block, Func<AppAction?, Task> run)
    {
        var tabs = block.Tabs.Where(t => t.Items.Count > 0).ToList();
        if (tabs.Count == 0)
            return null;
        var content = new ContentView();
        var buttons = new HorizontalStackLayout { Spacing = 8 };
        AppAction? more = null;
        View? moreLink = null;
        if (block.More != null || tabs.Any(t => t.More != null))
        {
            moreLink = new Label { Text = block.MoreLabel ?? "See all", FontSize = 15, VerticalOptions = LayoutOptions.Center };
            moreLink.SetDynamicResource(Label.TextColorProperty, "Primary");
            OnTap(moreLink, () => run(more));
        }
        void Show(int index)
        {
            for (var i = 0; i < buttons.Children.Count; i++)
            {
                var chip = (Border)buttons.Children[i];
                var label = (Label)chip.Content!;
                var selected = i == index;
                chip.BackgroundColor = selected ? Primary() : Color.FromArgb("#EEF1F4");
                label.TextColor = selected ? Colors.White : Color.FromArgb("#253D4E");
                SemanticProperties.SetDescription(chip, selected ? $"{label.Text}, selected" : label.Text);
            }
            var tab = tabs[index];
            more = block.More ?? tab.More;
            if (moreLink != null)
                moreLink.IsVisible = more != null;
            content.Content = Products(new ProductCarouselBlock { Id = block.Id, Layout = block.Layout, Items = tab.Items }, run);
        }
        for (var i = 0; i < tabs.Count; i++)
        {
            var index = i;
            var chip = new Border
            {
                Padding = new Thickness(14, 7),
                StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = 16 },
                Content = new Label { Text = tabs[i].Title, FontSize = 14, FontAttributes = FontAttributes.Bold }
            };
            OnTap(chip, () => { Show(index); return Task.CompletedTask; });
            buttons.Add(chip);
        }
        Show(0);
        var body = new VerticalStackLayout
        {
            Spacing = 10,
            Children = { new ScrollView { Orientation = ScrollOrientation.Horizontal, HorizontalScrollBarVisibility = ScrollBarVisibility.Never, Content = buttons }, content }
        };
        return Section(block.Title, body, moreLink);
    }

    /// <summary>A heading and a paragraph; the whole block is one tap target when it has an action.</summary>
    private static View? Text(TextBlock block, Func<AppAction?, Task> run)
    {
        if (string.IsNullOrWhiteSpace(block.Title) && string.IsNullOrWhiteSpace(block.Text))
            return null;
        var body = new VerticalStackLayout { Spacing = 4 };
        if (!string.IsNullOrWhiteSpace(block.Title))
            body.Add(new Label { Text = block.Title, FontSize = 18, FontAttributes = FontAttributes.Bold });
        if (!string.IsNullOrWhiteSpace(block.Text))
            body.Add(new Label { Text = block.Text, FontSize = 15, TextColor = Color.FromArgb("#424242") });
        if (block.Action == null)
            return body;
        var card = Card(body);
        OnTap(card, () => run(block.Action));
        return card;
    }

    /// <summary>
    /// A timed sale: heading, a line of text and the time left (days, hours, minutes, seconds), ticking each second.
    /// It hides itself when the time is up.
    /// </summary>
    private static View? Countdown(CountdownBlock block, Func<AppAction?, Task> run)
    {
        var ends = DateTime.SpecifyKind(block.EndsAt, DateTimeKind.Utc);
        if (ends <= DateTime.UtcNow)
            return null;
        var timer = new Label { FontSize = 24, FontAttributes = FontAttributes.Bold, TextColor = Colors.White };
        var body = new VerticalStackLayout { Spacing = 4 };
        if (!string.IsNullOrWhiteSpace(block.Title))
            body.Add(new Label { Text = block.Title, FontSize = 18, FontAttributes = FontAttributes.Bold, TextColor = Colors.White });
        if (!string.IsNullOrWhiteSpace(block.Text))
            body.Add(new Label { Text = block.Text, FontSize = 15, TextColor = Colors.White });
        body.Add(timer);
        var box = new Border
        {
            Padding = 14,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Content = body
        };
        if (block.Color != null)
            box.BackgroundColor = Color.FromArgb(block.Color);
        else
            box.SetDynamicResource(VisualElement.BackgroundColorProperty, "Primary");

        void Tick()
        {
            var left = ends - DateTime.UtcNow;
            if (left <= TimeSpan.Zero)
            {
                box.IsVisible = false;
                return;
            }
            timer.Text = left.Days > 0 ? $"{left.Days}d {left.Hours:00}:{left.Minutes:00}:{left.Seconds:00}" : $"{left.Hours:00}:{left.Minutes:00}:{left.Seconds:00}";
            SemanticProperties.SetDescription(timer, $"{left.Days} days {left.Hours} hours {left.Minutes} minutes left");
        }
        Tick();
        var ticker = box.Dispatcher.CreateTimer();
        ticker.Interval = TimeSpan.FromSeconds(1);
        ticker.Tick += (_, _) => Tick();
        box.Loaded += (_, _) => ticker.Start();
        box.Unloaded += (_, _) => ticker.Stop();
        if (block.Action != null)
            OnTap(box, () => run(block.Action));
        return box;
    }

    /// <summary>Round pictures with the name under them, in one row that scrolls sideways (categories, brands).</summary>
    private static View CategoryRow(CategoryGridBlock block, Func<AppAction?, Task> run)
    {
        var row = new HorizontalStackLayout { Spacing = 14 };
        foreach (var tile in block.Items)
        {
            var picture = new Border
            {
                WidthRequest = 68,
                HeightRequest = 68,
                StrokeShape = new Ellipse(),
                Stroke = Color.FromArgb("#E0E0E0"),
                StrokeThickness = 1,
                BackgroundColor = Colors.White,
                Content = new Image { Source = Picture(tile.ImageUrl), Aspect = Aspect.AspectFill }
            };
            var item = new VerticalStackLayout
            {
                Spacing = 4,
                WidthRequest = 76,
                Children = { picture, new Label { Text = tile.Name, FontSize = 12, HorizontalTextAlignment = TextAlignment.Center, MaxLines = 2, LineBreakMode = LineBreakMode.TailTruncation } }
            };
            SemanticProperties.SetDescription(item, tile.Name);
            OnTap(item, () => run(tile.Action));
            row.Add(item);
        }
        return Section(block.Title, new ScrollView { Orientation = ScrollOrientation.Horizontal, HorizontalScrollBarVisibility = ScrollBarVisibility.Never, Content = row });
    }

    /// <summary>
    /// What a store add-on renders into a widget zone, in a small web view as tall as its content. Its links open
    /// like any store link (the app-mode web view, or the browser for other sites); it never navigates itself.
    /// </summary>
    private static View HtmlZone(HtmlZoneBlock block, Func<AppAction?, Task> run, Uri storeUrl)
    {
        var web = new WebView
        {
            HeightRequest = block.HeightHint ?? 80,
            BackgroundColor = Colors.Transparent,
            Source = new HtmlWebViewSource
            {
                BaseUrl = storeUrl.ToString(),
                Html = "<!doctype html><html class=\"nopapp nopapp-zone\"><head><meta charset=\"utf-8\">" +
                       "<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">" +
                       "<style>html,body{margin:0;padding:0;background:transparent;font:15px/1.4 sans-serif;color:#212121}" +
                       // flow-root keeps the content's own margins (a topic's <p>) inside the measured box.
                       "#nopapp-zone{display:flow-root}" +
                       "img,iframe,video{max-width:100%;height:auto}a{color:#1565C0}</style></head>" +
                       $"<body><div id=\"nopapp-zone\">{block.Html}</div></body></html>"
            }
        };
        AutomationProperties.SetName(web, block.Zone);
        var loaded = false;
        web.Navigating += (_, e) =>
        {
            // The first load is the zone itself; anything after it is a tap on a link.
            if (!loaded)
                return;
            e.Cancel = true;
            if (Services.AppBridge.IsMessage(e.Url))
                Services.AppBridge.Receive(e.Url);
            else if (Uri.TryCreate(e.Url, UriKind.Absolute, out var link) && link.Scheme is "http" or "https")
                _ = run(new OpenWebAction(link.ToString()));
        };
        web.Navigated += async (_, _) =>
        {
            loaded = true;
            // Measure now and once more after pictures had a moment to load.
            for (var pass = 0; pass < 2; pass++)
            {
                try
                {
                    var height = await web.EvaluateJavaScriptAsync(
                        "Math.ceil(document.getElementById('nopapp-zone').getBoundingClientRect().height)");
                    if (double.TryParse(height?.Trim('"'), System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out var px) && px > 0)
                        web.HeightRequest = px;
                }
                catch (Exception)
                {
                    // Keep the hinted height.
                }
                await Task.Delay(1000);
            }
        };
        return web;
    }

    /// <summary>Rows in one card, like a settings list: title, optional subtitle, a chevron when the row opens something.</summary>
    public static View LinkList(IReadOnlyList<LinkRow> rows, Func<AppAction?, Task> run, Func<LinkRow, Task> openRow)
    {
        var list = new VerticalStackLayout();
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (i > 0)
                list.Add(new BoxView { HeightRequest = 1, Color = Color.FromArgb("#EEEEEE"), Margin = new Thickness(16, 0, 0, 0) });

            var opens = row.Children is { Count: > 0 } || row.Action != null;
            var text = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
            text.Add(new Label { Text = row.Title, FontSize = 16, TextColor = opens ? Color.FromArgb("#212121") : Colors.Gray });
            if (!string.IsNullOrWhiteSpace(row.Subtitle))
                text.Add(new Label { Text = row.Subtitle, FontSize = 13, TextColor = Colors.Gray });

            var line = new Grid
            {
                Padding = new Thickness(16, 14),
                ColumnSpacing = 12,
                MinimumHeightRequest = 52,
                BackgroundColor = Colors.White,
                ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }
            };
            if (row.Icon != null)
                line.Add(MenuViews.Icon(row.Icon, 22, Primary()), 0);
            else if (Picture(row.ImageUrl) is { } picture)
                line.Add(new Image { Source = picture, WidthRequest = 32, HeightRequest = 32, Aspect = Aspect.AspectFit }, 0);
            line.Add(text, 1);
            if (opens)
                line.Add(new Label { Text = "›", FontSize = 22, TextColor = Colors.Gray, VerticalOptions = LayoutOptions.Center }, 2);
            SemanticProperties.SetDescription(line, string.IsNullOrWhiteSpace(row.Subtitle) ? row.Title : $"{row.Title}, {row.Subtitle}");

            if (row.Children is { Count: > 0 })
                OnTap(line, () => openRow(row));
            else if (row.Action != null)
                OnTap(line, () => run(row.Action));
            list.Add(line);
        }
        return new Border
        {
            Stroke = Color.FromArgb("#E0E0E0"),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            BackgroundColor = Colors.White,
            Content = list
        };
    }

    private static View? Banners(BannerCarouselBlock block, Func<AppAction?, Task> run)
    {
        var items = block.Items.Where(b => b.Caption?.EndsAt is not { } end || DateTime.SpecifyKind(end, DateTimeKind.Utc) > DateTime.UtcNow).ToList();
        if (items.Count == 0)
            return null;
        if (block.Layout == "stack")
        {
            // Every banner, one under another, each as tall as its picture shape needs (or the default height).
            var stack = new VerticalStackLayout { Spacing = 12 };
            foreach (var banner in items)
            {
                var view = BannerView(run);
                view.BindingContext = banner;
                if (block.AspectRatio is double r and > 0)
                    view.SizeChanged += (_, _) => { if (view.Width > 0) view.HeightRequest = Math.Round(view.Width / r); };
                else
                    view.HeightRequest = banner.Caption?.Price != null ? 230 : 180;
                stack.Add(view);
            }
            return stack;
        }
        var carousel = new CarouselView
        {
            ItemsSource = items,
            HeightRequest = 190,
            Loop = items.Count > 1,
            ItemTemplate = new DataTemplate(() => BannerView(run))
        };
        var dots = new IndicatorView { HorizontalOptions = LayoutOptions.Center, IndicatorColor = Colors.LightGray, SelectedIndicatorColor = Colors.DimGray };
        carousel.IndicatorView = dots;
        // The store's picture shape (width ÷ height): as tall as the screen width needs.
        if (block.AspectRatio is double ratio and > 0)
            carousel.SizeChanged += (_, _) =>
            {
                if (carousel.Width > 0)
                    carousel.HeightRequest = Math.Round(carousel.Width / ratio);
            };

        if (block.AutoplayMs is > 0 && items.Count > 1)
        {
            var timer = carousel.Dispatcher.CreateTimer();
            timer.Interval = TimeSpan.FromMilliseconds(block.AutoplayMs.Value);
            timer.Tick += (_, _) => carousel.Position = (carousel.Position + 1) % items.Count;
            carousel.Loaded += (_, _) => timer.Start();
            carousel.Unloaded += (_, _) => timer.Stop();
        }
        return new VerticalStackLayout { Spacing = 6, Children = { carousel, dots } };
    }

    /// <summary>
    /// One banner, bound to a <see cref="Banner"/>: the picture filling the box, and the caption (when the banner has
    /// one) over its left side, on a soft fade so it stays readable on any picture. A tap runs the banner's action.
    /// </summary>
    private static View BannerView(Func<AppAction?, Task> run)
    {
        var image = new Image { Aspect = Aspect.AspectFill };
        var caption = new ContentView();
        var box = new Grid { Children = { image, caption } };
        IDispatcherTimer? ticker = null;
        box.BindingContextChanged += (_, _) =>
        {
            ticker?.Stop();
            caption.Content = null;
            if (box.BindingContext is not Banner banner)
                return;
            image.Source = Picture(banner.ImageUrl);
            SemanticProperties.SetDescription(box, banner.Caption?.Heading?.Replace('\n', ' ') ?? banner.Alt ?? banner.Title);
            if (banner.Caption is { } words)
                (caption.Content, ticker) = Caption(words, box);
            if (ticker != null && box.IsLoaded)
                ticker.Start();
        };
        box.Loaded += (_, _) => ticker?.Start();
        box.Unloaded += (_, _) => ticker?.Stop();
        OnTap(box, () => run((box.BindingContext as Banner)?.Action));
        return new Border { StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 10 }, Content = box };
    }

    /// <summary>A banner's words; the timer (when it ends) ticks each second and hides <paramref name="banner"/> at the end.</summary>
    private static (View, IDispatcherTimer?) Caption(BannerCaption words, VisualElement banner)
    {
        var ink = Color.FromArgb("#253D4E");
        var end = words.Align == "end";
        var text = new VerticalStackLayout { Spacing = 3, VerticalOptions = LayoutOptions.Center, Padding = new Thickness(16, 12), MaximumWidthRequest = 240, HorizontalOptions = end ? LayoutOptions.End : LayoutOptions.Start };
        if (!string.IsNullOrWhiteSpace(words.Kicker))
            text.Add(new Label { Text = words.Kicker, FontSize = 12, TextColor = Color.FromArgb("#6B7380") });
        if (!string.IsNullOrWhiteSpace(words.Heading))
        {
            var heading = new Label { Text = words.Heading, FontSize = 19, FontAttributes = FontAttributes.Bold, TextColor = ink, LineHeight = 1.1 };
            text.Add(heading);
        }
        if (!string.IsNullOrWhiteSpace(words.Text))
            text.Add(new Label { Text = words.Text, FontSize = 13, TextColor = Color.FromArgb("#4F5D77") });
        if (words.Price != null)
        {
            var prices = new HorizontalStackLayout { Spacing = 8, Margin = new Thickness(0, 4, 0, 0) };
            var price = new Label { Text = words.Price, FontSize = 18, FontAttributes = FontAttributes.Bold };
            price.SetDynamicResource(Label.TextColorProperty, "Primary");
            prices.Add(price);
            if (words.OldPrice != null)
                prices.Add(new Label { Text = words.OldPrice, FontSize = 14, TextDecorations = TextDecorations.Strikethrough, TextColor = Colors.Gray, VerticalOptions = LayoutOptions.Center });
            text.Add(prices);
        }
        IDispatcherTimer? ticker = null;
        if (words.EndsAt is { } endsAt)
        {
            var ends = DateTime.SpecifyKind(endsAt, DateTimeKind.Utc);
            var timer = new Label { FontSize = 15, FontAttributes = FontAttributes.Bold, TextColor = ink };
            void Tick()
            {
                var left = ends - DateTime.UtcNow;
                if (left <= TimeSpan.Zero)
                {
                    banner.IsVisible = false;
                    ticker?.Stop();
                    return;
                }
                timer.Text = left.Days > 0 ? $"{left.Days}d {left.Hours:00}:{left.Minutes:00}:{left.Seconds:00}" : $"{left.Hours:00}:{left.Minutes:00}:{left.Seconds:00}";
            }
            Tick();
            ticker = banner.Dispatcher.CreateTimer();
            ticker.Interval = TimeSpan.FromSeconds(1);
            ticker.Tick += (_, _) => Tick();
            text.Add(timer);
        }
        if (!string.IsNullOrWhiteSpace(words.Button))
        {
            var button = new Label { Text = words.Button + "  →", FontSize = 13, FontAttributes = FontAttributes.Bold, Margin = new Thickness(0, 6, 0, 0) };
            button.SetDynamicResource(Label.TextColorProperty, "Primary");
            text.Add(button);
        }
        // White fading to clear from the words' side: they stay readable whatever the picture.
        var fade = new BoxView
        {
            Background = new LinearGradientBrush(
                [new GradientStop(Color.FromRgba(255, 255, 255, 0.78), 0f), new GradientStop(Color.FromRgba(255, 255, 255, 0.45), 0.5f), new GradientStop(Colors.Transparent, 0.8f)],
                new Point(end ? 1 : 0, 0), new Point(end ? 0 : 1, 0))
        };
        return (new Grid { Children = { fade, text } }, ticker);
    }

    private static View Categories(CategoryGridBlock block, Func<AppAction?, Task> run)
    {
        const int columns = 2;
        var grid = new Grid { ColumnSpacing = 12, RowSpacing = 12 };
        for (var c = 0; c < columns; c++)
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

        for (var i = 0; i < block.Items.Count; i++)
        {
            var tile = block.Items[i];
            if (i % columns == 0)
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var view = Card(new VerticalStackLayout
            {
                Spacing = 6,
                Children =
                {
                    new Image { Source = Picture(tile.ImageUrl), HeightRequest = 96, Aspect = Aspect.AspectFit },
                    new Label { Text = tile.Name, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.Center, MaxLines = 2 }
                }
            });
            OnTap(view, () => run(tile.Action));
            grid.Add(view, i % columns, i / columns);
        }
        return Section(block.Title, grid);
    }

    private static View Products(ProductCarouselBlock block, Func<AppAction?, Task> run)
    {
        View? more = null;
        if (block.More != null)
        {
            more = new Label { Text = block.MoreLabel ?? "See all", FontSize = 15, VerticalOptions = LayoutOptions.Center };
            more.SetDynamicResource(Label.TextColorProperty, "Primary");
            OnTap(more, () => run(block.More));
        }
        if (block.Layout == "grid")
        {
            const int columns = 2;
            var grid = new Grid { ColumnSpacing = 12, RowSpacing = 12 };
            for (var c = 0; c < columns; c++)
                grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            for (var i = 0; i < block.Items.Count; i++)
            {
                var product = block.Items[i];
                if (i % columns == 0)
                    grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                var card = ProductCardView(product, width: null);
                OnTap(card, () => run(product.Action));
                grid.Add(card, i % columns, i / columns);
            }
            return Section(block.Title, grid, more);
        }

        var row = new HorizontalStackLayout { Spacing = 12 };
        foreach (var product in block.Items)
        {
            var card = ProductCardView(product, width: 150);
            OnTap(card, () => run(product.Action));
            row.Add(card);
        }
        // Not virtualised: fine for the 4–20 items a home-page block has.
        return Section(block.Title, new ScrollView { Orientation = ScrollOrientation.Horizontal, HorizontalScrollBarVisibility = ScrollBarVisibility.Never, Content = row }, more);
    }

    /// <param name="width">Fixed width in a carousel; null fills the cell of a product grid.</param>
    public static View ProductCardView(ProductCard product, double? width)
    {
        var prices = new HorizontalStackLayout { Spacing = 6 };
        if (product.Price != null)
            prices.Add(new Label { Text = product.Price, FontAttributes = FontAttributes.Bold });
        if (product.OldPrice != null)
            prices.Add(new Label { Text = product.OldPrice, TextDecorations = TextDecorations.Strikethrough, TextColor = Colors.Gray });

        var picture = new Grid
        {
            HeightRequest = 136,
            Children = { new Image { Source = Picture(product.ImageUrl), Aspect = Aspect.AspectFit } }
        };
        if (product.Badge == "new")
        {
            picture.Add(new Border
            {
                BackgroundColor = Color.FromArgb("#2E7D32"),
                StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = 4 },
                Padding = new Thickness(6, 2),
                HorizontalOptions = LayoutOptions.Start,
                VerticalOptions = LayoutOptions.Start,
                Content = new Label { Text = "NEW", FontSize = 11, TextColor = Colors.White, FontAttributes = FontAttributes.Bold }
            });
        }

        var body = new VerticalStackLayout
        {
            Spacing = 4,
            WidthRequest = width ?? -1,
            Children = { picture, new Label { Text = product.Name, MaxLines = 2, LineBreakMode = LineBreakMode.TailTruncation, HeightRequest = 40 }, prices }
        };
        if (product.Rating is { Count: > 0 } rating)
            body.Add(new Label { Text = $"★ {rating.Average:0.0} ({rating.Count})", FontSize = 12, TextColor = Colors.DarkGoldenrod });
        return Card(body);
    }

    /// <param name="more">Shown at the end of the heading ("See all").</param>
    private static View Section(string? title, View content, View? more = null)
    {
        if (string.IsNullOrWhiteSpace(title) && more == null)
            return content;
        var heading = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        heading.Add(new Label { Text = title, FontSize = 20, FontAttributes = FontAttributes.Bold }, 0);
        if (more != null)
            heading.Add(more, 1);
        return new VerticalStackLayout { Spacing = 8, Children = { heading, content } };
    }

    private static Border Card(View content) => new()
    {
        Padding = 10,
        Stroke = Color.FromArgb("#E0E0E0"),
        StrokeThickness = 1,
        StrokeShape = new RoundRectangle { CornerRadius = 10 },
        BackgroundColor = Colors.White,
        Content = content
    };

    /// <summary>The app colour (the store's, from the build), for views that switch colour after they are drawn.</summary>
    internal static Color Primary() =>
        Application.Current?.Resources.TryGetValue("Primary", out var value) == true && value is Color color ? color : Color.FromArgb("#512BD4");

    internal static ImageSource? Picture(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) ? Services.DevCertificates.Image(uri) : null;

    internal static void OnTap(View view, Func<Task> action)
    {
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await action();
        view.GestureRecognizers.Add(tap);
    }
}
