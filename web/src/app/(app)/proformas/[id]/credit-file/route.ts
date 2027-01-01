import { proxyFile } from "@/lib/file-proxy";

// The purchase order or approval uploaded with a credit exception.

type Context = { params: Promise<{ id: string }> };

export async function GET(request: Request, { params }: Context) {
  const { id } = await params;
  return proxyFile(request, `/proformas/${encodeURIComponent(id)}/credit-exception/file`);
}
