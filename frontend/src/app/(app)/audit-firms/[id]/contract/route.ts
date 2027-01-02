import { proxyFile } from "@/lib/file-proxy";

// The signed contract with an audit firm.

type Context = { params: Promise<{ id: string }> };

export async function GET(request: Request, { params }: Context) {
  const { id } = await params;
  return proxyFile(request, `/audit-firms/${encodeURIComponent(id)}/contract`);
}
