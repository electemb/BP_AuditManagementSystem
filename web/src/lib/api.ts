import "server-only";
import { headers } from "next/headers";
import { redirect } from "next/navigation";
import { API_BASE_URL, API_PREFIX } from "./cookies";
import { getSession } from "./session";
import type { FormState } from "./types";

export type Problem = {
  status: number;
  code: string;
  detail: string;
  errors?: Record<string, string[]>;
};

export type ApiResult<T> = { ok: true; data: T } | { ok: false; problem: Problem };

type Options = { method?: "GET" | "POST" | "PUT" | "DELETE"; body?: unknown; token?: string };

const UNREACHABLE: Problem = {
  status: 503,
  code: "api.unreachable",
  detail: "The service is not responding. Try again in a moment.",
};

/** Calls the CRM API from the server. The browser never talks to the API directly. */
export async function api<T>(path: string, { method = "GET", body, token }: Options = {}): Promise<ApiResult<T>> {
  const incoming = await headers();
  const outgoing: Record<string, string> = { Accept: "application/json", "X-Client-Type": "web" };

  // Pass on who is really calling, for the audit trail, rate limiting and device names.
  const forwardedFor = incoming.get("x-forwarded-for");
  const userAgent = incoming.get("user-agent");
  if (forwardedFor) outgoing["X-Forwarded-For"] = forwardedFor;
  if (userAgent) outgoing["User-Agent"] = userAgent;
  if (token) outgoing.Authorization = `Bearer ${token}`;
  // A form (a file upload) sets its own multipart content type.
  const isForm = body instanceof FormData;
  if (body !== undefined && !isForm) outgoing["Content-Type"] = "application/json";

  let response: Response;
  try {
    response = await fetch(`${API_BASE_URL}${API_PREFIX}${path}`, {
      method,
      headers: outgoing,
      body: body === undefined ? undefined : isForm ? body : JSON.stringify(body),
      cache: "no-store",
    });
  } catch {
    return { ok: false, problem: UNREACHABLE };
  }

  const text = await response.text();
  const json = text ? safeParse(text) : undefined;
  if (response.ok) {
    return { ok: true, data: json as T };
  }

  const problem = (json ?? {}) as Partial<Problem> & { title?: string };
  return {
    ok: false,
    problem: {
      status: response.status,
      code: problem.code ?? `http.${response.status}`,
      detail: problem.detail ?? problem.title ?? fallbackMessage(response.status),
      errors: problem.errors,
    },
  };
}

/** Calls the API as the signed-in user. Sends the browser to sign in when the session has ended. */
export async function authedApi<T>(path: string, options: Omit<Options, "token"> = {}): Promise<ApiResult<T>> {
  const session = await getSession();
  if (!session) {
    redirect("/session-expired");
  }

  const result = await api<T>(path, { ...options, token: session.accessToken });
  if (!result.ok && result.problem.status === 401) {
    redirect("/session-expired");
  }
  return result;
}

/** Turns an API failure into what a form shows: a message, and messages per field. */
export function toFormState(problem: Problem, values?: Record<string, string>): FormState {
  const fieldErrors = problem.errors
    ? Object.fromEntries(Object.entries(problem.errors).map(([field, messages]) => [camelCase(field), messages]))
    : undefined;
  return { error: fieldErrors ? undefined : problem.detail, fieldErrors, values };
}

/** What a save returns to a screen that keeps its own form state. */
export type SaveResult<T = undefined> =
  | { ok: true; message: string; data: T }
  | { ok: false; error: string; fieldErrors?: Record<string, string[]> };

export function toSaveFailure(problem: Problem): { ok: false; error: string; fieldErrors?: Record<string, string[]> } {
  return {
    ok: false,
    error: problem.detail,
    fieldErrors: problem.errors
      ? Object.fromEntries(Object.entries(problem.errors).map(([field, messages]) => [camelCase(field), messages]))
      : undefined,
  };
}

function camelCase(name: string): string {
  return name.charAt(0).toLowerCase() + name.slice(1);
}

function safeParse(text: string): unknown {
  try {
    return JSON.parse(text);
  } catch {
    return undefined;
  }
}

function fallbackMessage(status: number): string {
  if (status === 403) return "You do not have permission to do this.";
  if (status === 429) return "Too many attempts. Wait a minute, then try again.";
  return "Something went wrong. Try again.";
}
