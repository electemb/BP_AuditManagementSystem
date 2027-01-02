// Shapes of the CRM API's responses. They mirror Crm.Identity.Contracts; when the API's
// OpenAPI document is used to generate a client, this file is replaced by the generated one.

export type TokenPair = {
  accessToken: string;
  accessTokenExpiresAt: string;
  refreshToken: string;
  refreshTokenExpiresAt: string;
  sessionExpiresAt: string;
};

export type MfaChallenge = {
  challengeToken: string;
  expiresAt: string;
  rememberDeviceDays: number;
};

export type AuthResponse = {
  status: "authenticated" | "mfa_required" | "mfa_enrollment_required";
  tokens: TokenPair | null;
  mfa: MfaChallenge | null;
  trustedDevice: { token: string; expiresAt: string } | null;
  recoveryCodes: string[] | null;
};

export type MfaSetup = { sharedKey: string; authenticatorUri: string };

export type PermissionScope = "All" | "Own";

export type Profile = {
  id: string;
  email: string;
  fullName: string;
  userType: "Employee" | "Auditor" | "Customer";
  roles: string[];
  permissions: Record<string, PermissionScope>;
  mfaEnabled: boolean;
  mfaRequired: boolean;
  recoveryCodesLeft: number;
  passwordChangedAt: string | null;
};

export type TrustedDevice = {
  id: string;
  name: string;
  ipAddress: string | null;
  createdAt: string;
  lastUsedAt: string;
  expiresAt: string;
};

export type SessionInfo = {
  id: string;
  clientType: string;
  ipAddress: string | null;
  userAgent: string | null;
  createdAt: string;
  lastActivityAt: string;
  expiresAt: string;
  isCurrent: boolean;
};

export type UserSummary = {
  id: string;
  email: string;
  fullName: string;
  userType: string;
  status: "Invited" | "Active" | "Suspended" | "Deactivated";
  roles: string[];
  mfaEnabled: boolean;
  createdAt: string;
  lastSignInAt: string | null;
};

export type Paged<T> = { items: T[]; page: number; pageSize: number; total: number };

export type Role = {
  id: string;
  name: string;
  description: string;
  assignableTo: string;
  requiresMfa: boolean;
  isSystem: boolean;
  permissions: { permission: string; scope: PermissionScope }[];
};

export type SecurityPolicy = {
  mfaRememberDeviceDays: number;
  sessionIdleTimeoutMinutes: number;
  sessionLifetimeHours: number;
  maxRememberDeviceDays: number;
  updatedAt: string;
};

/** What a form action returns to the form that called it. */
export type FormState =
  | {
      error?: string;
      success?: string;
      fieldErrors?: Record<string, string[]>;
      /** Echoed back so the form keeps what was typed. Never contains passwords or codes. */
      values?: Record<string, string>;
    }
  | undefined;
