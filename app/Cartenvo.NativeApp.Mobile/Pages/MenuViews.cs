using Cartenvo.Plugin.Misc.NativeApp.Screens;
using Microsoft.Maui.Controls.Shapes;
using AppAction = Cartenvo.Plugin.Misc.NativeApp.Screens.AppAction;
using Path = Microsoft.Maui.Controls.Shapes.Path;

namespace Cartenvo.NativeApp.Mobile.Pages;

/// <summary>
/// The menu layouts of a <see cref="LinkListBlock"/> that follow a website's phone menu: "expand" rows open their
/// sub-entries in place (the title runs the entry's link, the chevron opens and closes), "icons" draws the rows as a
/// line of round icon buttons (social links). Rows may carry the theme's own icons, drawn as vectors in the store's
/// colour.
/// </summary>
public static class MenuViews
{
    private static readonly Color Text = Color.FromArgb("#222222");
    private static readonly Color Divider = Color.FromArgb("#EEEEEE");

    /// <summary>Entries whose sub-entries open under them, as a website's phone menu.</summary>
    public static View ExpandList(IReadOnlyList<LinkRow> rows, Func<AppAction?, Task> run)
    {
        var list = new VerticalStackLayout();
        AddRows(list, rows, run, depth: 0);
        return new Border
        {
            Stroke = Color.FromArgb("#E0E0E0"),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            BackgroundColor = Colors.White,
            Content = list
        };
    }

    private static void AddRows(VerticalStackLayout list, IReadOnlyList<LinkRow> rows, Func<AppAction?, Task> run, int depth)
    {
        foreach (var row in rows)
        {
            if (list.Children.Count > 0)
                list.Add(new BoxView { HeightRequest = 1, Color = Divider, Margin = new Thickness(16 + depth * 16, 0, 0, 0) });

            var line = new Grid
            {
                Padding = new Thickness(16 + depth * 16, 0, 4, 0),
                ColumnSpacing = 12,
                MinimumHeightRequest = depth == 0 ? 52 : 46,
                BackgroundColor = Colors.White,
                ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(48) }
            };
            if (row.Icon != null)
                line.Add(Icon(row.Icon, 22, BlockViews.Primary()), 0);
            var title = new Label
            {
                Text = row.Title,
                FontSize = depth == 0 ? 16 : 15,
                TextColor = row.Action != null || row.Children is { Count: > 0 } ? Text : Colors.Gray,
                VerticalOptions = LayoutOptions.Center,
                Padding = new Thickness(0, 14)
            };
            line.Add(title, 1);
            list.Add(line);
            SemanticProperties.SetDescription(title, row.Title);

            if (row.Children is not { Count: > 0 } children)
            {
                if (row.Action != null)
                    BlockViews.OnTap(line, () => run(row.Action));
                continue;
            }

            // The sub-entries, closed until the chevron (or a title without a link) opens them.
            var sub = new VerticalStackLayout { IsVisible = false, BackgroundColor = Color.FromArgb("#FAFAFA") };
            var chevron = new Label
            {
                Text = "›",
                FontSize = 24,
                TextColor = Colors.Gray,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                Rotation = 90
            };
            var toggle = new ContentView { Content = chevron, WidthRequest = 48, AutomationId = "menu-expand" };
            SemanticProperties.SetDescription(toggle, $"{row.Title}: show more");
            line.Add(toggle, 2);
            var filled = false;
            Task Toggle()
            {
                if (!filled)
                {
                    AddRows(sub, children, run, depth + 1);
                    filled = true;
                }
                sub.IsVisible = !sub.IsVisible;
                chevron.Rotation = sub.IsVisible ? -90 : 90;
                return Task.CompletedTask;
            }
            BlockViews.OnTap(toggle, Toggle);
            if (row.Action != null)
                BlockViews.OnTap(title, () => run(row.Action));
            else
                BlockViews.OnTap(line, Toggle);
            list.Add(sub);
        }
    }

    /// <summary>Round icon buttons side by side (a row without an icon shows its name).</summary>
    public static View IconRow(IReadOnlyList<LinkRow> rows, Func<AppAction?, Task> run)
    {
        var line = new HorizontalStackLayout { Spacing = 12 };
        foreach (var row in rows)
        {
            View content = row.Icon != null
                ? Icon(row.Icon, 20, BlockViews.Primary())
                : new Label { Text = row.Title, FontSize = 13, TextColor = Text, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
            var button = new Border
            {
                WidthRequest = row.Icon != null ? 44 : -1,
                HeightRequest = 44,
                Padding = row.Icon != null ? 0 : new Thickness(14, 0),
                StrokeThickness = 1,
                Stroke = Color.FromArgb("#E0E0E0"),
                StrokeShape = new RoundRectangle { CornerRadius = 22 },
                BackgroundColor = Colors.White,
                Content = content
            };
            SemanticProperties.SetDescription(button, row.Title);
            button.AutomationId = "social-" + row.Title.ToLowerInvariant();
            if (row.Action != null)
                BlockViews.OnTap(button, () => run(row.Action));
            line.Add(button);
        }
        return new ScrollView { Orientation = ScrollOrientation.Horizontal, HorizontalScrollBarVisibility = ScrollBarVisibility.Never, Content = line };
    }

    private static readonly PathGeometryConverter Geometry = new();

    /// <summary>A theme icon drawn as vector paths, <paramref name="size"/> wide, in <paramref name="color"/>.</summary>
    public static View Icon(VectorIcon icon, double size, Color color)
    {
        var box = icon.ViewBox.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries)
            .Select(v => double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : 0)
            .ToArray();
        double minX = box.Length == 4 ? box[0] : 0, minY = box.Length == 4 ? box[1] : 0;
        double width = box.Length == 4 && box[2] > 0 ? box[2] : 24, height = box.Length == 4 && box[3] > 0 ? box[3] : 24;
        var scale = size / Math.Max(width, height);
        // The paths at the viewBox's size, scaled from the top left corner into the icon's square.
        var canvas = new Grid
        {
            WidthRequest = width,
            HeightRequest = height,
            AnchorX = 0,
            AnchorY = 0,
            Scale = scale,
            TranslationX = -minX * scale,
            TranslationY = -minY * scale,
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Start,
            InputTransparent = true
        };
        foreach (var path in icon.Paths)
        {
            Geometry? data;
            try
            {
                data = Geometry.ConvertFromInvariantString((path.EvenOdd ? "F0 " : "F1 ") + path.D) as Geometry;
            }
            catch (Exception)
            {
                continue;
            }
            // A two-tone icon draws its lighter part at the SVG's opacity.
            var ink = path.Opacity is > 0 and < 1 ? color.WithAlpha((float)(color.Alpha * path.Opacity)) : color;
            canvas.Add(new Path
            {
                Data = data,
                Aspect = Stretch.None,
                Fill = path.Fill ? new SolidColorBrush(ink) : null,
                Stroke = path.StrokeWidth > 0 ? new SolidColorBrush(ink) : null,
                StrokeThickness = path.StrokeWidth,
                StrokeLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                WidthRequest = width,
                HeightRequest = height
            });
        }
        return new ContentView
        {
            WidthRequest = size,
            HeightRequest = size,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            IsClippedToBounds = true,
            InputTransparent = true,
            Content = canvas
        };
    }
}
