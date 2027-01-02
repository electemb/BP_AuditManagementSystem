import "server-only";
import { API_BASE_URL, API_PREFIX } from "@/lib/cookies";
import { getSession } from "@/lib/session";

const problem = (status: number, detail: string) => Response.json({ detail }, { status });

/**
 * Streams a stored file from the API to the browser for a signed-in user. The API decides
 * who may read it and records the view in the audit log.
 */
export async function proxyFile(request: Request, apiPath: string): Promise<Response> {
  // Only this application's own pages may ask, so another site cannot start the download.
  if (request.headers.get("sec-fetch-site") !== "same-origin") {
    return problem(403, "This request did not come from the application.");
  }

  const session = await getSession();
  if (!session) {
    return problem(401, "Your session has ended. Sign in again.");
  }

  const headers: Record<string, string> = { Authorization: `Bearer ${session.accessToken}`, "X-Client-Type": "web" };
  const forwardedFor = request.headers.get("x-forwarded-for");
  const userAgent = request.headers.get("user-agent");
  if (forwardedFor) headers["X-Forwarded-For"] = forwardedFor;
  if (userAgent) headers["User-Agent"] = userAgent;

  let upstream: Response;
  try {
    upstream = await fetch(`${API_BASE_URL}${API_PREFIX}${apiPath}`, { headers, cache: "no-store" });
  } catch {
    return problem(503, "The service is not responding. Try again in a moment.");
  }

  if (!upstream.ok) {
    const failure = (await upstream.json().catch(() => null)) as { detail?: string } | null;
    return problem(upstream.status, failure?.detail ?? "The document could not be opened.");
  }

  return new Response(upstream.body, {
    headers: {
      "Content-Type": upstream.headers.get("content-type") ?? "application/octet-stream",
      "Content-Disposition": upstream.headers.get("content-disposition") ?? "attachment",
      "Cache-Control": "no-store",
      "X-Content-Type-Options": "nosniff",
    },
  });
}

/**
 * Streams a file whose opening needs a reason. The browser posts the reason, and the API
 * writes it to the audit log before it sends the file.
 */
export async function proxyFileWithReason(request: Request, apiPath: string): Promise<Response> {
  // Only this application's own pages may ask: the cookie alone is not enough.
  const origin = request.headers.get("origin");
  const host = request.headers.get("x-forwarded-host") ?? request.headers.get("host");
  if (!origin || new URL(origin).host !== host) {
    return problem(403, "This request did not come from the application.");
  }

  const session = await getSession();
  if (!session) {
    return problem(401, "Your session has ended. Sign in again.");
  }

  const body = (await request.json().catch(() => null)) as { reason?: unknown } | null;
  const headers: Record<string, string> = {
    Authorization: `Bearer ${session.accessToken}`,
    "Content-Type": "application/json",
    "X-Client-Type": "web",
  };
  const forwardedFor = request.headers.get("x-forwarded-for");
  const userAgent = request.headers.get("user-agent");
  if (forwardedFor) headers["X-Forwarded-For"] = forwardedFor;
  if (userAgent) headers["User-Agent"] = userAgent;

  let upstream: Response;
  try {
    upstream = await fetch(`${API_BASE_URL}${API_PREFIX}${apiPath}`, {
      method: "POST",
      headers,
      body: JSON.stringify({ reason: typeof body?.reason === "string" ? body.reason : "" }),
      cache: "no-store",
    });
  } catch {
    return problem(503, "The service is not responding. Try again in a moment.");
  }

  if (!upstream.ok) {
    const failure = (await upstream.json().catch(() => null)) as { detail?: string } | null;
    return problem(upstream.status, failure?.detail ?? "The document could not be opened.");
  }

  return new Response(upstream.body, {
    headers: {
      "Content-Type": upstream.headers.get("content-type") ?? "application/octet-stream",
      "Content-Disposition": upstream.headers.get("content-disposition") ?? "attachment",
      "Cache-Control": "no-store",
      "X-Content-Type-Options": "nosniff",
    },
  });
}
