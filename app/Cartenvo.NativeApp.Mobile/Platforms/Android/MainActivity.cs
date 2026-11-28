using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Cartenvo.NativeApp.Mobile.Services;
using Microsoft.Maui.Platform;

namespace Cartenvo.NativeApp.Mobile;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
// Store links open the app (App Links). The host is the StoreHost build property; Android checks the store's
// /.well-known/assetlinks.json, which the plugin serves from its admin page.
[IntentFilter([Intent.ActionView],
    Categories = [Intent.CategoryDefault, Intent.CategoryBrowsable],
    DataSchemes = ["https"],
    DataHost = "${storeHost}",
    AutoVerify = true)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        // Started by tapping a notification (its data is in the extras) or a store link.
        OpenFrom(Intent);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        OpenFrom(intent);
    }

    private static void OpenFrom(Intent? intent)
    {
        AndroidPush.HandleIntent(intent);
        if (intent?.Action == Intent.ActionView && intent.DataString is { } link)
        {
            // Once: a re-created activity gets the same intent again.
            intent.SetData(null);
            DeepLinks.Opened(link);
        }
    }
}
