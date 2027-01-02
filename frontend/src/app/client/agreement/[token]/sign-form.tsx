"use client";

import { useId, useState } from "react";
import { Button, Icon, Note, Panel } from "@/components/ui";
import { signAgreement } from "./actions";

export function PrintButton() {
  return (
    <Button icon="printer" onClick={() => window.print()}>
      Print or save as PDF
    </Button>
  );
}

/** The client types their name and confirms their authority. That is the signature (SRS FR-QT-05). */
export function SignPanel({ token, company }: { token: string; company: string }) {
  const [name, setName] = useState("");
  const [authority, setAuthority] = useState(false);
  const [errors, setErrors] = useState<{ name?: string; authority?: string; form?: string }>({});
  const [busy, setBusy] = useState(false);
  const id = useId();

  async function sign() {
    const found = {
      name: name.trim().length < 3 ? "Type your full name to sign." : undefined,
      authority: authority ? undefined : "Confirm that you have authority to sign.",
    };
    setErrors(found);
    if (found.name || found.authority) return;
    setBusy(true);
    const result = await signAgreement(token, name.trim(), authority);
    setBusy(false);
    if (result.ok) window.scrollTo(0, 0);
    else setErrors({ name: result.fieldErrors?.fullName?.join(" "), authority: result.fieldErrors?.hasAuthority?.join(" "), form: result.fieldErrors ? undefined : result.error });
  }

  return (
    <Panel
      title="Sign the agreement"
      className="noprint"
      footer={
        <>
          <span className="sp" />
          <Button kind="p" disabled={busy} aria-busy={busy} onClick={() => void sign()}>
            Sign agreement
          </Button>
        </>
      }
    >
      <div className="stack">
          {errors.form ? <Note kind="bad">{errors.form}</Note> : null}
          <div className="fs">
            <div className={`f ${errors.name ? "e" : ""}`}>
              <label htmlFor={`${id}-name`}>
                Type your full name <span className="rq">*</span>
              </label>
              <input
                id={`${id}-name`}
                className="in"
                autoComplete="name"
                value={name}
                aria-invalid={errors.name ? true : undefined}
                aria-describedby={errors.name ? `${id}-name-e` : undefined}
                onChange={(event) => {
                  setName(event.target.value);
                  setErrors((current) => ({ ...current, name: undefined }));
                }}
              />
              {errors.name ? (
                <div className="er" id={`${id}-name-e`}>
                  <Icon name="circle-alert" />
                  {errors.name}
                </div>
              ) : null}
            </div>
            <div className="f">
              <div className="lb">Your signature</div>
              <div
                aria-hidden="true"
                style={{ height: 56, borderBottom: "1.5px solid var(--line-2)", font: "italic 500 26px Georgia,serif", display: "flex", alignItems: "center", overflow: "hidden" }}
              >
                {name}
              </div>
            </div>
          </div>
          <div className={`f s12 ${errors.authority ? "e" : ""}`}>
            <label className="opt">
              <input
                type="checkbox"
                checked={authority}
                aria-invalid={errors.authority ? true : undefined}
                onChange={(event) => {
                  setAuthority(event.target.checked);
                  setErrors((current) => ({ ...current, authority: undefined }));
                }}
              />
              <span>I have authority to sign for {company} and accept this agreement</span>
            </label>
            {errors.authority ? (
              <div className="er">
                <Icon name="circle-alert" />
                {errors.authority}
              </div>
            ) : null}
          </div>
      </div>
    </Panel>
  );
}
