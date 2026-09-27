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
    }

    [ObservableProperty] private string username = string.Empty;
    [ObservableProperty] private string password = string.Empty;
    [ObservableProperty] private bool rememberMe;
    [ObservableProperty] private string? validationMessage;
    [ObservableProperty] private bool isPasswordVisible;

    [RelayCommand]
    private async Task LoginAsync()
    {
        ValidationMessage = null;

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
