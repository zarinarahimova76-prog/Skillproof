import { createContext, useCallback, useContext, useEffect, useId, useRef, useState,
  type ButtonHTMLAttributes, type InputHTMLAttributes, type KeyboardEvent, type ReactNode, type SelectHTMLAttributes, type TextareaHTMLAttributes } from "react";
import { Link, type LinkProps } from "react-router-dom";
import { Icon, type IconName } from "./Icon";

export const cx = (...c: (string | false | undefined | null)[]) => c.filter(Boolean).join(" ");

/* ───────── Печать подтверждения ───────── */
export function Seal({ size = 40, animate, label = "Подтверждено" }: { size?: number; animate?: boolean; label?: string }) {
  return (
    <svg width={size} height={size} viewBox="0 0 48 48" role="img" aria-label={label} className={cx("shrink-0 text-accent", animate && "seal-anim")}>
      <circle cx="24" cy="24" r="22" fill="currentColor" />
      <circle cx="24" cy="24" r="17.5" fill="none" stroke="var(--on-accent)" strokeWidth="1.4" strokeDasharray="3 2.4" opacity=".85" />
      <path d="M15.5 24.8l5.6 5.6 11.4-12.6" fill="none" stroke="var(--on-accent)" strokeWidth="3.4" strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  );
}

export function Wordmark({ className }: { className?: string }) {
  return (
    <span className={cx("inline-flex items-center gap-2 font-serif text-xl font-semibold tracking-tight", className)}>
      <Seal size={26} label="" /> SkillProof
    </span>
  );
}

/* ───────── Загрузка, ошибки, пустые состояния ───────── */
export function Spinner({ className }: { className?: string }) {
  return <span role="status" aria-label="Загрузка" className={cx("inline-block h-5 w-5 animate-spin rounded-full border-2 border-accent border-t-transparent", className)} />;
}

export function Skeleton({ className }: { className?: string }) {
  return <div aria-hidden="true" className={cx("skeleton rounded-md", className)} />;
}

export function SkeletonList({ rows = 3 }: { rows?: number }) {
  return (
    <div role="status" aria-label="Загрузка" className="space-y-3">
      {Array.from({ length: rows }, (_, i) => (
        <div key={i} className="rounded-lg border border-line bg-surface p-4">
          <Skeleton className="h-4 w-1/3" /><Skeleton className="mt-3 h-3 w-2/3" /><Skeleton className="mt-2 h-3 w-1/2" />
        </div>
      ))}
    </div>
  );
}

const alertStyles = {
  error: "border-danger/40 bg-danger-soft text-danger-ink",
  success: "border-accent/40 bg-accent-soft text-accent-ink",
  info: "border-info-ink/25 bg-info-soft text-info-ink",
  warn: "border-warn-ink/30 bg-warn-soft text-warn-ink",
};
export function Alert({ kind = "error", children }: { kind?: keyof typeof alertStyles; children: ReactNode }) {
  return (
    <div role={kind === "error" ? "alert" : "status"} className={cx("flex items-start gap-2.5 rounded-md border px-3.5 py-2.5 text-sm", alertStyles[kind])}>
      <Icon name={kind === "success" ? "check" : kind === "error" || kind === "warn" ? "alert" : "spark"} size={16} className="mt-0.5 shrink-0" />
      <div>{children}</div>
    </div>
  );
}

/** Загрузка / ошибка / содержимое. */
export function Loader({ loading, error, children, onRetry, rows = 3 }: { loading: boolean; error?: string; children: ReactNode; onRetry?: () => void; rows?: number }) {
  if (loading) return <SkeletonList rows={rows} />;
  if (error) return (
    <div className="space-y-3"><Alert>{error}</Alert>{onRetry && <Button variant="secondary" onClick={onRetry}>Повторить</Button>}</div>
  );
  return <>{children}</>;
}

export function Empty({ children, icon = "inbox", action }: { children: ReactNode; icon?: IconName; action?: ReactNode }) {
  return (
    <div className="flex flex-col items-center gap-3 rounded-lg border border-dashed border-line-strong px-6 py-10 text-center text-sm text-muted">
      <span className="grid h-10 w-10 place-items-center rounded-full bg-sunken text-muted"><Icon name={icon} /></span>
      <div className="max-w-sm">{children}</div>
      {action}
    </div>
  );
}

