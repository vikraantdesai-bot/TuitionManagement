using System.Security.Claims;
using TuitionManagement.Models;
using TuitionManagement.Services;

namespace TuitionManagement.Api.Security;

/// <summary>
/// <see cref="ISessionService"/> for a stateless request: the "signed in" user is the
/// one described by the bearer token, so the EF services can stamp CreatedBy/ModifiedBy.
/// </summary>
public sealed class ApiSessionService : ISessionService
{
    private readonly IHttpContextAccessor _accessor;
    private User? _user;

    public ApiSessionService(IHttpContextAccessor accessor) => _accessor = accessor;

    public User? CurrentUser => _user ??= BuildUser();

    public bool IsAuthenticated => _accessor.HttpContext?.User.Identity?.IsAuthenticated == true;

    public string CurrentUsername => CurrentUser?.Username ?? "system";

    public void SignIn(User user) => _user = user;

    public void SignOut() => _user = null;

    // Nothing on the server observes the session, so the event has no subscribers.
    public event Action? SessionChanged { add { } remove { } }

    private User? BuildUser()
    {
        var principal = _accessor.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true)
            return null;

        return new User
        {
            UserId = int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0,
            Username = principal.FindFirstValue(ClaimTypes.Name) ?? string.Empty,
            FullName = principal.FindFirstValue(JwtTokenFactory.FullNameClaim) ?? string.Empty,
            Role = Enum.TryParse<UserRole>(principal.FindFirstValue(ClaimTypes.Role), out var role)
                ? role
                : UserRole.Teacher,
            IsActive = true,
        };
    }
}
