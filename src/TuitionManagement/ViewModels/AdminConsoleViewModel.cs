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

    /// <summary>View model this item opens; keeps the highlight in sync however the page was reached.</summary>
    public Type? PageType { get; init; }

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
        CurrentUserRole = session.CurrentUser?.Role.ToString() ?? "Administrator";
        UserInitials = Converters.InitialsConverter.Of(CurrentUser);
    }

    public ObservableCollection<NavItem> Menu { get; } = new();

    [ObservableProperty] private object? currentViewModel;
    [ObservableProperty] private string currentPageTitle = "Dashboard";
    [ObservableProperty] private string currentUser = string.Empty;
    [ObservableProperty] private string currentUserRole = string.Empty;
    [ObservableProperty] private string userInitials = string.Empty;

    public string TodayText => DateTime.Today.ToString("dddd, d MMMM yyyy");

    private void BuildMenu()
    {
        Menu.Clear();
        Menu.Add(Item<DashboardViewModel>("Dashboard", Icons.Home, ShowDashboard));

        Menu.Add(Header("Students"));
        Menu.Add(Item<StudentsViewModel>("All Students", Icons.Person, ShowStudents));
        Menu.Add(Item<RegistrationViewModel>("New Admission", Icons.Add, ShowRegistration));
        Menu.Add(Item<AttendanceViewModel>("Attendance", Icons.Checkmark, ShowAttendance));

        Menu.Add(Header("Fees"));
        Menu.Add(Item<FeeCollectionViewModel>("Collect Fee", Icons.Money, ShowFeeCollection));
        Menu.Add(Item<PendingFeesViewModel>("Pending Fees", Icons.Hourglass, ShowPendingFees));
        Menu.Add(Item<FeeHistoryViewModel>("Fee History", Icons.History, () => ShowFeeHistory(null)));

        Menu.Add(Header("Academics"));
        Menu.Add(Item<SubjectsViewModel>("Subjects", Icons.Book, ShowSubjects));
        Menu.Add(Item<SyllabusViewModel>("Syllabus", Icons.BookOpen, ShowSyllabus));
        Menu.Add(Item<StudentSyllabusViewModel>("Syllabus Progress", Icons.ClipboardTask, () => ShowStudentSyllabus()));

        Menu.Add(Header("Reports & Tools"));
        Menu.Add(Item<ReportsViewModel>("Reports", Icons.DocumentTable, ShowReports));
        Menu.Add(Item<AttendanceReportViewModel>("Attendance Report", Icons.ClipboardTask, ShowAttendanceReport));
        Menu.Add(Item<SmsViewModel>("Messages", Icons.CalendarAdd, ShowSms));
        Menu.Add(Item<SettingsViewModel>("Settings", Icons.Settings, ShowSettings));
        Menu.Add(Item<LogsViewModel>("System Logs", Icons.Eye, ShowLogs));
    }

    private static NavItem Header(string label) => new() { Label = label, IsHeader = true };
    private static NavItem Item<TPage>(string label, string glyph, Action action) =>
        new() { Label = label, Glyph = glyph, Command = action, PageType = typeof(TPage) };

    // Pages without their own menu entry highlight their parent section.
    private static Type MenuTypeFor(Type page) =>
        page == typeof(StudentEditorViewModel) || page == typeof(StudentProfileViewModel)
            ? typeof(StudentsViewModel)
            : page;

    private void HighlightMenuFor(Type page)
    {
        var target = MenuTypeFor(page);
        foreach (var m in Menu) m.IsSelected = m.PageType == target;
    }

    // Top-bar shortcuts for the two most frequent tasks.
    [RelayCommand]
    private void QuickCollectFee() => ShowFeeCollection();

    [RelayCommand]
    private void QuickNewAdmission() => ShowRegistration();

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
            HighlightMenuFor(typeof(T));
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
