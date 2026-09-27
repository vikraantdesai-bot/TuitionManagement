using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Services;

namespace TuitionManagement.ViewModels;

public partial class SettingsViewModel : ViewModelBase
{
    private readonly ISettingsService _settings;
    private readonly ISessionService _session;
    private readonly IAuthService _auth;
    private readonly INotificationService _notify;

    public SettingsViewModel(ISettingsService settings, ISessionService session, IAuthService auth, INotificationService notify)
    {
        _settings = settings;
        _session = session;
        _auth = auth;
        _notify = notify;
        Title = "Settings";
    }

    [ObservableProperty] private string defaultAcademicYear = string.Empty;
    [ObservableProperty] private string serverAddress = string.Empty;
    [ObservableProperty] private string currentUser = string.Empty;
    [ObservableProperty] private string currentRole = string.Empty;
    [ObservableProperty] private string? connectionStatus;

    [ObservableProperty] private string currentPassword = string.Empty;
    [ObservableProperty] private string newPassword = string.Empty;
    [ObservableProperty] private string confirmPassword = string.Empty;

    public override Task OnNavigatedToAsync(object? parameter)
    {
        DefaultAcademicYear = _settings.DefaultAcademicYear;
        ServerAddress = _settings.ApiBaseUrl;
        CurrentUser = _session.CurrentUser?.FullName ?? string.Empty;
        CurrentRole = _session.CurrentUser?.Role.ToString() ?? string.Empty;
        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task SavePreferencesAsync()
    {
        _settings.DefaultAcademicYear = DefaultAcademicYear?.Trim() ?? string.Empty;
        var address = ServerAddress?.Trim() ?? string.Empty;
        if (address.Length > 0)
            _settings.ApiBaseUrl = address;
        await _notify.ShowToastAsync("Preferences saved.");
    }

    [RelayCommand]
    private async Task TestConnectionAsync()
    {
        var (ok, detail) = await _auth.TestConnectionAsync();
        ConnectionStatus = detail;
        await _notify.ShowToastAsync(detail, !ok);
    }

    [RelayCommand]
    private async Task ChangePasswordAsync()
    {
        if (NewPassword != ConfirmPassword)
        {
            await _notify.ShowToastAsync("New passwords do not match.", true);
            return;
        }
        var (ok, error) = await _auth.ChangePasswordAsync(CurrentPassword, NewPassword);
        await _notify.ShowToastAsync(ok ? "Password changed." : error ?? "Could not change password.", !ok);
        if (ok)
        {
            CurrentPassword = string.Empty;
            NewPassword = string.Empty;
            ConfirmPassword = string.Empty;
        }
    }
}
