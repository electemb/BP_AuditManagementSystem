import { proxyFile } from "@/lib/file-proxy";

// The signed copy of an agreement.

type Context = { params: Promise<{ id: string }> };

export async function GET(request: Request, { params }: Context) {
  const { id } = await params;
  return proxyFile(request, `/agreements/${encodeURIComponent(id)}/file`);
}
