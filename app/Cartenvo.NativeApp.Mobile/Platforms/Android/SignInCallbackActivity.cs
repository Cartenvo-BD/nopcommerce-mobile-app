using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Cartenvo.NativeApp.Mobile.Services;

namespace Cartenvo.NativeApp.Mobile;

/// <summary>
/// Where the browser sign-in comes back: &lt;package name&gt;://auth?code=… (the authScheme placeholder, set from the
/// app ID in the .csproj). Hands the address to <see cref="BrowserSignIn"/> and brings the app back to the front,
/// closing the Custom Tab on top of it.
/// </summary>
[Activity(NoHistory = true, Exported = true, LaunchMode = LaunchMode.SingleTop, Theme = "@android:style/Theme.Translucent.NoTitleBar")]
[IntentFilter([Intent.ActionView],
    Categories = [Intent.CategoryDefault, Intent.CategoryBrowsable],
    DataScheme = "${authScheme}",
    DataHost = "auth")]
public class SignInCallbackActivity : Activity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        if (Intent?.DataString is { } data && Uri.TryCreate(data, UriKind.Absolute, out var uri))
            BrowserSignIn.Callback(uri);
        var main = new Intent(this, typeof(MainActivity));
        main.AddFlags(ActivityFlags.ClearTop | ActivityFlags.SingleTop);
        StartActivity(main);
        Finish();
    }
}
