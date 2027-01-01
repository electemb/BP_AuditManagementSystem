"use client";

import {
  createContext,
  use,
  useActionState,
  useEffect,
  useEffectEvent,
  useId,
  useRef,
  useState,
  type ComponentProps,
  type ReactNode,
} from "react";
import { useFormStatus } from "react-dom";
import type { FormState } from "@/lib/types";
import { Button, Icon, Note, type ButtonKind } from "./ui";

// One form implementation for the whole application: it calls a server action, shows the
// message and field errors that come back, keeps what was typed, and disables the button
// while the action runs. The markup is the design system's (.f, .in, .er, .hint).

type Action = (state: FormState, formData: FormData) => Promise<FormState>;

const FormStateContext = createContext<FormState>(undefined);

export function ActionForm({
  action,
  head,
  children,
  submitLabel,
  submitKind = "p",
  wide = true,
  footer,
  className,
  onSuccess,
}: {
  action: Action;
  /** Heading and introduction, shown above any message. */
  head?: ReactNode;
  children: ReactNode;
  submitLabel: string;
  submitKind?: ButtonKind;
  /** Full-width submit button, as on the sign-in screens. */
  wide?: boolean;
  footer?: ReactNode;
  className?: string;
  onSuccess?: (message: string) => void;
}) {
  const [state, formAction, pending] = useActionState(action, undefined);
  const done = useEffectEvent((message: string) => onSuccess?.(message));

  useEffect(() => {
    if (state?.success) done(state.success);
  }, [state]);

  return (
    <form action={formAction} className={className} noValidate>
      {head}
      {state?.error ? <Note kind="bad">{state.error}</Note> : null}
      {state?.success && !onSuccess ? <Note kind="ok">{state.success}</Note> : null}
      <FormStateContext value={state}>{children}</FormStateContext>
      {wide ? (
        <Button type="submit" kind={submitKind} wide disabled={pending} aria-busy={pending}>
          {submitLabel}
        </Button>
      ) : (
        <div className="row wrap">
          <Button type="submit" kind={submitKind} disabled={pending} aria-busy={pending}>
            {submitLabel}
          </Button>
          {footer}
        </div>
      )}
      {wide ? footer : null}
    </form>
  );
}

/** A form inside a modal or drawer: fields in the body, Cancel and submit in the footer. */
export function OverlayForm({
  action,
  children,
  submitLabel,
  submitKind = "p",
  onCancel,
  onSuccess,
}: {
  action: Action;
  children: ReactNode;
  submitLabel: string;
  submitKind?: ButtonKind;
  onCancel: () => void;
  onSuccess: (message: string) => void;
}) {
  const [state, formAction, pending] = useActionState(action, undefined);
  const done = useEffectEvent(onSuccess);

  useEffect(() => {
    if (state?.success) done(state.success);
  }, [state]);

  return (
    <form action={formAction} noValidate>
      <div className="bd">
        <div className="stack">
          {state?.error ? <Note kind="bad">{state.error}</Note> : null}
          <div className="fs">
            <FormStateContext value={state}>{children}</FormStateContext>
          </div>
        </div>
      </div>
      <footer>
        <Button onClick={onCancel}>Cancel</Button>
        <Button type="submit" kind={submitKind} disabled={pending} aria-busy={pending}>
          {submitLabel}
        </Button>
      </footer>
    </form>
  );
}

type FieldShell = { name: string; label: string; hint?: ReactNode; span?: 3 | 4 | 6 | 8 | 12; required?: boolean };

function FieldWrap({
  id,
  name,
  label,
  hint,
  span = 12,
  required,
  children,
}: FieldShell & { id: string; children: (props: { "aria-invalid"?: true; "aria-describedby"?: string }) => ReactNode }) {
  const state = use(FormStateContext);
  const errors = state?.fieldErrors?.[name];
  return (
    <div className={`f ${span === 6 ? "" : `s${span}`} ${errors ? "e" : ""}`}>
      <label htmlFor={id}>
        {label}
        {required ? (
          <>
            {" "}
            <span className="rq" title="Required">
              *
            </span>
          </>
        ) : null}
      </label>
      {children(errors ? { "aria-invalid": true, "aria-describedby": `${id}-e` } : hint ? { "aria-describedby": `${id}-h` } : {})}
      {errors ? (
        <div className="er" id={`${id}-e`}>
          <Icon name="circle-alert" />
          {errors.join(" ")}
        </div>
      ) : hint ? (
        <div className="hint" id={`${id}-h`}>
          {hint}
        </div>
      ) : null}
    </div>
  );
}

type InputProps = Omit<ComponentProps<"input">, "name" | "id" | "className">;

export function Field({ name, label, hint, span, required, ...input }: FieldShell & InputProps) {
  const state = use(FormStateContext);
  const id = useId();
  return (
    <FieldWrap id={id} name={name} label={label} hint={hint} span={span} required={required}>
      {(aria) => (
        <input
          {...input}
          {...aria}
          id={id}
          name={name}
          required={required}
          className="in"
          defaultValue={state?.values?.[name] ?? input.defaultValue}
        />
      )}
    </FieldWrap>
  );
}

