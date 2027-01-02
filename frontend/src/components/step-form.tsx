"use client";

import type { ReactNode } from "react";
import type { FormModel } from "./fields";
import { Button, Icon, Note } from "./ui";

/**
 * A form split into numbered steps. Going forward checks every step on the way and stops at
 * the first one with a mistake; going back never checks.
 */
export function StepForm<T extends Record<string, unknown>>({
  form,
  steps,
  step,
  onStep,
  check,
  submitLabel,
  onCancel,
  onSubmit,
  children,
}: {
  form: FormModel<T>;
  steps: string[];
  step: number;
  onStep: (step: number) => void;
  /** The mistakes on one step, by field. Empty when the step is complete. */
  check: (step: number, values: T) => Record<string, string>;
  submitLabel: string;
  onCancel: () => void;
  onSubmit: () => void;
  children: ReactNode;
}) {
  const last = step === steps.length - 1;

  /** Checks the steps from one up to another. Stops on the first with a mistake and shows it. */
  function complete(from: number, until: number): boolean {
    for (let index = from; index < until; index++) {
      const found = check(index, form.values);
      if (Object.keys(found).length) {
        form.fail(found);
        if (index !== step) onStep(index);
        return false;
      }
    }
    return true;
  }

  function go(target: number) {
    if (target === step || (target > step && !complete(step, target))) return;
    form.fail({});
    onStep(target);
    window.scrollTo(0, 0);
  }

  return (
    <section className="pn">
      <div className="steps">
        {steps.map((label, index) => (
          <button
            key={label}
            type="button"
            className={index === step ? "on" : index < step ? "done" : ""}
            aria-current={index === step ? "step" : undefined}
            onClick={() => go(index)}
          >
            <i>{index < step ? <Icon name="check" className="s" /> : index + 1}</i>
            <span>{label}</span>
          </button>
        ))}
      </div>
      <div className="bd">
        {form.error ? (
          <div style={{ marginBottom: 16 }}>
            <Note kind="bad">{form.error}</Note>
          </div>
        ) : null}
        {children}
      </div>
      <div className="fbar">
        {step > 0 ? <Button onClick={() => go(step - 1)}>Back</Button> : <Button onClick={onCancel}>Cancel</Button>}
        <span className="sp" />
        {last ? (
          <Button kind="p" disabled={form.busy} aria-busy={form.busy} onClick={() => complete(0, steps.length) && onSubmit()}>
            {submitLabel}
          </Button>
        ) : (
          <Button kind="p" onClick={() => go(step + 1)}>
            Continue
          </Button>
        )}
      </div>
    </section>
  );
}
