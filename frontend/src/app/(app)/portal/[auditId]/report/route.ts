import { proxyFile } from "@/lib/file-proxy";

// The stored copy of the portal report. Each view is written to the audit log.

type Context = { params: Promise<{ auditId: string }> };

export async function GET(request: Request, { params }: Context) {
  const { auditId } = await params;
  return proxyFile(request, `/portal/${encodeURIComponent(auditId)}/report`);
}
