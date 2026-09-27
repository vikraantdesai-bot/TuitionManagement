using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Models;
using TuitionManagement.Services;

namespace TuitionManagement.ViewModels;

public partial class SyllabusViewModel : ViewModelBase
{
    private readonly ISyllabusService _syllabus;
    private readonly ISubjectService _subjects;
    private readonly ISettingsService _settings;
    private readonly IDialogService _dialog;
    private readonly INotificationService _notify;

    public SyllabusViewModel(ISyllabusService syllabus, ISubjectService subjects, ISettingsService settings, IDialogService dialog, INotificationService notify)
    {
        _syllabus = syllabus;
        _subjects = subjects;
        _settings = settings;
        _dialog = dialog;
        _notify = notify;
        Title = "Syllabus Management";
    }

    public ObservableCollection<Syllabus> Syllabi { get; } = new();
    public ObservableCollection<Subject> SubjectOptions { get; } = new();
    public ObservableCollection<SyllabusChapter> Chapters { get; } = new();

    [ObservableProperty] private Syllabus? selectedSyllabus;
    [ObservableProperty] private string? classFilter;
    [ObservableProperty] private Subject? subjectFilter;

    // Create-syllabus form
    [ObservableProperty] private bool isCreating;
    [ObservableProperty] private string newClassName = "8";
    [ObservableProperty] private Subject? newSubject;
    [ObservableProperty] private string newAcademicYear;
    [ObservableProperty] private string? newDescription;
    [ObservableProperty] private string? validationMessage;

    // Inline add chapter/topic
    [ObservableProperty] private string? newChapterName;
    [ObservableProperty] private string? newTopicName;
    [ObservableProperty] private SyllabusChapter? selectedChapter;

    public ObservableCollection<string> ClassOptions { get; } = new() { "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "12" };

    public override async Task OnNavigatedToAsync(object? parameter)
    {
        NewAcademicYear = _settings.DefaultAcademicYear;
        await RunBusyAsync(async () =>
        {
            SubjectOptions.Clear();
            foreach (var s in await _subjects.GetActiveAsync()) SubjectOptions.Add(s);
        });
        await LoadAsync();
    }

    partial void OnSelectedSyllabusChanged(Syllabus? value) => _ = LoadTreeAsync();

    [RelayCommand]
    private async Task LoadAsync()
    {
        await RunBusyAsync(async () =>
        {
            var list = await _syllabus.GetSyllabiAsync(ClassFilter, SubjectFilter?.SubjectId, null);
            Syllabi.Clear();
            foreach (var s in list) Syllabi.Add(s);
        });
    }

    private async Task LoadTreeAsync()
    {
        Chapters.Clear();
        if (SelectedSyllabus is null) return;
        var tree = await _syllabus.GetSyllabusTreeAsync(SelectedSyllabus.SyllabusId);
        if (tree is null) return;
        foreach (var c in tree.Chapters) Chapters.Add(c);
    }

    [RelayCommand]
    private void StartCreate()
    {
        NewClassName = "8";
        NewSubject = null;
        NewAcademicYear = _settings.DefaultAcademicYear;
        NewDescription = null;
        ValidationMessage = null;
        IsCreating = true;
    }

    [RelayCommand]
    private void CancelCreate() => IsCreating = false;

    [RelayCommand]
    private async Task CreateAsync()
    {
        ValidationMessage = null;
        var model = new Syllabus
        {
            ClassName = NewClassName,
            SubjectId = NewSubject?.SubjectId ?? 0,
            AcademicYear = NewAcademicYear,
            Description = NewDescription
        };
        var validation = await _syllabus.ValidateSyllabusAsync(model, true);
        if (!validation.IsValid)
        {
            ValidationMessage = validation.FirstError;
            return;
        }
        await RunBusyAsync(async () =>
        {
            await _syllabus.CreateSyllabusAsync(model);
            IsCreating = false;
            await _notify.ShowToastAsync("Syllabus created.");
            await LoadAsync();
        });
    }

    [RelayCommand]
    private async Task AddChapterAsync()
    {
        if (SelectedSyllabus is null || string.IsNullOrWhiteSpace(NewChapterName)) return;
        await RunBusyAsync(async () =>
        {
            await _syllabus.AddChapterAsync(SelectedSyllabus.SyllabusId, NewChapterName!.Trim(), null);
            NewChapterName = null;
            await LoadTreeAsync();
            await _notify.ShowToastAsync("Chapter added.");
        });
    }

    [RelayCommand]
    private async Task AddTopicAsync()
    {
        if (SelectedChapter is null || string.IsNullOrWhiteSpace(NewTopicName)) return;
        await RunBusyAsync(async () =>
        {
            await _syllabus.AddTopicAsync(SelectedChapter.ChapterId, NewTopicName!.Trim(), null, null);
            NewTopicName = null;
            await LoadTreeAsync();
            await _notify.ShowToastAsync("Topic added.");
        });
    }

    [RelayCommand]
    private async Task DeleteChapterAsync(SyllabusChapter? chapter)
    {
        if (chapter is null) return;
        var ok = await _dialog.ConfirmAsync("Delete chapter", $"Delete '{chapter.ChapterName}' and all its topics?", "Delete", "Cancel");
        if (!ok) return;
        await _syllabus.DeleteChapterAsync(chapter.ChapterId);
        await LoadTreeAsync();
        await _notify.ShowToastAsync("Chapter deleted.");
    }

    [RelayCommand]
    private async Task DeleteTopicAsync(SyllabusTopic? topic)
    {
        if (topic is null) return;
        var ok = await _dialog.ConfirmAsync("Delete topic", $"Delete '{topic.TopicName}'?", "Delete", "Cancel");
        if (!ok) return;
        await _syllabus.DeleteTopicAsync(topic.TopicId);
        await LoadTreeAsync();
        await _notify.ShowToastAsync("Topic deleted.");
    }
}
