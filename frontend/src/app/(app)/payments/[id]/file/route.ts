import { proxyFile } from "@/lib/file-proxy";

// The bank advice uploaded with a payment.

type Context = { params: Promise<{ id: string }> };

export async function GET(request: Request, { params }: Context) {
  const { id } = await params;
  return proxyFile(request, `/payments/${encodeURIComponent(id)}/file`);
}
