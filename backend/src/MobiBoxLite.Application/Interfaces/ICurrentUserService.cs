using MobiBoxLite.Application.Contracts;

namespace MobiBoxLite.Application.Interfaces;

public interface ICurrentUserService
{
    StaffProfile User { get; }
    Guid SessionId { get; }
}
