using System.Globalization;
using TuitionManagement.ViewModels;
using TuitionManagement.Views;

namespace TuitionManagement.Converters;

/// <summary>
/// Resolves a ViewModel instance to its corresponding View, wiring the BindingContext.
/// Used by the admin console's content host (content-swap navigation without Shell routing).
/// </summary>
public class ViewLocator : IValueConverter
{
    private static readonly Dictionary<Type, Func<ContentView>> Map = new()
    {
        [typeof(DashboardViewModel)] = () => new DashboardView(),
        [typeof(StudentsViewModel)] = () => new StudentsView(),
        [typeof(RegistrationViewModel)] = () => new RegistrationView(),
        [typeof(StudentEditorViewModel)] = () => new StudentEditorView(),
        [typeof(StudentProfileViewModel)] = () => new StudentProfileView(),
        [typeof(SubjectsViewModel)] = () => new SubjectsView(),
        [typeof(FeeCollectionViewModel)] = () => new FeeCollectionView(),
        [typeof(FeeHistoryViewModel)] = () => new FeeHistoryView(),
        [typeof(PendingFeesViewModel)] = () => new PendingFeesView(),
        [typeof(SyllabusViewModel)] = () => new SyllabusView(),
        [typeof(StudentSyllabusViewModel)] = () => new StudentSyllabusView(),
        [typeof(AttendanceViewModel)] = () => new AttendanceView(),
        [typeof(AttendanceReportViewModel)] = () => new AttendanceReportView(),
        [typeof(ReportsViewModel)] = () => new ReportsView(),
        [typeof(SettingsViewModel)] = () => new SettingsView(),
        [typeof(LogsViewModel)] = () => new LogsView(),
        [typeof(SmsViewModel)] = () => new SmsView(),
    };

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is null) return null;
        if (!Map.TryGetValue(value.GetType(), out var factory)) return null;

        var view = factory();
        view.BindingContext = value;
        return view;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
