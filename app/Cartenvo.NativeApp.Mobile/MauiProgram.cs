using BarcodeScanning;
using Cartenvo.NativeApp.Mobile.Services;
using Microsoft.Extensions.Logging;

namespace Cartenvo.NativeApp.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseBarcodeScanning()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        builder.Services.AddSingleton(_ => StoreConfig.Load());
        builder.Services.AddSingleton<ScreenClient>();
        builder.Services.AddSingleton<ActionRunner>();

        ConfigureAppModeWebView();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }

    /// <summary>
    /// The web view announces itself with the NopApp user-agent token (so the plugin can render store pages without
    /// header and footer), runs the theme's scripts and accepts the cookies payment pages need.
    /// </summary>
    private static void ConfigureAppModeWebView()
    {
#if ANDROID
        Microsoft.Maui.Handlers.WebViewHandler.Mapper.AppendToMapping("NopAppMode", (handler, _) =>
        {
            var settings = handler.PlatformView.Settings;
            if (settings.UserAgentString?.Contains("NopApp/") != true)
                // NopAppLogin: this app has its own sign-in screen, so store pages send social sign-in buttons to it.
                settings.UserAgentString = $"{settings.UserAgentString} {StoreConfig.UserAgentToken} NopAppLogin/1";
            settings.JavaScriptEnabled = true;
            settings.DomStorageEnabled = true;
            Android.Webkit.CookieManager.Instance!.SetAcceptThirdPartyCookies(handler.PlatformView, true);
            handler.PlatformView.SetWebViewClient(new AppModeWebViewClient((Microsoft.Maui.Handlers.WebViewHandler)handler));
        });
#endif
    }
}