/* ───────── Структура страницы ───────── */
export function Card({ children, className, as: Tag = "section" }: { children: ReactNode; className?: string; as?: "section" | "div" | "article" | "li" }) {
  return <Tag className={cx("rounded-lg border border-line bg-surface p-4 sm:p-5", className)}>{children}</Tag>;
}

export function SectionTitle({ children, aside }: { children: ReactNode; aside?: ReactNode }) {
  return (
    <div className="mb-3 flex items-baseline justify-between gap-3">
      <h2 className="text-lg">{children}</h2>{aside}
    </div>
  );
}

export function PageHeader({ title, subtitle, actions, eyebrow }: { title: string; subtitle?: string; actions?: ReactNode; eyebrow?: string }) {
  return (
    <div className="mb-8 flex flex-wrap items-end justify-between gap-4 border-b border-line pb-6">
      <div className="min-w-0">
        {eyebrow && <div className="eyebrow mb-2 flex items-center gap-2"><span className="h-2 w-2 rounded-[2px] bg-accent" />{eyebrow}</div>}
        <h1 className="text-4xl sm:text-5xl">{title}</h1>
        {subtitle && <p className="mt-1.5 max-w-2xl text-[15px] text-muted">{subtitle}</p>}
      </div>
      {actions && <div className="flex flex-wrap items-center gap-2">{actions}</div>}
    </div>
  );
}

/* ───────── Кнопки ───────── */
type Variant = "primary" | "secondary" | "danger" | "ai" | "ghost" | "signal";
const variants: Record<Variant, string> = {
  primary: "btn-glow bg-accent text-on-accent hover:bg-accent-strong disabled:opacity-50",
  signal: "btn-glow bg-signal font-semibold text-[#0a1f17] hover:brightness-95 disabled:opacity-50",
  secondary: "border border-line-strong bg-surface text-ink hover:bg-sunken disabled:opacity-50",
  danger: "bg-danger text-white hover:opacity-90 disabled:opacity-50 dark:text-[#2a0805]",
  ai: "border border-accent/50 bg-accent-soft text-accent-ink hover:border-accent disabled:opacity-50",
  ghost: "text-ink hover:bg-sunken disabled:opacity-50",
};
const btn = "inline-flex min-h-9 items-center justify-center gap-2 rounded-md px-3.5 py-1.5 text-sm font-medium whitespace-nowrap transition-colors disabled:cursor-not-allowed";

export function Button({ variant = "primary", busy, children, className, disabled, ...rest }: ButtonHTMLAttributes<HTMLButtonElement> & { variant?: Variant; busy?: boolean }) {
  return (
    <button type="button" {...rest} disabled={disabled || busy} aria-busy={busy || undefined} className={cx(btn, variants[variant], className)}>
      {busy ? <Spinner className="h-4 w-4 border-current border-t-transparent" /> : variant === "ai" ? <Icon name="spark" size={15} /> : null}
      {children}
    </button>
  );
}

export function LinkButton({ variant = "secondary", className, ...rest }: LinkProps & { variant?: Variant }) {
  return <Link {...rest} className={cx(btn, variants[variant], className)} />;
}

/* ───────── Поля формы ───────── */
const field = "w-full rounded-md border border-line-strong bg-surface px-3 py-2 text-[15px] text-ink placeholder:text-muted transition-colors focus:border-accent focus:outline-none focus-visible:ring-2 focus-visible:ring-accent/35 disabled:bg-sunken disabled:text-muted";

export function Field({ label, hint, children }: { label: string; hint?: string; children: ReactNode }) {
  return (
    <label className="block space-y-1.5">
      <span className="text-sm font-medium">{label}</span>
      {children}
      {hint && <span className="block text-xs text-muted">{hint}</span>}
    </label>
  );
}

export const Input = (p: InputHTMLAttributes<HTMLInputElement>) => <input {...p} className={cx(field, p.className)} />;
export const Textarea = (p: TextareaHTMLAttributes<HTMLTextAreaElement>) => <textarea rows={4} {...p} className={cx(field, p.className)} />;

