"use client";

import { useId, useState, type ReactNode } from "react";
import type { SaveResult } from "@/lib/api";
import { Overlay, PickList } from "./overlay";
import { Button, Icon, Note } from "./ui";

// Forms whose fields depend on each other (a state only for India, a reason only when lost)
// or hold lists keep their values in the browser and send them as one object. The markup is
// the same design-system markup the simpler action forms use.

type Values = Record<string, unknown>;

export type FormModel<T extends Values> = {
  values: T;
  errors: Record<string, string[]>;
  error: string | null;
  busy: boolean;
  set: <K extends keyof T>(key: K, value: T[K]) => void;
  patch: (changes: Partial<T>) => void;
  /** Shows these messages on their fields, replacing what was shown. Returns true when there are none. */
  fail: (found: Record<string, string>) => boolean;
  /** Runs the save. Field errors and the message that come back are shown on the form. */
  submit: <R>(save: (values: T) => Promise<SaveResult<R>>, onSaved: (message: string, data: R) => void) => Promise<void>;
};

export function useFormModel<T extends Values>(initial: T, check?: (values: T) => Record<string, string>): FormModel<T> {
  const [values, setValues] = useState(initial);
  const [errors, setErrors] = useState<Record<string, string[]>>({});
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  // A message goes away when its field changes. Changing a list also clears the messages on its rows.
  function clear(keys: string[]) {
    const stale = (name: string) => keys.some((key) => name === key || name.startsWith(`${key}.`));
    setErrors((current) => (Object.keys(current).some(stale) ? Object.fromEntries(Object.entries(current).filter(([name]) => !stale(name))) : current));
  }

  function fail(found: Record<string, string>) {
    setErrors(Object.fromEntries(Object.entries(found).map(([key, message]) => [key, [message]])));
    setError(null);
    return Object.keys(found).length === 0;
  }

  return {
    values,
    errors,
    error,
    busy,
    set(key, value) {
      setValues((current) => ({ ...current, [key]: value }));
      clear([key as string]);
    },
    patch(changes) {
      setValues((current) => ({ ...current, ...changes }));
      clear(Object.keys(changes));
    },
    fail,
    async submit(save, onSaved) {
      if (!fail(check?.(values) ?? {})) {
        return;
      }
      setBusy(true);
      try {
        const result = await save(values);
        if (result.ok) {
          onSaved(result.message, result.data);
        } else {
          setErrors(result.fieldErrors ?? {});
          setError(result.fieldErrors && Object.keys(result.fieldErrors).length ? null : result.error);
        }
      } finally {
        setBusy(false);
      }
    },
  };
}

/** A modal or drawer holding one form: sections in the body, Cancel and save in the footer. */
export function FormOverlay<T extends Values>({
  form,
  title,
  description,
  drawer,
  size,
  submitLabel,
  onClose,
  onSubmit,
  children,
}: {
  form: FormModel<T>;
  title: string;
  description?: ReactNode;
  drawer?: boolean;
  size?: "" | "sm" | "lg";
  submitLabel: string;
  onClose: () => void;
  onSubmit: () => void;
  children: ReactNode;
}) {
  // Errors for fields the form does not show (a row of a list, say) still have to be seen.
  const loose = Object.entries(form.errors).filter(([key]) => /[[\]]/.test(key));
  return (
    <Overlay title={title} description={description} drawer={drawer} size={size} onClose={onClose}>
      <form
        noValidate
        onSubmit={(event) => {
          event.preventDefault();
          onSubmit();
        }}
      >
        <div className="bd">
          <div className="stack">
            {form.error ? <Note kind="bad">{form.error}</Note> : null}
            {loose.length ? <Note kind="bad">{loose.map(([, messages]) => messages.join(" ")).join(" ")}</Note> : null}
            <div>{children}</div>
          </div>
        </div>
        <footer>
          <Button onClick={onClose}>Cancel</Button>
          <Button type="submit" kind="p" disabled={form.busy} aria-busy={form.busy}>
            {submitLabel}
          </Button>
        </footer>
      </form>
    </Overlay>
  );
}

export function Section({ title, description, children }: { title?: string; description?: string; children: ReactNode }) {
  return (
    <div className="fsec">
      {title ? <h3>{title}</h3> : null}
      {description ? <p>{description}</p> : null}
      <div className="fs">{children}</div>
    </div>
  );
}

