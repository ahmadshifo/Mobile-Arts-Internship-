using MobiBoxLite.Application.Contracts;

namespace MobiBoxLite.Application.Interfaces;

public interface IStaffUserService
{
    Task<IReadOnlyList<StaffUser>> ListAsync(CancellationToken ct);
    Task<StaffUser> CreateAsync(CreateUserRequest request, CancellationToken ct);
    Task<StaffUser> UpdateRoleAsync(Guid id, Guid actorId, UpdateUserRoleRequest request, CancellationToken ct);
    Task<StaffUser> UpdateStatusAsync(Guid id, Guid actorId, UpdateUserStatusRequest request, CancellationToken ct);
}
