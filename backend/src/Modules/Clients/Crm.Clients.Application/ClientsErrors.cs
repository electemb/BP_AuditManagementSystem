using Crm.SharedKernel.Results;

namespace Crm.Clients.Application;

internal static class ClientsErrors
{
    public static readonly Error LeadNotFound = Error.NotFound("leads.not_found", "This lead no longer exists.");

    public static readonly Error PrivacyNotAllowed = Error.Forbidden("privacy.not_allowed", "Only an Admin works with consents and data requests.");

    public static readonly Error ConsentNotFound = Error.NotFound("consents.not_found", "This consent no longer exists.");

    public static readonly Error ConsentWithdrawn = Error.Conflict("consents.withdrawn", "This consent is already withdrawn.");

    public static readonly Error ConsentLinkNotFound = Error.NotFound("consent_links.not_found", "This link is not valid.");

    public static readonly Error ConsentLinkExpired = Error.Conflict("consent_links.expired", "This link has expired.");

    public static readonly Error NoConsentForAudit = Error.Conflict(
        "quotations.consent_withdrawn", "The client withdrew consent for audit services, so no new quotation can be made for this enrollment.");

    public static readonly Error DataRequestNotFound = Error.NotFound("data_requests.not_found", "This request no longer exists.");

    public static readonly Error DataRequestCompleted = Error.Conflict("data_requests.completed", "This request is already completed.");

    public static readonly Error NotAnAccessRequest = Error.Conflict("data_requests.not_access", "Only a request for a copy of the data can be exported.");

    public static readonly Error IdentityNotChecked = Error.Conflict("data_requests.identity_unchecked", "Check who is asking before you export their data.");

    public static readonly Error CompanyNotFound = Error.NotFound("companies.not_found", "This company no longer exists.");

    public static readonly Error ContactNotFound = Error.NotFound("companies.contact_not_found", "This contact no longer exists.");

    public static readonly Error DocumentNotFound = Error.NotFound("companies.document_not_found", "This document no longer exists.");

    public static readonly Error FileMissing = Error.NotFound("companies.file_missing", "The file for this document could not be found.");

    public static readonly Error FacilityNotFound = Error.NotFound("facilities.not_found", "This facility no longer exists.");

    public static readonly Error UnmaskNotAllowed = Error.Forbidden(
        "clients.unmask_not_allowed", "Only the owner or an administrator can see this in full.");

    public static readonly Error ConvertNeedsEnrollment = Error.Conflict(
        "leads.convert_needs_enrollment", "A lead becomes converted when an enrollment is created from it.");

    public static readonly Error LeadClosed = Error.Conflict(
        "leads.closed", "This lead is closed. Edit the lead to reopen it first.");

    public static readonly Error EnrollmentNotFound = Error.NotFound("enrollments.not_found", "This enrollment no longer exists.");

    public static readonly Error EnrollmentLocked = Error.Conflict(
        "enrollments.locked", "Research has started, so the facility, scheme and paying party are fixed.");

    public static readonly Error EnrollmentNotDraft = Error.Conflict(
        "enrollments.not_draft", "Only a draft can be submitted.");

    public static readonly Error EnrollmentCannotHold = Error.Conflict(
        "enrollments.cannot_hold", "An enrollment that is decided or already on hold cannot be put on hold.");

    public static readonly Error EnrollmentNotOnHold = Error.Conflict(
        "enrollments.not_on_hold", "This enrollment is not on hold.");

    public static readonly Error EnrollmentInUse = Error.Conflict(
        "enrollments.in_use", "Research has started on this enrollment, so it cannot be deleted. Put it on hold instead.");

    public static readonly Error LeadAlreadyConverted = Error.Conflict(
        "leads.already_converted", "An enrollment has already been created from this lead.");

    public static readonly Error EuTransferNeeded = Error.Conflict(
        "enrollments.eu_transfer_needed",
        "EU clients can be enrolled only if their agreement allows data transfer, until the EU region is live. Record the permission on the company first.");

    public static readonly Error LinkNotFound = Error.NotFound(
        "enrollment_links.not_found", "This link is not valid. Ask us to send you a new one.");

    public static readonly Error LinkUsed = Error.Conflict(
        "enrollment_links.used", "This link has already been used. Your application is with us.");

    public static readonly Error LinkExpired = Error.Conflict(
        "enrollment_links.expired", "This link has expired. Ask us to send you a new one.");

    public static readonly Error ResearchNotFound = Error.NotFound("research.not_found", "This research file no longer exists.");

    public static readonly Error ResearchFindingsNotAllowed = Error.Forbidden(
        "research.findings_not_allowed", "You can see the result of the research, not its findings.");

    public static readonly Error ResearchCannotStart = Error.Conflict(
        "research.cannot_start", "Research starts on a submitted enrollment.");

    public static readonly Error ResearchOnHold = Error.Conflict(
        "research.on_hold", "This enrollment is on hold. Resume it to continue the research.");

    public static readonly Error ResearchNotOpen = Error.Conflict(
        "research.not_open", "The checks can no longer be changed, because a decision has been recorded.");

    public static readonly Error ResearchChecksIncomplete = Error.Conflict(
        "research.checks_incomplete", "Finish all six checks first.");

    public static readonly Error ResearchAlreadyDecided = Error.Conflict(
        "research.already_decided", "A decision has already been recorded on this research.");

    public static readonly Error ResearchNeedsReviewer = Error.Forbidden(
        "research.needs_reviewer", "A high finding was recorded, so a Reviewer must approve the decision.");

