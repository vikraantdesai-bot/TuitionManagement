using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Models;
using TuitionManagement.Services;

namespace TuitionManagement.ViewModels;

public partial class DashboardViewModel : ViewModelBase
{
    private const int BirthdayBannerDays = 7;

    private readonly IDashboardService _dashboard;
    private readonly IStudentService _students;
    private readonly ISessionService _session;

    public DashboardViewModel(IDashboardService dashboard, IStudentService students, ISessionService session)
    {
        _dashboard = dashboard;
        _students = students;
        _session = session;
        Title = "Dashboard";
    }

    [ObservableProperty] private DashboardStats stats = new();
    [ObservableProperty] private string welcomeMessage = string.Empty;

    public ObservableCollection<BirthdayRow> Birthdays { get; } = new();

    public bool HasBirthdays => Birthdays.Count > 0;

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
            await LoadBirthdaysAsync();
        });
    }

    private async Task LoadBirthdaysAsync()
    {
        var today = DateTime.Today;
        var all = await _students.SearchAsync(null, null, null, false);

        var upcoming = new List<BirthdayRow>();
        foreach (var s in all.Where(s => s.DateOfBirth is not null))
        {
            var dob = s.DateOfBirth!.Value;
            var (days, nextYear) = SmsViewModel.NextBirthday(dob, today);
            if (days > BirthdayBannerDays) continue;
            upcoming.Add(new BirthdayRow
            {
                StudentId = s.StudentId,
                FullName = s.FullName,
                MobileNumber = s.MobileNumber,
                DateOfBirth = dob,
                TurningAge = nextYear - dob.Year,
                DaysUntil = days
            });
        }

        Birthdays.Clear();
        foreach (var b in upcoming.OrderBy(x => x.DaysUntil).ThenBy(x => x.FullName))
            Birthdays.Add(b);
        OnPropertyChanged(nameof(HasBirthdays));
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
