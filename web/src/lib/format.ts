const dateTime = new Intl.DateTimeFormat("en-IN", {
  day: "2-digit",
  month: "short",
  year: "numeric",
  hour: "2-digit",
  minute: "2-digit",
  hour12: false,
  timeZone: "Asia/Kolkata",
});

const dateOnly = new Intl.DateTimeFormat("en-IN", {
  day: "2-digit",
  month: "short",
  year: "numeric",
  timeZone: "Asia/Kolkata",
});

export function formatDateTime(iso: string | null | undefined): string {
  return iso ? dateTime.format(new Date(iso)) : "Never";
}

export function formatDate(iso: string | null | undefined): string {
  return iso ? dateOnly.format(new Date(iso)) : "Never";
}

export function plural(count: number, singular: string, pluralForm = `${singular}s`): string {
  return `${count} ${count === 1 ? singular : pluralForm}`;
}

const INDIA_OFFSET_MS = 5.5 * 60 * 60 * 1000;
const DAY_MS = 24 * 60 * 60 * 1000;

/** Today in India, as the API writes dates: 2027-01-31. */
export function todayIso(): string {
  return new Date(Date.now() + INDIA_OFFSET_MS).toISOString().slice(0, 10);
}

export function addDays(iso: string, days: number): string {
  return new Date(Date.parse(iso) + days * DAY_MS).toISOString().slice(0, 10);
}

/** Days from today to the date: negative when it has passed. */
export function daysUntil(iso: string): number {
  return Math.round((Date.parse(iso) - Date.parse(todayIso())) / DAY_MS);
}

export function relativeDay(iso: string): string {
  const days = daysUntil(iso);
  if (days === 0) return "Today";
  if (days === 1) return "Tomorrow";
  if (days === -1) return "Yesterday";
  return days > 0 ? `In ${days} days` : `${-days} days ago`;
}

/** An amount in rupees, grouped the Indian way: ₹1,85,000. */
export function money(amount: number | null | undefined): string {
  const value = Math.round((amount ?? 0) * 100) / 100;
  const digits = value % 1 ? 2 : 0;
  return `\u20B9${value.toLocaleString("en-IN", { maximumFractionDigits: digits, minimumFractionDigits: digits })}`;
}

/** An amount in the currency of a quotation: rupees grouped the Indian way, or dollars. */
export function moneyIn(amount: number | null | undefined, currency: string): string {
  if (currency !== "USD") return money(amount);
  const value = Math.round((amount ?? 0) * 100) / 100;
  const digits = value % 1 ? 2 : 0;
  return `$${value.toLocaleString("en-US", { maximumFractionDigits: digits, minimumFractionDigits: digits })}`;
}

/** A total in lakh or crore, for headings where the exact figure is not needed. */
export function lakh(amount: number): string {
  if (amount >= 1e7) return `\u20B9${(amount / 1e7).toFixed(2)} Cr`;
  return amount >= 1e5 ? `\u20B9${(amount / 1e5).toFixed(2)} L` : money(amount);
}

const ONES = ["", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten", "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen", "Sixteen", "Seventeen", "Eighteen", "Nineteen"];
const TENS = ["", "", "Twenty", "Thirty", "Forty", "Fifty", "Sixty", "Seventy", "Eighty", "Ninety"];

function belowThousand(value: number): string {
  if (value < 20) return ONES[value];
  if (value < 100) return `${TENS[Math.floor(value / 10)]}${value % 10 ? ` ${ONES[value % 10]}` : ""}`;
  return `${ONES[Math.floor(value / 100)]} Hundred${value % 100 ? ` ${belowThousand(value % 100)}` : ""}`;
}

function inGroups(value: number, groups: [size: number, name: string][]): string {
  let rest = value;
  const parts: string[] = [];
  for (const [size, name] of groups) {
    const count = Math.floor(rest / size);
    if (count) {
      parts.push(`${count < 1000 ? belowThousand(count) : inGroups(count, groups)} ${name}`);
      rest %= size;
    }
  }
  if (rest) parts.push(belowThousand(rest));
  return parts.join(" ") || "Zero";
}

/** An amount as it is written on a receipt: rupees in lakh and crore, dollars in thousands and millions. */
export function amountInWords(amount: number, currency: string): string {
  const whole = Math.floor(amount);
  const fraction = Math.round((amount - whole) * 100);
  const dollars = currency === "USD";
  const words = dollars
    ? inGroups(whole, [[1e9, "Billion"], [1e6, "Million"], [1e3, "Thousand"]])
    : inGroups(whole, [[1e7, "Crore"], [1e5, "Lakh"], [1e3, "Thousand"]]);
  const small = fraction ? ` and ${belowThousand(fraction)} ${dollars ? "Cents" : "Paise"}` : "";
  return `${dollars ? "US Dollars" : "Rupees"} ${words}${small} only`;
}
