import { proxyFileWithReason } from "@/lib/file-proxy";

// Streams a KYC file from the API to the browser. It is a POST because opening a document
// needs a reason, which the API writes to the audit log before it sends the file.

type Context = { params: Promise<{ id: string; documentId: string }> };

export async function POST(request: Request, { params }: Context) {
  const { id, documentId } = await params;
  return proxyFileWithReason(request, `/companies/${encodeURIComponent(id)}/kyc/${encodeURIComponent(documentId)}/open`);
}