type Span = 3 | 4 | 6 | 8 | 12;
type Shell<T extends Values> = { form: FormModel<T>; name: keyof T & string; label: string; hint?: ReactNode; span?: Span; required?: boolean; optional?: boolean };

function Wrap<T extends Values>({
  form,
  name,
  label,
  hint,
  span = 6,
  required,
  optional,
  bare,
  children,
}: Shell<T> & { bare?: boolean; children: (id: string, aria: { "aria-invalid"?: true; "aria-describedby"?: string }) => ReactNode }) {
  const id = useId();
  const errors = form.errors[name];
  return (
    <div className={`f ${span === 6 ? "" : `s${span}`} ${errors ? "e" : ""}`}>
      {bare ? null : (
        <label htmlFor={id}>
          {label}
          {required ? (
            <>
              {" "}
              <span className="rq" title="Required">
                *
              </span>
            </>
          ) : optional ? (
            <span className="muted"> (optional)</span>
          ) : null}
        </label>
      )}
      {children(id, errors ? { "aria-invalid": true, "aria-describedby": `${id}-e` } : hint ? { "aria-describedby": `${id}-h` } : {})}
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

export function TextInput<T extends Values>({
  type = "text",
  placeholder,
  upper,
  prefix,
  numeric,
  readOnly,
  min,
  max,
  form,
  name,
  ...wrap
}: Shell<T> & {
  type?: "text" | "email" | "tel" | "date";
  placeholder?: string;
  upper?: boolean;
  /** Shown in front of the box, such as a currency sign. */
  prefix?: string;
  numeric?: boolean;
  readOnly?: boolean;
  min?: string;
  max?: string;
}) {
  const input = (id: string, aria: object) => (
    <input
      {...aria}
      id={id}
      className={`in ${numeric || type === "date" ? "num" : ""}`}
      type={type}
      inputMode={numeric ? "decimal" : undefined}
      value={String(form.values[name] ?? "")}
      placeholder={placeholder ?? (numeric && prefix ? "0" : undefined)}
      readOnly={readOnly}
      min={min}
      max={max}
      autoComplete="off"
      style={upper ? { textTransform: "uppercase" } : undefined}
      onChange={(event) => form.set(name, event.target.value as T[typeof name])}
    />
  );
  return (
    <Wrap form={form} name={name} {...wrap}>
      {(id, aria) =>
        prefix ? (
          <div className="ig">
            <em>{prefix}</em>
            {input(id, aria)}
          </div>
        ) : (
          input(id, aria)
        )
      }
    </Wrap>
  );
}

export function TextArea<T extends Values>({ rows, placeholder, ...shell }: Shell<T> & { rows?: number; placeholder?: string }) {
  const { form, name } = shell;
  return (
    <Wrap {...shell} span={shell.span ?? 12}>
      {(id, aria) => (
        <textarea
          {...aria}
          id={id}
          className="ta"
          rows={rows}
          placeholder={placeholder}
          value={String(form.values[name] ?? "")}
          onChange={(event) => form.set(name, event.target.value as T[typeof name])}
        />
      )}
    </Wrap>
  );
}

export type Option = string | { value: string; label: string };
const optionValue = (option: Option) => (typeof option === "string" ? option : option.value);
const optionLabel = (option: Option) => (typeof option === "string" ? option : option.label);

export function SelectInput<T extends Values>({
  options,
  placeholder = "Select",
  onPick,
  disabled,
  ...shell
}: Shell<T> & { options: Option[]; placeholder?: string | null; onPick?: (value: string) => void; disabled?: boolean }) {
  const { form, name } = shell;
  return (
    <Wrap {...shell}>
      {(id, aria) => (
        <select
          {...aria}
          id={id}
          className="in"
          disabled={disabled}
          value={String(form.values[name] ?? "")}
          onChange={(event) => (onPick ? onPick(event.target.value) : form.set(name, event.target.value as T[typeof name]))}
        >
          {placeholder === null ? null : <option value="">{placeholder}</option>}
          {options.map((option) => (
            <option key={optionValue(option)} value={optionValue(option)}>
              {optionLabel(option)}
            </option>
          ))}
        </select>
      )}
    </Wrap>
  );
}

/** Several values from a list, shown as chips in the box. */
export function MultiSelect<T extends Values>({ options, ...shell }: Shell<T> & { options: string[] }) {
  const { form, name } = shell;
  const [anchor, setAnchor] = useState<HTMLElement | null>(null);
  const picked = (form.values[name] as string[] | undefined) ?? [];
  return (
    <Wrap {...shell} span={shell.span ?? 12}>
      {(id, aria) => (
        <>
          <button
            {...aria}
            id={id}
            type="button"
            className="sel multi"
            aria-haspopup="listbox"
            aria-expanded={Boolean(anchor)}
            onClick={(event) => setAnchor(anchor ? null : event.currentTarget)}
          >
            <span className={picked.length ? "" : "ph"}>
              {picked.length
                ? picked.map((value) => (
                    <em key={value} className="chip" style={{ fontStyle: "normal" }}>
                      {value}
                    </em>
                  ))
                : "Select"}
            </span>
            <Icon name="chevron-down" />
          </button>
          {anchor ? (
            <PickList
              anchor={anchor}
              multi
              options={options.map((value) => ({ value, label: value }))}
              value={picked}
              onPick={(values) => form.set(name, options.filter((option) => values.includes(option)) as T[typeof name])}
              onClose={() => setAnchor(null)}
            />
          ) : null}
        </>
      )}
    </Wrap>
  );
}

/** A tick box. With <c>switchLook</c> it is drawn as an on and off switch. */
export function Check<T extends Values>({ switchLook, ...shell }: Shell<T> & { switchLook?: boolean }) {
  const { form, name, label, hint } = shell;
  return (
    <Wrap {...shell} hint={undefined} span={shell.span ?? 12} bare>
      {(id, aria) => (
        <label className={switchLook ? "sw" : "opt"}>
          <input
            {...aria}
            id={id}
            type="checkbox"
            role={switchLook ? "switch" : undefined}
            checked={Boolean(form.values[name])}
            onChange={(event) => form.set(name, event.target.checked as T[typeof name])}
          />
          <span>
            {label}
            {shell.required ? (
              <>
                {" "}
                <span className="rq">*</span>
              </>
            ) : null}
            {hint ? <small>{hint}</small> : null}
          </span>
        </label>
      )}
    </Wrap>
  );
}

export function RadioCards<T extends Values>({
  options,
  onPick,
  ...shell
}: Shell<T> & { options: { value: string; label: string; sub?: string }[]; onPick?: (value: string) => void }) {
  const { form, name, label } = shell;
  const group = useId();
  return (
    <Wrap {...shell} span={shell.span ?? 12}>
      {(id) => (
        <div className="rcs" role="radiogroup" aria-label={label}>
          {options.map((option, index) => (
            <label key={option.value} className="rc">
              <input
                type="radio"
                id={index === 0 ? id : undefined}
                name={group}
                value={option.value}
                checked={form.values[name] === option.value}
                onChange={() => (onPick ? onPick(option.value) : form.set(name, option.value as T[typeof name]))}
              />
              <span>
                {option.label}
                {option.sub ? <small>{option.sub}</small> : null}
              </span>
            </label>
          ))}
        </div>
      )}
    </Wrap>
  );
}

/** A file to upload. The value is the File itself, or null. */
export function FileInput<T extends Values>({ accept = ".pdf,.jpg,.jpeg,.png", help, current, ...shell }: Shell<T> & { accept?: string; help: string; current?: string }) {
  const { form, name } = shell;
  const [over, setOver] = useState(false);
  const file = form.values[name] as File | null;
  const take = (picked: File | undefined) => picked && form.set(name, picked as T[typeof name]);
  return (
    <Wrap {...shell} span={shell.span ?? 12}>
      {(id, aria) => (
        <label
          className={`drop ${over ? "over" : ""}`}
          onDragOver={(event) => {
            event.preventDefault();
            setOver(true);
          }}
          onDragLeave={() => setOver(false)}
          onDrop={(event) => {
            event.preventDefault();
            setOver(false);
            take(event.dataTransfer.files[0]);
          }}
        >
          <input {...aria} id={id} type="file" className="sr" accept={accept} onChange={(event) => take(event.target.files?.[0])} />
          <Icon name={file || current ? "file-check" : "upload"} />
          <span>
            {file ? (
              <>
                <b>{file.name}</b>
                <small>{Math.max(1, Math.round(file.size / 1024))} KB, choose another file to replace it</small>
              </>
            ) : current ? (
              <>
                <b>{current}</b>
                <small>Choose another file to replace it</small>
              </>
            ) : (
              <>
                <b>Choose a file or drop it here</b>
                <small>{help}</small>
              </>
            )}
          </span>
        </label>
      )}
    </Wrap>
  );
}

/**
 * Lets a group of fields written for one set of values sit inside a larger form that has
 * those values and more. Both names point at the same form.
 */
export function narrowForm<Part extends Values, Whole extends Part>(form: FormModel<Whole>): FormModel<Part> {
  return form as unknown as FormModel<Part>;
}

export type LineColumn<R> = {
  /** Names the column in messages: name.row.key. A column that only shows a sum can use any name. */
  key: string;
  label: string;
  required?: boolean;
  width?: string;
  /** The control for one cell. Give it the label, which says which row it is in. */
  cell: (row: R, set: (change: Partial<R>) => void, label: string, invalid: boolean) => ReactNode;
};

/** A list the person adds rows to, one row per line. Messages for a cell are keyed name.row.column. */
export function Lines<T extends Values, R>({
  form,
  name,
  columns,
  addLabel,
  none = "Nothing added yet.",
  blank,
  fixed,
}: {
  form: FormModel<T>;
  name: keyof T & string;
  columns: LineColumn<R>[];
  addLabel: string;
  none?: string;
  blank: () => R;
  /** Rows that cannot be removed. */
  fixed?: (row: R) => boolean;
}) {
  const rows = form.values[name] as R[];
  const setRows = (next: R[]) => form.set(name, next as T[typeof name]);
  const whole = form.errors[name];
  return (
    <div className={`f s12 ${whole ? "e" : ""}`}>
      {rows.length ? (
        <table className="lines rs">
          <thead>
            <tr>
              {columns.map((column) => (
                <th key={column.key} style={column.width ? { width: column.width } : undefined}>
                  {column.label}
                  {column.required ? (
                    <>
                      {" "}
                      <span className="rq">*</span>
                    </>
                  ) : null}
                </th>
              ))}
              <th style={{ width: 40 }}>
                <span className="sr">Remove</span>
              </th>
            </tr>
          </thead>
          <tbody>
            {rows.map((row, index) => (
              <tr key={index}>
                {columns.map((column) => {
                  const errors = form.errors[`${name}.${index}.${column.key}`];
                  return (
                    <td key={column.key} className={`f ${errors ? "e" : ""}`} style={{ display: "table-cell" }}>
                      {column.cell(
                        row,
                        (change) => setRows(rows.map((other, i) => (i === index ? { ...other, ...change } : other))),
                        `${column.label}, row ${index + 1}`,
                        Boolean(errors),
                      )}
                      {errors ? <div className="er">{errors.join(" ")}</div> : null}
                    </td>
                  );
                })}
                <td>
                  {fixed?.(row) ? null : (
                    <button
                      type="button"
                      className="ib"
                      aria-label={`Remove row ${index + 1}`}
                      title={`Remove row ${index + 1}`}
                      onClick={() => setRows(rows.filter((_, i) => i !== index))}
                    >
                      <Icon name="trash-2" />
                    </button>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      ) : (
        <p className="muted" style={{ padding: "4px 0 10px" }}>
          {none}
        </p>
      )}
      {whole ? (
        <div className="er">
          <Icon name="circle-alert" />
          {whole.join(" ")}
        </div>
      ) : null}
      <div style={{ marginTop: 8 }}>
        <Button small icon="plus" onClick={() => setRows([...rows, blank()])}>
          {addLabel}
        </Button>
      </div>
    </div>
  );
}

/** A file picker that fits in one cell of a list. */
export function LineFile({ file, label, invalid, onPick }: { file: File | null; label: string; invalid: boolean; onPick: (file: File | null) => void }) {
  return (
    <label className="drop">
      <input
        type="file"
        className="sr"
        accept=".pdf,.jpg,.jpeg,.png"
        aria-label={label}
        aria-invalid={invalid || undefined}
        onChange={(event) => onPick(event.target.files?.[0] ?? null)}
      />
      <Icon name={file ? "file-check" : "upload"} />
      <span>{file ? file.name : "Choose a file"}</span>
    </label>
  );
}