/** A password box with a show and hide button. What was typed is never echoed back. */
export function PasswordField({ name, label, hint, span, required = true, ...input }: FieldShell & InputProps) {
  const id = useId();
  const [shown, setShown] = useState(false);
  return (
    <FieldWrap id={id} name={name} label={label} hint={hint} span={span} required={required}>
      {(aria) => (
        <div className="ig">
          <input
            autoComplete="current-password"
            {...input}
            {...aria}
            id={id}
            name={name}
            required={required}
            className="in"
            type={shown ? "text" : "password"}
          />
          <button
            type="button"
            className="ib"
            aria-label={shown ? "Hide password" : "Show password"}
            title={shown ? "Hide password" : "Show password"}
            aria-pressed={shown}
            onClick={() => setShown(!shown)}
          >
            <Icon name={shown ? "eye-off" : "eye"} />
          </button>
        </div>
      )}
    </FieldWrap>
  );
}

export function SelectField({
  name,
  label,
  hint,
  span,
  required,
  options,
  placeholder,
  ...select
}: FieldShell & { options: { value: string; label: string }[]; placeholder?: string } & Omit<
    ComponentProps<"select">,
    "name" | "id" | "className"
  >) {
  const state = use(FormStateContext);
  const id = useId();
  return (
    <FieldWrap id={id} name={name} label={label} hint={hint} span={span} required={required}>
      {(aria) => (
        <select
          {...select}
          {...aria}
          id={id}
          name={name}
          required={required}
          className="in"
          defaultValue={state?.values?.[name] ?? select.defaultValue ?? ""}
        >
          {placeholder ? <option value="">{placeholder}</option> : null}
          {options.map((option) => (
            <option key={option.value} value={option.value}>
              {option.label}
            </option>
          ))}
        </select>
      )}
    </FieldWrap>
  );
}

/** Six boxes for a code from an authenticator app. Submits as one field. */
export function CodeBoxes({ name = "code" }: { name?: string }) {
  const state = use(FormStateContext);
  const errors = state?.fieldErrors?.[name];
  const [digits, setDigits] = useState<string[]>(["", "", "", "", "", ""]);
  const boxes = useRef<(HTMLInputElement | null)[]>([]);

  function fill(text: string, from: number) {
    const clean = text.replace(/\D/g, "");
    const next = [...digits];
    if (!clean) {
      next[from] = "";
    } else {
      for (let i = 0; i < clean.length && from + i < 6; i++) next[from + i] = clean[i];
    }
    setDigits(next);
    if (clean) boxes.current[Math.min(5, from + clean.length)]?.focus();
  }

  return (
    <div className={`f s12 ${errors ? "e" : ""}`}>
      <input type="hidden" name={name} value={digits.join("")} />
      <div className="otp" role="group" aria-label="6-digit code">
        {digits.map((digit, index) => (
          <input
            key={index}
            ref={(node) => {
              boxes.current[index] = node;
            }}
            className="in num"
            inputMode="numeric"
            maxLength={1}
            aria-label={`Digit ${index + 1}`}
            autoComplete={index === 0 ? "one-time-code" : "off"}
            autoFocus={index === 0}
            value={digit}
            onChange={(event) => fill(event.target.value, index)}
            onPaste={(event) => {
              event.preventDefault();
              fill(event.clipboardData.getData("text"), 0);
            }}
            onKeyDown={(event) => {
              if (event.key === "Backspace" && !digit && index > 0) boxes.current[index - 1]?.focus();
            }}
          />
        ))}
      </div>
      {errors ? (
        <div className="er">
          <Icon name="circle-alert" />
          {errors.join(" ")}
        </div>
      ) : null}
    </div>
  );
}

export function Checkbox({ name, label, hint, defaultChecked }: { name: string; label: string; hint?: string; defaultChecked?: boolean }) {
  return (
    <label className="opt">
      <input type="checkbox" name={name} defaultChecked={defaultChecked} />
      <span>
        {label}
        {hint ? <small>{hint}</small> : null}
      </span>
    </label>
  );
}

/** A one-button form for a single action, such as "Sign out" on a session. */
export function ActionButton({
  action,
  children,
  kind = "",
  small = true,
  wide,
}: {
  action: () => Promise<void>;
  children: ReactNode;
  kind?: ButtonKind;
  small?: boolean;
  wide?: boolean;
}) {
  return (
    <form action={action} style={wide ? undefined : { display: "contents" }}>
      <PendingButton kind={kind} small={small} wide={wide}>
        {children}
      </PendingButton>
    </form>
  );
}

function PendingButton({ children, kind, small, wide }: { children: ReactNode; kind: ButtonKind; small: boolean; wide?: boolean }) {
  const { pending } = useFormStatus();
  return (
    <Button type="submit" kind={kind} small={small} wide={wide} disabled={pending} aria-busy={pending}>
      {children}
    </Button>
  );
}
