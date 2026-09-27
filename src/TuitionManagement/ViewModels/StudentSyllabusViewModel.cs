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
    public Func<int, TopicStatus, Task>? OnStatusChangedCallback { get; init; }

    [ObservableProperty] private TopicStatus status;

    partial void OnStatusChanged(TopicStatus value)
    {
        if (OnStatusChangedCallback is not null) _ = OnStatusChangedCallback(TopicId, value);
    }
}

public class ChapterRow
{
    public int ChapterNumber { get; init; }
    public string ChapterName { get; init; } = string.Empty;
    public double ProgressPercent { get; init; }
    public ObservableCollection<TopicRow> Topics { get; init; } = new();
}

public partial class StudentSyllabusViewModel : ViewModelBase
{
    private readonly IProgressService _progress;
    private readonly IStudentService _students;
    private readonly ISyllabusService _syllabus;
    private readonly INotificationService _notify;
    private int _studentId;

    public StudentSyllabusViewModel(IProgressService progress, IStudentService students, ISyllabusService syllabus, INotificationService notify)
    {
        _progress = progress;
        _students = students;
        _syllabus = syllabus;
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
    [ObservableProperty] private int totalTopics;
    [ObservableProperty] private int completedTopics;
    [ObservableProperty] private int inProgressTopics;
    [ObservableProperty] private int pendingTopics;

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
        TotalTopics = list.Sum(s => s.TotalTopics);
        CompletedTopics = list.Sum(s => s.Completed);
        InProgressTopics = list.Sum(s => s.InProgress);
        PendingTopics = list.Sum(s => s.Pending);
        OverallProgress = TotalTopics == 0 ? 0 : Math.Round(CompletedTopics * 100.0 / TotalTopics, 1);
    }

    private async Task LoadTreeAsync()
    {
        Chapters.Clear();
        if (SelectedStudent is null || SelectedSubject is null) return;

        var syllabi = await _syllabus.GetSyllabiAsync(SelectedStudent.ClassName, SelectedSubject.SubjectId, SelectedStudent.AcademicYear);
        var syllabusId = syllabi.FirstOrDefault()?.SyllabusId;
        if (!syllabusId.HasValue) return;

        var tree = await _progress.GetTopicTreeAsync(_studentId, syllabusId.Value);
        foreach (var c in tree)
        {
            var row = new ChapterRow
            {
                ChapterNumber = c.ChapterNumber,
                ChapterName = c.ChapterName,
                ProgressPercent = c.ProgressPercent
            };
            foreach (var t in c.Topics)
            {
                row.Topics.Add(new TopicRow
                {
                    TopicId = t.TopicId,
                    TopicName = t.TopicName,
                    Status = t.Status,
                    OnStatusChangedCallback = SaveStatusAsync
                });
            }
            Chapters.Add(row);
        }
    }

    private async Task SaveStatusAsync(int topicId, TopicStatus status)
    {
        await _progress.SetTopicStatusAsync(_studentId, topicId, status);
        var summaries = await _progress.GetSubjectProgressAsync(_studentId);
        Subjects.Clear();
        foreach (var s in summaries) Subjects.Add(s);
        UpdateOverall(summaries);
        await _notify.ShowToastAsync("Progress updated.");
    }
}
