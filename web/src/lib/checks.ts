// Shape checks the browser can make before asking the server. The API makes the same checks.

export const GSTIN = /^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$/;
export const PAN = /^[A-Z]{5}[0-9]{4}[A-Z]$/;
/** Accepts the masked form too, so an unchanged masked number can be sent back. */
export const PHONE = /^\+?[\dX][\dX\s-]{7,19}$/;
export const EMAIL = /^[^@\s]+@[^@\s]+\.[^@\s]+$/;

export const MESSAGES = {
  gstin: "A GSTIN has 15 characters, like 33AABCN4821K1Z6.",
  pan: "A PAN has 10 characters, like AABCN4821K.",
  phone: "Enter a mobile number like +91 98765 43210.",
  email: "Enter an email address like name@company.com.",
} as const;

export const KYC_MAX_BYTES = 10 * 1024 * 1024;
export const KYC_FILE_TYPES = [".pdf", ".jpg", ".jpeg", ".png"];
