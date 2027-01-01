import { EncryptJWT, jwtDecrypt } from "jose";

// Encrypts cookie contents so that API tokens never reach the browser in a readable form.
// Imported by proxy.ts as well, so it must not depend on next/headers.

const DEV_SECRET = "development-only-session-secret-change-me";

let key: Promise<Uint8Array> | undefined;

function encryptionKey(): Promise<Uint8Array> {
  key ??= (async () => {
    const secret = process.env.SESSION_SECRET ?? (process.env.NODE_ENV === "production" ? "" : DEV_SECRET);
    if (secret.length < 32) {
      throw new Error("SESSION_SECRET must be set to at least 32 characters.");
    }
    const digest = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(secret));
    return new Uint8Array(digest);
  })();
  return key;
}

export async function seal(payload: Record<string, unknown>, expiresAt: Date): Promise<string> {
  return new EncryptJWT(payload)
    .setProtectedHeader({ alg: "dir", enc: "A256GCM" })
    .setIssuedAt()
    .setExpirationTime(expiresAt)
    .encrypt(await encryptionKey());
}

/** The payload, or null when the value is missing, tampered with or expired. */
export async function unseal<T>(value: string | undefined): Promise<T | null> {
  if (!value) {
    return null;
  }
  try {
    const { payload } = await jwtDecrypt(value, await encryptionKey());
    return payload as T;
  } catch {
    return null;
  }
}
