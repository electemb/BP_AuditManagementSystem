import { proxyFile } from "@/lib/file-proxy";

// The supporting document of a research check.

type Context = { params: Promise<{ id: string; category: string }> };

export async function GET(request: Request, { params }: Context) {
  const { id, category } = await params;
  return proxyFile(request, `/research/${encodeURIComponent(id)}/checks/${encodeURIComponent(category)}/file`);
}