    public static readonly Error ResearchDecisionNotAllowed = Error.Forbidden(
        "research.decision_not_allowed", "Only Operations can record the decision on open research.");

    public static readonly Error ResearchNotAwaitingApproval = Error.Conflict(
        "research.not_awaiting_approval", "This research is not waiting for approval.");

    public static readonly Error RateCardNotFound = Error.NotFound("rate_cards.not_found", "This rate card no longer exists.");

    public static readonly Error QuotationNotFound = Error.NotFound("quotations.not_found", "This quotation no longer exists.");

    public static readonly Error QuotationNotYours = Error.Forbidden(
        "quotations.not_yours", "Only the owner of this quotation can change it.");

    public static readonly Error QuotationEnrollmentNotApproved = Error.Conflict(
        "quotations.enrollment_not_approved", "A quotation can be made only after the research decision is Go.");

    public static readonly Error QuotationNotDraft = Error.Conflict(
        "quotations.not_draft", "This quotation has been sent. Create a new revision to change it.");

    public static readonly Error QuotationDeleteNotDraft = Error.Conflict(
        "quotations.delete_not_draft", "Only a draft can be deleted. A quotation that was sent stays on record.");

    public static readonly Error QuotationNotOpen = Error.Conflict(
        "quotations.not_open", "This can be done only while the quotation is with the client.");

    public static readonly Error QuotationNeedsApproval = Error.Conflict(
        "quotations.needs_discount_approval", "An Admin must approve the discount first.");

    public static readonly Error QuotationNoApprovalNeeded = Error.Conflict(
        "quotations.no_approval_needed", "This quotation has no discount waiting for approval.");

    public static readonly Error QuotationExpired = Error.Conflict(
        "quotations.expired", "This quotation has expired. Create a new revision with a later date first.");

    public static readonly Error AgreementNotFound = Error.NotFound("agreements.not_found", "This agreement no longer exists.");

    public static readonly Error AgreementNotAwaiting = Error.Conflict(
        "agreements.not_awaiting", "This agreement is not waiting for a signature.");

    public static readonly Error AgreementLinkNotFound = Error.NotFound(
        "agreement_links.not_found", "This link is not valid. Ask us to send you a new one.");

    public static readonly Error AgreementLinkExpired = Error.Conflict(
        "agreement_links.expired", "This link has expired. Ask us to send you a new one.");

    public static readonly Error AgreementWithdrawn = Error.Conflict(
        "agreement_links.withdrawn", "This agreement was replaced. Ask us for the new one.");

    public static readonly Error ProformaNotFound = Error.NotFound("proformas.not_found", "This proforma does not exist.");

    public static readonly Error PaymentNotFound = Error.NotFound("payments.not_found", "This receipt does not exist.");

    public static readonly Error BankAccountNotFound = Error.NotFound("bank_accounts.not_found", "This bank account does not exist.");

    public static readonly Error AdvanceLocked = Error.Conflict(
        "proformas.advance_locked", "The advance cannot change after a payment has been received or a credit exception approved.");

    public static readonly Error CreditNotAllowed = Error.Conflict(
        "proformas.credit_not_allowed", "A credit exception is only for a proforma whose advance is still due, and only once.");

    public static readonly Error AgreementNotSigned = Error.Conflict(
        "proformas.agreement_not_signed", "A proforma is raised once the agreement is signed.");

    public static readonly Error InvoiceNotFound = Error.NotFound("invoices.not_found", "This tax invoice does not exist.");

    public static readonly Error InvoiceNotReady = Error.Conflict(
        "invoices.not_ready", "A tax invoice is raised once the advance is received or a credit exception is approved.");

    public static readonly Error IrnNotPending = Error.Conflict(
        "invoices.irn_not_pending", "This invoice is not waiting to be registered.");

    public static Error InvoiceExists(string number) => Error.Conflict(
        "invoices.already_exists", $"{number} is already raised for this proforma.");

    public static Error ProformaExists(string number) => Error.Conflict(
        "proformas.already_exists", $"{number} is already raised for this agreement.");

    public static Error QuotationExists(string number) => Error.Conflict(
        "quotations.already_exists", $"{number} is already made for this enrollment.");

    public static Error AgreementExists(string number) => Error.Conflict(
        "agreements.already_exists", $"{number} is already made for this quotation.");

    public static Error FacilityInUse(string name, int enrollments) => Error.Conflict(
        "facilities.in_use",
        $"{name} cannot be deleted. It is linked to {enrollments} {(enrollments == 1 ? "enrollment" : "enrollments")}. "
        + "Deleting it would break those records.");

    public static Error CompanyPaysFor(string name, int enrollments) => Error.Conflict(
        "companies.in_use",
        $"{name} cannot be deleted. It is linked to {enrollments} {(enrollments == 1 ? "enrollment" : "enrollments")}. "
        + "Deleting it would break those records. Mark it as inactive instead.");

    public static Error EnrollmentAlreadyOpen(string number) => Error.Conflict(
        "enrollments.already_open", $"{number} is already open for this facility and scheme.");

    public static Error Field(string code, string field, string message) =>
        Error.Validation(code, message, new Dictionary<string, string[]> { [field] = [message] });

    public static Error CompanyInUse(string name, int facilities) => Error.Conflict(
        "companies.in_use",
        $"{name} cannot be deleted. It is linked to {facilities} {(facilities == 1 ? "facility" : "facilities")}. "
        + "Deleting it would break those records. Mark it as inactive instead.");
}
