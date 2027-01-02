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

/**
 * Saves rows as a CSV file. Text a spreadsheet would run as a formula gets an apostrophe in front,
 * because some of it is typed by people outside the company. Numbers and phone numbers stay as they are.
 */
export function saveCsv(name: string, rows: (string | number)[][]) {
  const cell = (value: string | number) => {
    const text = String(value);
    const formula = typeof value === "string" && (/^[=@\t\r]/.test(text) || (/^[+-]/.test(text) && !/^[+-][\d\s().,-]*$/.test(text)));
    return `"${(formula ? `'${text}` : text).replace(/"/g, '""')}"`;
  };
  const url = URL.createObjectURL(new Blob([`\uFEFF${rows.map((row) => row.map(cell).join(",")).join("\r\n")}`], { type: "text/csv" }));
  const link = document.createElement("a");
  link.href = url;
  link.download = `${name.toLowerCase().replace(/[^a-z0-9]+/g, "-")}.csv`;
  link.click();
  URL.revokeObjectURL(url);
}
