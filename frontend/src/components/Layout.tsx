import { useEffect, useState } from "react";
import { Link, NavLink, Outlet, useLocation, useNavigate } from "react-router-dom";
import { client, unwrap, type Role } from "../api/client";
import { useAuth } from "../lib/auth";
import { roleLabel } from "../lib/labels";
import { useTheme } from "../lib/theme";
import { Icon, type IconName } from "./Icon";
import { Avatar, Wordmark, cx } from "./ui";

interface NavItem { to: string; label: string; icon: IconName; roles?: Role[]; group: string }

const NAV: NavItem[] = [
  { to: "/home", label: "Главная", icon: "home", group: "Обзор" },
  { to: "/tasks", label: "Задания", icon: "file", group: "Обзор" },
  { to: "/vacancies", label: "Вакансии", icon: "briefcase", group: "Обзор" },
  { to: "/my/assignments", label: "Мои решения", icon: "inbox", roles: ["Candidate"], group: "Мой путь" },
  { to: "/my/results", label: "Навыки", icon: "shield", roles: ["Candidate"], group: "Мой путь" },
  { to: "/my/applications", label: "Отклики", icon: "send", roles: ["Candidate"], group: "Мой путь" },
  { to: "/profile", label: "Профиль", icon: "user", roles: ["Candidate"], group: "Мой путь" },
  { to: "/employer", label: "Кабинет", icon: "grid", roles: ["Employer"], group: "Найм" },
  { to: "/candidates", label: "Кандидаты", icon: "search", roles: ["Employer", "Admin"], group: "Найм" },
  { to: "/favorites", label: "Избранное", icon: "star", roles: ["Employer"], group: "Найм" },
  { to: "/evaluator", label: "Проверка", icon: "check", roles: ["Evaluator", "Admin"], group: "Оценка" },
  { to: "/admin", label: "Администрирование", icon: "trend", roles: ["Admin"], group: "Система" },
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

function Sidebar({ items, onNav }: { items: NavItem[]; onNav?: () => void }) {
  const { user, logout } = useAuth();
  const { theme, toggle } = useTheme();
  const nav = useNavigate();
  const groups = [...new Set(items.map((i) => i.group))];
  const fullName = `${user?.firstName ?? ""} ${user?.lastName ?? ""}`.trim();
  const roles = user?.roles.map((r) => roleLabel[r] ?? r).join(", ");
  return (
    <div className="mesh grain flex h-full flex-col text-[#e8efe9]">
      <div className="px-5 pb-4 pt-5"><Link to="/home" onClick={onNav} aria-label="SkillProof — главная"><Wordmark className="text-white" /></Link></div>
      <nav aria-label="Основная навигация" className="flex-1 overflow-y-auto px-3 pb-4">
        {groups.map((g) => (
          <div key={g} className="mt-5 first:mt-2">
            <div className="px-3 pb-1.5 text-[10.5px] font-semibold uppercase tracking-[.14em] text-[#6f8a7c]">{g}</div>
            {items.filter((i) => i.group === g).map((i) => (
              <NavLink key={i.to} to={i.to} onClick={onNav} className={({ isActive }) => cx(
                "group relative flex items-center gap-3 rounded-lg px-3 py-2.5 text-sm font-medium transition-all",
                isActive ? "bg-white/10 text-white" : "text-[#a9bdb1] hover:translate-x-0.5 hover:bg-white/5 hover:text-white")}>
                {({ isActive }) => (<>
                  {isActive && <span className="absolute -left-3 top-1/2 h-6 w-1 -translate-y-1/2 rounded-r bg-signal" />}
                  <Icon name={i.icon} size={18} className={isActive ? "text-signal" : "text-[#7f9a8c] group-hover:text-signal"} />{i.label}
                </>)}
              </NavLink>
            ))}
          </div>
        ))}
      </nav>
      <div className="border-t border-white/10 p-3">
        <Link to={user?.roles.includes("Candidate") ? "/profile" : "/account"} onClick={onNav} className="flex items-center gap-3 rounded-lg p-2 hover:bg-white/5">
          <Avatar name={fullName} size={38} />
          <span className="min-w-0 text-xs leading-tight"><span className="block truncate text-sm font-semibold text-white">{fullName}</span><span className="block truncate text-[#8fa89b]">{roles}</span></span>
        </Link>
        <div className="mt-1 flex items-center gap-1">
          <Link to="/account" onClick={onNav} className="flex-1 rounded-md px-2.5 py-2 text-xs text-[#a9bdb1] hover:bg-white/5 hover:text-white">Аккаунт</Link>
          <button type="button" onClick={toggle} aria-label={theme === "dark" ? "Включить светлую тему" : "Включить тёмную тему"} className="rounded-md p-2 text-[#a9bdb1] hover:bg-white/5 hover:text-white"><Icon name={theme === "dark" ? "sun" : "moon"} size={17} /></button>
          <button type="button" aria-label="Выйти" className="rounded-md p-2 text-[#a9bdb1] hover:bg-white/5 hover:text-white" onClick={async () => { await logout(); nav("/"); }}><Icon name="logout" size={17} /></button>
        </div>
      </div>
    </div>
  );
}

export default function Layout() {
  const { hasRole } = useAuth();
  const loc = useLocation();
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

  useEffect(() => { setOpen(false); window.scrollTo(0, 0); }, [loc.pathname]);
  useEffect(() => {
    if (!open) return;
    const h = (e: KeyboardEvent) => { if (e.key === "Escape") setOpen(false); };
    window.addEventListener("keydown", h);
    return () => window.removeEventListener("keydown", h);
  }, [open]);

  const items = NAV.filter((i) => !i.roles || hasRole(...i.roles));

  return (
    <div className="min-h-screen lg:pl-64">
      <a href="#main" className="sr-only focus:not-sr-only focus:fixed focus:left-3 focus:top-3 focus:z-[60] focus:rounded-md focus:bg-accent focus:px-3 focus:py-2 focus:text-on-accent">К содержимому</a>
      <aside className="fixed inset-y-0 left-0 z-40 hidden w-64 lg:block"><Sidebar items={items} /></aside>

      {open && (
        <div className="fixed inset-0 z-50 lg:hidden" role="dialog" aria-modal="true" aria-label="Меню">
          <button type="button" aria-label="Закрыть меню" className="absolute inset-0 bg-black/55" onClick={() => setOpen(false)} />
          <div className="absolute inset-y-0 left-0 w-72 max-w-[85vw] shadow-2xl" style={{ animation: "rise .22s ease-out both" }}><Sidebar items={items} onNav={() => setOpen(false)} /></div>
        </div>
      )}

      <header className="sticky top-0 z-30 border-b border-line bg-bg/85 backdrop-blur">
        <div className="mx-auto flex h-14 max-w-6xl items-center gap-3 px-4">
          <button type="button" className="rounded-md p-2 hover:bg-sunken lg:hidden" aria-label="Меню" aria-expanded={open} onClick={() => setOpen(true)}><Icon name="menu" /></button>
          <Link to="/home" className="lg:hidden" aria-label="SkillProof"><Wordmark className="text-lg" /></Link>
          <div className="ml-auto flex items-center gap-1">
            <ThemeToggle className="lg:hidden" />
            <Link to="/notifications" className="relative rounded-md p-2 text-muted hover:bg-sunken hover:text-ink" aria-label={unread ? `Уведомления, непрочитанных: ${unread}` : "Уведомления"}>
              <Icon name="bell" />
              {unread > 0 && <span className="num absolute right-0.5 top-0.5 grid h-4 min-w-4 place-items-center rounded-full bg-accent px-1 text-[10px] font-bold leading-none text-on-accent" style={{ animation: "pulse-ring 1.8s ease-out infinite" }}>{unread > 9 ? "9+" : unread}</span>}
            </Link>
          </div>
        </div>
      </header>
      <main id="main" tabIndex={-1} className="mx-auto w-full max-w-6xl px-4 py-8 outline-none sm:py-10">
        <div key={loc.pathname} className="page-enter"><Outlet /></div>
      </main>
    </div>
  );
}
