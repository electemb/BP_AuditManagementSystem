"use client";

import {
  createContext,
  use,
  useCallback,
  useEffect,
  useId,
  useLayoutEffect,
  useRef,
  useState,
  type ReactNode,
} from "react";
import { createPortal } from "react-dom";
import { Button, Icon } from "./ui";

// Everything that floats above the page: toasts, modals and drawers, the confirm box and
// the row or account menu. One implementation each, used by every screen.

/* ---------- Toasts ---------- */

type Toast = { id: number; message: string; bad: boolean };
const ToastContext = createContext<(message: string, bad?: boolean) => void>(() => {});

export function useToast() {
  return use(ToastContext);
}

export function Toasts({ children }: { children: ReactNode }) {
  const [toasts, setToasts] = useState<Toast[]>([]);
  const next = useRef(0);

  const show = useCallback((message: string, bad = false) => {
    const id = ++next.current;
    setToasts((list) => [...list, { id, message, bad }]);
    setTimeout(() => setToasts((list) => list.filter((toast) => toast.id !== id)), 4200);
  }, []);

  return (
    <ToastContext value={show}>
      {children}
      <div className="toasts" role="status" aria-live="polite">
        {toasts.map((toast) => (
          <div key={toast.id} className={`toast ${toast.bad ? "bad" : ""}`}>
            <Icon name={toast.bad ? "circle-alert" : "circle-check"} />
            <div>{toast.message}</div>
          </div>
        ))}
      </div>
    </ToastContext>
  );
}

/* ---------- Modal and drawer ---------- */

export function Overlay({
  title,
  description,
  drawer,
  size = "",
  footer,
  onClose,
  children,
}: {
  title: string;
  description?: ReactNode;
  /** Slide in from the right, for longer forms. */
  drawer?: boolean;
  size?: "" | "sm" | "lg";
  footer?: ReactNode;
  onClose: () => void;
  children: ReactNode;
}) {
  const id = useId();
  const box = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const before = document.activeElement as HTMLElement | null;
    const overflow = document.body.style.overflow;
    document.body.style.overflow = "hidden";
    const first = box.current?.querySelector<HTMLElement>(".bd input:not([type=hidden]), .bd textarea, .bd select, button");
    first?.focus();
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") onClose();
    };
    document.addEventListener("keydown", onKey);
    return () => {
      document.removeEventListener("keydown", onKey);
      document.body.style.overflow = overflow;
      if (before?.isConnected) before.focus();
    };
  }, [onClose]);

  return createPortal(
    <div
      className="ov"
      onMouseDown={(event) => {
        if (event.target === event.currentTarget) onClose();
      }}
    >
      <div ref={box} className={`${drawer ? "dw" : "md"} ${size}`} role="dialog" aria-modal="true" aria-labelledby={id}>
        <header>
          <div>
            <h2 id={id}>{title}</h2>
            {description ? <p>{description}</p> : null}
          </div>
          <button type="button" className="ib" aria-label="Close" title="Close" onClick={onClose}>
            <Icon name="x" />
          </button>
        </header>
        {children}
        {footer ? <footer>{footer}</footer> : null}
      </div>
    </div>,
    document.body,
  );
}

/* ---------- Confirm ---------- */

export function ConfirmBox({
  title,
  description,
  confirmLabel,
  danger,
  reasonLabel,
  onConfirm,
  onClose,
}: {
  title: string;
  description: ReactNode;
  confirmLabel: string;
  danger?: boolean;
  /** When set, the person must say why. The reason is passed to onConfirm. */
  reasonLabel?: string;
  onConfirm: (reason: string) => void | Promise<void>;
  onClose: () => void;
}) {
  const [reason, setReason] = useState("");
  const [missing, setMissing] = useState(false);
  const [busy, setBusy] = useState(false);
  const id = useId();

  async function confirm() {
    if (reasonLabel && reason.trim().length < 4) {
      setMissing(true);
      return;
    }
    setBusy(true);
    try {
      await onConfirm(reason.trim());
    } finally {
      setBusy(false);
    }
    onClose();
  }

  return (
    <Overlay
      title={title}
      size="sm"
      onClose={onClose}
      footer={
        <>
          <Button onClick={onClose}>Cancel</Button>
          <Button kind={danger ? "dd" : "p"} onClick={confirm} disabled={busy} aria-busy={busy}>
            {confirmLabel}
          </Button>
        </>
      }
    >
      <div className="bd">
        <div className="stack">
          <p className="soft">{description}</p>
          {reasonLabel ? (
            <div className={`f s12 ${missing ? "e" : ""}`}>
              <label htmlFor={id}>
                {reasonLabel} <span className="rq">*</span>
              </label>
              <textarea id={id} className="ta" value={reason} onChange={(event) => setReason(event.target.value)} />
              {missing ? (
                <div className="er">
                  <Icon name="circle-alert" />
                  Enter a reason of at least 4 characters.
                </div>
              ) : null}
            </div>
          ) : null}
        </div>
      </div>
    </Overlay>
  );
}

