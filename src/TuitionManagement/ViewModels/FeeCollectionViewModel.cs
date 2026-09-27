using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Models;
using TuitionManagement.Services;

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

    public FeeCollectionViewModel(IFeeService fees, IDialogService dialog, INotificationService notify)
    {
        _fees = fees;
        _dialog = dialog;
        _notify = notify;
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

    [RelayCommand]
    private void OpenPayment(FeeRow? row)
    {
        if (row is null) return;
        PaymentTarget = row;
        PaymentAmount = row.Balance > 0 ? row.Balance : 0;
        PaymentDate = DateTime.UtcNow.Date;
        PaymentMode = PaymentMode.Cash;
        TransactionReference = null;
        PaymentRemarks = null;
        AllowAdvance = false;
        PaymentError = null;
        IsPaymentOpen = true;
    }

    [RelayCommand]
    private void ClosePayment() => IsPaymentOpen = false;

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
            var result = await _fees.RecordPaymentAsync(new PaymentInput
            {
                StudentFeeId = PaymentTarget.StudentFeeId,
                Amount = PaymentAmount,
                PaymentDate = PaymentDate,
                PaymentMode = PaymentMode,
                TransactionReference = TransactionReference,
                Remarks = PaymentRemarks,
                AllowAdvance = AllowAdvance
            });

            if (!result.Success)
            {
                PaymentError = result.Error;
                return;
            }

            IsPaymentOpen = false;
            await _notify.ShowToastAsync($"Payment saved. Receipt {result.ReceiptNumber}");
            await LoadAsync();
        });
    }
}
