namespace TuitionManagement.Services;

/// <summary>
/// Replaces the root page of the current window (login &lt;-&gt; admin console).
/// Replaces the obsolete <c>Application.MainPage</c> pattern removed in MAUI 10.
/// </summary>
public static class RootNavigator
{
    public static Page? CurrentPage => Application.Current?.Windows.FirstOrDefault()?.Page;

    public static void SetRoot(Page page)
    {
        var window = Application.Current?.Windows.FirstOrDefault();
        if (window is not null)
            window.Page = page;
    }
}
