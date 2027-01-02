using Crm.SharedKernel.Results;

namespace Crm.Scheduling.Application;

internal static class SchedulingErrors
{
    public static readonly Error AuditNotFound = Error.NotFound("audits.not_found", "This audit no longer exists.");

    public static readonly Error OfferNotFound = Error.NotFound("offers.not_found", "This offer no longer exists.");

    public static readonly Error AuditorNotFound = Error.NotFound("offers.auditor_not_found", "This auditor no longer exists.");

    public static readonly Error NotAnAuditor = Error.Forbidden("my_work.not_an_auditor", "This page is for auditors.");

    public static readonly Error NotAllowed = Error.Forbidden("scheduling.not_allowed", "You do not have permission to do this.");

    public static readonly Error SecretDate = Error.Forbidden(
        "scheduling.secret_date", "Only Operations can set or change the date of a semi-announced or unannounced audit.");

    public static readonly Error NotWaiting = Error.Conflict("audits.not_waiting", "This audit already has an auditor, or is no longer open.");

    public static readonly Error OfferWaiting = Error.Conflict(
        "audits.offer_waiting", "An offer is waiting for a reply. Withdraw it before you change the dates or choose someone else.");

    public static readonly Error NoDates = Error.Conflict("audits.no_dates", "Set the audit dates first.");

    public static readonly Error NotEligible = Error.Conflict("offers.not_eligible", "This auditor is no longer eligible. Choose another.");

    public static readonly Error NoLongerPasses = Error.Conflict(
        "offers.no_longer_passes", "This auditor no longer passes the checks. Withdraw the offer and choose another.");

    public static readonly Error OfferClosed = Error.Conflict("offers.closed", "This offer has already been answered, withdrawn or has expired.");

    public static readonly Error NotAssigned = Error.Conflict("offers.not_assigned", "This auditor is no longer on the audit.");

    public static readonly Error NotBooked = Error.Conflict("audits.not_booked", "Only an audit that is scheduled and not yet started can be changed this way.");

    public static readonly Error CannotCancel = Error.Conflict("audits.cannot_cancel", "This audit has started, or is already cancelled.");

    public static readonly Error ExpenseNotFound = Error.NotFound("expenses.not_found", "This expense no longer exists.");

    public static readonly Error ReceiptNotFound = Error.NotFound("expenses.receipt_not_found", "The receipt is no longer on file.");

    public static readonly Error NotDue = Error.Conflict("visits.not_due", "This audit is not waiting for a check-in.");

    public static readonly Error TooEarly = Error.Conflict("visits.too_early", "Check-in opens on the day of the audit.");

    public static readonly Error NotOnSite = Error.Conflict("visits.not_on_site", "This audit has no visit in progress.");

    public static readonly Error ExpenseDecided = Error.Conflict("expenses.decided", "This expense has already been approved or rejected.");

    public static readonly Error NotAfterFieldwork = Error.Conflict(
        "reviews.not_after_fieldwork", "This is open after fieldwork, until the audit is sent for review.");

    public static readonly Error NotReleased = Error.Forbidden("portal.not_released", "The portal record is shown after the report is released.");

    public static readonly Error StageReached = Error.Conflict("portal.stage_reached", "This stage is already reached. Open the audit again.");

    public static readonly Error NotReadyToSubmit = Error.Conflict(
        "portal.not_ready", "An audit is submitted once, after fieldwork and after its internal review is approved.");

    public static readonly Error NotReadyToRelease = Error.Conflict("portal.not_submitted", "A report is released once, after the audit is submitted on the portal.");

    public static readonly Error NotLate = Error.Conflict("portal.not_late", "This audit is not late, so there is nothing to remind about.");

    public static readonly Error NoStoredReport = Error.NotFound("portal.no_report", "There is no stored report for this audit.");

    public static readonly Error ReportLinkNotFound = Error.NotFound("report_links.not_found", "This link is not valid.");

    public static readonly Error ReportLinkExpired = Error.Conflict("report_links.expired", "This link has expired.");

    public static readonly Error FindingNotFound = Error.NotFound("findings.not_found", "This finding no longer exists.");

    public static readonly Error NotForFindings = Error.Conflict(
        "findings.not_open", "Findings are kept from the release of the report until the audit is closed.");

    public static readonly Error FindingMoved = Error.Conflict("findings.moved", "The status of this finding has already changed. Open the audit again.");

    public static readonly Error FindingsStillOpen = Error.Conflict("findings.still_open", "Findings are still open, so the audit cannot be closed.");

    public static readonly Error NotReadyToClose = Error.Conflict("audits.not_released", "An audit is closed once, after its report is released.");

    public static readonly Error NotAnExternalAuditor = Error.Forbidden("payables.external_only", "This page is for auditors who are paid a fee.");

    public static readonly Error PayableNotFound = Error.NotFound("payables.not_found", "This payable no longer exists.");

    public static readonly Error ClaimsWaiting = Error.Conflict(
        "payables.claims_waiting", "An expense of this audit is waiting for a decision. Approve or reject it first.");

    public static readonly Error PayableDecided = Error.Conflict("payables.decided", "This payable is already approved.");

    public static readonly Error PayableNotApproved = Error.Conflict("payables.not_approved", "Only an approved payable that is not paid yet can be paid.");

    public static readonly Error PayableChanged = Error.Conflict("payables.changed", "Someone else changed this payable. Open it again.");

    public static readonly Error ReviewNotNeeded = Error.Conflict("reviews.not_needed", "This scheme does not need an internal review.");

    public static readonly Error NoPortalReference = Error.Conflict("reviews.no_reference", "Add the portal reference first.");

    public static readonly Error NotInReview = Error.Conflict("reviews.not_in_review", "This audit is not waiting for a review.");

    public static readonly Error OwnAudit = Error.Forbidden("reviews.own_audit", "You carried out this audit, so another Reviewer must decide.");

    public static readonly Error DraftNotFound = Error.NotFound("reviews.draft_not_found", "There is no draft report on file.");

    public static readonly Error ChangedMeanwhile = Error.Conflict("audits.changed", "Someone else changed this audit. Open it again.");

    public static Error Field(string code, string field, string message) =>
        Error.Validation(code, message, new Dictionary<string, string[]> { [field] = [message] });
}
