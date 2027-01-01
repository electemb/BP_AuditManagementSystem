import { proxyFile } from "@/lib/file-proxy";

// The proof uploaded with an audit done before joining.

type Context = { params: Promise<{ id: string; pastAuditId: string }> };

export async function GET(request: Request, { params }: Context) {
  const { id, pastAuditId } = await params;
  return proxyFile(request, `/auditors/${encodeURIComponent(id)}/past-audits/${encodeURIComponent(pastAuditId)}/file`);
}
