using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Models;
using TuitionManagement.Services;

namespace TuitionManagement.ViewModels;

public partial class TopicRow : ObservableObject
{
    public int TopicId { get; init; }
    public string TopicName { get; init; } = string.Empty;
    public Func<int, TopicStatus, string?, Task>? OnStatusChangedCallback { get; init; }

    [ObservableProperty] private TopicStatus status;
    [ObservableProperty] private string? remarks;

    partial void OnStatusChanged(TopicStatus value)
    {
        if (OnStatusChangedCallback is not null) _ = OnStatusChangedCallback(TopicId, value, Remarks);
    }
}

public partial class ChapterRow : ObservableObject
{
    public int ChapterId { get; init; }
    public int ChapterNumber { get; init; }
    public string ChapterName { get; init; } = string.Empty;
    public double ProgressPercent { get; init; }
    public ObservableCollection<TopicRow> Topics { get; init; } = new();

    /// <summary>Marks the chapter as a whole, so topics stay optional detail underneath it.</summary>
    public Func<int, TopicStatus, string?, Task>? OnStatusChangedCallback { get; init; }

    [ObservableProperty] private TopicStatus status;
    [ObservableProperty] private string? remarks;

    partial void OnStatusChanged(TopicStatus value)
    {
        if (OnStatusChangedCallback is not null) _ = OnStatusChangedCallback(ChapterId, value, Remarks);
    }
}

public partial class StudentSyllabusViewModel : ViewModelBase
{
    private readonly IProgressService _progress;
    private readonly IStudentService _students;
    private readonly INotificationService _notify;
    private int _studentId;

    public StudentSyllabusViewModel(IProgressService progress, IStudentService students, INotificationService notify)
    {
        _progress = progress;
        _students = students;
        _notify = notify;
        Title = "Student Syllabus Status";
    }

    public ObservableCollection<Student> StudentMatches { get; } = new();
    public ObservableCollection<SubjectProgressSummary> Subjects { get; } = new();
    public ObservableCollection<ChapterRow> Chapters { get; } = new();

    [ObservableProperty] private Student? selectedStudent;
    [ObservableProperty] private string? studentSearch;
    [ObservableProperty] private SubjectProgressSummary? selectedSubject;
    [ObservableProperty] private double overallProgress;
    [ObservableProperty] private int totalUnits;
    [ObservableProperty] private int completedUnits;

    public Array StatusOptions { get; } = Enum.GetValues(typeof(TopicStatus));

    public override async Task OnNavigatedToAsync(object? parameter)
    {
        if (parameter is int id && id > 0)
        {
            SelectedStudent = await _students.GetAsync(id);
            await LoadStudentAsync();
        }
    }

    [RelayCommand]
    private async Task SearchStudentAsync()
    {
        if (string.IsNullOrWhiteSpace(StudentSearch)) return;
        var list = await _students.SearchAsync(StudentSearch, null, null, false);
        StudentMatches.Clear();
        foreach (var s in list.Take(20)) StudentMatches.Add(s);
    }

    partial void OnSelectedStudentChanged(Student? value) => _ = LoadStudentAsync();
    partial void OnSelectedSubjectChanged(SubjectProgressSummary? value) => _ = LoadTreeAsync();

    private async Task LoadStudentAsync()
    {
        Chapters.Clear();
        Subjects.Clear();
        if (SelectedStudent is null) return;
        _studentId = SelectedStudent.StudentId;

        await RunBusyAsync(async () =>
        {
            var summaries = await _progress.GetSubjectProgressAsync(_studentId);
            foreach (var s in summaries) Subjects.Add(s);
            UpdateOverall(summaries);
        });
    }

    private void UpdateOverall(IEnumerable<SubjectProgressSummary> summaries)
    {
        var list = summaries.ToList();
        // A chapter mark covers its topics, so a subject with chapters counts chapters.
        TotalUnits = list.Sum(s => s.TotalChapters > 0 ? s.TotalChapters : s.TotalTopics);
        CompletedUnits = list.Sum(s => s.TotalChapters > 0 ? s.ChaptersCompleted : s.Completed);
        OverallProgress = TotalUnits == 0 ? 0 : Math.Round(CompletedUnits * 100.0 / TotalUnits, 1);
    }

    private async Task LoadTreeAsync()
    {
        Chapters.Clear();
        // The subject row already carries the syllabus its counters came from, so the tree here is
        // the same syllabus: marking a chapter moves the percentage shown beside it.
        if (SelectedStudent is null || SelectedSubject?.SyllabusId is not { } syllabusId) return;

        var tree = await _progress.GetTopicTreeAsync(_studentId, syllabusId);
        foreach (var c in tree)
        {
            // Status is assigned before the callback, so loading the tree does not save it back.
            var row = new ChapterRow
            {
                ChapterId = c.ChapterId,
                ChapterNumber = c.ChapterNumber,
                ChapterName = c.ChapterName,
                ProgressPercent = c.ProgressPercent,
                Status = c.Status,
                Remarks = c.Remarks,
                OnStatusChangedCallback = SaveChapterStatusAsync
            };
            foreach (var t in c.Topics)
            {
                row.Topics.Add(new TopicRow
                {
                    TopicId = t.TopicId,
                    TopicName = t.TopicName,
                    Status = t.Status,
                    Remarks = t.Remarks,
                    OnStatusChangedCallback = SaveStatusAsync
                });
            }
            Chapters.Add(row);
        }
    }

    private async Task SaveStatusAsync(int topicId, TopicStatus status, string? remarks)
    {
        await _progress.SetTopicStatusAsync(_studentId, topicId, status, remarks);
        await RefreshProgressAsync();
        await _notify.ShowToastAsync("Progress updated.");
    }

    private async Task SaveChapterStatusAsync(int chapterId, TopicStatus status, string? remarks)
    {
        await _progress.SetChapterStatusAsync(_studentId, chapterId, status, remarks);
        await RefreshProgressAsync();
        await _notify.ShowToastAsync("Chapter updated.");
    }

    /// <summary>Persists the remarks typed for a topic without reloading the tree (keeps focus).</summary>
    public async Task SaveRemarksAsync(TopicRow row)
    {
        if (_studentId <= 0) return;
        await _progress.SetTopicStatusAsync(_studentId, row.TopicId, row.Status, row.Remarks);
    }

    public async Task SaveChapterRemarksAsync(ChapterRow row)
    {
        if (_studentId <= 0) return;
        await _progress.SetChapterStatusAsync(_studentId, row.ChapterId, row.Status, row.Remarks);
    }

    /// <summary>
    /// Reloads the per-subject counters while keeping the open subject selected. Clearing the
    /// collection nulls the bound SelectedItem, which used to close the topic tree and force the
    /// user to re-pick the subject after every status change.
    /// </summary>
    private async Task RefreshProgressAsync()
    {
        var selectedSubjectId = SelectedSubject?.SubjectId;

        var summaries = await _progress.GetSubjectProgressAsync(_studentId);
        Subjects.Clear();
        foreach (var s in summaries) Subjects.Add(s);
        UpdateOverall(summaries);

        if (selectedSubjectId.HasValue)
        {
            var match = summaries.FirstOrDefault(s => s.SubjectId == selectedSubjectId.Value);
            if (match is not null) SelectedSubject = match; // re-selects -> reloads the tree in place
        }
    }
}
