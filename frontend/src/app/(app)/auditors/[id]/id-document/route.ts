import { proxyFileWithReason } from "@/lib/file-proxy";

// An auditor's identity document. It is a POST because opening it needs a reason.

type Context = { params: Promise<{ id: string }> };

export async function POST(request: Request, { params }: Context) {
  const { id } = await params;
  return proxyFileWithReason(request, `/auditors/${encodeURIComponent(id)}/id-document/open`);
}
