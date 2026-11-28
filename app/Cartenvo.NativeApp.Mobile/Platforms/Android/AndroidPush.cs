using Android.App;
using Android.Content;
using Android.Gms.Extensions;
using Android.OS;
using AndroidX.Core.App;
using Cartenvo.NativeApp.Mobile.Services;
using Firebase;
using Firebase.Messaging;

namespace Cartenvo.NativeApp.Mobile;

/// <summary>
/// Firebase Cloud Messaging on Android. Firebase is set up from store.json at start-up (no google-services.json),
/// so one app build serves any store's Firebase project.
/// </summary>
public static class AndroidPush
{
    /// <summary>The same channel id the plugin sends (FcmClient.OrdersChannel).</summary>
    public const string OrdersChannel = "orders";

    public const string ActionExtra = "action";

    public static void Start(Context context, StoreConfig store)
    {
        if (store.Firebase is not { } firebase)
            return;
        if (Build.VERSION.SdkInt >= BuildVersionCodes.O && context.GetSystemService(Context.NotificationService) is NotificationManager manager)
            manager.CreateNotificationChannel(new NotificationChannel(OrdersChannel, "Order updates", NotificationImportance.High)
            {
                Description = "Your orders: placed, shipped, delivered."
            });

        if (FirebaseApp.GetApps(context).Count == 0)
        {
            FirebaseApp.InitializeApp(context, new FirebaseOptions.Builder()
                .SetProjectId(firebase.ProjectId)
                .SetApplicationId(firebase.ApplicationId)
                .SetApiKey(firebase.ApiKey)
                .SetGcmSenderId(firebase.SenderId)
                .Build());
        }
        Push.TokenSource = async () => (await FirebaseMessaging.Instance.GetToken().AsAsync<Java.Lang.String>())?.ToString();
    }

    /// <summary>A notification that arrived while the app was open (Android doesn't show those by itself).</summary>
    public static void Show(Context context, string? title, string? body, string? actionJson)
    {
        var intent = new Intent(context, typeof(MainActivity));
        intent.AddFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        if (actionJson != null)
            intent.PutExtra(ActionExtra, actionJson);
        var id = System.Environment.TickCount;
        var tap = PendingIntent.GetActivity(context, id, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);
        var notification = new NotificationCompat.Builder(context, OrdersChannel)
            .SetSmallIcon(Resource.Mipmap.appicon)
            .SetContentTitle(title)
            .SetContentText(body)
            .SetStyle(new NotificationCompat.BigTextStyle().BigText(body))
            .SetAutoCancel(true)
            .SetPriority(NotificationCompat.PriorityHigh)
            .SetContentIntent(tap)
            .Build();
        try
        {
            NotificationManagerCompat.From(context).Notify(id, notification);
        }
        catch (Java.Lang.SecurityException)
        {
            // Notifications turned off for the app.
        }
    }

    /// <summary>Runs the action of a tapped notification (the system's own, or one from <see cref="Show"/>).</summary>
    public static void HandleIntent(Intent? intent)
    {
        var json = intent?.GetStringExtra(ActionExtra);
        if (json == null)
            return;
        intent!.RemoveExtra(ActionExtra);
        Push.Opened(json);
    }
}

[Service(Exported = false)]
[IntentFilter(["com.google.firebase.MESSAGING_EVENT"])]
public class PushService : FirebaseMessagingService
{
    private static ScreenClient? Client => IPlatformApplication.Current?.Services.GetService<ScreenClient>();

    public override void OnNewToken(string token)
    {
        if (Client is { } client)
            _ = Push.SyncAsync(client, token);
    }

    public override void OnMessageReceived(RemoteMessage message)
    {
        var notification = message.GetNotification();
        message.Data.TryGetValue(AndroidPush.ActionExtra, out var action);
        AndroidPush.Show(this, notification?.Title, notification?.Body, action);
    }
}
