/** Fetches a file through this application and hands it to the browser. Returns a message when it fails. */
export async function downloadFile(url: string, init: RequestInit, fileName: string): Promise<string | null> {
  let response: Response;
  try {
    response = await fetch(url, init);
  } catch {
    return "The document could not be opened. Check your connection and try again.";
  }
  if (!response.ok) {
    const failure = (await response.json().catch(() => null)) as { detail?: string } | null;
    return failure?.detail ?? "The document could not be opened.";
  }

  const objectUrl = URL.createObjectURL(await response.blob());
  const link = window.document.createElement("a");
  link.href = objectUrl;
  link.download = fileName;
  link.click();
  setTimeout(() => URL.revokeObjectURL(objectUrl), 60_000);
  return null;
}
