using CommunityToolkit.Maui.Alerts;
using CommunityToolkit.Maui.Core;
using TuitionManagement.Services.Logging;

namespace TuitionManagement.Services;

public interface IDialogService
{
    Task ShowAsync(string title, string message);
    Task<bool> ConfirmAsync(string title, string message, string accept = "Yes", string cancel = "No");
}

public interface INotificationService
{
    Task ShowToastAsync(string message, bool isError = false);
}

/// <summary>Modal dialogs backed by the current MAUI page.</summary>
public class DialogService : IDialogService
{
    private static Page? CurrentPage => RootNavigator.CurrentPage;

    public async Task ShowAsync(string title, string message)
    {
        var page = CurrentPage;
        if (page is not null) await page.DisplayAlertAsync(title, message, "OK");
    }

    public async Task<bool> ConfirmAsync(string title, string message, string accept = "Yes", string cancel = "No")
    {
        var page = CurrentPage;
        return page is not null && await page.DisplayAlertAsync(title, message, accept, cancel);
    }
}

/// <summary>Non-blocking toast notifications.</summary>
public class ToastNotificationService : INotificationService
{
    public async Task ShowToastAsync(string message, bool isError = false)
    {
        try
        {
            var toast = Toast.Make(message, isError ? ToastDuration.Long : ToastDuration.Short);
            await toast.Show();
        }
        catch (Exception ex)
        {
            // On unpackaged Windows builds AppNotificationManager.Show can throw
            // ("Element not found"). The underlying operation already succeeded, so a
            // toast failure must never surface as an error to the caller.
            AppLog.Warn(nameof(ToastNotificationService), "Toast suppressed: " + ex.Message);
        }
    }
}
