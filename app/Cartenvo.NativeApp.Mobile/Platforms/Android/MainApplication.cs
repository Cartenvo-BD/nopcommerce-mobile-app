using Android.App;
using Android.Runtime;
using Cartenvo.NativeApp.Mobile.Services;

namespace Cartenvo.NativeApp.Mobile;

[Application]
public class MainApplication : MauiApplication
{
	public MainApplication(IntPtr handle, JniHandleOwnership ownership)
		: base(handle, ownership)
	{
	}

	protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

	public override void OnCreate()
	{
		base.OnCreate();
		// Also runs when only the push service starts (app closed, new token), before any activity.
		AndroidPush.Start(this, Services.GetRequiredService<StoreConfig>());
	}
}
