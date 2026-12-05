namespace TuitionManagement.Services.Sms;

/// <summary>
/// Cross-platform facade over native SIM-card SMS. Only Android can send SMS directly from
/// the device's SIM (<see cref="Platforms.Android.NativeSmsSender"/>); on every other platform
/// this reports unsupported so callers fall back to the HTTP gateway / log-only mode.
/// </summary>
public static class NativeSms
{
    public static bool IsSupported =>
#if ANDROID
        Platforms.Android.NativeSmsSender.IsSupported;
#else
        false;
#endif

    public static Task<SmsResult> SendAsync(string mobile, string message) =>
#if ANDROID
        Platforms.Android.NativeSmsSender.SendAsync(mobile, message);
#else
        Task.FromResult(SmsResult.Fail("Native SIM SMS is only available on Android."));
#endif
}
