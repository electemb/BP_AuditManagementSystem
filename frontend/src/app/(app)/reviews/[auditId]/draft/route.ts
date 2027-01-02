import { proxyFile } from "@/lib/file-proxy";

// The draft report sent along with an audit for internal review.

type Context = { params: Promise<{ auditId: string }> };

export async function GET(request: Request, { params }: Context) {
  const { auditId } = await params;
  return proxyFile(request, `/reviews/${encodeURIComponent(auditId)}/draft`);
}
