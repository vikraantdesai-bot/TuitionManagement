using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Models;
using TuitionManagement.Services;
using TuitionManagement.Services.Sms;
using TuitionManagement.Services.WhatsApp;

namespace TuitionManagement.ViewModels;

/// <summary>A student whose birthday falls today or within the look-ahead window.</summary>
public class BirthdayRow
{
    public int StudentId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string MobileNumber { get; set; } = string.Empty;
    public DateTime DateOfBirth { get; set; }
    public int TurningAge { get; set; }
    public int DaysUntil { get; set; }
    public bool IsToday => DaysUntil == 0;
    public string When => IsToday ? "Today" : DaysUntil == 1 ? "Tomorrow" : $"In {DaysUntil} days";
    public string DisplayDate => DateOfBirth.ToString("dd MMM");
}

public partial class SmsViewModel : ViewModelBase
{
    private const int BirthdayLookAheadDays = 7;

    private readonly IStudentService _students;
    private readonly IFeeService _fees;
    private readonly ISmsService _sms;
    private readonly IWhatsAppService _wa;
    private readonly INotificationService _notify;
    private readonly ISettingsService _settings;
    private readonly IFeeReminderService _reminders;

    public SmsViewModel(IStudentService students, IFeeService fees, ISmsService sms, IWhatsAppService wa,
        INotificationService notify, ISettingsService settings, IFeeReminderService reminders)
    {
        _students = students;
        _fees = fees;
        _sms = sms;
        _wa = wa;
        _notify = notify;
        _settings = settings;
        _reminders = reminders;
        Title = "Message Center";
    }

    public ObservableCollection<BirthdayRow> Birthdays { get; } = new();
    public ObservableCollection<PendingFeeRow> FeeReminders { get; } = new();
    public ObservableCollection<string> FeeReminderMonths { get; } = new();

    private const string AllMonthsLabel = "All months";

    private readonly List<PendingFeeRow> _allFeeRows = new();
    private bool _rebuildingMonths;

    [ObservableProperty] private string selectedFeeReminderMonth = AllMonthsLabel;

    partial void OnSelectedFeeReminderMonthChanged(string value)
    {
        if (_rebuildingMonths) return;
        ApplyFeeReminderFilter();
    }

    [ObservableProperty] private string gatewayStatus = string.Empty;
    [ObservableProperty] private string testMobile = string.Empty;
    [ObservableProperty] private string testMessage = "This is a test message from Veers Academy.";
    [ObservableProperty] private string testResult = string.Empty;
    [ObservableProperty] private bool testResultIsError;

    public override async Task OnNavigatedToAsync(object? parameter) => await LoadAsync();

    [RelayCommand]
    private Task SendTestSmsAsync() => SendTestAsync(false);

    [RelayCommand]
    private Task SendTestWhatsAppAsync() => SendTestAsync(true);

    private async Task SendTestAsync(bool whatsApp)
    {
        var mobile = TestMobile?.Trim() ?? string.Empty;
        if (mobile.Length == 0)
        {
            TestResultIsError = true;
            TestResult = "Enter a mobile number to test.";
            await _notify.ShowToastAsync(TestResult, true);
            return;
        }

        var message = string.IsNullOrWhiteSpace(TestMessage)
            ? "This is a test message from Veers Academy."
            : TestMessage.Trim();

        var channel = whatsApp ? "WhatsApp" : "SMS";
        TestResultIsError = false;
        TestResult = $"Sending test {channel} to {mobile}…";

        var result = await SendViaAsync(whatsApp, mobile, message);
        TestResultIsError = !result.Success;
        TestResult = result.Detail;
        RefreshGatewayStatus();
        await _notify.ShowToastAsync(result.Detail, !result.Success);
    }

    private Task<SmsResult> SendViaAsync(bool whatsApp, string mobile, string message) =>
        whatsApp ? _wa.SendAsync(mobile, message) : _sms.SendAsync(mobile, message);

    private string BirthdayMessage(BirthdayRow b) =>
        _settings.SmsBirthdayTemplate
            .Replace("{name}", b.FullName, StringComparison.OrdinalIgnoreCase)
            .Replace("{age}", b.TurningAge.ToString(), StringComparison.OrdinalIgnoreCase)
            .Replace("{mobile}", b.MobileNumber, StringComparison.OrdinalIgnoreCase);

