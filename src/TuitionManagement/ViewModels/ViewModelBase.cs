using CommunityToolkit.Mvvm.ComponentModel;
using TuitionManagement.Services.Logging;

namespace TuitionManagement.ViewModels;

/// <summary>Implemented by every page shown inside the admin console's content host.</summary>
public interface IAdminPage
{
    string Title { get; }
    Task OnNavigatedToAsync(object? parameter);
}

/// <summary>Central navigation for the admin console (content-swap, no Shell routing).</summary>
public interface IAppNavigation
{
    void ShowDashboard();
    void ShowStudents();
    void ShowRegistration();
    void ShowStudentEditor(int? studentId);
    void ShowStudentProfile(int studentId);
    void ShowSubjects();
    void ShowFeeCollection();
    void ShowFeeHistory(int? studentId);
    void ShowPendingFees();
    void ShowSyllabus();
    void ShowStudentSyllabus(int? studentId = null);
    void ShowAttendance();
    void ShowAttendanceReport();
    void ShowReports();
    void ShowSettings();
    void ShowLogs();
    void ShowSms();
}

public partial class ViewModelBase : ObservableObject, IAdminPage
{
    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string title = string.Empty;

    [ObservableProperty]
    private string? errorMessage;

    public virtual Task OnNavigatedToAsync(object? parameter) => Task.CompletedTask;

    protected async Task RunBusyAsync(Func<Task> action)
    {
        if (IsBusy) return;
        try
        {
            IsBusy = true;
            ErrorMessage = null;
            await action();
        }
        catch (Exception ex)
        {
            AppLog.Error(GetType().Name, "Operation failed: " + ex.Message, ex);
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
