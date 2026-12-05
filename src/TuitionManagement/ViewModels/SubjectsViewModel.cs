using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Models;
using TuitionManagement.Services;

namespace TuitionManagement.ViewModels;

public partial class SubjectsViewModel : ViewModelBase
{
    private readonly ISubjectService _subjects;
    private readonly IDialogService _dialog;
    private readonly INotificationService _notify;

    public SubjectsViewModel(ISubjectService subjects, IDialogService dialog, INotificationService notify)
    {
        _subjects = subjects;
        _dialog = dialog;
        _notify = notify;
        Title = "Subject Master";
    }

    public ObservableCollection<Subject> Subjects { get; } = new();

    [ObservableProperty] private string? searchTerm;
    [ObservableProperty] private string activeFilter = "All";

    /// <summary>Maps the Status picker label to the repository filter (null = all).</summary>
    private bool? ActiveFilterValue => ActiveFilter switch { "Active" => true, "Inactive" => false, _ => null };
    [ObservableProperty] private Subject? selectedSubject;

    // Inline editor state
    [ObservableProperty] private bool isEditing;
    [ObservableProperty] private bool isNew;
    [ObservableProperty] private Subject draft = new();
    [ObservableProperty] private string? validationMessage;

    public string[] ActiveFilters { get; } = { "All", "Active", "Inactive" };
    public Array Boards { get; } = Enum.GetValues(typeof(SubjectBoard));

    public override async Task OnNavigatedToAsync(object? parameter) => await LoadAsync();

    [RelayCommand]
    private async Task LoadAsync()
    {
        await RunBusyAsync(async () =>
        {
            var list = await _subjects.SearchAsync(SearchTerm, null, ActiveFilterValue);
            Subjects.Clear();
            foreach (var s in list) Subjects.Add(s);
        });
    }

    [RelayCommand]
    private void New()
    {
        IsNew = true;
        Draft = new Subject { IsActive = true, Board = SubjectBoard.CBSE };
        ValidationMessage = null;
        IsEditing = true;
    }

    [RelayCommand]
    private void Edit(Subject? subject)
    {
        if (subject is null) return;
        IsNew = false;
        Draft = new Subject
        {
            SubjectId = subject.SubjectId,
            SubjectCode = subject.SubjectCode,
            SubjectName = subject.SubjectName,
            ClassName = subject.ClassName,
            Board = subject.Board,
            Description = subject.Description,
            Fee = subject.Fee,
            IsActive = subject.IsActive
        };
        ValidationMessage = null;
        IsEditing = true;
    }

    [RelayCommand]
    private void CancelEdit()
    {
        IsEditing = false;
        ValidationMessage = null;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        ValidationMessage = null;
        await RunBusyAsync(async () =>
        {
            var validation = await _subjects.ValidateAsync(Draft, IsNew);
            if (!validation.IsValid)
            {
                ValidationMessage = validation.FirstError;
                return;
            }

            if (IsNew) await _subjects.CreateAsync(Draft);
            else await _subjects.UpdateAsync(Draft);

            IsEditing = false;
            await _notify.ShowToastAsync(IsNew ? "Subject added." : "Subject updated.");
            await LoadAsync();
        });
    }

    [RelayCommand]
    private async Task ToggleActiveAsync(Subject? subject)
    {
        if (subject is null) return;
        await RunBusyAsync(async () =>
        {
            await _subjects.SetActiveAsync(subject.SubjectId, !subject.IsActive);
            await _notify.ShowToastAsync(subject.IsActive ? "Subject deactivated." : "Subject activated.");
            await LoadAsync();
        });
    }

    [RelayCommand]
    private async Task DeleteAsync(Subject? subject)
    {
        if (subject is null) return;
        var ok = await _dialog.ConfirmAsync("Delete subject",
            $"Permanently delete {subject.SubjectName}? This cannot be undone.", "Delete", "Cancel");
        if (!ok) return;

        try
        {
            await _subjects.DeleteAsync(subject.SubjectId);
            await _notify.ShowToastAsync("Subject deleted.");
            await LoadAsync();
        }
        catch (Exception ex)
        {
            await _dialog.ShowAsync("Cannot delete",
                "This subject is referenced by students or syllabus. Deactivate it instead.\n\n" + ex.Message);
        }
    }
}