export function Select<T extends string>({ options, placeholder, value, onChange, ...rest }:
  Omit<SelectHTMLAttributes<HTMLSelectElement>, "onChange" | "value"> & {
    options: { value: T; label: string }[]; placeholder?: string; value: T | "" | undefined | null; onChange: (v: T | "") => void }) {
  return (
    <select {...rest} value={value ?? ""} onChange={(e) => onChange(e.target.value as T | "")} className={cx(field, "pr-8", rest.className)}>
      {placeholder !== undefined && <option value="">{placeholder}</option>}
      {options.map((o) => <option key={o.value} value={o.value}>{o.label}</option>)}
    </select>
  );
}

export function Check({ label, checked, onChange }: { label: ReactNode; checked: boolean; onChange: (v: boolean) => void }) {
  return (
    <label className="inline-flex cursor-pointer items-center gap-2 text-sm">
      <input type="checkbox" checked={checked} onChange={(e) => onChange(e.target.checked)} className="h-4 w-4 rounded-sm border-line-strong accent-[var(--accent)]" />
      {label}
    </label>
  );
}

/* ───────── Бейджи, шкалы, таймлайн ───────── */
const tones = {
  slate: "bg-sunken text-muted", green: "bg-accent-soft text-accent-ink", red: "bg-danger-soft text-danger-ink",
  amber: "bg-warn-soft text-warn-ink", blue: "bg-info-soft text-info-ink", violet: "bg-accent-soft text-accent-ink",
};
export function Badge({ tone = "slate", children }: { tone?: keyof typeof tones; children: ReactNode }) {
  return <span className={cx("inline-flex items-center gap-1 rounded-sm px-2 py-0.5 text-xs font-medium", tones[tone])}>{children}</span>;
}

export function VerifiedBadge({ children }: { children: ReactNode }) {
  return (
    <span className="inline-flex items-center gap-1.5 rounded-full border border-accent/45 bg-accent-soft py-0.5 pl-1 pr-2.5 text-xs font-semibold text-accent-ink">
      <Seal size={16} label="" />{children}
    </span>
  );
}

export function Pager({ page, totalPages, onPage }: { page: number; totalPages: number; onPage: (p: number) => void }) {
  if (totalPages <= 1) return null;
  return (
    <nav aria-label="Страницы" className="mt-6 flex items-center justify-center gap-3 text-sm">
      <Button variant="secondary" disabled={page <= 1} onClick={() => onPage(page - 1)}>← Назад</Button>
      <span className="text-muted">Страница <span className="num font-semibold text-ink">{page}</span> из {totalPages}</span>
      <Button variant="secondary" disabled={page >= totalPages} onClick={() => onPage(page + 1)}>Вперёд →</Button>
    </nav>
  );
}

export function AiNote({ children }: { children?: ReactNode }) {
  return (
    <p className="flex items-start gap-2 rounded-md bg-accent-soft px-3 py-2 text-xs text-accent-ink">
      <Icon name="spark" size={14} className="mt-px shrink-0" />{children ?? "Подсказка создана AI и может содержать ошибки. Окончательное решение принимает человек."}
    </p>
  );
}

/** Тонкая шкала результата с крупным числом. */
export function ScoreBar({ value, compact }: { value: number; compact?: boolean }) {
  const v = Math.max(0, Math.min(100, value));
  return (
    <div className="flex items-center gap-2.5" role="img" aria-label={`Результат ${Math.round(v)}%`}>
      <div className={cx("overflow-hidden rounded-full bg-sunken", compact ? "h-1.5 w-16" : "h-1.5 w-28")}>
        <div className="h-full rounded-full bg-accent transition-[width] duration-700" style={{ width: `${v}%` }} />
      </div>
      <span className="num text-sm font-semibold">{Math.round(v)}<span className="text-xs text-muted">%</span></span>
    </div>
  );
}

