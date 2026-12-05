using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Models;
using TuitionManagement.Services;
using TuitionManagement.Services.Sms;

namespace TuitionManagement.ViewModels;

public partial class FeeHistoryViewModel : ViewModelBase
{
    private readonly IFeeService _fees;
    private readonly IStudentService _students;

    public FeeHistoryViewModel(IFeeService fees, IStudentService students)
    {
        _fees = fees;
        _students = students;
        Title = "Fee History";
    }

    public ObservableCollection<PaymentRow> Payments { get; } = new();
    public ObservableCollection<FeeRow> MonthlyHistory { get; } = new();
    public ObservableCollection<Student> StudentMatches { get; } = new();

    [ObservableProperty] private int? studentId;
    [ObservableProperty] private string? studentSearch;
    [ObservableProperty] private string studentLabel = "All students";
    [ObservableProperty] private PaymentMode? modeFilter;
    [ObservableProperty] private DateTime? fromDate;
    [ObservableProperty] private DateTime? toDate;

    public Array PaymentModes { get; } = new PaymentMode?[] { null, PaymentMode.Cash, PaymentMode.UPI, PaymentMode.BankTransfer, PaymentMode.Cheque, PaymentMode.Other };

    public override async Task OnNavigatedToAsync(object? parameter)
    {
        if (parameter is int id && id > 0)
        {
            StudentId = id;
            var s = await _students.GetAsync(id);
            StudentLabel = s is null ? "All students" : s.FullName;
        }
        else
        {
            StudentId = null;
            StudentLabel = "All students";
        }
        await LoadAsync();
    }

    [RelayCommand]
    private async Task SearchStudentAsync()
    {
        if (string.IsNullOrWhiteSpace(StudentSearch)) return;
        var list = await _students.SearchAsync(StudentSearch, null, null, false);
        StudentMatches.Clear();
        foreach (var s in list.Take(20)) StudentMatches.Add(s);
    }

    [RelayCommand]
    private async Task SelectStudentAsync(Student? student)
    {
        if (student is null) return;
        StudentId = student.StudentId;
        StudentLabel = student.FullName;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task ClearStudentAsync()
    {
        StudentId = null;
        StudentLabel = "All students";
        StudentSearch = null;
        StudentMatches.Clear();
        await LoadAsync();
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        await RunBusyAsync(async () =>
        {
            var payments = await _fees.GetPaymentsAsync(StudentId, ModeFilter, FromDate, ToDate);
            Payments.Clear();
            foreach (var p in payments) Payments.Add(p);

            MonthlyHistory.Clear();
            if (StudentId.HasValue)
            {
                var monthly = await _fees.GetStudentHistoryAsync(StudentId.Value);
                foreach (var m in monthly) MonthlyHistory.Add(m);
            }
        });
    }
}

public partial class PendingFeesViewModel : ViewModelBase
{
    private readonly IFeeService _fees;
    private readonly IAppNavigation _nav;
    private readonly IFeeReminderService _reminders;
    private readonly INotificationService _notify;

    public PendingFeesViewModel(IFeeService fees, IAppNavigation nav, IFeeReminderService reminders, INotificationService notify)
    {
        _fees = fees;
        _nav = nav;
        _reminders = reminders;
        _notify = notify;
        Title = "Pending Fees";
    }

    public ObservableCollection<PendingFeeRow> Pending { get; } = new();

    [ObservableProperty] private string? searchTerm;
    [ObservableProperty] private decimal totalOutstanding;
    [ObservableProperty] private int pendingCount;

    public override async Task OnNavigatedToAsync(object? parameter) => await LoadAsync();

    [RelayCommand]
    private async Task LoadAsync()
    {
        await RunBusyAsync(async () =>
        {
            var rows = await _fees.GetPendingAsync(SearchTerm);
            Pending.Clear();
            foreach (var r in rows) Pending.Add(r);
            TotalOutstanding = rows.Sum(r => r.Outstanding);
            PendingCount = rows.Count;
        });
    }

    [RelayCommand]
    private void Collect(PendingFeeRow? row)
    {
        if (row is not null) _nav.ShowFeeCollection();
    }

    [RelayCommand]
    private async Task SendReminderAsync(PendingFeeRow? row)
    {
        if (row is null) return;
        var result = await _reminders.SendAsync(row, SmsReminderChannel.Sms);
        await _notify.ShowToastAsync(
            result.Success ? $"Reminder sent to {row.StudentName} ({result.Mobile})." : result.Detail,
            !result.Success);
        await LoadAsync();
    }
}
