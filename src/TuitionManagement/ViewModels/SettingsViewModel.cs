using CommunityToolkit.Maui.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Models;
using TuitionManagement.Services;
using TuitionManagement.Services.Logging;
using TuitionManagement.Services.Pdf;

namespace TuitionManagement.ViewModels;

public partial class ThemeTile : ObservableObject
{
    public ThemeTile(ThemeOption theme) => Theme = theme;
    public ThemeOption Theme { get; }
    [ObservableProperty] private bool isSelected;
}

public sealed class ThemePackGroup
{
    public ThemePackGroup(string name, IReadOnlyList<ThemeTile> themes) { Name = name; Themes = themes; }
    public string Name { get; }
    public string Title => $"{Name} pack";
    public string Summary => $"{Themes.Count(t => !t.Theme.IsDark)} light · {Themes.Count(t => t.Theme.IsDark)} dark";
    public IReadOnlyList<ThemeTile> Themes { get; }
}

public partial class SettingsViewModel : ViewModelBase
{
    private readonly ISettingsService _settings;
    private readonly ISessionService _session;
    private readonly IAuthService _auth;
    private readonly INotificationService _notify;
    private readonly IBackupService _backup;
    private readonly IFileSaver _saver;

    public SettingsViewModel(ISettingsService settings, ISessionService session, IAuthService auth,
        INotificationService notify, IBackupService backup, IFileSaver saver)
    {
        _settings = settings;
        _session = session;
        _auth = auth;
        _notify = notify;
        _backup = backup;
        _saver = saver;
        Title = "Settings";
    }

    [ObservableProperty] private bool isAdmin;
    [ObservableProperty] private string? backupStatus;

    [ObservableProperty] private string defaultAcademicYear = string.Empty;
    [ObservableProperty] private string serverAddress = string.Empty;
    [ObservableProperty] private string currentUser = string.Empty;
    [ObservableProperty] private string currentRole = string.Empty;
    [ObservableProperty] private string? connectionStatus;

    [ObservableProperty] private string smsGatewayUrl = string.Empty;
    [ObservableProperty] private string smsAuthKey = string.Empty;
    [ObservableProperty] private string smsSenderId = string.Empty;

    [ObservableProperty] private string whatsAppGatewayUrl = string.Empty;
    [ObservableProperty] private string whatsAppAuthKey = string.Empty;
    [ObservableProperty] private string whatsAppSenderId = string.Empty;

    [ObservableProperty] private string birthdayTemplate = string.Empty;
    [ObservableProperty] private string feeReminderTemplate = string.Empty;

    [ObservableProperty] private string currentPassword = string.Empty;
    [ObservableProperty] private string newPassword = string.Empty;
    [ObservableProperty] private string confirmPassword = string.Empty;

    /// <summary>Theme picker (Appearance card): one group per theme pack.</summary>
    public IReadOnlyList<ThemePackGroup> ThemePacks { get; } = ThemeService.Packs
        .Select(p => new ThemePackGroup(p.Key, p.Select(t => new ThemeTile(t)).ToList()))
        .ToList();

    private IEnumerable<ThemeTile> Themes => ThemePacks.SelectMany(p => p.Themes);

    [RelayCommand]
    private void SelectTheme(ThemeTile? tile)
    {
        if (tile is null) return;
        ThemeService.Apply(tile.Theme.Key);
        SyncThemeSelection();
    }

    private void SyncThemeSelection()
    {
        foreach (var t in Themes) t.IsSelected = t.Theme.Key == ThemeService.Current?.Key;
    }

    public override Task OnNavigatedToAsync(object? parameter)
    {
        SyncThemeSelection();
        DefaultAcademicYear = _settings.DefaultAcademicYear;
        ServerAddress = _settings.ApiBaseUrl;
        SmsGatewayUrl = _settings.SmsGatewayUrl;
        SmsAuthKey = _settings.SmsAuthKey;
        SmsSenderId = _settings.SmsSenderId;
        WhatsAppGatewayUrl = _settings.WhatsAppGatewayUrl;
        WhatsAppAuthKey = _settings.WhatsAppAuthKey;
        WhatsAppSenderId = _settings.WhatsAppSenderId;
        BirthdayTemplate = _settings.SmsBirthdayTemplate;
        FeeReminderTemplate = _settings.SmsFeeReminderTemplate;
        CurrentUser = _session.CurrentUser?.FullName ?? string.Empty;
        CurrentRole = _session.CurrentUser?.Role.ToString() ?? string.Empty;
        IsAdmin = _session.CurrentUser?.Role == UserRole.Admin;
        return Task.CompletedTask;
    }

    /// <summary>
    /// Full MySQL backup (tables with data, views, procedures, functions, triggers) saved as a
    /// .sql file in Downloads. Through the API the server also keeps its own copy.
    /// </summary>
    [RelayCommand]
    private Task BackupDatabaseAsync() => RunBusyAsync(async () =>
    {
        BackupStatus = "Creating backup...";
        try
        {
            var backup = await _backup.CreateBackupAsync();
            var path = await SaveBackupAsync(backup);
            if (path is null)
            {
                BackupStatus = "Backup created but not saved (cancelled).";
                return;
            }
            BackupStatus = $"Saved to {path}\n{backup.Summary}";
            AppLog.Info(nameof(SettingsViewModel), $"Database backup saved to {path}: {backup.Summary}");
            await _notify.ShowToastAsync("Database backup saved.");
        }
        catch (Exception ex)
        {
            BackupStatus = "Backup failed: " + ex.Message;
            await _notify.ShowToastAsync("Backup failed: " + ex.Message, true);
            throw;
        }
    });

    private async Task<string?> SaveBackupAsync(DatabaseBackup backup)
    {
        if (OperatingSystem.IsWindows() || OperatingSystem.IsAndroid())
            return await PdfFileStore.SaveToDownloadsAsync(backup.FileName, backup.Content, "application/octet-stream");

        using var stream = new MemoryStream(backup.Content);
        var result = await _saver.SaveAsync(backup.FileName, stream, CancellationToken.None);
        return result.IsSuccessful ? result.FilePath : null;
    }

    [RelayCommand]
    private async Task SavePreferencesAsync()
    {
        _settings.DefaultAcademicYear = DefaultAcademicYear?.Trim() ?? string.Empty;
        var address = ServerAddress?.Trim() ?? string.Empty;
        if (address.Length > 0)
            _settings.ApiBaseUrl = address;

        _settings.SmsGatewayUrl = SmsGatewayUrl?.Trim() ?? string.Empty;
        _settings.SmsAuthKey = SmsAuthKey?.Trim() ?? string.Empty;
        _settings.SmsSenderId = SmsSenderId?.Trim() ?? string.Empty;

        _settings.WhatsAppGatewayUrl = WhatsAppGatewayUrl?.Trim() ?? string.Empty;
        _settings.WhatsAppAuthKey = WhatsAppAuthKey?.Trim() ?? string.Empty;
        _settings.WhatsAppSenderId = WhatsAppSenderId?.Trim() ?? string.Empty;

        _settings.SmsBirthdayTemplate = BirthdayTemplate ?? string.Empty;
        _settings.SmsFeeReminderTemplate = FeeReminderTemplate ?? string.Empty;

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
