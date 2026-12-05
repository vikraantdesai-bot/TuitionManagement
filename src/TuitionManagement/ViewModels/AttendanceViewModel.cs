using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Models;
using TuitionManagement.Services;

namespace TuitionManagement.ViewModels;

/// <summary>One student's row in the daily register.</summary>
public partial class AttendanceItem : ObservableObject
{
    public int StudentId { get; init; }
    public string StudentName { get; init; } = string.Empty;
    public string AdmissionNumber { get; init; } = string.Empty;
    public string ClassName { get; init; } = string.Empty;

    /// <summary>False when the day is being marked for the first time.</summary>
    public bool WasMarked { get; init; }

    [ObservableProperty] private AttendanceStatus status = AttendanceStatus.Present;
    [ObservableProperty] private string? note;

    [RelayCommand]
    private void Mark(string status)
    {
        if (Enum.TryParse<AttendanceStatus>(status, out var value)) Status = value;
    }
}

/// <summary>
/// Daily attendance register. Marking a day is a record only: it never changes fees,
/// and re-saving a day corrects it instead of adding duplicates.
/// </summary>
public partial class AttendanceViewModel : ViewModelBase
{
    public const string AllClasses = "All classes";

    private readonly IAttendanceService _attendance;
    private readonly IStudentService _students;
    private readonly INotificationService _notify;

    public AttendanceViewModel(IAttendanceService attendance, IStudentService students, INotificationService notify)
    {
        _attendance = attendance;
        _students = students;
        _notify = notify;
        Title = "Attendance";

        ClassOptions.Add(AllClasses);
        selectedClass = AllClasses;
    }

    public ObservableCollection<AttendanceItem> Register { get; } = new();
    public ObservableCollection<string> ClassOptions { get; } = new();

    [ObservableProperty] private DateTime selectedDate = DateTime.Today;
    [ObservableProperty] private string selectedClass;
    [ObservableProperty] private string summary = string.Empty;

    private string? ClassNameFilter => SelectedClass == AllClasses ? null : SelectedClass;

    public override async Task OnNavigatedToAsync(object? parameter)
    {
        await LoadClassesAsync();
        await LoadAsync();
    }

    partial void OnSelectedDateChanged(DateTime value) => _ = LoadAsync();
    partial void OnSelectedClassChanged(string value) => _ = LoadAsync();

    private async Task LoadClassesAsync()
    {
        var names = await _students.GetClassNamesAsync();
        var current = SelectedClass;
        ClassOptions.Clear();
        ClassOptions.Add(AllClasses);
        foreach (var name in names) ClassOptions.Add(name);

        var wanted = names.Contains(current) ? current : AllClasses;
        if (wanted != SelectedClass) SelectedClass = wanted;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        await RunBusyAsync(async () =>
        {
            var className = ClassNameFilter;
            var rows = await _attendance.GetDayAsync(SelectedDate, className);

            foreach (var item in Register) item.PropertyChanged -= OnItemChanged;
            Register.Clear();

            foreach (var row in rows)
            {
                var item = new AttendanceItem
                {
                    StudentId = row.StudentId,
                    StudentName = row.StudentName,
                    AdmissionNumber = row.AdmissionNumber,
                    ClassName = row.ClassName,
                    WasMarked = row.IsMarked,
                    Status = row.Status ?? AttendanceStatus.Present,
                    Note = row.Note,
                };
                item.PropertyChanged += OnItemChanged;
                Register.Add(item);
            }

            UpdateSummary();
        });
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AttendanceItem.Status)) UpdateSummary();
    }

    [RelayCommand]
    private void MarkAllPresent()
    {
        foreach (var item in Register) item.Status = AttendanceStatus.Present;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (Register.Count == 0) return;

        await RunBusyAsync(async () =>
        {
            var entries = Register.Select(i => new AttendanceEntry
            {
                StudentId = i.StudentId,
                Status = i.Status,
                Note = i.Status == AttendanceStatus.Leave ? i.Note : null,
            }).ToList();

            var saved = await _attendance.SaveDayAsync(SelectedDate, entries);
            await _notify.ShowToastAsync($"Attendance saved for {SelectedDate:dd MMM yyyy} ({saved} student(s)).");
            await LoadAsync();
        });
    }

    private void UpdateSummary()
    {
        if (Register.Count == 0)
        {
            Summary = SelectedDate == DateTime.Today
                ? "No active students to mark for today."
                : "No active students in this selection.";
            return;
        }

        var present = Register.Count(i => i.Status == AttendanceStatus.Present);
        var absent = Register.Count(i => i.Status == AttendanceStatus.Absent);
        var late = Register.Count(i => i.Status == AttendanceStatus.Late);
        var leave = Register.Count(i => i.Status == AttendanceStatus.Leave);
        var fresh = Register.Count(i => !i.WasMarked);

        Summary = $"{Register.Count} student(s)  •  Present {present}  •  Absent {absent}  •  " +
                  $"Late {late}  •  Leave {leave}";
        if (fresh > 0) Summary += $"  •  {fresh} not marked yet";
    }
}
