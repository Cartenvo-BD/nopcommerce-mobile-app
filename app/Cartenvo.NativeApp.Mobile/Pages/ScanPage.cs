using BarcodeScanning;
using Cartenvo.NativeApp.Mobile.Services;

namespace Cartenvo.NativeApp.Mobile.Pages;

/// <summary>
/// Scans a product barcode (EAN/UPC, Code 128/39, QR) with the camera and opens the product it belongs to. The
/// store decides what a code means (GET /app/v1/barcode), so GTINs, SKUs and part numbers all work.
/// </summary>
public sealed class ScanPage : ContentPage
{
    private const BarcodeFormats Retail = BarcodeFormats.Ean13 | BarcodeFormats.Ean8 | BarcodeFormats.Upca |
        BarcodeFormats.Upce | BarcodeFormats.Code128 | BarcodeFormats.Code39 | BarcodeFormats.QRCode;

    private readonly ScreenClient _client;
    private readonly ActionRunner _actions;
    private readonly CameraView _camera;
    private readonly Label _message;
    private readonly Button _again;
    private const string Prompt = "Point the camera at a product's barcode.";

    private string? _lastCode;
    private DateTime _lastCodeAt;
    private bool _busy;
    private bool _noCamera;

    public ScanPage(ScreenClient client, ActionRunner actions)
    {
        _client = client;
        _actions = actions;
        Title = "Scan";
        BackgroundColor = Colors.Black;

        _camera = new CameraView
        {
            BarcodeSymbologies = Retail,
            ViewfinderMode = true,
            TapToFocusEnabled = true,
            VibrationOnDetected = false
        };
        _camera.OnDetectionFinished += OnDetected;

        _message = new Label
        {
            Text = Prompt,
            TextColor = Colors.White,
            HorizontalTextAlignment = TextAlignment.Center,
            AutomationId = "scan-message"
        };
        _again = new Button { Text = "Scan again", IsVisible = false, AutomationId = "scan-again" };
        _again.Clicked += (_, _) =>
        {
            if (_noCamera)
                AppInfo.Current.ShowSettingsUI();
            else
                Resume(Prompt);
        };

        var panel = new VerticalStackLayout
        {
            Spacing = 12,
            Padding = new Thickness(24),
            BackgroundColor = Color.FromRgba(0, 0, 0, 0.6),
            VerticalOptions = LayoutOptions.End,
            Children = { _message, _again }
        };
        Content = new Grid { Children = { _camera, panel } };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        // Asked again on every visit, so allowing the camera in Settings and coming back just works.
        _noCamera = !await Methods.AskForRequiredPermissionAsync();
        if (_noCamera)
        {
            _again.Text = "Open Settings";
            Stop("The camera is off for this app. Allow it in Settings to scan barcodes.");
            return;
        }
        _again.Text = "Scan again";
        if (!_busy)
            Resume(Prompt);
        _camera.CameraEnabled = true;
    }

    protected override void OnDisappearing()
    {
        _camera.CameraEnabled = false;
        base.OnDisappearing();
    }

    private void OnDetected(object? sender, OnDetectionFinishedEventArg e)
    {
        var code = e.BarcodeResults.Select(r => r.DisplayValue ?? r.RawValue).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
        if (code == null || _busy)
            return;
        // The camera reports the same code on every frame while it stays in view.
        if (code == _lastCode && DateTime.UtcNow - _lastCodeAt < TimeSpan.FromSeconds(3))
            return;
        _lastCode = code;
        _lastCodeAt = DateTime.UtcNow;
        MainThread.BeginInvokeOnMainThread(async () => await LookupAsync(code));
    }

    private async Task LookupAsync(string code)
    {
        _busy = true;
        _camera.PauseScanning = true;
        _message.Text = $"Looking up {code}…";
        try
        {
            var found = await _client.LookupAsync(code);
            if (found == null)
            {
                Stop($"No product in this store has the code {code}.");
                return;
            }
            try { HapticFeedback.Default.Perform(HapticFeedbackType.Click); } catch (FeatureNotSupportedException) { }
            // Replace this page with the product, so Back from the product returns to where the scan started.
            await _actions.RunAsync(Navigation, found.Action);
            Navigation.RemovePage(this);
        }
        catch (Exception ex) when (ex is ScreenException or HttpRequestException or TaskCanceledException)
        {
            Stop(ex is ScreenException ? ex.Message : "Couldn't reach the store. Check the connection and scan again.");
        }
    }

    private void Stop(string message)
    {
        _message.Text = message;
        _again.IsVisible = true;
    }

    private void Resume(string message)
    {
        _message.Text = message;
        _again.IsVisible = false;
        _lastCode = null;
        _busy = false;
        _camera.PauseScanning = false;
    }
}
