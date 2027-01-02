namespace Crm.SharedKernel.Security;

/// <summary>The signed-in user behind the current request. Implemented by the host.</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    /// <summary>Null when the request is anonymous.</summary>
    Guid? UserId { get; }

    /// <summary>The sign-in session the access token belongs to.</summary>
    Guid? SessionId { get; }

    IReadOnlyCollection<string> Roles { get; }
}
