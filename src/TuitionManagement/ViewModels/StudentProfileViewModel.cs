using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Helpers;
using TuitionManagement.Models;
using TuitionManagement.Services;

namespace TuitionManagement.ViewModels;

public partial class StudentProfileViewModel : ViewModelBase
{
    private readonly IStudentService _students;
    private readonly ISubjectService _subjects;
    private readonly IFeeService _fees;
    private readonly IProgressService _progress;
    private readonly IAttendanceService _attendance;
    private readonly IAppNavigation _nav;
    private int _studentId;

    public StudentProfileViewModel(IStudentService students, ISubjectService subjects, IFeeService fees, IProgressService progress,
        IAttendanceService attendance, IAppNavigation nav)
    {
        _students = students;
        _subjects = subjects;
        _fees = fees;
        _progress = progress;
        _attendance = attendance;
        _nav = nav;
    }

    [ObservableProperty] private Student student = new();
    [ObservableProperty] private decimal outstanding;
    [ObservableProperty] private decimal monthlyTotal;
    [ObservableProperty] private double overallProgress;
    [ObservableProperty] private string currentMonthStatus = "Pending";
    [ObservableProperty] private string attendanceSummary = "No attendance recorded yet.";

    public ObservableCollection<StudentSubject> Subjects { get; } = new();
    public ObservableCollection<FeeRow> FeeHistory { get; } = new();
    public ObservableCollection<SubjectProgressSummary> SubjectProgress { get; } = new();
    public ObservableCollection<AttendanceRow> Attendance { get; } = new();

    public override async Task OnNavigatedToAsync(object? parameter)
    {
        _studentId = parameter is int id ? id : 0;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        await RunBusyAsync(async () =>
        {
            var s = await _students.GetWithDetailsAsync(_studentId);
            if (s is null) return;
            Student = s;
            Title = s.FullName;

            Subjects.Clear();
            var assigned = await _subjects.GetStudentSubjectsAsync(_studentId);
            foreach (var a in assigned) Subjects.Add(a);

            // Same roll-up the fee service bills with, so the total here matches the bill.
            MonthlyTotal = FeeRules.EffectiveMonthlyFee(assigned.Sum(a => a.EffectiveFee), s.MonthlyFee);

            FeeHistory.Clear();
            var history = await _fees.GetStudentHistoryAsync(_studentId);
            foreach (var f in history) FeeHistory.Add(f);

            Outstanding = history.Where(f => f.Balance > 0).Sum(f => f.Balance);

            var now = DateTime.UtcNow;
            CurrentMonthStatus = history.FirstOrDefault(f => f.FeeMonth == now.Month && f.FeeYear == now.Year)?.PaymentStatus.ToString() ?? "No record";

            SubjectProgress.Clear();
            var progress = await _progress.GetSubjectProgressAsync(_studentId);
            foreach (var p in progress) SubjectProgress.Add(p);
            OverallProgress = progress.Count == 0 ? 0 : Math.Round(progress.Average(p => p.ProgressPercent), 1);

            Attendance.Clear();
            foreach (var a in await _attendance.GetRecentAsync(_studentId, 10)) Attendance.Add(a);

            var month = (await _attendance.GetMonthAsync(now.Year, now.Month, null, _studentId)).FirstOrDefault();
            AttendanceSummary = month is null || month.Marked == 0
                ? $"No attendance marked for {new DateTime(now.Year, now.Month, 1):MMMM yyyy}."
                : $"{new DateTime(now.Year, now.Month, 1):MMMM yyyy}: {month.Marked} day(s)  •  P {month.Present}  •  A {month.Absent}  •  L {month.Late}  •  V {month.Leave}  •  {month.Percent:0.#}% attended";
        });
    }

    [RelayCommand] private void Edit() => _nav.ShowStudentEditor(_studentId);
    [RelayCommand] private void ViewFees() => _nav.ShowFeeHistory(_studentId);
    [RelayCommand] private void ViewSyllabus() => _nav.ShowStudentSyllabus(_studentId);
    [RelayCommand] private void Back() => _nav.ShowStudents();
}
