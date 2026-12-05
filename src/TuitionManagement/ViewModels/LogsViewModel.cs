using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using TuitionManagement.Services.Logging;

namespace TuitionManagement.ViewModels;

public partial class LogsViewModel : ViewModelBase
{
    public LogsViewModel()
    {
        Title = "System Logs";
        LogFolder = AppLog.Directory;
    }

    public ObservableCollection<LogEntry> Entries { get; } = new();

    public string[] LevelOptions { get; } = { "All", "Info", "Warning", "Error" };

    [ObservableProperty] private string selectedLevel = "All";
    [ObservableProperty] private int count;
    [ObservableProperty] private string logFolder = string.Empty;

    public override Task OnNavigatedToAsync(object? parameter) => LoadAsync();

    partial void OnSelectedLevelChanged(string value) => _ = LoadAsync();

    [RelayCommand]
    private Task LoadAsync() => RunBusyAsync(() =>
    {
        LogLevel? min = SelectedLevel switch
        {
            "Info" => LogLevel.Information,
            "Warning" => LogLevel.Warning,
            "Error" => LogLevel.Error,
            _ => null
        };

        var list = AppLog.Read(min);
        Entries.Clear();
        foreach (var e in list) Entries.Add(e);
        Count = Entries.Count;
        LogFolder = AppLog.Directory;
        return Task.CompletedTask;
    });

    [RelayCommand]
    private void Clear()
    {
        AppLog.ClearToday();
        Entries.Clear();
        Count = 0;
    }
}
