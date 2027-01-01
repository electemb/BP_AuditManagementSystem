import Image from "next/image";
import Link from "next/link";
import { Icon } from "@/components/ui";

const ROUTE: { label: string; by?: string; state: "done" | "sealed" | "pending" }[] = [
  { label: "Advance received", by: "Finance", state: "done" },
  { label: "Auditor accepted", by: "Operations", state: "done" },
  { label: "Audit date", state: "sealed" },
  { label: "Report released", state: "pending" },
];

export default function AuthLayout({ children }: { children: React.ReactNode }) {
  return (
    <div className="auth">
      <section>
        <Link href="/sign-in" style={{ alignSelf: "flex-start" }}>
          <Image
            src="/logo-full.png"
            alt="Blue Planet Assurance. Social, Technical, Environment"
            width={560}
            height={403}
            priority
            style={{ display: "block", flex: "none", height: "auto", width: 250, background: "#fff", borderRadius: 12, padding: "18px 20px", boxSizing: "border-box" }}
          />
        </Link>
        <h1>From first call to closed audit</h1>
        <p>Clients, auditors, dates and payments for every audit, in one place.</p>
        <ul className="route">
          {ROUTE.map((step) => (
            <li key={step.label} className={step.state === "done" ? "" : "p"}>
              <i>{step.state === "done" ? <Icon name="check" /> : null}</i>
              <b className="strong">{step.label}</b>
              {step.state === "sealed" ? (
                <div className="seal">
                  <Icon name="lock" />
                  <i>Sealed until check-in</i>
                </div>
              ) : (
                <span>{step.by}</span>
              )}
            </li>
          ))}
        </ul>
      </section>
      <main id="main">
        
        {children}
      </main>
    </div>
  );
}
