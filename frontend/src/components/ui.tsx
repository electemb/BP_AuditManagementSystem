import Link from "next/link";
import type { ComponentProps, ReactNode } from "react";

// Presentational building blocks shared by every screen. They produce the markup the design
// system in globals.css styles (.b, .pn, .pl and so on). No data access, no state.

export function Icon({ name, className = "" }: { name: string; className?: string }) {
  return (
    <svg className={`i ${className}`} aria-hidden="true">
      <use href={`/icons.svg#i-${name}`} />
    </svg>
  );
}

/** p: primary, n: navy, d: danger outline, dd: danger filled, g: ghost. */
export type ButtonKind = "" | "p" | "n" | "d" | "dd" | "g";

export function buttonClass(kind: ButtonKind = "", options: { small?: boolean; wide?: boolean } = {}): string {
  return ["b", kind, options.small ? "sm" : "", options.wide ? "w" : ""].filter(Boolean).join(" ");
}

type ButtonProps = { kind?: ButtonKind; small?: boolean; wide?: boolean; icon?: string };

export function Button({ kind, small, wide, icon, children, type = "button", ...props }: ComponentProps<"button"> & ButtonProps) {
  return (
    <button {...props} type={type} className={buttonClass(kind, { small, wide })}>
      {icon ? <Icon name={icon} /> : null}
      <span>{children}</span>
    </button>
  );
}

export function LinkButton({ kind, small, wide, icon, children, href }: ButtonProps & { href: string; children: ReactNode }) {
  return (
    <Link href={href} className={buttonClass(kind, { small, wide })}>
      {icon ? <Icon name={icon} /> : null}
      <span>{children}</span>
    </Link>
  );
}

export type Tone = "ok" | "warn" | "bad" | "info" | "teal" | "vio" | "";

const TONES: Record<string, Tone> = {};
function tone(value: Tone, statuses: string) {
  for (const status of statuses.split("|")) TONES[status] = value;
}
tone("ok", "Active|On|Verified|Granted|Completed|Confirmed|Valid|Live|Available|Approved|Go|Converted|Accepted|Signed|Paid|Settled|Registered|Scheduled|Report released|Closed");
tone("warn", "Onboarding|Pending|Off|Suspended|On hold|Expiring|Due soon|Open|Go with conditions|Medium|Awaiting approval|Negotiation|Awaiting client|Expired|Part paid|Unpaid|Unannounced|Returned|Findings open|Major|To approve|Waiting for approval");
tone("bad", "Business critical|Critical|Ended|Overdue|Rejected|Declined|Withdrawn|Cancelled|No-go|High|Lost");
tone("info", "Minor|Full time|Internal|Employee|Submitted|Sent|Under research|In progress|Contacted|Offered|Semi-announced|Under review|In review|Submitted on portal");
tone("vio", "Freelancer|External|Auditor|Customer");
tone("teal", "Announced|Contract|Ready to schedule|Fieldwork done|Ready to pay");

/** A status pill. The colour follows the status word unless a tone is given. */
export function Pill({ children, tone: given }: { children: string; tone?: Tone }) {
  return <span className={`pl ${given ?? TONES[children] ?? ""}`}>{children}</span>;
}

export function initials(name: string): string {
  return name
    .replace(/^(Dr|Mr|Ms)\.? /, "")
    .split(/\s+/)
    .slice(0, 2)
    .map((part) => part[0] ?? "")
    .join("")
    .toUpperCase();
}

export function Avatar({ name, size = "" }: { name: string; size?: "" | "sm" | "lg" }) {
  let hash = 0;
  for (let i = 0; i < name.length; i++) hash += name.charCodeAt(i);
  return (
    <span className={`av a${hash % 5} ${size}`} aria-hidden="true">
      {initials(name)}
    </span>
  );
}

