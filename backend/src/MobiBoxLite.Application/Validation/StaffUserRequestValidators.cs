using FluentValidation;
using MobiBoxLite.Application.Contracts;

namespace MobiBoxLite.Application.Validation;

public sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(r => r.Email).NotEmpty().MaximumLength(256).EmailAddress().OverridePropertyName("email");
        RuleFor(r => r.FullName).NotEmpty().MaximumLength(160).OverridePropertyName("fullName");
        RuleFor(r => r.InitialPassword).NotEmpty().OverridePropertyName("initialPassword");
        RuleFor(r => r.Role).Must(StaffRoles.IsKnown).WithMessage("Choose Admin, Editor, or Viewer.").OverridePropertyName("role");
    }
}

public sealed class UpdateUserRoleRequestValidator : AbstractValidator<UpdateUserRoleRequest>
{
    public UpdateUserRoleRequestValidator() =>
        RuleFor(r => r.Role).Must(StaffRoles.IsKnown).WithMessage("Choose Admin, Editor, or Viewer.").OverridePropertyName("role");
}

public sealed class UpdateUserStatusRequestValidator : AbstractValidator<UpdateUserStatusRequest>
{
    public UpdateUserStatusRequestValidator() =>
        RuleFor(r => r.IsEnabled).NotNull().WithMessage("Specify whether the account is enabled.").OverridePropertyName("isEnabled");
}
