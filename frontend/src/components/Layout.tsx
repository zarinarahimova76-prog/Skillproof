import { useEffect, useRef, useState } from "react";
import { Link, NavLink, Outlet, useLocation, useNavigate } from "react-router-dom";
import { client, unwrap, type Role } from "../api/client";
import { useAuth } from "../lib/auth";
import { roleLabel } from "../lib/labels";
import { useTheme } from "../lib/theme";
import { Icon } from "./Icon";
import { Avatar, Wordmark, cx } from "./ui";

interface NavItem { to: string; label: string; roles?: Role[] }

const NAV: NavItem[] = [
  { to: "/tasks", label: "Задания" },
  { to: "/vacancies", label: "Вакансии" },
  { to: "/my/assignments", label: "Мои решения", roles: ["Candidate"] },
  { to: "/my/results", label: "Навыки", roles: ["Candidate"] },
  { to: "/my/applications", label: "Отклики", roles: ["Candidate"] },
  { to: "/employer", label: "Кабинет", roles: ["Employer"] },
  { to: "/candidates", label: "Кандидаты", roles: ["Employer", "Admin"] },
  { to: "/favorites", label: "Избранное", roles: ["Employer"] },
  { to: "/evaluator", label: "Проверка", roles: ["Evaluator", "Admin"] },
  { to: "/admin", label: "Админ", roles: ["Admin"] },
];

export function ThemeToggle({ className }: { className?: string }) {
  const { theme, toggle } = useTheme();
  return (
    <button type="button" onClick={toggle} aria-label={theme === "dark" ? "Включить светлую тему" : "Включить тёмную тему"}
      className={cx("rounded-md p-2 text-muted hover:bg-sunken hover:text-ink", className)}>
      <Icon name={theme === "dark" ? "sun" : "moon"} />
    </button>
  );
}

export default function Layout() {
  const { user, logout, hasRole } = useAuth();
  const nav = useNavigate();
  const loc = useLocation();
  const [open, setOpen] = useState(false);
  const [unread, setUnread] = useState(0);
  const main = useRef<HTMLElement>(null);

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

  useEffect(() => { setOpen(false); window.scrollTo(0, 0); }, [loc.pathname]);

  const items = NAV.filter((i) => !i.roles || hasRole(...i.roles));
  const fullName = `${user?.firstName ?? ""} ${user?.lastName ?? ""}`.trim();
  const roles = user?.roles.map((r) => roleLabel[r] ?? r).join(", ");

  return (
    <div className="flex min-h-screen flex-col">
      <a href="#main" className="sr-only focus:not-sr-only focus:fixed focus:left-3 focus:top-3 focus:z-50 focus:rounded-md focus:bg-accent focus:px-3 focus:py-2 focus:text-on-accent">К содержимому</a>
      <header className="sticky top-0 z-30 border-b border-line bg-bg/90 backdrop-blur">
        <div className="mx-auto flex h-16 max-w-6xl items-center gap-6 px-4">
          <Link to="/" aria-label="SkillProof — на главную"><Wordmark /></Link>
          <nav className="hidden flex-1 items-center gap-0.5 lg:flex" aria-label="Основная навигация">
            {items.map((i) => (
              <NavLink key={i.to} to={i.to} className={({ isActive }) =>
                cx("relative rounded-md px-3 py-2 text-sm font-medium transition-colors",
                  isActive ? "text-ink after:absolute after:inset-x-3 after:-bottom-[13px] after:h-0.5 after:bg-accent" : "text-muted hover:text-ink")}>{i.label}</NavLink>
            ))}
          </nav>
          <div className="ml-auto flex items-center gap-1">
            <ThemeToggle />
            <Link to="/notifications" className="relative rounded-md p-2 text-muted hover:bg-sunken hover:text-ink" aria-label={unread ? `Уведомления, непрочитанных: ${unread}` : "Уведомления"}>
              <Icon name="bell" />
              {unread > 0 && <span className="num absolute right-0.5 top-0.5 grid h-4 min-w-4 place-items-center rounded-full bg-accent px-1 text-[10px] font-bold leading-none text-on-accent">{unread > 9 ? "9+" : unread}</span>}
            </Link>
            <Link to={hasRole("Candidate") ? "/profile" : "/account"} className="ml-1 hidden items-center gap-2.5 rounded-md py-1 pl-1 pr-2 hover:bg-sunken sm:flex">
              <Avatar name={fullName} size={32} />
              <span className="max-w-[9.5rem] text-left text-xs leading-tight"><span className="block truncate font-semibold">{fullName}</span><span className="block truncate text-muted">{roles}</span></span>
            </Link>
            <button type="button" className="hidden rounded-md px-2.5 py-1.5 text-sm text-muted hover:bg-sunken hover:text-ink sm:block"
              onClick={async () => { await logout(); nav("/"); }}>Выйти</button>
            <button type="button" className="rounded-md p-2 text-ink hover:bg-sunken lg:hidden" aria-label="Меню" aria-expanded={open} aria-controls="mobile-nav" onClick={() => setOpen((o) => !o)}>
              <Icon name={open ? "x" : "menu"} />
            </button>
          </div>
        </div>
        {open && (
          <nav id="mobile-nav" className="border-t border-line bg-bg px-4 pb-4 pt-2 lg:hidden" aria-label="Мобильная навигация">
            <div className="mb-2 flex items-center gap-3 border-b border-line pb-3">
              <Avatar name={fullName} /><div className="text-sm"><div className="font-semibold">{fullName}</div><div className="text-muted">{roles}</div></div>
            </div>
            {items.concat(hasRole("Candidate") ? [{ to: "/profile", label: "Профиль" }] : [], [{ to: "/account", label: "Аккаунт" }]).map((i) => (
              <NavLink key={i.to} to={i.to} className={({ isActive }) =>
                cx("block rounded-md px-3 py-2.5 text-[15px] font-medium", isActive ? "bg-accent-soft text-accent-ink" : "text-ink")}>{i.label}</NavLink>
            ))}
            <button type="button" className="mt-2 w-full rounded-md border border-line-strong px-3 py-2.5 text-left text-[15px]"
              onClick={async () => { await logout(); nav("/"); }}>Выйти</button>
          </nav>
        )}
      </header>
      <main id="main" ref={main} tabIndex={-1} className="mx-auto w-full max-w-6xl flex-1 px-4 py-8 outline-none">
        <div key={loc.pathname} className="page-enter"><Outlet /></div>
      </main>
      <footer className="border-t border-line py-6 text-center text-xs text-muted">SkillProof · навыки, подтверждённые делом</footer>
    </div>
  );
}
