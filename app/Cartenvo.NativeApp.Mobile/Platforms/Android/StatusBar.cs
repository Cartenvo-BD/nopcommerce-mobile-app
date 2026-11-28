using Google.Android.Material.AppBar;
using Microsoft.Maui.Platform;
using View = Android.Views.View;
using ViewGroup = Android.Views.ViewGroup;

namespace Cartenvo.NativeApp.Mobile.Platforms.Android;

/// <summary>
/// The status bar in the header's colour. Android 15 draws apps edge to edge and ignores the window's status bar
/// colour: what shows behind the clock is MAUI's app bar, which reaches under it (colorPrimary until set here). Its
/// icons turn dark on a light header.
/// </summary>
public static class StatusBar
{
    /// <param name="within">A view of a modal page: MAUI shows modals in a dialog with its own window and app bar.</param>
    /// <returns>False when the app bar isn't on screen yet.</returns>
    public static bool Set(Color color, View? within = null)
    {
        var window = Platform.CurrentActivity?.Window;
        if (window == null)
            return false;
        var light = 0.2126 * color.Red + 0.7152 * color.Green + 0.0722 * color.Blue > 0.6;
        var found = false;
        foreach (var root in new[] { window.DecorView, within?.RootView }.Where(r => r != null).Distinct())
        {
            foreach (var bar in Find(root))
            {
                bar.SetBackgroundColor(color.ToPlatform());
                found = true;
            }
        }
        if (AndroidX.Core.View.WindowCompat.GetInsetsController(window, window.DecorView) is { } insets)
            insets.AppearanceLightStatusBars = light;
        // The modal's dialog window has its own status bar icons.
#pragma warning disable CS0618 // The view's window controller is the way to reach a dialog's window from its view.
        if (within != null && AndroidX.Core.View.ViewCompat.GetWindowInsetsController(within) is { } modal)
            modal.AppearanceLightStatusBars = light;
#pragma warning restore CS0618
        return found;
    }

    private static IEnumerable<AppBarLayout> Find(View? view)
    {
        if (view is AppBarLayout bar)
            yield return bar;
        else if (view is ViewGroup group)
        {
            for (var i = 0; i < group.ChildCount; i++)
            {
                foreach (var found in Find(group.GetChildAt(i)))
                    yield return found;
            }
        }
    }
}
