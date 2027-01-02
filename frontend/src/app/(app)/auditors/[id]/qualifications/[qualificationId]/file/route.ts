import { proxyFile } from "@/lib/file-proxy";

// The certificate uploaded as proof of a qualification.

type Context = { params: Promise<{ id: string; qualificationId: string }> };

export async function GET(request: Request, { params }: Context) {
  const { id, qualificationId } = await params;
  return proxyFile(request, `/auditors/${encodeURIComponent(id)}/qualifications/${encodeURIComponent(qualificationId)}/file`);
}
