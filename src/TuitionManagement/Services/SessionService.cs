using TuitionManagement.Models;

namespace TuitionManagement.Services;

/// <summary>Holds the logged-in user for the lifetime of the app.</summary>
public class SessionService : ISessionService
{
    public User? CurrentUser { get; private set; }
    public bool IsAuthenticated => CurrentUser is not null;
    public string CurrentUsername => CurrentUser?.Username ?? string.Empty;

    public event Action? SessionChanged;

    public void SignIn(User user)
    {
        CurrentUser = user;
        SessionChanged?.Invoke();
    }

    public void SignOut()
    {
        CurrentUser = null;
        SessionChanged?.Invoke();
    }
}
