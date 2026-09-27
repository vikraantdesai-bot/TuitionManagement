using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Models;
using TuitionManagement.Services;

namespace TuitionManagement.ViewModels;

public partial class StudentsViewModel : ViewModelBase
{
    private readonly IStudentService _students;
    private readonly IAppNavigation _nav;
    private readonly IDialogService _dialog;
    private readonly INotificationService _notify;

    public StudentsViewModel(IStudentService students, IAppNavigation nav, IDialogService dialog, INotificationService notify)
    {
        _students = students;
        _nav = nav;
        _dialog = dialog;
        _notify = notify;
        Title = "Student Details";
    }

    public ObservableCollection<Student> Students { get; } = new();
    public ObservableCollection<string> ClassNames { get; } = new();

    [ObservableProperty] private string? searchTerm;
    [ObservableProperty] private StudentStatus? statusFilter;
    [ObservableProperty] private string? classFilter;
    [ObservableProperty] private bool includeInactive;
    [ObservableProperty] private Student? selectedStudent;

    public Array StatusOptions { get; } = new StudentStatus?[] { null, StudentStatus.Active, StudentStatus.Inactive, StudentStatus.Completed, StudentStatus.Left };

    public override async Task OnNavigatedToAsync(object? parameter) => await LoadAsync();

    partial void OnSelectedStudentChanged(Student? value)
    {
        if (value is not null) _nav.ShowStudentProfile(value.StudentId);
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        await RunBusyAsync(async () =>
        {
            var list = await _students.SearchAsync(SearchTerm, StatusFilter, ClassFilter, IncludeInactive);
            Students.Clear();
            foreach (var s in list) Students.Add(s);

            var classes = await _students.GetClassNamesAsync();
            ClassNames.Clear();
            ClassNames.Add(string.Empty);
            foreach (var c in classes) ClassNames.Add(c);
        });
    }

    [RelayCommand]
    private void Add() => _nav.ShowStudentEditor(null);

    [RelayCommand]
    private void Edit(Student? student)
    {
        if (student is not null) _nav.ShowStudentEditor(student.StudentId);
    }

    [RelayCommand]
    private void View(Student? student)
    {
        if (student is not null) _nav.ShowStudentProfile(student.StudentId);
    }

    [RelayCommand]
    private async Task DeactivateAsync(Student? student)
    {
        if (student is null) return;
        var ok = await _dialog.ConfirmAsync("Deactivate student",
            $"Deactivate {student.FullName}? This is a soft delete; records are preserved.", "Deactivate", "Cancel");
        if (!ok) return;

        await RunBusyAsync(async () =>
        {
            await _students.DeactivateAsync(student.StudentId);
            await _notify.ShowToastAsync($"{student.FullName} deactivated.");
            await LoadAsync();
        });
    }
}
