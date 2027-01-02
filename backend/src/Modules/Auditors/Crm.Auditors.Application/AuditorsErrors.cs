using Crm.SharedKernel.Results;

namespace Crm.Auditors.Application;

internal static class AuditorsErrors
{
    public static readonly Error AuditorNotFound = Error.NotFound("auditors.not_found", "This auditor no longer exists.");

    public static readonly Error FirmNotFound = Error.NotFound("audit_firms.not_found", "This audit firm no longer exists.");

    public static readonly Error QualificationNotFound = Error.NotFound("auditors.qualification_not_found", "This qualification no longer exists.");

    public static readonly Error PeriodNotFound = Error.NotFound("auditors.availability_not_found", "These dates no longer exist.");

    public static readonly Error CvEntryNotFound = Error.NotFound("auditors.cv_not_found", "This entry no longer exists.");

    public static readonly Error LastEducation = Error.Conflict(
        "auditors.last_education", "An auditor needs at least one education entry. Add another before removing this one.");

    public static readonly Error NotAnAuditor = Error.Forbidden("conduct.not_an_auditor", "Only an auditor can accept the code of conduct.");

    public static readonly Error FileMissing = Error.NotFound("auditors.file_missing", "No file is stored for this.");

    public static readonly Error NoAuditorRecord = Error.Forbidden("auditors.no_record", "This page is for auditors.");

    public static readonly Error NotAllowed = Error.Forbidden("auditors.not_allowed", "You do not have permission to do this.");

    public static readonly Error Ended = Error.Conflict("auditors.ended", "This engagement has ended, so the record cannot be changed.");

    public static readonly Error StepNotOpen = Error.Conflict("auditors.step_not_open", "This onboarding step is already done, or does not apply.");

    public static readonly Error LastQualification = Error.Conflict(
        "auditors.last_qualification", "An auditor needs at least one qualification. Add another before removing this one.");

    public static Error Field(string code, string field, string message) =>
        Error.Validation(code, message, new Dictionary<string, string[]> { [field] = [message] });

    public static Error Invalid(IReadOnlyDictionary<string, string[]> details) =>
        Error.Validation("request.invalid", "Some fields need your attention.", details);
}
