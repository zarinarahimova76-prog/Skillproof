import { useEffect, useState } from "react";
import { Link, NavLink, Outlet, useNavigate } from "react-router-dom";
import { client, unwrap, type Role } from "../api/client";
import { useAuth } from "../lib/auth";
import { roleLabel } from "../lib/labels";

interface NavItem { to: string; label: string; roles?: Role[] }

const NAV: NavItem[] = [
  { to: "/tasks", label: "Задания" },
  { to: "/vacancies", label: "Вакансии" },
  { to: "/my/assignments", label: "Мои решения", roles: ["Candidate"] },
  { to: "/my/results", label: "Оценки и навыки", roles: ["Candidate"] },
  { to: "/my/applications", label: "Мои отклики", roles: ["Candidate"] },
  { to: "/profile", label: "Профиль", roles: ["Candidate"] },
  { to: "/employer", label: "Кабинет", roles: ["Employer"] },
  { to: "/candidates", label: "Кандидаты", roles: ["Employer", "Admin"] },
  { to: "/favorites", label: "Избранное", roles: ["Employer"] },
  { to: "/evaluator", label: "Проверка", roles: ["Evaluator", "Admin"] },
  { to: "/admin", label: "Админ", roles: ["Admin"] },
];

export default function Layout() {
  const { user, logout, hasRole } = useAuth();
  const nav = useNavigate();
  const [open, setOpen] = useState(false);
  const [unread, setUnread] = useState(0);

  useEffect(() => {
    let alive = true;
    const load = () => unwrap(client.GET("/api/v1/notifications/unread-count"))
      .then((r) => { if (alive) setUnread((r as { count: number }).count ?? 0); })
      .catch(() => undefined);
    load();
    const t = setInterval(load, 30_000);
    window.addEventListener("sp:notifications-changed", load);
    return () => { alive = false; clearInterval(t); window.removeEventListener("sp:notifications-changed", load); };
  }, []);

  const items = NAV.filter((i) => !i.roles || hasRole(...i.roles));

  return (
    <div className="min-h-screen">
      <header className="sticky top-0 z-20 border-b border-slate-200 bg-white/90 backdrop-blur">
        <div className="mx-auto flex max-w-6xl items-center gap-4 px-4 py-3">
          <Link to="/" className="flex items-center gap-2 text-lg font-bold text-brand-700">
            <span className="grid h-8 w-8 place-items-center rounded-lg bg-brand-600 text-white">✓</span> SkillProof
          </Link>
          <nav className="hidden flex-1 flex-wrap items-center gap-1 lg:flex" aria-label="Основная навигация">
            {items.map((i) => (
              <NavLink key={i.to} to={i.to} className={({ isActive }) =>
                `rounded-md px-3 py-1.5 text-sm font-medium ${isActive ? "bg-brand-50 text-brand-700" : "text-slate-600 hover:bg-slate-100"}`}>{i.label}</NavLink>
            ))}
          </nav>
          <div className="ml-auto flex items-center gap-2">
            <Link to="/notifications" className="relative rounded-lg p-2 hover:bg-slate-100" aria-label="Уведомления">
              🔔{unread > 0 && <span className="absolute -right-0.5 -top-0.5 grid h-5 min-w-5 place-items-center rounded-full bg-red-600 px-1 text-[11px] font-semibold text-white">{unread}</span>}
            </Link>
            <Link to="/account" className="hidden text-right text-xs leading-tight sm:block">
              <div className="font-medium">{user?.firstName} {user?.lastName}</div>
              <div className="text-slate-500">{user?.roles.map((r) => roleLabel[r] ?? r).join(", ")}</div>
            </Link>
            <button className="rounded-lg border border-slate-300 px-3 py-1.5 text-sm hover:bg-slate-50"
              onClick={async () => { await logout(); nav("/login"); }}>Выйти</button>
            <button className="rounded-lg p-2 hover:bg-slate-100 lg:hidden" aria-label="Меню" aria-expanded={open} onClick={() => setOpen((o) => !o)}>☰</button>
          </div>
        </div>
        {open && (
          <nav className="border-t border-slate-200 px-4 py-2 lg:hidden" aria-label="Мобильная навигация">
            {items.concat([{ to: "/account", label: "Аккаунт" }]).map((i) => (
              <NavLink key={i.to} to={i.to} onClick={() => setOpen(false)} className={({ isActive }) =>
                `block rounded-md px-3 py-2 text-sm font-medium ${isActive ? "bg-brand-50 text-brand-700" : "text-slate-700"}`}>{i.label}</NavLink>
            ))}
          </nav>
        )}
      </header>
      <main className="mx-auto max-w-6xl px-4 py-6"><Outlet /></main>
    </div>
  );
}
