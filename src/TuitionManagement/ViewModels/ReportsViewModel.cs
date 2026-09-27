using System.Collections.ObjectModel;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Models;
using TuitionManagement.Services;

namespace TuitionManagement.ViewModels;

public enum ReportType { Student, Fee, Outstanding, SyllabusProgress }

public partial class ReportsViewModel : ViewModelBase
{
    private readonly IReportService _reports;
    private readonly INotificationService _notify;

    public ReportsViewModel(IReportService reports, INotificationService notify)
    {
        _reports = reports;
        _notify = notify;
        Title = "Reports";

        var now = DateTime.UtcNow;
        var months = new List<int> { 0 };
        months.AddRange(Enumerable.Range(1, 12));
        Months = months;
        var years = new List<int> { 0 };
        years.AddRange(Enumerable.Range(now.Year - 3, 6));
        Years = years;
        selectedMonth = 0;
        selectedYear = 0;
    }

    public ObservableCollection<ReportType> ReportTypes { get; } = new(Enum.GetValues(typeof(ReportType)).Cast<ReportType>());
    public ObservableCollection<StudentReportRow> StudentReport { get; } = new();
    public ObservableCollection<FeeRow> FeeReport { get; } = new();
    public ObservableCollection<OutstandingReportRow> OutstandingReport { get; } = new();
    public ObservableCollection<SyllabusProgressReportRow> SyllabusReport { get; } = new();
    public ObservableCollection<string> ClassOptions { get; } = new();

    public IReadOnlyList<int> Months { get; }
    public IReadOnlyList<int> Years { get; }

    [ObservableProperty] private ReportType selectedReportType = ReportType.Student;
    [ObservableProperty] private string? classFilter;
    [ObservableProperty] private int selectedMonth;
    [ObservableProperty] private int selectedYear;
    [ObservableProperty] private StudentStatus? statusFilter;
    [ObservableProperty] private int rowCount;

    public Array StatusFilters { get; } = new StudentStatus?[] { null, StudentStatus.Active, StudentStatus.Inactive, StudentStatus.Completed, StudentStatus.Left };

    public override async Task OnNavigatedToAsync(object? parameter)
    {
        ClassOptions.Clear();
        ClassOptions.Add(string.Empty);
        foreach (var c in Enumerable.Range(1, 12).Select(i => i.ToString())) ClassOptions.Add(c);
        await LoadAsync();
    }

    partial void OnSelectedReportTypeChanged(ReportType value) => _ = LoadAsync();

    [RelayCommand]
    private async Task LoadAsync()
    {
        await RunBusyAsync(async () =>
        {
            StudentReport.Clear(); FeeReport.Clear(); OutstandingReport.Clear(); SyllabusReport.Clear();

            switch (SelectedReportType)
            {
                case ReportType.Student:
                    foreach (var r in await _reports.GetStudentReportAsync(ClassFilter, StatusFilter)) StudentReport.Add(r);
                    RowCount = StudentReport.Count;
                    break;
                case ReportType.Fee:
                    var fee = await _reports.GetFeeReportAsync(SelectedMonth == 0 ? null : SelectedMonth, SelectedYear == 0 ? null : SelectedYear, null);
                    foreach (var r in fee) FeeReport.Add(r);
                    RowCount = FeeReport.Count;
                    break;
                case ReportType.Outstanding:
                    foreach (var r in await _reports.GetOutstandingReportAsync()) OutstandingReport.Add(r);
                    RowCount = OutstandingReport.Count;
                    break;
                case ReportType.SyllabusProgress:
                    foreach (var r in await _reports.GetSyllabusProgressReportAsync(ClassFilter)) SyllabusReport.Add(r);
                    RowCount = SyllabusReport.Count;
                    break;
            }
        });
    }

    [RelayCommand]
    private async Task ExportCsvAsync()
    {
        var sb = new StringBuilder();
        switch (SelectedReportType)
        {
            case ReportType.Student:
                sb.AppendLine("Name,Admission No,Class,Mobile,Subjects,Status");
                foreach (var r in StudentReport)
                    sb.AppendLine($"\"{r.StudentName}\",\"{r.AdmissionNumber}\",\"{r.ClassName}\",\"{r.MobileNumber}\",\"{r.Subjects}\",{r.Status}");
                break;
            case ReportType.Fee:
                sb.AppendLine("Student,Period,Expected,Paid,Balance,Status");
                foreach (var r in FeeReport)
                    sb.AppendLine($"\"{r.StudentName}\",\"{r.Period}\",{r.ExpectedFee},{r.PaidAmount},{r.Balance},{r.PaymentStatus}");
                break;
            case ReportType.Outstanding:
                sb.AppendLine("Student,Admission No,Mobile,Outstanding");
                foreach (var r in OutstandingReport)
                    sb.AppendLine($"\"{r.StudentName}\",\"{r.AdmissionNumber}\",\"{r.MobileNumber}\",{r.Outstanding}");
                break;
            case ReportType.SyllabusProgress:
                sb.AppendLine("Student,Subject,Class,Total,Completed,InProgress,Pending,Percent");
                foreach (var r in SyllabusReport)
                    sb.AppendLine($"\"{r.StudentName}\",\"{r.SubjectName}\",\"{r.ClassName}\",{r.TotalTopics},{r.Completed},{r.InProgress},{r.Pending},{r.ProgressPercent}");
                break;
        }

        try
        {
            var dir = FileSystem.CacheDirectory;
            var path = Path.Combine(dir, $"{SelectedReportType}_Report_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv");
            await File.WriteAllTextAsync(path, sb.ToString());
            await _notify.ShowToastAsync($"Exported to {path}");
        }
        catch (Exception ex)
        {
            await _notify.ShowToastAsync("Export failed: " + ex.Message, true);
        }
    }
}
