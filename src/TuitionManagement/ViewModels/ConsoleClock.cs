namespace TuitionManagement.ViewModels;

/// <summary>Static helpers bindable via x:Static for the console chrome.</summary>
public static class ConsoleClock
{
    public static string Today => DateTime.Now.ToString("dddd, dd MMMM yyyy");
}
