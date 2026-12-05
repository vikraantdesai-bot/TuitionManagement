using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Models;
using TuitionManagement.Services;
using TuitionManagement.Services.Import;
using TuitionManagement.Services.Logging;

namespace TuitionManagement.ViewModels;

public partial class SyllabusViewModel : ViewModelBase
{
    private readonly ISyllabusService _syllabus;
    private readonly ISubjectService _subjects;
    private readonly ISettingsService _settings;
    private readonly IDialogService _dialog;
    private readonly INotificationService _notify;
    private readonly SyllabusFileImporter _importer;

    public SyllabusViewModel(ISyllabusService syllabus, ISubjectService subjects, ISettingsService settings,
        IDialogService dialog, INotificationService notify, SyllabusFileImporter importer)
    {
        _syllabus = syllabus;
        _subjects = subjects;
        _settings = settings;
        _dialog = dialog;
        _notify = notify;
        _importer = importer;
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
    [ObservableProperty] private SubjectBoard newBoard = SubjectBoard.CBSE;
    [ObservableProperty] private string newAcademicYear;
    [ObservableProperty] private string? newDescription;
    [ObservableProperty] private string? validationMessage;

    // Inline add chapter/topic
    [ObservableProperty] private string? newChapterName;
    [ObservableProperty] private string? newTopicName;
    [ObservableProperty] private SyllabusChapter? selectedChapter;

    // Edit row for the tapped chapter: both fields are saved together.
    [ObservableProperty] private string? editChapterName;
    [ObservableProperty] private string? editChapterNumber;

    // File import preview
    [ObservableProperty] private bool hasImportPreview;
    [ObservableProperty] private string importSummary = string.Empty;
    [ObservableProperty] private string? importWarnings;
    public ObservableCollection<SyllabusImportChapter> ImportPreview { get; } = new();

    public ObservableCollection<string> ClassOptions { get; } = new() { "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "12" };
    public Array Boards { get; } = Enum.GetValues(typeof(SubjectBoard));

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

    partial void OnSelectedSyllabusChanged(Syllabus? value)
    {
        // A pending preview belongs to the syllabus that was selected when the files were read.
        ClearImportPreview();
        _ = LoadTreeAsync();
    }

    partial void OnSelectedChapterChanged(SyllabusChapter? value)
    {
        EditChapterName = value?.ChapterName;
        EditChapterNumber = value?.ChapterNumber.ToString();
    }

    // Syllabus inherits its subject's board by default, but stays user-adjustable.
    partial void OnNewSubjectChanged(Subject? value)
    {
        if (value is not null) NewBoard = value.Board;
    }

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
        // The rows are rebuilt from the database, which drops the selection; the add-topic and
        // rename boxes both act on it, so it is restored to the same chapter afterwards.
        var selectedId = SelectedChapter?.ChapterId;

        Chapters.Clear();
        if (SelectedSyllabus is null) return;
        var tree = await _syllabus.GetSyllabusTreeAsync(SelectedSyllabus.SyllabusId);
        if (tree is null) return;
        foreach (var c in tree.Chapters) Chapters.Add(c);

        if (selectedId is int chapterId) SelectedChapter = Chapters.FirstOrDefault(c => c.ChapterId == chapterId);
    }

    [RelayCommand]
    private void StartCreate()
    {
        NewClassName = "8";
        NewSubject = null;
        NewBoard = SubjectBoard.CBSE;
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
            Board = NewBoard,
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
    private async Task UpdateChapterAsync()
    {
        var chapter = SelectedChapter;
        if (chapter is null) return;

        var name = (EditChapterName ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            await _notify.ShowToastAsync("Type the chapter name first.", true);
            return;
        }
        if (name.Length > 200)
        {
            await _notify.ShowToastAsync("Chapter names are limited to 200 characters.", true);
            return;
        }
        if (!int.TryParse((EditChapterNumber ?? string.Empty).Trim(), out var number) || number < 1 || number > 9999)
        {
            await _notify.ShowToastAsync("Chapter number must be a whole number from 1 to 9999.", true);
            return;
        }
        if (name == chapter.ChapterName && number == chapter.ChapterNumber) return;

        // Import matching keys chapters by their normalized name, so two chapters that
        // normalize alike would silently share imported topics.
        var key = SyllabusOutlineParser.NormalizeName(name);
        if (Chapters.Any(c => c.ChapterId != chapter.ChapterId &&
                              SyllabusOutlineParser.NormalizeName(c.ChapterName) == key))
        {
            await _notify.ShowToastAsync("Another chapter already has that name.", true);
            return;
        }

        // Chapter numbers are unique per syllabus in the database, so a clash would come back as
        // a failed request instead of a message saying which number is already used.
        if (Chapters.Any(c => c.ChapterId != chapter.ChapterId && c.ChapterNumber == number))
        {
            await _notify.ShowToastAsync($"Chapter {number} already exists in this syllabus.", true);
            return;
        }

        await RunBusyAsync(async () =>
        {
            await _syllabus.UpdateChapterAsync(chapter.ChapterId, name, number);
            await LoadTreeAsync();
            await _notify.ShowToastAsync("Chapter updated.");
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
    private async Task ImportFilesAsync()
    {
        if (SelectedSyllabus is null)
        {
            await _notify.ShowToastAsync("Select a syllabus first.", true);
            return;
        }

        IReadOnlyList<FileResult> files;
        try
        {
            var picked = await FilePicker.Default.PickMultipleAsync(new PickOptions
            {
                PickerTitle = "Select syllabus files (Excel, PDF, images)",
                FileTypes = SyllabusImportFileTypes.All,
            });
            files = picked?.ToList() ?? new List<FileResult>();
        }
        catch (Exception ex)
        {
            AppLog.Warn(nameof(SyllabusViewModel), "File picker failed: " + ex.Message);
            await _notify.ShowToastAsync("Could not open the file picker.", true);
            return;
        }

        if (files.Count == 0) return;

        await RunBusyAsync(async () =>
        {
            var result = await _importer.ExtractAsync(files);

            ImportPreview.Clear();
            foreach (var chapter in result.Chapters) ImportPreview.Add(chapter);

            var topicCount = result.Chapters.Sum(chapter => chapter.Topics.Count);
            var fileWord = result.Files.Count == 1 ? "file" : "files";
            ImportSummary = $"{result.Chapters.Count} chapter(s) and {topicCount} topic(s) found in {result.Files.Count} {fileWord}.";
            ImportWarnings = result.Warnings.Count == 0 ? null : string.Join("\n", result.Warnings);
            HasImportPreview = true;

            if (result.Chapters.Count == 0)
                await _notify.ShowToastAsync("No chapters or topics were recognized. See the details below.", true);
        });
    }

    [RelayCommand]
    private void CancelImport() => ClearImportPreview();

    [RelayCommand]
    private async Task ConfirmImportAsync()
    {
        if (SelectedSyllabus is null || ImportPreview.Count == 0) return;

        await RunBusyAsync(async () =>
        {
            // Existing chapters are matched by name (ignoring "Chapter N" prefixes); matching
            // chapters receive only the topics they do not already have.
            var existing = new Dictionary<string, SyllabusChapter>();
            foreach (var chapter in Chapters)
                existing[SyllabusOutlineParser.NormalizeName(chapter.ChapterName)] = chapter;

            var chaptersAdded = 0;
            var topicsAdded = 0;
            var skipped = 0;

            foreach (var chapter in ImportPreview)
            {
                var name = SyllabusOutlineParser.CleanName(chapter.Name);
                if (name.Length == 0) continue;
                var key = SyllabusOutlineParser.NormalizeName(name);

                if (!existing.TryGetValue(key, out var target))
                {
                    var chapterId = await _syllabus.AddChapterAsync(SelectedSyllabus.SyllabusId, name, null);
                    target = new SyllabusChapter
                    {
                        ChapterId = chapterId,
                        SyllabusId = SelectedSyllabus.SyllabusId,
                        ChapterName = name,
                    };
                    existing[key] = target;
                    chaptersAdded++;
                }

                var topicKeys = new HashSet<string>(target.Topics.Select(topic => SyllabusOutlineParser.NormalizeName(topic.TopicName)));
                foreach (var topic in chapter.Topics)
                {
                    var topicName = SyllabusOutlineParser.CleanName(topic);
                    if (topicName.Length == 0) continue;
                    if (!topicKeys.Add(SyllabusOutlineParser.NormalizeName(topicName)))
                    {
                        skipped++;
                        continue;
                    }

                    var topicId = await _syllabus.AddTopicAsync(target.ChapterId, topicName, null, null);
                    target.Topics.Add(new SyllabusTopic { TopicId = topicId, ChapterId = target.ChapterId, TopicName = topicName });
                    topicsAdded++;
                }
            }

            ClearImportPreview();
            await LoadTreeAsync();

            var duplicateNote = skipped > 0 ? $" {skipped} duplicate topic(s) skipped." : string.Empty;
            await _notify.ShowToastAsync($"Imported {chaptersAdded} chapter(s) and {topicsAdded} topic(s).{duplicateNote}");
        });
    }

    private void ClearImportPreview()
    {
        HasImportPreview = false;
        ImportSummary = string.Empty;
        ImportWarnings = null;
        ImportPreview.Clear();
    }

    [RelayCommand]
    private async Task DeleteChapterAsync(SyllabusChapter? chapter)
    {
        if (chapter is null) return;

        // Deleting closes the numbering up, overwriting any hand-set numbers, so it is warned
        // about rather than discovered afterwards.
        var renumberNote = Chapters.Count > 1
            ? $" The remaining chapters will be renumbered 1 to {Chapters.Count - 1}."
            : string.Empty;
        var ok = await _dialog.ConfirmAsync(
            "Delete chapter",
            $"Delete '{chapter.ChapterName}' and all its topics?{renumberNote}",
            "Delete",
            "Cancel");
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
