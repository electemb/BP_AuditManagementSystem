import { proxyFile } from "@/lib/file-proxy";

// The certificate uploaded with a CV entry.

type Context = { params: Promise<{ id: string; entryId: string }> };

export async function GET(request: Request, { params }: Context) {
  const { id, entryId } = await params;
  return proxyFile(request, `/auditors/${encodeURIComponent(id)}/cv/${encodeURIComponent(entryId)}/file`);
}
