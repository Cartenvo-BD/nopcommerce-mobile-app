using Cartenvo.NativeApp.Mobile.Services;
using Cartenvo.Plugin.Misc.NativeApp.Screens;

namespace Cartenvo.NativeApp.Mobile.Pages;

/// <summary>
/// The product grid's filters (specification attributes, manufacturers), as the website shows them next to the
/// products: tick values, then "Show products". Returns the chosen values per query parameter, or null when the
/// shopper closed the sheet without applying.
/// </summary>
public sealed class FilterPage : ContentPage
{
    private readonly TaskCompletionSource<Dictionary<string, HashSet<int>>?> _result = new();
    private readonly List<(string Param, int Value, CheckBox Box)> _boxes = [];

    private FilterPage(string title, IReadOnlyList<FilterGroup> groups, IReadOnlyDictionary<string, HashSet<int>> chosen)
    {
        Title = title;
        BackgroundColor = Colors.White;
        var list = new VerticalStackLayout { Spacing = 4, Padding = new Thickness(16, 8, 16, 24) };
        foreach (var group in groups)
        {
            if (!string.IsNullOrWhiteSpace(group.Name))
                list.Add(new Label { Text = group.Name, FontAttributes = FontAttributes.Bold, FontSize = 16, Margin = new Thickness(0, 16, 0, 4) });
            foreach (var option in group.Options)
            {
                var box = new CheckBox
                {
                    IsChecked = chosen.TryGetValue(group.Param, out var values) ? values.Contains(option.Value) : option.Selected,
                    AutomationId = $"filter-{group.Param}-{option.Value}"
                };
                box.SetDynamicResource(CheckBox.ColorProperty, "Primary");
                _boxes.Add((group.Param, option.Value, box));
                var row = new HorizontalStackLayout { Spacing = 8, Children = { box } };
                if (option.Color != null)
                    row.Add(new BoxView { Color = Color.FromArgb(option.Color), WidthRequest = 18, HeightRequest = 18, CornerRadius = 3, VerticalOptions = LayoutOptions.Center });
                row.Add(new Label { Text = option.Label, VerticalOptions = LayoutOptions.Center, FontSize = 15 });
                // The whole row toggles, not only the small box.
                var tap = new TapGestureRecognizer();
                tap.Tapped += (_, _) => box.IsChecked = !box.IsChecked;
                row.GestureRecognizers.Add(tap);
                list.Add(row);
            }
        }

        var apply = new Button { Text = "Show products", AutomationId = "filter-apply", Margin = new Thickness(16, 8, 16, 16) };
        apply.Clicked += async (_, _) => await CloseAsync(Chosen());
        Content = new Grid
        {
            RowDefinitions = [new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto)],
            Children = { new ScrollView { Content = list } }
        };
        ((Grid)Content).Add(apply, 0, 1);

        ToolbarItems.Add(new ToolbarItem
        {
            Text = "Clear",
            AutomationId = "filter-clear",
            Command = new Command(() => _boxes.ForEach(b => b.Box.IsChecked = false))
        });
        ToolbarItems.Add(new ToolbarItem
        {
            Text = "Close",
            IconImageSource = "icon_close.png",
            AutomationId = "filter-close",
            Command = new Command(async () => await CloseAsync(null))
        });
    }

    /// <summary>Shows the filters over the screen; the chosen values per parameter, or null when closed unchanged.</summary>
    public static async Task<Dictionary<string, HashSet<int>>?> ShowAsync(INavigation navigation, string title,
        IReadOnlyList<FilterGroup> groups, IReadOnlyDictionary<string, HashSet<int>> chosen)
    {
        var page = new FilterPage(title, groups, chosen);
        var sheet = new NavigationPage(page);
        AppHeader.Style(sheet, brand: false);
        await navigation.PushModalAsync(sheet);
        return await page._result.Task;
    }

    protected override bool OnBackButtonPressed()
    {
        _ = CloseAsync(null);
        return true;
    }

    private Dictionary<string, HashSet<int>> Chosen()
    {
        var chosen = new Dictionary<string, HashSet<int>>();
        foreach (var (param, value, box) in _boxes.Where(b => b.Box.IsChecked))
        {
            if (!chosen.TryGetValue(param, out var values))
                chosen[param] = values = [];
            values.Add(value);
        }
        return chosen;
    }

    private async Task CloseAsync(Dictionary<string, HashSet<int>>? result)
    {
        if (_result.Task.IsCompleted)
            return;
        _result.SetResult(result);
        await Navigation.PopModalAsync();
    }
}
