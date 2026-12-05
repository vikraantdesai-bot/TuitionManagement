using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Services;
using TuitionManagement.Views;

namespace TuitionManagement.ViewModels;

public partial class LoginViewModel : ViewModelBase
{
    private readonly IAuthService _auth;
    private readonly ISettingsService _settings;
    private readonly INotificationService _notify;
    private readonly IServiceProvider _services;

    public LoginViewModel(IAuthService auth, ISettingsService settings, INotificationService notify, IServiceProvider services)
    {
        _auth = auth;
        _settings = settings;
        _notify = notify;
        _services = services;
        Title = "Sign in";

        RememberMe = _settings.RememberUsername;
        if (RememberMe) Username = _settings.RememberedUsername;
        ServerAddress = _settings.ApiBaseUrl;
#if ANDROID
        // On a fresh APK the database server must be pointed at the API before login can work,
        // so show the database settings panel expanded by default on Android.
        IsServerPanelVisible = true;
#endif
    }

    [ObservableProperty] private string username = string.Empty;
    [ObservableProperty] private string password = string.Empty;
    [ObservableProperty] private bool rememberMe;
    [ObservableProperty] private string? validationMessage;
    [ObservableProperty] private bool isPasswordVisible;

    // Server/DB settings, reachable before login so a fresh APK can be pointed at the
    // API server (mobile reaches the database only through TuitionManagement.Api).
    [ObservableProperty] private string serverAddress = string.Empty;
    [ObservableProperty] private bool isServerPanelVisible;
    [ObservableProperty] private string? serverStatus;
    [ObservableProperty] private bool serverStatusIsError;

    [RelayCommand]
    private void ToggleServerPanel() => IsServerPanelVisible = !IsServerPanelVisible;

    [RelayCommand]
    private void SaveServer()
    {
        var address = ServerAddress?.Trim() ?? string.Empty;
        if (address.Length == 0)
        {
            ServerStatusIsError = true;
            ServerStatus = "Enter the server address.";
            return;
        }

        _settings.ApiBaseUrl = address;
        ServerAddress = _settings.ApiBaseUrl;
        ServerStatusIsError = false;
        ServerStatus = $"Saved. The app will connect to {_settings.ApiBaseUrl}.";
    }

    [RelayCommand]
    private async Task TestServerAsync()
    {
        SaveServer();
        if (ServerStatusIsError) return;

        ServerStatus = $"Testing {_settings.ApiBaseUrl}…";
        var (ok, detail) = await _auth.TestConnectionAsync();
        ServerStatusIsError = !ok;
        ServerStatus = detail;
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        ValidationMessage = null;

        // Persist a typed-but-unsaved address: otherwise Sign In keeps using the previous
        // default (10.0.2.2 on Android) and fails with "cannot reach the server".
        var typedAddress = ServerAddress?.Trim() ?? string.Empty;
        if (typedAddress.Length > 0 && !string.Equals(typedAddress.TrimEnd('/'), _settings.ApiBaseUrl, StringComparison.OrdinalIgnoreCase))
        {
            _settings.ApiBaseUrl = typedAddress;
            ServerAddress = _settings.ApiBaseUrl;
        }

        if (string.IsNullOrWhiteSpace(Username))
        {
            ValidationMessage = "Please enter your username.";
            return;
        }
        if (string.IsNullOrWhiteSpace(Password))
        {
            ValidationMessage = "Please enter your password.";
            return;
        }

        await RunBusyAsync(async () =>
        {
            var result = await _auth.AuthenticateAsync(Username, Password);
            if (!result.Success)
            {
                ValidationMessage = result.Error;
                return;
            }

            _settings.RememberUsername = RememberMe;
            _settings.RememberedUsername = RememberMe ? Username : string.Empty;

            Password = string.Empty;
            RootNavigator.SetRoot(_services.GetRequiredService<AdminConsolePage>());
        });
    }

    [RelayCommand]
    private void TogglePasswordVisibility() => IsPasswordVisible = !IsPasswordVisible;
}
