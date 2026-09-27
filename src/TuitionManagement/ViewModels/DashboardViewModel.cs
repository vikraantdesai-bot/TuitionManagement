using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Models;
using TuitionManagement.Services;

namespace TuitionManagement.ViewModels;

public partial class DashboardViewModel : ViewModelBase
{
    private readonly IDashboardService _dashboard;
    private readonly ISessionService _session;

    public DashboardViewModel(IDashboardService dashboard, ISessionService session)
    {
        _dashboard = dashboard;
        _session = session;
        Title = "Dashboard";
    }

    [ObservableProperty] private DashboardStats stats = new();
    [ObservableProperty] private string welcomeMessage = string.Empty;

    public string CurrentPeriod => DateTime.UtcNow.ToString("MMMM yyyy");

    public override async Task OnNavigatedToAsync(object? parameter) => await LoadAsync();

    [RelayCommand]
    private async Task LoadAsync()
    {
        await RunBusyAsync(async () =>
        {
            Stats = await _dashboard.GetStatsAsync();
            WelcomeMessage = $"Welcome back, {_session.CurrentUser?.FullName ?? "Admin"}";
            OnPropertyChanged(nameof(CurrentPeriod));
        });
    }

    // Convenience display values bound from XAML.
    public string ActivePercent => Stats.TotalStudents == 0 ? "0" :
        Math.Round(Stats.ActiveStudents * 100.0 / Stats.TotalStudents, 0).ToString();

    public double ActiveRatio => Stats.TotalStudents == 0 ? 0 :
        (double)Stats.ActiveStudents / Stats.TotalStudents;

    partial void OnStatsChanged(DashboardStats value)
    {
        OnPropertyChanged(nameof(ActivePercent));
        OnPropertyChanged(nameof(ActiveRatio));
    }
}
