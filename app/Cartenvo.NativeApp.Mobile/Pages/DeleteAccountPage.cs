using Cartenvo.NativeApp.Mobile.Services;

namespace Cartenvo.NativeApp.Mobile.Pages;

/// <summary>
/// Delete account, from the More tab (Apple and Google require it in apps where shoppers can sign up). The password
/// is asked again and the deletion confirmed once more; the store does the deletion (POST /app/v1/account/delete)
/// and answers in its own words when it refuses.
/// </summary>
public sealed class DeleteAccountPage : ContentPage
{
    private readonly ScreenClient _client;
    private readonly Entry _password = new() { IsPassword = true, Placeholder = "Password", AutomationId = "delete-password", ReturnType = ReturnType.Done };
    private readonly Label _error = new() { TextColor = Color.FromArgb("#C62828"), IsVisible = false, AutomationId = "delete-error" };
    private readonly Button _delete = new()
    {
        Text = "Delete my account",
        BackgroundColor = Color.FromArgb("#C62828"),
        TextColor = Colors.White,
        AutomationId = "delete-account"
    };
    private readonly ActivityIndicator _busy = new() { IsRunning = false, IsVisible = false };

    public DeleteAccountPage(ScreenClient client, string? title)
    {
        _client = client;
        Title = string.IsNullOrWhiteSpace(title) ? "Delete account" : title;
        BackgroundColor = Color.FromArgb("#F7F7F7");
        _delete.Clicked += async (_, _) => await DeleteAsync();
        _password.Completed += async (_, _) => await DeleteAsync();
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(20),
                Spacing = 16,
                Children =
                {
                    new Label
                    {
                        Text = "This permanently deletes your account: your addresses, wish lists, reviews and newsletter " +
                               "subscription, and you can no longer sign in with it. Orders you placed are kept for the " +
                               "store's records, without your account. This cannot be undone."
                    },
                    new Label { Text = "Enter your password to confirm", FontAttributes = FontAttributes.Bold },
                    _password,
                    _error,
                    _delete,
                    _busy
                }
            }
        };
    }

    private async Task DeleteAsync()
    {
        if (_busy.IsRunning)
            return;
        _error.IsVisible = false;
        if (string.IsNullOrEmpty(_password.Text))
        {
            ShowError("Enter your password.");
            return;
        }
        if (!await DisplayAlertAsync("Delete account?", "Your account will be deleted for good.", "Delete", "Cancel"))
            return;

        SetBusy(true);
        try
        {
            await _client.DeleteAccountAsync(_password.Text);
        }
        catch (ScreenException ex)
        {
            ShowError(ex.Message);
            return;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            ShowError("Can't reach the store. Check your connection and try again.");
            return;
        }
        finally
        {
            _password.Text = "";
            SetBusy(false);
        }

        // The store signed the account out; start over as a new guest on both sides.
        _client.ForgetCustomer();
        _ = CartBadge.RefreshAsync();
        _ = Push.SyncAsync(_client);
        await DisplayAlertAsync("Account deleted", "Your account has been deleted.", "OK");
        await Navigation.PopToRootAsync();
    }

    private void ShowError(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
    }

    private void SetBusy(bool busy)
    {
        _busy.IsRunning = _busy.IsVisible = busy;
        _delete.IsEnabled = _password.IsEnabled = !busy;
    }
}
