import { proxyFile } from "@/lib/file-proxy";

// The receipt or ticket attached to an expense claim.

type Context = { params: Promise<{ id: string }> };

export async function GET(request: Request, { params }: Context) {
  const { id } = await params;
  return proxyFile(request, `/expenses/${encodeURIComponent(id)}/receipt`);
}
