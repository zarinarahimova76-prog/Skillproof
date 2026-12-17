import { type ButtonHTMLAttributes, type InputHTMLAttributes, type ReactNode, type SelectHTMLAttributes, type TextareaHTMLAttributes } from "react";
import { Link, type LinkProps } from "react-router-dom";

const cx = (...c: (string | false | undefined | null)[]) => c.filter(Boolean).join(" ");

export function Spinner({ className }: { className?: string }) {
  return <span role="status" aria-label="Загрузка" className={cx("inline-block h-5 w-5 animate-spin rounded-full border-2 border-brand-600 border-t-transparent", className)} />;
}

export function Alert({ kind = "error", children }: { kind?: "error" | "success" | "info" | "warn"; children: ReactNode }) {
  const styles = {
    error: "border-red-200 bg-red-50 text-red-800",
    success: "border-emerald-200 bg-emerald-50 text-emerald-800",
    info: "border-sky-200 bg-sky-50 text-sky-800",
    warn: "border-amber-200 bg-amber-50 text-amber-900",
  }[kind];
  return <div role={kind === "error" ? "alert" : "status"} className={cx("rounded-lg border px-3 py-2 text-sm", styles)}>{children}</div>;
}

/** Показывает загрузку / ошибку / содержимое. */
export function Loader({ loading, error, children, onRetry }: { loading: boolean; error?: string; children: ReactNode; onRetry?: () => void }) {
  if (loading) return <div className="flex justify-center py-10"><Spinner className="h-8 w-8" /></div>;
  if (error) return (
    <div className="space-y-2"><Alert>{error}</Alert>{onRetry && <Button variant="secondary" onClick={onRetry}>Повторить</Button>}</div>
  );
  return <>{children}</>;
}

export function Card({ children, className }: { children: ReactNode; className?: string }) {
  return <section className={cx("rounded-xl border border-slate-200 bg-white p-4 shadow-sm sm:p-5", className)}>{children}</section>;
}

export function PageHeader({ title, subtitle, actions }: { title: string; subtitle?: string; actions?: ReactNode }) {
  return (
    <div className="mb-5 flex flex-wrap items-start justify-between gap-3">
      <div>
        <h1 className="text-2xl font-bold tracking-tight">{title}</h1>
        {subtitle && <p className="mt-1 text-sm text-slate-600">{subtitle}</p>}
      </div>
      {actions && <div className="flex flex-wrap items-center gap-2">{actions}</div>}
    </div>
  );
}

type Variant = "primary" | "secondary" | "danger" | "ai" | "ghost";
const variants: Record<Variant, string> = {
  primary: "bg-brand-600 text-white hover:bg-brand-700 disabled:bg-brand-600/50",
  secondary: "border border-slate-300 bg-white text-slate-800 hover:bg-slate-50 disabled:opacity-50",
  danger: "bg-red-600 text-white hover:bg-red-700 disabled:bg-red-600/50",
  ai: "bg-gradient-to-r from-violet-600 to-fuchsia-600 text-white hover:from-violet-700 hover:to-fuchsia-700 disabled:opacity-50",
  ghost: "text-slate-700 hover:bg-slate-100",
};
const btn = "inline-flex items-center justify-center gap-2 rounded-lg px-3.5 py-2 text-sm font-medium transition focus:outline-none focus-visible:ring-2 focus-visible:ring-brand-500 disabled:cursor-not-allowed";

export function Button({ variant = "primary", busy, children, className, disabled, ...rest }: ButtonHTMLAttributes<HTMLButtonElement> & { variant?: Variant; busy?: boolean }) {
  return (
    <button type="button" {...rest} disabled={disabled || busy} className={cx(btn, variants[variant], className)}>
      {busy && <Spinner className="h-4 w-4 border-current border-t-transparent" />}
      {children}
    </button>
  );
}

export function LinkButton({ variant = "secondary", className, ...rest }: LinkProps & { variant?: Variant }) {
  return <Link {...rest} className={cx(btn, variants[variant], className)} />;
}

const field = "w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm shadow-sm placeholder:text-slate-400 focus:border-brand-500 focus:outline-none focus:ring-2 focus:ring-brand-500/30 disabled:bg-slate-100";

export function Field({ label, hint, children }: { label: string; hint?: string; children: ReactNode }) {
  return (
    <label className="block space-y-1">
      <span className="text-sm font-medium text-slate-700">{label}</span>
      {children}
      {hint && <span className="block text-xs text-slate-500">{hint}</span>}
    </label>
  );
}

export const Input = (p: InputHTMLAttributes<HTMLInputElement>) => <input {...p} className={cx(field, p.className)} />;
export const Textarea = (p: TextareaHTMLAttributes<HTMLTextAreaElement>) => <textarea rows={4} {...p} className={cx(field, p.className)} />;

export function Select<T extends string>({ options, placeholder, value, onChange, ...rest }:
  Omit<SelectHTMLAttributes<HTMLSelectElement>, "onChange" | "value"> & {
    options: { value: T; label: string }[]; placeholder?: string; value: T | "" | undefined | null; onChange: (v: T | "") => void }) {
  return (
    <select {...rest} value={value ?? ""} onChange={(e) => onChange(e.target.value as T | "")} className={cx(field, rest.className)}>
      {placeholder !== undefined && <option value="">{placeholder}</option>}
      {options.map((o) => <option key={o.value} value={o.value}>{o.label}</option>)}
    </select>
  );
}

const tones = { slate: "bg-slate-100 text-slate-700", green: "bg-emerald-100 text-emerald-800", red: "bg-red-100 text-red-800",
  amber: "bg-amber-100 text-amber-900", blue: "bg-sky-100 text-sky-800", violet: "bg-violet-100 text-violet-800" };
export function Badge({ tone = "slate", children }: { tone?: keyof typeof tones; children: ReactNode }) {
  return <span className={cx("inline-block rounded-full px-2.5 py-0.5 text-xs font-medium", tones[tone])}>{children}</span>;
}

export function Empty({ children }: { children: ReactNode }) {
  return <div className="rounded-xl border border-dashed border-slate-300 bg-white/60 px-4 py-8 text-center text-sm text-slate-500">{children}</div>;
}

export function Pager({ page, totalPages, onPage }: { page: number; totalPages: number; onPage: (p: number) => void }) {
  if (totalPages <= 1) return null;
  return (
    <div className="mt-4 flex items-center justify-center gap-3 text-sm">
      <Button variant="secondary" disabled={page <= 1} onClick={() => onPage(page - 1)}>← Назад</Button>
      <span className="text-slate-600">Страница {page} из {totalPages}</span>
      <Button variant="secondary" disabled={page >= totalPages} onClick={() => onPage(page + 1)}>Вперёд →</Button>
    </div>
  );
}

export function AiNote({ children }: { children?: ReactNode }) {
  return <p className="rounded-lg bg-violet-50 px-3 py-2 text-xs text-violet-800">✨ {children ?? "Подсказка создана AI и может содержать ошибки. Окончательное решение принимает человек."}</p>;
}

export function ScoreBar({ value }: { value: number }) {
  const v = Math.max(0, Math.min(100, value));
  const color = v >= 85 ? "bg-emerald-500" : v >= 50 ? "bg-brand-500" : "bg-amber-500";
  return (
    <div className="flex items-center gap-2">
      <div className="h-2 w-24 overflow-hidden rounded-full bg-slate-200"><div className={cx("h-full", color)} style={{ width: `${v}%` }} /></div>
      <span className="text-xs tabular-nums text-slate-600">{Math.round(v)}%</span>
    </div>
  );
}

export const grid2 = "grid gap-4 sm:grid-cols-2";