const LEVELS = ["Beginner", "Intermediate", "Advanced", "Expert"] as const;
/** Четыре деления — уровень подтверждённого навыка. */
export function LevelMeter({ level, label }: { level?: string | null; label?: string }) {
  const n = level ? LEVELS.indexOf(level as (typeof LEVELS)[number]) + 1 : 0;
  return (
    <div className="flex items-center gap-2" role="img" aria-label={label ? `Уровень: ${label}` : "Уровень не определён"}>
      <div className="flex gap-1">
        {LEVELS.map((_, i) => <span key={i} className={cx("h-2 w-5 rounded-[2px]", i < n ? "bg-accent" : "bg-line")} />)}
      </div>
      {label && <span className="text-xs font-medium text-muted">{label}</span>}
    </div>
  );
}

export function Timeline({ items }: { items: { id: string; title: ReactNode; meta?: ReactNode; date?: string; done?: boolean }[] }) {
  return (
    <ol className="relative space-y-5 border-l border-line-strong pl-6">
      {items.map((it) => (
        <li key={it.id} className="relative">
          <span className={cx("absolute -left-[31px] top-1 grid h-3.5 w-3.5 place-items-center rounded-full border-2 border-surface", it.done === false ? "bg-line-strong" : "bg-accent")} />
          {it.date && <div className="eyebrow mb-0.5">{it.date}</div>}
          <div className="text-sm font-medium">{it.title}</div>
          {it.meta && <div className="mt-0.5 text-sm text-muted">{it.meta}</div>}
        </li>
      ))}
    </ol>
  );
}

export function Stat({ value, label }: { value: ReactNode; label: string }) {
  return (
    <div className="lift rounded-lg border border-line bg-surface p-5">
      <div className="num text-5xl font-semibold leading-none">{value}</div>
      <div className="mt-3 text-sm text-muted">{label}</div>
    </div>
  );
}

export function Avatar({ name, size = 40 }: { name: string; size?: number }) {
  const initials = name.split(/\s+/).filter(Boolean).slice(0, 2).map((s) => s[0]?.toUpperCase()).join("");
  return (
    <span aria-hidden="true" style={{ width: size, height: size, fontSize: size * 0.38 }}
      className="grid shrink-0 place-items-center rounded-full bg-sunken font-serif font-semibold text-ink ring-1 ring-line-strong">{initials || "?"}</span>
  );
}

/* ───────── Вкладки ───────── */
export function Tabs<T extends string>({ tabs, value, onChange, label }: { tabs: { id: T; label: string }[]; value: T; onChange: (v: T) => void; label: string }) {
  const id = useId();
  const onKey = (e: KeyboardEvent) => {
    const i = tabs.findIndex((t) => t.id === value);
    const next = e.key === "ArrowRight" ? i + 1 : e.key === "ArrowLeft" ? i - 1 : e.key === "Home" ? 0 : e.key === "End" ? tabs.length - 1 : null;
    if (next == null) return;
    e.preventDefault();
    const t = tabs[(next + tabs.length) % tabs.length];
    onChange(t.id);
    document.getElementById(`${id}-${t.id}`)?.focus();
  };
  return (
    <div role="tablist" aria-label={label} onKeyDown={onKey} className="-mx-1 mb-6 flex gap-1 overflow-x-auto border-b border-line px-1">
      {tabs.map((t) => (
        <button key={t.id} id={`${id}-${t.id}`} role="tab" type="button" aria-selected={t.id === value} tabIndex={t.id === value ? 0 : -1}
          onClick={() => onChange(t.id)}
          className={cx("-mb-px whitespace-nowrap border-b-2 px-3.5 py-2.5 text-sm font-medium transition-colors",
            t.id === value ? "border-accent text-ink" : "border-transparent text-muted hover:text-ink")}>{t.label}</button>
      ))}
    </div>
  );
}

/* ───────── Модальное окно (нативный <dialog>: фокус и Esc из коробки) ───────── */
export function Modal({ open, title, onClose, children, footer }: { open: boolean; title: string; onClose: () => void; children?: ReactNode; footer?: ReactNode }) {
  const ref = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const d = ref.current;
    if (!d) return;
    if (open && !d.open) d.showModal();
    if (!open && d.open) d.close();
  }, [open]);
  return (
    <dialog ref={ref} onClose={onClose} onClick={(e) => { if (e.target === ref.current) onClose(); }}
      className="m-auto w-[min(92vw,30rem)] rounded-xl border border-line bg-surface p-0 text-ink shadow-2xl">
      <div className="p-5 sm:p-6">
        <div className="mb-3 flex items-start justify-between gap-4">
          <h2 className="text-xl">{title}</h2>
          <button type="button" onClick={onClose} aria-label="Закрыть" className="-m-1 rounded-md p-1 text-muted hover:bg-sunken hover:text-ink"><Icon name="x" /></button>
        </div>
        <div className="text-sm text-muted">{children}</div>
        {footer && <div className="mt-5 flex flex-wrap justify-end gap-2">{footer}</div>}
      </div>
    </dialog>
  );
}

