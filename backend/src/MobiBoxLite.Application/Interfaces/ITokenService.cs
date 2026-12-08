using MobiBoxLite.Application.Contracts;

namespace MobiBoxLite.Application.Interfaces;

public interface ITokenService
{
    AccessSession IssueAccessToken(StaffProfile user, Guid sessionId, DateTimeOffset issuedAt);
}
