using Cartenvo.NativeApp.Mobile.Services;
using Cartenvo.Plugin.Misc.NativeApp.Screens;

namespace Cartenvo.NativeApp.Mobile.Pages;

/// <summary>
/// The sub-items of a menu row (a category's subcategories). The row's own link comes first as "All …", like the
/// category link at the top of the website's drop-down menu.
/// </summary>
public sealed class LinkListPage : ContentPage
{
    public LinkListPage(LinkRow parent, ActionRunner actions)
    {
        Title = parent.Title;
        BackgroundColor = Color.FromArgb("#F7F7F7");

        var rows = new List<LinkRow>();
        if (parent.Action != null)
            rows.Add(new LinkRow($"All {parent.Title}", null, null, parent.Action, null));
        rows.AddRange(parent.Children ?? []);

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(16),
                Spacing = 16,
                Children =
                {
                    AppHeader.Heading(parent.Title),
                    BlockViews.LinkList(rows, a => actions.RunAsync(Navigation, a), row => Navigation.PushAsync(new LinkListPage(row, actions)))
                }
            }
        };
    }
}
