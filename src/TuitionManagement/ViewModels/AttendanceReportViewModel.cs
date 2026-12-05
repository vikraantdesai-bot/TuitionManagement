using System.Collections.ObjectModel;
using CommunityToolkit.Maui.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Models;
using TuitionManagement.Services;
using TuitionManagement.Services.Pdf;

namespace TuitionManagement.ViewModels;

/// <summary>Monthly attendance totals, with the class-wise register sheet as a PDF.</summary>
public partial class AttendanceReportViewModel : ViewModelBase
{
    private readonly IAttendanceService _attendance;
    private readonly IStudentService _students;
    private readonly INotificationService _notify;
    private readonly IFileSaver _saver;

    public AttendanceReportViewModel(
        IAttendanceService attendance, IStudentService students, INotificationService notify, IFileSaver saver)
    {
        _attendance = attendance;
        _students = students;
        _notify = notify;
        _saver = saver;
        Title = "Attendance Report";

        var now = DateTime.Today;
        Months = Enumerable.Range(1, 12)
            .Select(m => new MonthOption(m, System.Globalization.CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(m)))
            .ToList();
        Years = Enumerable.Range(now.Year - 3, 6).ToList();
        selectedMonth = Months.First(m => m.Number == now.Month);
        selectedYear = now.Year;
        selectedClass = AttendanceViewModel.AllClasses;
        ClassOptions.Add(AttendanceViewModel.AllClasses);
    }

    public ObservableCollection<AttendanceMonthRow> Rows { get; } = new();
    public ObservableCollection<string> ClassOptions { get; } = new();

    public IReadOnlyList<MonthOption> Months { get; }
    public IReadOnlyList<int> Years { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Heading))]
    private MonthOption selectedMonth;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Heading))]
    private int selectedYear;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Heading))]
    private string selectedClass;

    [ObservableProperty] private string summary = string.Empty;
    [ObservableProperty] private string exportMessage = string.Empty;

    public string PeriodText => $"{SelectedMonth.Name} {SelectedYear}";
    public string ScopeText => SelectedClass == AttendanceViewModel.AllClasses ? "all classes" : "class " + SelectedClass;
    public string Heading => $"Attendance for {PeriodText}  ({ScopeText})";

    private string? ClassNameFilter => SelectedClass == AttendanceViewModel.AllClasses ? null : SelectedClass;

    public override async Task OnNavigatedToAsync(object? parameter)
    {
        await LoadClassesAsync();
        await LoadAsync();
    }

    partial void OnSelectedMonthChanged(MonthOption value) => _ = LoadAsync();
    partial void OnSelectedYearChanged(int value) => _ = LoadAsync();
    partial void OnSelectedClassChanged(string value) => _ = LoadAsync();

    private async Task LoadClassesAsync()
    {
        var names = await _students.GetClassNamesAsync();
        var current = SelectedClass;
        ClassOptions.Clear();
        ClassOptions.Add(AttendanceViewModel.AllClasses);
        foreach (var name in names) ClassOptions.Add(name);

        var wanted = names.Contains(current) ? current : AttendanceViewModel.AllClasses;
        if (wanted != SelectedClass) SelectedClass = wanted;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        await RunBusyAsync(async () =>
        {
            var rows = await _attendance.GetMonthAsync(SelectedYear, SelectedMonth.Number, ClassNameFilter, null);
            Rows.Clear();
            foreach (var r in rows) Rows.Add(r);

            var students = rows.Count;
            var markedDays = rows.Sum(r => r.Marked);
            var attended = rows.Sum(r => r.Present + r.Late);
            var average = markedDays == 0 ? 0 : Math.Round(attended * 100.0 / markedDays, 1);

            Summary = students == 0
                ? $"No active students in {ScopeText}."
                : $"{students} student(s)  •  {markedDays} day-mark(s)  •  average attendance {average:0.#}%";
        });
    }

    /// <summary>Class-wise register sheet: every day of the month down the columns.</summary>
    [RelayCommand]
    private async Task ExportPdfAsync()
    {
        if (Rows.Count == 0)
        {
            await _notify.ShowToastAsync("There is nothing to export for this month.");
            return;
        }

        await RunBusyAsync(async () =>
        {
            var fileName = $"Attendance-{SelectedYear:D4}-{SelectedMonth.Number:D2}" +
                           (ClassNameFilter is null ? string.Empty : $"-Class{ClassNameFilter}") + ".pdf";
            var pdf = AttendanceRegisterPdf.Create(Rows.ToList(), PeriodText, ScopeText, DateTime.Now);
            var path = await SavePdfAsync(fileName, pdf);
            if (path is null) return;

            ExportMessage = $"Register sheet saved to {path}";
            await _notify.ShowToastAsync(ExportMessage);
        });
    }

    /// <summary>
    /// Windows and Android write straight into Downloads: the toolkit's save picker can come back
    /// "cancelled" without ever showing a dialog, which looks like nothing happened.
    /// </summary>
    private async Task<string?> SavePdfAsync(string fileName, byte[] pdf)
    {
        if (OperatingSystem.IsWindows() || OperatingSystem.IsAndroid())
            return await PdfFileStore.SaveToDownloadsAsync(fileName, pdf);

        using var stream = new MemoryStream(pdf);
        var result = await _saver.SaveAsync(fileName, stream, CancellationToken.None);
        if (result.IsSuccessful) return result.FilePath;
        if (result.Exception is not null) throw result.Exception;
        return null;
    }
}
