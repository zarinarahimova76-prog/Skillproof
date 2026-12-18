import type { ReactNode } from "react";
import { Link } from "react-router-dom";
import { Seal, Wordmark } from "./ui";
import { ThemeToggle } from "./Layout";

export function AuthShell({ title, subtitle, children }: { title: string; subtitle?: string; children: ReactNode }) {
  return (
    <div className="grid min-h-screen lg:grid-cols-[minmax(0,5fr)_minmax(0,6fr)]">
      <aside className="relative hidden flex-col justify-between overflow-hidden bg-[#0f1f18] p-10 text-[#eceee6] lg:flex">
        <div className="ruled pointer-events-none absolute inset-0 opacity-[.07]" style={{ backgroundImage: "linear-gradient(#fff 1px, transparent 1px)" }} />
        <Link to="/" className="relative"><Wordmark className="text-[#eceee6]" /></Link>
        <div className="relative max-w-sm">
          <Seal size={72} animate />
          <p className="mt-6 font-serif text-3xl leading-tight">Навык, который видно по работе, а не по строчке в резюме.</p>
          <p className="mt-4 text-sm text-[#9fb3a8]">Выполните задание, получите проверку эксперта и печать подтверждения на профиле.</p>
        </div>
        <p className="relative text-xs text-[#7d9387]">© SkillProof</p>
      </aside>
      <div className="flex min-h-screen flex-col px-5 py-6 sm:px-10">
        <div className="flex items-center justify-between lg:justify-end">
          <Link to="/" className="lg:hidden"><Wordmark /></Link>
          <ThemeToggle />
        </div>
        <div className="m-auto w-full max-w-md py-10 page-enter">
          <h1 className="text-3xl">{title}</h1>
          {subtitle && <p className="mt-2 text-muted">{subtitle}</p>}
          <div className="mt-7">{children}</div>
        </div>
      </div>
    </div>
  );
}
