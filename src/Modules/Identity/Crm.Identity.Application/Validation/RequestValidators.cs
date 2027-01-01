using Crm.Identity.Contracts.Account;
using Crm.Identity.Contracts.Admin;
using Crm.Identity.Contracts.Auth;
using Crm.Identity.Domain.Users;
using FluentValidation;

namespace Crm.Identity.Application.Validation;

// Shape checks only. Rules that need the database or the password policy live in the services.

internal static class Rules
{
    public const int EmailMaxLength = 256;
    public const int PasswordMaxLength = 128;
    public const int TokenMaxLength = 4096;

    public static IRuleBuilderOptions<T, string> Email<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("Enter an email address.")
            .MaximumLength(EmailMaxLength)
            .EmailAddress().WithMessage("Enter an email address like name@company.com.");

    public static IRuleBuilderOptions<T, string> Password<T>(this IRuleBuilder<T, string> rule, string label) =>
        rule.NotEmpty().WithMessage($"Enter {label}.").MaximumLength(PasswordMaxLength);

    public static IRuleBuilderOptions<T, string> Token<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(TokenMaxLength);

    public static IRuleBuilderOptions<T, string> AuthenticatorCode<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("Enter the 6-digit code from your authenticator app.")
            .Matches(@"^[\d\s-]{6,9}$").WithMessage("The code has 6 digits.");
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).Email();
        RuleFor(x => x.Password).Password("your password");
        RuleFor(x => x.TrustedDeviceToken).MaximumLength(Rules.TokenMaxLength);
    }
}

public sealed class VerifyMfaRequestValidator : AbstractValidator<VerifyMfaRequest>
{
    public VerifyMfaRequestValidator()
    {
        RuleFor(x => x.ChallengeToken).Token();
        RuleFor(x => x.Code).AuthenticatorCode();
        RuleFor(x => x.DeviceName).MaximumLength(120);
    }
}

public sealed class RecoveryCodeRequestValidator : AbstractValidator<RecoveryCodeRequest>
{
    public RecoveryCodeRequestValidator()
    {
        RuleFor(x => x.ChallengeToken).Token();
        RuleFor(x => x.RecoveryCode).NotEmpty().WithMessage("Enter a recovery code.").MaximumLength(64);
    }
}

public sealed class StartMfaEnrollmentRequestValidator : AbstractValidator<StartMfaEnrollmentRequest>
{
    public StartMfaEnrollmentRequestValidator() => RuleFor(x => x.ChallengeToken).Token();
}

public sealed class ConfirmMfaEnrollmentRequestValidator : AbstractValidator<ConfirmMfaEnrollmentRequest>
{
    public ConfirmMfaEnrollmentRequestValidator()
    {
        RuleFor(x => x.ChallengeToken).Token();
        RuleFor(x => x.Code).AuthenticatorCode();
        RuleFor(x => x.DeviceName).MaximumLength(120);
    }
}

public sealed class RefreshRequestValidator : AbstractValidator<RefreshRequest>
{
    public RefreshRequestValidator() => RuleFor(x => x.RefreshToken).Token();
}

public sealed class LogoutRequestValidator : AbstractValidator<LogoutRequest>
{
    public LogoutRequestValidator() => RuleFor(x => x.RefreshToken).Token();
}

public sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator() => RuleFor(x => x.Email).Email();
}

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Token).Token();
        RuleFor(x => x.NewPassword).Password("a new password");
    }
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).Password("your current password");
        RuleFor(x => x.NewPassword).Password("a new password")
            .NotEqual(x => x.CurrentPassword).WithMessage("Choose a password different from your current one.");
    }
}

public sealed class EnableMfaRequestValidator : AbstractValidator<EnableMfaRequest>
{
    public EnableMfaRequestValidator() => RuleFor(x => x.Code).AuthenticatorCode();
}

public sealed class ConfirmPasswordRequestValidator : AbstractValidator<ConfirmPasswordRequest>
{
    public ConfirmPasswordRequestValidator() => RuleFor(x => x.Password).Password("your password");
}

public sealed class InviteUserRequestValidator : AbstractValidator<InviteUserRequest>
{
    public InviteUserRequestValidator()
    {
        RuleFor(x => x.Email).Email();
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Enter the person's full name.")
            .MaximumLength(User.FullNameMaxLength);
        RuleFor(x => x.UserType).NotEmpty().WithMessage("Choose a user type.");
        RuleFor(x => x.Roles).NotEmpty().WithMessage("Choose at least one role.");
    }
}

public sealed class SetUserRolesRequestValidator : AbstractValidator<SetUserRolesRequest>
{
    public SetUserRolesRequestValidator() =>
        RuleFor(x => x.Roles).NotEmpty().WithMessage("Choose at least one role.");
}
