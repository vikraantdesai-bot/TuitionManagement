using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Models;
using TuitionManagement.Services;

namespace TuitionManagement.ViewModels;

public partial class SubjectOption : ObservableObject
{
    public Subject Subject { get; init; } = null!;
    public string Display => Subject.SubjectName;
    [ObservableProperty] private bool isSelected;
}

public partial class StudentEditorViewModel : ViewModelBase
{
    private readonly IStudentService _students;
    private readonly ISubjectService _subjects;
    private readonly ISettingsService _settings;
    private readonly IAppNavigation _nav;
    private readonly INotificationService _notify;
    private int _studentId;

    public StudentEditorViewModel(IStudentService students, ISubjectService subjects, ISettingsService settings, IAppNavigation nav, INotificationService notify)
    {
        _students = students;
        _subjects = subjects;
        _settings = settings;
        _nav = nav;
        _notify = notify;
    }

    [ObservableProperty] private Student student = new();
    [ObservableProperty] private bool isNew = true;
    [ObservableProperty] private string? validationMessage;

    public ObservableCollection<SubjectOption> SubjectOptions { get; } = new();
    public Array Genders { get; } = Enum.GetValues(typeof(Gender));
    public Array Statuses { get; } = Enum.GetValues(typeof(StudentStatus));
    public ObservableCollection<string> ClassOptions { get; } = new() { "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "12" };

    public override async Task OnNavigatedToAsync(object? parameter)
    {
        _studentId = parameter is int id ? id : 0;
        IsNew = _studentId == 0;
        Title = IsNew ? "Add Student" : "Edit Student";

        await RunBusyAsync(async () =>
        {
            var activeSubjects = await _subjects.GetActiveAsync();
            SubjectOptions.Clear();
            foreach (var s in activeSubjects) SubjectOptions.Add(new SubjectOption { Subject = s });

            if (IsNew)
            {
                Student = new Student
                {
                    AdmissionNumber = await _students.GetNextAdmissionNumberAsync(),
                    AdmissionDate = DateTime.UtcNow.Date,
                    AcademicYear = _settings.DefaultAcademicYear,
                    Status = StudentStatus.Active
                };
            }
            else
            {
                var existing = await _students.GetAsync(_studentId);
                if (existing is not null) Student = existing;

                var assigned = await _subjects.GetStudentSubjectsAsync(_studentId);
                var assignedIds = assigned.Select(a => a.SubjectId).ToHashSet();
                foreach (var opt in SubjectOptions) opt.IsSelected = assignedIds.Contains(opt.Subject.SubjectId);
            }
        });
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        ValidationMessage = null;
        await RunBusyAsync(async () =>
        {
            var validation = await _students.ValidateAsync(Student, IsNew);
            if (!validation.IsValid)
            {
                ValidationMessage = validation.FirstError;
                return;
            }

            if (IsNew)
                _studentId = await _students.CreateAsync(Student);
            else
                await _students.UpdateAsync(Student);

            await SyncSubjectsAsync();

            await _notify.ShowToastAsync(IsNew ? "Student added." : "Student updated.");
            _nav.ShowStudents();
        });
    }

    private async Task SyncSubjectsAsync()
    {
        var current = await _subjects.GetStudentSubjectsAsync(_studentId);
        var currentIds = current.Select(c => c.SubjectId).ToHashSet();
        var selectedIds = SubjectOptions.Where(o => o.IsSelected).Select(o => o.Subject.SubjectId).ToHashSet();

        foreach (var id in selectedIds.Except(currentIds))
            await _subjects.AssignAsync(_studentId, id, Student.AcademicYear);

        foreach (var mapping in current.Where(c => !selectedIds.Contains(c.SubjectId)))
            await _subjects.UnassignAsync(mapping.StudentSubjectId);
    }

    [RelayCommand]
    private void Cancel() => _nav.ShowStudents();
}
