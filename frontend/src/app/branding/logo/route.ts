import { API_BASE_URL, API_PREFIX } from "@/lib/cookies";

// The organisation's logo, or the built-in one while none has been uploaded. It is shown on
// the sign-in page and on documents a client opens, so no session is needed.

export async function GET(request: Request) {
  const url = new URL(request.url);
  let upstream: Response;
  try {
    upstream = await fetch(`${API_BASE_URL}${API_PREFIX}/public/branding/logo`, { cache: "no-store" });
  } catch {
    return new Response(null, { status: 503 });
  }

  if (upstream.status === 404) {
    return Response.redirect(new URL("/logo-full.png", url), 302);
  }

  if (!upstream.ok) {
    return new Response(null, { status: upstream.status });
  }

  return new Response(upstream.body, {
    headers: {
      "Content-Type": upstream.headers.get("content-type") ?? "image/png",
      // An address that carries the logo's id changes with the logo, so it can be kept for long.
      "Cache-Control": url.searchParams.has("v") ? "public, max-age=86400" : "no-cache",
      "X-Content-Type-Options": "nosniff",
    },
  });
}
