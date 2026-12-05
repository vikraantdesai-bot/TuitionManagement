using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Services;
using TuitionManagement.Services.Logging;
using TuitionManagement.Views;

namespace TuitionManagement.ViewModels;

public partial class NavItem : ObservableObject
{
    public string Label { get; init; } = string.Empty;
    public string Glyph { get; init; } = string.Empty;
    public bool IsHeader { get; init; }
    public Action? Command { get; init; }

    [ObservableProperty] private bool isSelected;
}

public partial class AdminConsoleViewModel : ViewModelBase, IAppNavigation
{
    private readonly IServiceProvider _services;
    private readonly ISessionService _session;
    private readonly IDialogService _dialog;

    public AdminConsoleViewModel(IServiceProvider services, ISessionService session, IDialogService dialog)
    {
        _services = services;
        _session = session;
        _dialog = dialog;
        Title = "Admin Console";
        BuildMenu();
        CurrentUser = session.CurrentUser?.FullName ?? "Administrator";
    }

    public ObservableCollection<NavItem> Menu { get; } = new();

    [ObservableProperty] private object? currentViewModel;
    [ObservableProperty] private string currentPageTitle = "Dashboard";
    [ObservableProperty] private string currentUser = string.Empty;

    private void BuildMenu()
    {
        Menu.Clear();
        Menu.Add(Item("Dashboard", Icons.Home, ShowDashboard));

        Menu.Add(Header("Student Management"));
        Menu.Add(Item("Student Details", Icons.Person, ShowStudents));
        Menu.Add(Item("New Registration", Icons.Add, ShowRegistration));

        Menu.Add(Header("Fee Management"));
        Menu.Add(Item("Fee Collection", Icons.Money, ShowFeeCollection));
        Menu.Add(Item("Fee History", Icons.History, () => ShowFeeHistory(null)));
        Menu.Add(Item("Pending Fees", Icons.Hourglass, ShowPendingFees));

        Menu.Add(Header("Academic"));
        Menu.Add(Item("Subject Master", Icons.Book, ShowSubjects));
        Menu.Add(Item("Syllabus Management", Icons.BookOpen, ShowSyllabus));
        Menu.Add(Item("Student Syllabus Status", Icons.ClipboardTask, () => ShowStudentSyllabus()));
        Menu.Add(Item("Attendance", Icons.Checkmark, ShowAttendance));
        Menu.Add(Item("Attendance Report", Icons.History, ShowAttendanceReport));

        Menu.Add(Header("Workspace"));
        Menu.Add(Item("Reports", Icons.DocumentTable, ShowReports));
        Menu.Add(Item("Message Center", Icons.CalendarAdd, ShowSms));
        Menu.Add(Item("System Logs", Icons.Eye, ShowLogs));
        Menu.Add(Item("Settings", Icons.Settings, ShowSettings));
        Menu.Add(Item("Logout", Icons.SignOut, async () => await LogoutAsync()));
    }

    private static NavItem Header(string label) => new() { Label = label, IsHeader = true };
    private static NavItem Item(string label, string glyph, Action action) => new() { Label = label, Glyph = glyph, Command = action };

    [RelayCommand]
    private void SelectMenu(NavItem? item)
    {
        if (item is null || item.IsHeader) return;
        foreach (var m in Menu) m.IsSelected = ReferenceEquals(m, item);
        item.Command?.Invoke();
    }

    public override async Task OnNavigatedToAsync(object? parameter)
    {
        if (CurrentViewModel is null) ShowDashboard();
        await Task.CompletedTask;
    }

    private async Task NavigateToAsync<T>(object? parameter) where T : class
    {
        try
        {
            var vm = _services.GetRequiredService<T>();
            CurrentViewModel = vm;
            CurrentPageTitle = vm is IAdminPage page ? page.Title : typeof(T).Name;
            if (vm is IAdminPage p) await p.OnNavigatedToAsync(parameter);
        }
        catch (Exception ex)
        {
            // These calls are fire-and-forget, so without this the page would silently stay put.
            AppLog.Error(nameof(AdminConsoleViewModel), $"Could not open {typeof(T).Name}: {ex.Message}", ex);
        }
    }

    // ---- IAppNavigation ----
    public void ShowDashboard() => _ = NavigateToAsync<DashboardViewModel>(null);
    public void ShowStudents() => _ = NavigateToAsync<StudentsViewModel>(null);
    public void ShowRegistration() => _ = NavigateToAsync<RegistrationViewModel>(null);
    public void ShowStudentEditor(int? studentId) => _ = NavigateToAsync<StudentEditorViewModel>(studentId ?? 0);
    public void ShowStudentProfile(int studentId) => _ = NavigateToAsync<StudentProfileViewModel>(studentId);
    public void ShowSubjects() => _ = NavigateToAsync<SubjectsViewModel>(null);
    public void ShowFeeCollection() => _ = NavigateToAsync<FeeCollectionViewModel>(null);
    public void ShowFeeHistory(int? studentId) => _ = NavigateToAsync<FeeHistoryViewModel>(studentId ?? 0);
    public void ShowPendingFees() => _ = NavigateToAsync<PendingFeesViewModel>(null);
    public void ShowSyllabus() => _ = NavigateToAsync<SyllabusViewModel>(null);
    public void ShowStudentSyllabus(int? studentId = null) => _ = NavigateToAsync<StudentSyllabusViewModel>(studentId ?? 0);
    public void ShowAttendance() => _ = NavigateToAsync<AttendanceViewModel>(null);
    public void ShowAttendanceReport() => _ = NavigateToAsync<AttendanceReportViewModel>(null);
    public void ShowReports() => _ = NavigateToAsync<ReportsViewModel>(null);
    public void ShowSettings() => _ = NavigateToAsync<SettingsViewModel>(null);
    public void ShowLogs() => _ = NavigateToAsync<LogsViewModel>(null);
    public void ShowSms() => _ = NavigateToAsync<SmsViewModel>(null);

    [RelayCommand]
    private async Task LogoutAsync()
    {
        var ok = await _dialog.ConfirmAsync("Logout", "Sign out of the admin console?", "Logout", "Cancel");
        if (!ok) return;
        _session.SignOut();
        RootNavigator.SetRoot(_services.GetRequiredService<LoginPage>());
    }
}