    private void RefreshGatewayStatus()
    {
#if ANDROID
        var sms = "SMS: sent from this device's SIM card (no gateway needed).";
#else
        var sms = _sms.IsConfigured
            ? "SMS: configured — messages will be transmitted."
            : "SMS: not configured — logged only. Set the gateway in Settings to transmit.";
#endif
        var wa = _wa.IsConfigured
            ? "WhatsApp: configured — messages will be transmitted."
            : "WhatsApp: not configured — logged only. Set the gateway in Settings to transmit.";
        GatewayStatus = sms + Environment.NewLine + wa;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        await RunBusyAsync(async () =>
        {
            RefreshGatewayStatus();

            var today = DateTime.Today;
            var all = await _students.SearchAsync(null, null, null, false);

            var upcoming = new List<BirthdayRow>();
            foreach (var s in all.Where(s => s.DateOfBirth is not null))
            {
                var dob = s.DateOfBirth!.Value;
                var (days, nextYear) = NextBirthday(dob, today);
                if (days > BirthdayLookAheadDays) continue;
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

            await RefreshFeeRemindersAsync();
        });
    }

    private async Task RefreshFeeRemindersAsync()
    {
        var rows = await _fees.GetPendingAsync(null);

        _allFeeRows.Clear();
        _allFeeRows.AddRange(rows);

        RebuildFeeReminderMonths();
        ApplyFeeReminderFilter();
    }

    private void RebuildFeeReminderMonths()
    {
        var previous = SelectedFeeReminderMonth;

        _rebuildingMonths = true;
        try
        {
            FeeReminderMonths.Clear();
            FeeReminderMonths.Add(AllMonthsLabel);
            foreach (var period in _allFeeRows
                         .OrderByDescending(r => r.FeeYear).ThenByDescending(r => r.FeeMonth)
                         .Select(r => r.Period)
                         .Distinct())
                FeeReminderMonths.Add(period);

            SelectedFeeReminderMonth = previous is not null && FeeReminderMonths.Contains(previous)
                ? previous
                : AllMonthsLabel;
        }
        finally
        {
            _rebuildingMonths = false;
        }
    }

    private void ApplyFeeReminderFilter()
    {
        var month = SelectedFeeReminderMonth;
        var all = string.IsNullOrWhiteSpace(month) || month == AllMonthsLabel;

        FeeReminders.Clear();
        foreach (var row in all ? _allFeeRows : _allFeeRows.Where(r => r.Period == month))
            FeeReminders.Add(row);
    }

    [RelayCommand]
    private Task SendBirthdayWishAsync(BirthdayRow? row) => SendBirthdayCoreAsync(row, false);

    [RelayCommand]
    private Task SendBirthdayWishWhatsAppAsync(BirthdayRow? row) => SendBirthdayCoreAsync(row, true);

    private async Task SendBirthdayCoreAsync(BirthdayRow? row, bool whatsApp)
    {
        if (row is null) return;
        var result = await SendViaAsync(whatsApp, row.MobileNumber, BirthdayMessage(row));
        await _notify.ShowToastAsync(result.Detail, !result.Success);
    }

    [RelayCommand]
    private Task SendAllBirthdayWishesAsync() => SendAllBirthdaysCoreAsync(false);

    [RelayCommand]
    private Task SendAllBirthdayWishesWhatsAppAsync() => SendAllBirthdaysCoreAsync(true);

    private async Task SendAllBirthdaysCoreAsync(bool whatsApp)
    {
        var todays = Birthdays.Where(b => b.IsToday).ToList();
        if (todays.Count == 0)
        {
            await _notify.ShowToastAsync("No birthdays today.");
            return;
        }

        var sent = 0;
        foreach (var b in todays)
            if ((await SendViaAsync(whatsApp, b.MobileNumber, BirthdayMessage(b))).Success) sent++;

        var channel = whatsApp ? "WhatsApp" : "SMS";
        await _notify.ShowToastAsync($"Birthday wishes sent via {channel} to {sent} of {todays.Count} student(s).");
    }

    [RelayCommand]
    private Task SendFeeReminderAsync(PendingFeeRow? row) => SendFeeCoreAsync(row, false);

    [RelayCommand]
    private Task SendFeeReminderWhatsAppAsync(PendingFeeRow? row) => SendFeeCoreAsync(row, true);

    private async Task SendFeeCoreAsync(PendingFeeRow? row, bool whatsApp)
    {
        if (row is null) return;
        var result = await _reminders.SendAsync(row, whatsApp ? SmsReminderChannel.WhatsApp : SmsReminderChannel.Sms);
        await _notify.ShowToastAsync(
            result.Success ? $"{result.Detail} ({result.Mobile})" : $"{result.Detail} ({row.StudentName})",
            !result.Success);
        await RefreshFeeRemindersAsync();
    }

    [RelayCommand]
    private Task SendAllFeeRemindersAsync() => SendAllFeesCoreAsync(false);

    [RelayCommand]
    private Task SendAllFeeRemindersWhatsAppAsync() => SendAllFeesCoreAsync(true);

    private async Task SendAllFeesCoreAsync(bool whatsApp)
    {
        if (FeeReminders.Count == 0)
        {
            await _notify.ShowToastAsync(SelectedFeeReminderMonth == AllMonthsLabel
                ? "No pending fees to remind."
                : $"No pending fees to remind for {SelectedFeeReminderMonth}.");
            return;
        }

        var channel = whatsApp ? SmsReminderChannel.WhatsApp : SmsReminderChannel.Sms;
        var targets = FeeReminders.ToList();
        var sent = 0;
        foreach (var p in targets)
        {
            var result = await _reminders.SendAsync(p, channel);
            if (result.Success) sent++;
        }

        await RefreshFeeRemindersAsync();
        var label = whatsApp ? "WhatsApp" : "SMS";
        var scope = SelectedFeeReminderMonth == AllMonthsLabel ? string.Empty : $" for {SelectedFeeReminderMonth}";
        await _notify.ShowToastAsync(
            $"Fee reminders via {label}{scope}: {sent} sent, {targets.Count - sent} not sent.",
            sent < targets.Count);
    }

    /// <summary>Returns days until the next birthday and the year it falls in (clamps Feb 29).</summary>
    public static (int Days, int Year) NextBirthday(DateTime dob, DateTime today)
    {
        var day = Math.Min(dob.Day, DateTime.DaysInMonth(today.Year, dob.Month));
        var next = new DateTime(today.Year, dob.Month, day);
        if (next.Date < today.Date) next = next.AddYears(1);
        return ((next.Date - today.Date).Days, next.Year);
    }
}
