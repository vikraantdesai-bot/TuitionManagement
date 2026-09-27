using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Models;
using TuitionManagement.Services;

namespace TuitionManagement.ViewModels;

public partial class SubjectOption : ObservableObject
{
    public Subject Subject { get; init; } = null!;
    public string Display => Subject.IsActive ? Subject.SubjectName : Subject.SubjectName + " (inactive)";

    [ObservableProperty] private bool isSelected;
    [ObservableProperty] private string feeText = string.Empty;

    /// <summary>Parsed on save; null means the subject's standard fee applies.</summary>
    public decimal? FeeOverride { get; set; }

    public event Action? Changed;

    partial void OnIsSelectedChanged(bool value) => Changed?.Invoke();
    partial void OnFeeTextChanged(string value) => Changed?.Invoke();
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
    [ObservableProperty] private string subjectFeeSummary = string.Empty;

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
            var allSubjects = await _subjects.SearchAsync(null, null, null);
            SubjectOptions.Clear();
            foreach (var s in allSubjects)
            {
                var option = new SubjectOption { Subject = s };
                option.Changed += RecalculateSubjectFeeSummary;
                SubjectOptions.Add(option);
            }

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
                foreach (var opt in SubjectOptions)
                {
                    var mapping = assigned.FirstOrDefault(a => a.SubjectId == opt.Subject.SubjectId);
                    if (mapping is null) continue;
                    opt.FeeOverride = mapping.Fee;
                    opt.FeeText = mapping.Fee?.ToString("0.##", CultureInfo.CurrentCulture) ?? string.Empty;
                    opt.IsSelected = true;
                }
            }

            RecalculateSubjectFeeSummary();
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

            if (!TryReadSubjectFees(out var feeError))
            {
                ValidationMessage = feeError;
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

    private bool TryReadSubjectFees(out string? error)
    {
        error = null;
        foreach (var opt in SubjectOptions.Where(o => o.IsSelected))
        {
            if (!TryParseFee(opt.FeeText, out var fee))
            {
                error = $"Enter a valid non-negative monthly fee for {opt.Display}.";
                return false;
            }
            opt.FeeOverride = fee;
        }
        return true;
    }

    private async Task SyncSubjectsAsync()
    {
        var current = await _subjects.GetStudentSubjectsAsync(_studentId);

        foreach (var opt in SubjectOptions.Where(o => o.IsSelected))
        {
            var mapping = current.FirstOrDefault(c => c.SubjectId == opt.Subject.SubjectId);
            // A mapping from another academic year is re-assigned below, then retired by the loop underneath.
            if (mapping is not null && mapping.AcademicYear == Student.AcademicYear && mapping.Fee == opt.FeeOverride) continue;
            await _subjects.AssignAsync(_studentId, opt.Subject.SubjectId, Student.AcademicYear, opt.FeeOverride);
        }

        foreach (var mapping in current.Where(c =>
                     c.AcademicYear != Student.AcademicYear ||
                     SubjectOptions.All(o => !o.IsSelected || o.Subject.SubjectId != c.SubjectId)))
            await _subjects.UnassignAsync(mapping.StudentSubjectId);
    }

    private void RecalculateSubjectFeeSummary()
    {
        decimal total = 0;
        var count = 0;
        foreach (var opt in SubjectOptions.Where(o => o.IsSelected))
        {
            total += EffectiveFee(opt);
            count++;
        }

        if (count == 0)
            SubjectFeeSummary = "No subjects selected — the Monthly Fee below applies.";
        else if (total <= 0)
            SubjectFeeSummary = "Selected subjects have no fees configured — the Monthly Fee below applies.";
        else
            SubjectFeeSummary = $"Monthly total from subjects: {Money(total)}";
    }

    private static decimal EffectiveFee(SubjectOption option) =>
        TryParseFee(option.FeeText, out var fee) ? fee ?? option.Subject.Fee : option.Subject.Fee;

    private static bool TryParseFee(string? text, out decimal? fee)
    {
        fee = null;
        if (string.IsNullOrWhiteSpace(text)) return true;

        var raw = text.Trim();
        if (!decimal.TryParse(raw, NumberStyles.Number, CultureInfo.CurrentCulture, out var value) &&
            !decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out value))
            return false;
        if (value < 0) return false;

        fee = value;
        return true;
    }

    private static string Money(decimal value) => value.ToString("C2", CultureInfo.GetCultureInfo("en-IN"));

    [RelayCommand]
    private void Cancel() => _nav.ShowStudents();
}
