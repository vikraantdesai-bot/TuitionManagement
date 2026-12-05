using Android.Content.PM;
using AndroidSmsManager = Android.Telephony.SmsManager;
using AndroidX.Core.App;
using AndroidX.Core.Content;
using Microsoft.Maui.ApplicationModel;
using TuitionManagement.Services.Sms;

namespace TuitionManagement.Platforms.Android;

/// <summary>
/// Sends real SMS from the device's SIM card using Android's <see cref="SmsManager"/>.
/// Handles the dangerous SEND_SMS runtime permission (dialog on first use) and splits
/// long messages into multipart SMS automatically. Used as the primary SMS transport on
/// Android so the APK works without any internet gateway; falls back to the HTTP gateway
/// (then to log-only) when the device has no SIM/telephony.
/// </summary>
public static class NativeSmsSender
{
    private const int RequestCode = 4100;
    private static TaskCompletionSource<bool>? _permissionTcs;

    public static bool IsSupported => true;

    public static async Task<SmsResult> SendAsync(string mobile, string message)
    {
        var activity = Platform.CurrentActivity;
        if (activity is null)
            return SmsResult.Fail("No Android activity available to send SMS.");

        if (ContextCompat.CheckSelfPermission(activity, global::Android.Manifest.Permission.SendSms) != Permission.Granted)
        {
            var granted = await RequestPermissionAsync(activity);
            if (!granted)
                return SmsResult.Fail("SMS permission denied. Grant it in Android settings and retry.");
        }

        try
        {
            var mgr = AndroidSmsManager.Default;
            if (mgr is null)
                return SmsResult.Fail("This device has no SMS service (no SIM?).");

            var parts = mgr.DivideMessage(message);
            if (parts is null || parts.Count == 0)
                return SmsResult.Fail("Empty SMS message.");

            if (parts.Count == 1)
                mgr.SendTextMessage(mobile, null, parts[0], null, null);
            else
                mgr.SendMultipartTextMessage(mobile, null, parts, null, null);

            return SmsResult.Ok($"SMS handed to the SIM for {mobile}.");
        }
        catch (Exception ex)
        {
            return SmsResult.Fail("Native SMS failed: " + ex.Message);
        }
    }

    private static Task<bool> RequestPermissionAsync(global::Android.App.Activity activity)
    {
        _permissionTcs = new TaskCompletionSource<bool>();
        ActivityCompat.RequestPermissions(activity, new[] { global::Android.Manifest.Permission.SendSms }, RequestCode);
        return _permissionTcs.Task;
    }

    /// <summary>Called by MainActivity.OnRequestPermissionsResult to complete the pending request.</summary>
    public static void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        if (requestCode != RequestCode || _permissionTcs is null) return;
        var granted = grantResults.Length > 0 && grantResults[0] == Permission.Granted;
        _permissionTcs.TrySetResult(granted);
        _permissionTcs = null;
    }
}