/** A person: avatar, name and a second line. */
export function Who({ name, sub }: { name: string; sub?: string }) {
  return (
    <div className="row">
      <Avatar name={name} size="sm" />
      <div className="cell">
        <span>{name}</span>
        {sub ? <small>{sub}</small> : null}
      </div>
    </div>
  );
}

export function Panel({
  title,
  description,
  right,
  footer,
  raw,
  className = "",
  children,
}: {
  title?: string;
  description?: string;
  right?: ReactNode;
  footer?: ReactNode;
  /** Render the children edge to edge, without the padded body. */
  raw?: boolean;
  className?: string;
  children: ReactNode;
}) {
  return (
    <section className={`pn ${className}`}>
      {title ? (
        <header>
          <h2>
            {title}
            {description ? <p>{description}</p> : null}
          </h2>
          {right}
        </header>
      ) : null}
      {raw ? children : <div className="bd">{children}</div>}
      {footer ? <footer>{footer}</footer> : null}
    </section>
  );
}

export function PageHead({
  title,
  description,
  actions,
  crumbs,
}: {
  title: string;
  description?: ReactNode;
  actions?: ReactNode;
  crumbs?: [label: string, href: string][];
}) {
  return (
    <div className="phead">
      <div>
        {crumbs ? (
          <nav className="crumbs" aria-label="Breadcrumb">
            {crumbs.map(([label, href], index) => (
              <span key={href} className="row" style={{ gap: 6 }}>
                {index > 0 ? <Icon name="chevron-right" /> : null}
                <Link href={href}>{label}</Link>
              </span>
            ))}
          </nav>
        ) : null}
        <h1>{title}</h1>
        {description ? <p>{description}</p> : null}
      </div>
      {actions ? <div className="acts">{actions}</div> : null}
    </div>
  );
}

const NOTE_ICONS = { warn: "triangle-alert", bad: "circle-alert", ok: "circle-check", "": "info" } as const;

export function Note({ kind = "", icon, children }: { kind?: "" | "warn" | "bad" | "ok"; icon?: string; children: ReactNode }) {
  return (
    <div className={`note ${kind}`} role={kind === "bad" ? "alert" : "status"}>
      <Icon name={icon ?? NOTE_ICONS[kind]} />
      <div>{children}</div>
    </div>
  );
}

export function Empty({ icon, title, description, children }: { icon: string; title: string; description: string; children?: ReactNode }) {
  return (
    <div className="empty">
      <Icon name={icon} />
      <b>{title}</b>
      <span>{description}</span>
      {children ? <div>{children}</div> : null}
    </div>
  );
}

export function DescriptionList({ items, one }: { items: [label: string, value: ReactNode][]; one?: boolean }) {
  return (
    <dl className={`dl ${one ? "one" : ""}`}>
      {items.map(([label, value]) => (
        <div key={label}>
          <dt>{label}</dt>
          <dd>{value === undefined || value === null || value === "" ? <span className="muted">Not recorded</span> : value}</dd>
        </div>
      ))}
    </dl>
  );
}

export function Skeleton({ width = "100%", height = 16 }: { width?: number | string; height?: number }) {
  return <div aria-hidden className="sk" style={{ width, height }} />;
}

export function PageSkeleton() {
  return (
    <div className="stack" aria-busy="true" aria-label="Loading">
      <Skeleton width={260} height={30} />
      <Skeleton width="min(420px, 100%)" />
      <Skeleton height={220} />
    </div>
  );
}

/** Placeholder for a sign-in screen while it loads. */
export function AuthSkeleton() {
  return (
    <div className="box" aria-busy="true" aria-label="Loading">
      <Skeleton width={160} height={30} />
      <Skeleton height={40} />
      <Skeleton height={40} />
      <Skeleton height={40} />
    </div>
  );
}

export function NoAccess() {
  return (
    <div className="pn">
      <Empty icon="lock" title="Your role cannot open this page" description="Ask an Admin if you need it for your work.">
        <LinkButton kind="p" href="/dashboard">
          Go to the start page
        </LinkButton>
      </Empty>
    </div>
  );
}
