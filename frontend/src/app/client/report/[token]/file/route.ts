import { API_BASE_URL, API_PREFIX } from "@/lib/cookies";

// The report behind a client's link. There is no session: the secret in the address is what lets them in.

type Context = { params: Promise<{ token: string }> };

export async function GET(request: Request, { params }: Context) {
  const { token } = await params;
  const page = new URL(`/client/report/${encodeURIComponent(token)}`, request.url);
  const headers: Record<string, string> = { "X-Client-Type": "web" };
  const forwardedFor = request.headers.get("x-forwarded-for");
  const userAgent = request.headers.get("user-agent");
  if (forwardedFor) headers["X-Forwarded-For"] = forwardedFor;
  if (userAgent) headers["User-Agent"] = userAgent;

  let upstream: Response;
  try {
    upstream = await fetch(`${API_BASE_URL}${API_PREFIX}/public/report-links/${encodeURIComponent(token)}/file`, { headers, cache: "no-store" });
  } catch {
    return Response.json({ detail: "The service is not responding. Try again in a moment." }, { status: 503 });
  }

  // The page says what is wrong with the link.
  if (!upstream.ok) {
    return Response.redirect(page, 302);
  }

  return new Response(upstream.body, {
    headers: {
      "Content-Type": upstream.headers.get("content-type") ?? "application/octet-stream",
      "Content-Disposition": upstream.headers.get("content-disposition") ?? "attachment",
      "Cache-Control": "no-store",
      "X-Content-Type-Options": "nosniff",
      "Referrer-Policy": "no-referrer",
    },
  });
}
