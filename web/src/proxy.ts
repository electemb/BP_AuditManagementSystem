import { NextResponse, type NextRequest } from "next/server";
import {
  API_BASE_URL,
  API_PREFIX,
  HOME_PATH,
  SESSION_COOKIE,
  SIGN_IN_PATH,
  cookieOptions,
  type Session,
} from "@/lib/cookies";
import { seal, unseal } from "@/lib/seal";
import type { TokenPair } from "@/lib/types";

// Runs before every page and server action. It keeps signed-out visitors on the public
// pages and renews the access token shortly before it expires, so pages always render with
// a valid one. Authorization itself is enforced by the API on every call.

const PUBLIC_PATHS = ["/sign-in", "/two-factor", "/forgot-password", "/set-password", "/session-expired", "/client", "/branding"];
const SIGNED_OUT_ONLY = ["/sign-in", "/two-factor", "/forgot-password"];
const REFRESH_WHEN_LESS_THAN_MS = 60_000;

export async function proxy(request: NextRequest) {
  const { pathname } = request.nextUrl;
  const session = await unseal<Session>(request.cookies.get(SESSION_COOKIE)?.value);

  if (!session) {
    return matches(pathname, PUBLIC_PATHS) ? NextResponse.next() : redirectToSignIn(request);
  }

  if (pathname === "/" || matches(pathname, SIGNED_OUT_ONLY)) {
    return NextResponse.redirect(new URL(HOME_PATH, request.url));
  }

  if (Date.parse(session.accessTokenExpiresAt) - Date.now() > REFRESH_WHEN_LESS_THAN_MS) {
    return NextResponse.next();
  }

  const renewed = await refresh(session, request);
  if (!renewed) {
    const response = redirectToSignIn(request);
    response.cookies.delete(SESSION_COOKIE);
    return response;
  }

  // Put the new session on the request, so this render uses it, and on the response, so
  // the browser keeps it.
  const expires = new Date(renewed.refreshTokenExpiresAt);
  const sealed = await seal(renewed, expires);
  request.cookies.set(SESSION_COOKIE, sealed);
  const response = NextResponse.next({ request: { headers: request.headers } });
  response.cookies.set(SESSION_COOKIE, sealed, cookieOptions(expires));
  return response;
}

async function refresh(session: Session, request: NextRequest): Promise<TokenPair | null> {
  try {
    const response = await fetch(`${API_BASE_URL}${API_PREFIX}/auth/refresh`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        "X-Client-Type": "web",
        "User-Agent": request.headers.get("user-agent") ?? "",
        ...(request.headers.get("x-forwarded-for")
          ? { "X-Forwarded-For": request.headers.get("x-forwarded-for")! }
          : {}),
      },
      body: JSON.stringify({ refreshToken: session.refreshToken }),
      cache: "no-store",
    });
    return response.ok ? ((await response.json()) as TokenPair) : null;
  } catch {
    return null;
  }
}

function redirectToSignIn(request: NextRequest): NextResponse {
  const url = new URL(SIGN_IN_PATH, request.url);
  const { pathname, search } = request.nextUrl;
  if (request.method === "GET" && pathname !== "/") {
    url.searchParams.set("next", pathname + search);
  }
  return NextResponse.redirect(url);
}

function matches(pathname: string, prefixes: string[]): boolean {
  return prefixes.some((prefix) => pathname === prefix || pathname.startsWith(`${prefix}/`));
}

export const config = {
  // Everything except Next.js internals and files served from /public.
  matcher: ["/((?!_next/|.*\\.(?:png|jpg|jpeg|svg|ico|webp|woff2|txt|xml)$).*)"],
};
