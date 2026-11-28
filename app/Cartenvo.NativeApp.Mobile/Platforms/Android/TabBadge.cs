using View = Android.Views.View;
using ViewGroup = Android.Views.ViewGroup;
using Google.Android.Material.BottomNavigation;

namespace Cartenvo.NativeApp.Mobile.Platforms.Android;

/// <summary>A number badge on a bottom tab. MAUI's TabbedPage has none, so this sets it on the Material view.</summary>
public static class TabBadge
{
    /// <returns>False when the tab bar isn't on screen yet.</returns>
    public static bool Set(int index, int count)
    {
        var bar = Find(Platform.CurrentActivity?.Window?.DecorView);
        if (bar?.Menu is not { } menu || index < 0 || index >= menu.Size())
            return false;
        var id = menu.GetItem(index)!.ItemId;
        if (count <= 0)
        {
            bar.RemoveBadge(id);
            return true;
        }
        var badge = bar.GetOrCreateBadge(id);
        badge.Number = count;
        badge.SetVisible(true);
        return true;
    }

    private static BottomNavigationView? Find(View? view)
    {
        if (view is BottomNavigationView bar)
            return bar;
        if (view is ViewGroup group)
        {
            for (var i = 0; i < group.ChildCount; i++)
            {
                if (Find(group.GetChildAt(i)) is { } found)
                    return found;
            }
        }
        return null;
    }
}
