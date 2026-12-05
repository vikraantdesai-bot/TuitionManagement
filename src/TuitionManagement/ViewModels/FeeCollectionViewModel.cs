using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Models;
using TuitionManagement.Services;
using TuitionManagement.Services.Sms;

namespace TuitionManagement.ViewModels;

public record MonthOption(int Number, string Name)
{
    public override string ToString() => Name;
}

public partial class FeeCollectionViewModel : ViewModelBase
{
    private readonly IFeeService _fees;
    private readonly IDialogService _dialog;
    private readonly INotificationService _notify;
    private readonly ISmsService _sms;

    public FeeCollectionViewModel(IFeeService fees, IDialogService dialog, INotificationService notify, ISmsService sms)
    {
        _fees = fees;
        _dialog = dialog;
        _notify = notify;
        _sms = sms;
        Title = "Fee Collection";

        var now = DateTime.UtcNow;
        Months = Enumerable.Range(1, 12)
            .Select(m => new MonthOption(m, System.Globalization.CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(m)))
            .ToList();
        Years = Enumerable.Range(now.Year - 3, 6).ToList();
        selectedMonth = Months.First(m => m.Number == now.Month);
        selectedYear = now.Year;
    }

    public ObservableCollection<FeeRow> FeeGrid { get; } = new();
    public ObservableCollection<PaymentRow> FeePayments { get; } = new();

    public IReadOnlyList<MonthOption> Months { get; }
    public IReadOnlyList<int> Years { get; }

    [ObservableProperty] private MonthOption selectedMonth;
    [ObservableProperty] private int selectedYear;
    [ObservableProperty] private string? searchTerm;

    // Inline payment form
    [ObservableProperty] private bool isPaymentOpen;
    [ObservableProperty] private FeeRow? paymentTarget;
    [ObservableProperty] private decimal paymentAmount;
    [ObservableProperty] private DateTime paymentDate = DateTime.UtcNow.Date;
    [ObservableProperty] private PaymentMode paymentMode = PaymentMode.Cash;
    [ObservableProperty] private string? transactionReference;
    [ObservableProperty] private string? paymentRemarks;
    [ObservableProperty] private bool allowAdvance;
    [ObservableProperty] private string? paymentError;
    [ObservableProperty] private int editingPaymentId;
    [ObservableProperty] private string paymentHeading = "Record Payment";

    public Array PaymentModes { get; } = Enum.GetValues(typeof(PaymentMode));

    public override async Task OnNavigatedToAsync(object? parameter) => await LoadAsync();

    partial void OnSelectedMonthChanged(MonthOption value) => _ = LoadAsync();
    partial void OnSelectedYearChanged(int value) => _ = LoadAsync();

    [RelayCommand]
    private async Task LoadAsync()
    {
        await RunBusyAsync(async () =>
        {
            var rows = await _fees.GetFeeGridAsync(SelectedMonth.Number, SelectedYear, SearchTerm, null);
            FeeGrid.Clear();
            foreach (var r in rows) FeeGrid.Add(r);
        });
    }

    [RelayCommand]
    private async Task GenerateAsync()
    {
        var ok = await _dialog.ConfirmAsync("Generate monthly fees",
            $"Create fee records for all active students for {SelectedMonth.Name} {SelectedYear}?", "Generate", "Cancel");
        if (!ok) return;

        await RunBusyAsync(async () =>
        {
            var created = await _fees.GenerateMonthlyFeesForAllAsync(SelectedMonth.Number, SelectedYear);
            await _notify.ShowToastAsync(created == 0 ? "All fee records already exist." : $"Created {created} fee record(s).");
            await LoadAsync();
        });
    }

    /// <summary>Sends an SMS fee reminder to every student with an outstanding balance in the current grid.</summary>
    [RelayCommand]
    private async Task SendFeeRemindersAsync()
    {
        var pending = FeeGrid.Where(r => r.Balance > 0).ToList();
        if (pending.Count == 0)
        {
            await _notify.ShowToastAsync("No outstanding balances in this period.");
            return;
        }

        var ok = await _dialog.ConfirmAsync("Send fee reminders",
            $"Send an SMS reminder to {pending.Count} student(s) with outstanding fees for {SelectedMonth.Name} {SelectedYear}?",
            "Send", "Cancel");
        if (!ok) return;

        var sent = 0;
        foreach (var r in pending)
        {
            var message = $"Dear parent, the fee of {r.Balance:0.##} for {r.StudentName} ({r.Period}) is pending. Kindly pay at the earliest. — Veers Academy";
            if ((await _sms.SendAsync(r.MobileNumber, message)).Success) sent++;
        }
        await _notify.ShowToastAsync($"Fee reminders sent to {sent} of {pending.Count} student(s).");
    }