/** Подтверждение опасного действия. */
export function Confirm({ open, title, text, confirmLabel = "Подтвердить", busy, onConfirm, onClose }:
  { open: boolean; title: string; text: ReactNode; confirmLabel?: string; busy?: boolean; onConfirm: () => void; onClose: () => void }) {
  return (
    <Modal open={open} title={title} onClose={onClose}
      footer={<><Button variant="secondary" onClick={onClose}>Отмена</Button><Button variant="danger" busy={busy} onClick={onConfirm}>{confirmLabel}</Button></>}>
      {text}
    </Modal>
  );
}

/* ───────── Уведомления-тосты ───────── */
type ToastKind = "success" | "error" | "info";
interface ToastItem { id: number; kind: ToastKind; text: string }
const ToastCtx = createContext<(kind: ToastKind, text: string) => void>(() => undefined);
export const useToast = () => useContext(ToastCtx);
export const TOAST_EVENT = "sp:toast";

export function ToastProvider({ children }: { children: ReactNode }) {
  const [items, setItems] = useState<ToastItem[]>([]);
  const push = useCallback((kind: ToastKind, text: string) => {
    const id = Date.now() + Math.random();
    setItems((l) => [...l.slice(-3), { id, kind, text }]);
    setTimeout(() => setItems((l) => l.filter((x) => x.id !== id)), 5200);
  }, []);
  useEffect(() => {
    const h = (e: Event) => { const d = (e as CustomEvent<{ kind: ToastKind; text: string }>).detail; push(d.kind, d.text); };
    window.addEventListener(TOAST_EVENT, h);
    return () => window.removeEventListener(TOAST_EVENT, h);
  }, [push]);
  return (
    <ToastCtx.Provider value={push}>
      {children}
      <div aria-live="polite" className="pointer-events-none fixed inset-x-0 bottom-4 z-50 flex flex-col items-center gap-2 px-4">
        {items.map((t) => (
          <div key={t.id} role="status" style={{ animation: "toast-in .22s ease-out both" }}
            className={cx("pointer-events-auto flex max-w-md items-center gap-2.5 rounded-lg border px-4 py-2.5 text-sm shadow-lg", alertStyles[t.kind])}>
            <Icon name={t.kind === "success" ? "check" : "alert"} size={16} />{t.text}
          </div>
        ))}
      </div>
    </ToastCtx.Provider>
  );
}

export const grid2 = "grid gap-4 sm:grid-cols-2";

/** Кольцо прогресса с числом по центру. */
export function ProgressRing({ value, size = 132, stroke = 10, label }: { value: number; size?: number; stroke?: number; label?: ReactNode }) {
  const v = Math.max(0, Math.min(100, value));
  const r = (size - stroke) / 2;
  const c = 2 * Math.PI * r;
  return (
    <div className="relative grid place-items-center" style={{ width: size, height: size }} role="img" aria-label={`${Math.round(v)}%`}>
      <svg width={size} height={size} className="-rotate-90">
        <circle cx={size / 2} cy={size / 2} r={r} fill="none" stroke="currentColor" strokeOpacity=".18" strokeWidth={stroke} />
        <circle cx={size / 2} cy={size / 2} r={r} fill="none" stroke="var(--signal)" strokeWidth={stroke} strokeLinecap="round"
          strokeDasharray={c} className="ring-draw" style={{ "--len": c, "--off": c * (1 - v / 100), strokeDashoffset: c * (1 - v / 100) } as React.CSSProperties} />
      </svg>
      <div className="absolute inset-0 grid place-items-center text-center">{label}</div>
    </div>
  );
}
