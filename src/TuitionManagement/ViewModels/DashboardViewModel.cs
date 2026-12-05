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
    private readonly IAppNavigation _nav;

    public DashboardViewModel(IDashboardService dashboard, IStudentService students, ISessionService session,
        IAppNavigation nav)
    {
        _dashboard = dashboard;
        _students = students;
        _session = session;
        _nav = nav;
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

    public double CollectionRatio => Stats.CurrentMonthExpected <= 0 ? 0 :
        Math.Clamp((double)(Stats.CurrentMonthPaid / Stats.CurrentMonthExpected), 0, 1);

    public string CollectionPercent => $"{Math.Round(CollectionRatio * 100, 0)}%";

    partial void OnStatsChanged(DashboardStats value)
    {
        OnPropertyChanged(nameof(ActivePercent));
        OnPropertyChanged(nameof(ActiveRatio));
        OnPropertyChanged(nameof(CollectionRatio));
        OnPropertyChanged(nameof(CollectionPercent));
    }

    // Quick actions: the everyday tasks, one click from the dashboard.
    [RelayCommand] private void CollectFee() => _nav.ShowFeeCollection();
    [RelayCommand] private void NewAdmission() => _nav.ShowRegistration();
    [RelayCommand] private void MarkAttendance() => _nav.ShowAttendance();
    [RelayCommand] private void PendingFees() => _nav.ShowPendingFees();
}