    [RelayCommand]
    private async Task OpenPaymentAsync(FeeRow? row)
    {
        if (row is null) return;
        PaymentTarget = row;
        await ResetPaymentFormAsync();
        IsPaymentOpen = true;
    }

    [RelayCommand]
    private void ClosePayment() => IsPaymentOpen = false;

    /// <summary>Loads an existing payment into the form for editing.</summary>
    [RelayCommand]
    private async Task EditPaymentAsync(PaymentRow? payment)
    {
        if (payment is null) return;
        EditingPaymentId = payment.PaymentId;
        PaymentHeading = "Edit Payment";
        PaymentAmount = payment.Amount;
        PaymentDate = payment.PaymentDate;
        PaymentMode = payment.PaymentMode;
        TransactionReference = payment.TransactionReference;
        PaymentRemarks = payment.Remarks;
        AllowAdvance = false;
        PaymentError = null;
        IsPaymentOpen = true;
        await Task.CompletedTask;
    }

    /// <summary>Returns the form to add-a-new-payment mode.</summary>
    [RelayCommand]
    private async Task NewPaymentAsync() => await ResetPaymentFormAsync();

    private async Task ResetPaymentFormAsync()
    {
        EditingPaymentId = 0;
        PaymentHeading = "Record Payment";
        PaymentAmount = PaymentTarget?.Balance > 0 ? PaymentTarget.Balance : 0;
        PaymentDate = DateTime.UtcNow.Date;
        PaymentMode = PaymentMode.Cash;
        TransactionReference = null;
        PaymentRemarks = null;
        AllowAdvance = false;
        PaymentError = null;
        await RefreshPaymentsAsync();
    }

    private async Task RefreshPaymentsAsync()
    {
        FeePayments.Clear();
        if (PaymentTarget is null || PaymentTarget.StudentFeeId == 0) return;
        foreach (var p in await _fees.GetPaymentsForFeeAsync(PaymentTarget.StudentFeeId))
            FeePayments.Add(p);
    }

    [RelayCommand]
    private async Task SavePaymentAsync()
    {
        PaymentError = null;
        if (PaymentTarget is null) return;

        if (PaymentTarget.StudentFeeId == 0)
        {
            PaymentError = "Generate the monthly fee record for this student first.";
            return;
        }
        if (PaymentAmount <= 0)
        {
            PaymentError = "Amount must be greater than zero.";
            return;
        }

        await RunBusyAsync(async () =>
        {
            PaymentResult result;
            if (EditingPaymentId > 0)
            {
                result = await _fees.UpdatePaymentAsync(new PaymentEditInput
                {
                    PaymentId = EditingPaymentId,
                    Amount = PaymentAmount,
                    PaymentDate = PaymentDate,
                    PaymentMode = PaymentMode,
                    TransactionReference = TransactionReference,
                    Remarks = PaymentRemarks,
                    AllowAdvance = AllowAdvance
                });
            }
            else
            {
                result = await _fees.RecordPaymentAsync(new PaymentInput
                {
                    StudentFeeId = PaymentTarget.StudentFeeId,
                    Amount = PaymentAmount,
                    PaymentDate = PaymentDate,
                    PaymentMode = PaymentMode,
                    TransactionReference = TransactionReference,
                    Remarks = PaymentRemarks,
                    AllowAdvance = AllowAdvance
                });
            }

            if (!result.Success)
            {
                PaymentError = result.Error;
                return;
            }

            IsPaymentOpen = false;
            await _notify.ShowToastAsync(EditingPaymentId > 0
                ? $"Payment updated. Receipt {result.ReceiptNumber}"
                : $"Payment saved. Receipt {result.ReceiptNumber}");
            await LoadAsync();
        });
    }
}