/* ---------- Popover ---------- */

export type MenuItem =
  | "-"
  | { label: string; sub?: string; icon: string; danger?: boolean; checked?: boolean; onSelect: () => void };

/** A panel anchored under a button. Closes on outside click, Escape, scroll or resize. */
export function Popover({
  anchor,
  right,
  onClose,
  children,
}: {
  anchor: HTMLElement;
  right?: boolean;
  onClose: () => void;
  children: ReactNode;
}) {
  const ref = useRef<HTMLDivElement>(null);
  const [style, setStyle] = useState<{ left: number; top: number } | null>(null);

  useLayoutEffect(() => {
    const pop = ref.current;
    if (!pop) return;
    const a = anchor.getBoundingClientRect();
    const width = pop.offsetWidth;
    const height = pop.offsetHeight;
    let left = right ? a.right - width : a.left;
    left = Math.max(8, Math.min(left, window.innerWidth - width - 8));
    let top = a.bottom + 6;
    if (top + height > window.innerHeight - 8) top = Math.max(8, a.top - height - 6);
    setStyle({ left, top });
  }, [anchor, right]);

  useEffect(() => {
    const onDown = (event: MouseEvent) => {
      const target = event.target as Node;
      if (!ref.current?.contains(target) && !anchor.contains(target)) onClose();
    };
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        // Handled here first, so a dialog or drawer underneath stays open.
        event.stopPropagation();
        onClose();
        anchor.focus();
      }
    };
    document.addEventListener("mousedown", onDown);
    document.addEventListener("keydown", onKey, true);
    window.addEventListener("resize", onClose);
    return () => {
      document.removeEventListener("mousedown", onDown);
      document.removeEventListener("keydown", onKey, true);
      window.removeEventListener("resize", onClose);
    };
  }, [anchor, onClose]);

  return createPortal(
    <div ref={ref} className="pop" style={style ?? { left: 0, top: 0, visibility: "hidden" }}>
      {children}
    </div>,
    document.body,
  );
}

export function Menu({ anchor, items, onClose }: { anchor: HTMLElement; items: MenuItem[]; onClose: () => void }) {
  const ref = useRef<HTMLDivElement>(null);

  useEffect(() => {
    ref.current?.querySelector("button")?.focus();
  }, []);

  function onKeyDown(event: React.KeyboardEvent) {
    if (event.key !== "ArrowDown" && event.key !== "ArrowUp") return;
    event.preventDefault();
    const buttons = Array.from(ref.current?.querySelectorAll("button") ?? []);
    const index = buttons.indexOf(document.activeElement as HTMLButtonElement);
    buttons[(index + (event.key === "ArrowDown" ? 1 : -1) + buttons.length) % buttons.length]?.focus();
  }

  return (
    <Popover anchor={anchor} right onClose={onClose}>
      <div className="mn" ref={ref} onKeyDown={onKeyDown}>
        {items.map((item, index) =>
          item === "-" ? (
            <hr key={index} />
          ) : (
            <button
              key={item.label}
              type="button"
              className={item.danger ? "dg" : ""}
              onClick={() => {
                onClose();
                item.onSelect();
              }}
            >
              <Icon name={item.icon} />
              <span>
                {item.label}
                {item.sub ? <small>{item.sub}</small> : null}
              </span>
              {item.checked ? <Icon name="check" className="tk" /> : null}
            </button>
          ),
        )}
      </div>
    </Popover>
  );
}

/** A list to pick one or several values from, as used by grid filters and page-size. */
export function PickList<T extends string | number>({
  anchor,
  options,
  value,
  multi,
  right,
  onPick,
  onClose,
}: {
  anchor: HTMLElement;
  options: { value: T; label: string }[];
  value: T[];
  multi?: boolean;
  right?: boolean;
  onPick: (value: T[]) => void;
  onClose: () => void;
}) {
  return (
    <Popover anchor={anchor} right={right} onClose={onClose}>
      <div className="mn" role="listbox" aria-multiselectable={multi}>
        {options.map((option) => {
          const on = value.includes(option.value);
          return (
            <button
              key={option.value}
              type="button"
              role="option"
              aria-selected={on}
              onClick={() => {
                if (multi) {
                  onPick(on ? value.filter((x) => x !== option.value) : [...value, option.value]);
                } else {
                  onPick([option.value]);
                  onClose();
                }
              }}
            >
              {multi ? <input type="checkbox" checked={on} readOnly tabIndex={-1} /> : null}
              <span>{option.label}</span>
              {!multi && on ? <Icon name="check" className="tk" /> : null}
            </button>
          );
        })}
      </div>
    </Popover>
  );
}
