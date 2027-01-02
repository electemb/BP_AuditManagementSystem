import { Brand } from "@/components/brand";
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
        <Brand href="/sign-in" sub="by ElectEmb" />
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
