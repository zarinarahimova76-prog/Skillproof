import { useState, type FormEvent, type ReactNode } from "react";
import { client, unwrap } from "../api/client";
import { Icon } from "../components/Icon";
import { Alert, Badge, Button, Card, Confirm, Empty, Input, Loader, PageHeader, Pager, SectionTitle, Select, Stat, Tabs } from "../components/ui";
import { useAction, useLoad } from "../lib/hooks";
import { fmtDateTime, roleLabel } from "../lib/labels";

type Tab = "stats" | "users" | "catalog" | "companies" | "audit";

const GROUPS: { title: string; items: [string, string][] }[] = [
  { title: "Люди", items: [["users", "Пользователей"], ["candidates", "Кандидатов"], ["employers", "Работодателей"], ["evaluators", "Оценщиков"]] },
  { title: "Подтверждение навыков", items: [["publishedTasks", "Опубликованных заданий"], ["pendingReviews", "Ждут проверки"], ["completedAssessments", "Завершённых оценок"], ["verifiedSkills", "Подтверждённых навыков"]] },
  { title: "Рынок труда", items: [["companies", "Компаний"], ["publishedVacancies", "Открытых вакансий"], ["jobApplications", "Откликов"]] },
];

function Stats() {
  const q = useLoad(() => unwrap(client.GET("/api/v1/admin/stats")), []);
  return (
    <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
      <div className="space-y-8">
        {GROUPS.map((g) => (
          <section key={g.title}>
            <h2 className="eyebrow mb-3">{g.title}</h2>
            <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
              {g.items.map(([k, l]) => <Stat key={k} value={(q.data as Record<string, number> | undefined)?.[k] ?? 0} label={l} />)}
            </div>
          </section>
        ))}
      </div>
    </Loader>
  );
}

function Table({ head, children }: { head: string[]; children: ReactNode }) {
  return (
    <div className="overflow-x-auto">
      <table className="w-full text-left text-sm">
        <thead><tr className="border-b border-line">{head.map((h, i) => <th key={i} scope="col" className="eyebrow whitespace-nowrap px-3 py-2.5">{h}</th>)}</tr></thead>
        <tbody className="divide-y divide-line">{children}</tbody>
      </table>
    </div>
  );
}

function Users() {
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState("");
  const q = useLoad(() => unwrap(client.GET("/api/v1/admin/users", { params: { query: { Page: page, PageSize: 10, Search: search || undefined } } })), [page, search]);
  const a = useAction();
  const c = useAction();
  const [f, setF] = useState({ email: "", password: "", firstName: "", lastName: "", role: "Evaluator" });

  const create = async (e: FormEvent) => {
    e.preventDefault();
    const r = await c.run(() => unwrap(client.POST("/api/v1/admin/users", { body: f })), "Сотрудник создан");
    if (r) { setF({ ...f, email: "", password: "", firstName: "", lastName: "" }); q.reload(); }
  };

  return (
    <div className="space-y-6">
      <Card>
        <SectionTitle>Создать оценщика или администратора</SectionTitle>
        <form onSubmit={create} className="grid gap-3 sm:grid-cols-3">
          <Input placeholder="Имя" aria-label="Имя" required value={f.firstName} onChange={(e) => setF({ ...f, firstName: e.target.value })} />
          <Input placeholder="Фамилия" aria-label="Фамилия" required value={f.lastName} onChange={(e) => setF({ ...f, lastName: e.target.value })} />
          <Select aria-label="Роль" value={f.role} onChange={(v) => setF({ ...f, role: v })} options={[{ value: "Evaluator", label: "Оценщик" }, { value: "Admin", label: "Администратор" }]} />
          <Input type="email" placeholder="E-mail" aria-label="E-mail" required value={f.email} onChange={(e) => setF({ ...f, email: e.target.value })} />
          <Input type="password" placeholder="Пароль" aria-label="Пароль" required minLength={8} value={f.password} onChange={(e) => setF({ ...f, password: e.target.value })} />
          <Button type="submit" busy={c.busy}>Создать</Button>
        </form>
        {c.error && <div className="mt-3"><Alert>{c.error}</Alert></div>}
      </Card>
      <Card>
        <div className="mb-4 max-w-sm"><Input type="search" aria-label="Поиск" placeholder="Поиск по имени или e-mail" value={search} onChange={(e) => { setSearch(e.target.value); setPage(1); }} /></div>
        {a.error && <div className="mb-3"><Alert>{a.error}</Alert></div>}
        <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
          {q.data?.items.length === 0 ? <Empty icon="search">Никого не нашли.</Empty> : (
            <Table head={["Пользователь", "Роли", "Последний вход", "Статус", ""]}>
              {q.data?.items.map((u) => (
                <tr key={u.id}>
                  <td className="px-3 py-3"><div className="font-medium">{u.firstName} {u.lastName}</div><div className="text-xs text-muted">{u.email}</div></td>
                  <td className="px-3">{u.roles.map((r) => roleLabel[r] ?? r).join(", ")}</td>
                  <td className="whitespace-nowrap px-3 text-muted">{fmtDateTime(u.lastLoginAt)}</td>
                  <td className="px-3">{u.isActive ? <Badge tone="green">активен</Badge> : <Badge tone="red">заблокирован</Badge>}</td>
                  <td className="px-3 text-right"><Button variant="ghost" onClick={async () => { await a.run(() => unwrap(client.PUT("/api/v1/admin/users/{id}/active", { params: { path: { id: u.id } }, body: { isActive: !u.isActive } })), u.isActive ? "Пользователь заблокирован" : "Пользователь разблокирован"); q.reload(); }}>{u.isActive ? "Заблокировать" : "Разблокировать"}</Button></td>
                </tr>
              ))}
            </Table>
          )}
          {q.data && <Pager page={q.data.page} totalPages={q.data.totalPages} onPage={setPage} />}
        </Loader>
      </Card>
    </div>
  );
}

function Catalog() {
  const cats = useLoad(() => unwrap(client.GET("/api/v1/skill-categories")), []);
  const skills = useLoad(() => unwrap(client.GET("/api/v1/skills", { params: { query: { PageSize: 100, IncludeInactive: true } } })), []);
  const profs = useLoad(() => unwrap(client.GET("/api/v1/professions", { params: { query: { includeInactive: true } } })), []);
  const a = useAction();
  const [cat, setCat] = useState("");
  const [skill, setSkill] = useState({ name: "", categoryId: "" });
  const [prof, setProf] = useState("");
  const [del, setDel] = useState<{ label: string; run: () => Promise<unknown> } | null>(null);
  const reloadAll = () => { cats.reload(); skills.reload(); profs.reload(); };
  const catOpts = (cats.data ?? []).map((c) => ({ value: c.id, label: c.name ?? "" }));
  const Remove = ({ label, run }: { label: string; run: () => Promise<unknown> }) => (
    <button type="button" aria-label={`Удалить: ${label}`} className="rounded p-1 text-muted hover:text-danger" onClick={() => setDel({ label, run })}><Icon name="trash" size={15} /></button>
  );

  return (
    <div className="grid gap-5 lg:grid-cols-3">
      {a.error && <div className="lg:col-span-3"><Alert>{a.error}</Alert></div>}
      <Card>
        <SectionTitle>Категории</SectionTitle>
        <ul className="mb-4 divide-y divide-line text-sm">{(cats.data ?? []).map((c) => (
          <li key={c.id} className="flex items-center justify-between py-2"><span>{c.name} <span className="text-muted">({c.skillsCount})</span></span>
            <Remove label={c.name ?? ""} run={() => unwrap(client.DELETE("/api/v1/skill-categories/{id}", { params: { path: { id: c.id } } }))} /></li>))}</ul>
        <div className="flex gap-2"><Input aria-label="Новая категория" placeholder="Новая категория" value={cat} onChange={(e) => setCat(e.target.value)} />
          <Button aria-label="Добавить категорию" disabled={!cat.trim()} onClick={async () => { await a.run(() => unwrap(client.POST("/api/v1/skill-categories", { body: { name: cat, description: null } })), "Категория добавлена"); setCat(""); reloadAll(); }}><Icon name="plus" size={16} /></Button></div>
      </Card>
      <Card>
        <SectionTitle>Навыки</SectionTitle>
        <ul className="mb-4 max-h-72 divide-y divide-line overflow-auto text-sm">{(skills.data?.items ?? []).map((s) => (
          <li key={s.id} className="flex items-center justify-between gap-2 py-2"><span className="min-w-0">{s.name} <span className="text-muted">· {s.categoryName}</span> {!s.isActive && <Badge tone="red">выкл.</Badge>}</span>
            <Remove label={s.name ?? ""} run={() => unwrap(client.DELETE("/api/v1/skills/{id}", { params: { path: { id: s.id } } }))} /></li>))}</ul>
        <div className="space-y-2"><Input aria-label="Название навыка" placeholder="Название навыка" value={skill.name} onChange={(e) => setSkill({ ...skill, name: e.target.value })} />
          <Select aria-label="Категория" value={skill.categoryId} onChange={(v) => setSkill({ ...skill, categoryId: v })} placeholder="Категория" options={catOpts} />
          <Button disabled={!skill.name.trim() || !skill.categoryId} onClick={async () => { await a.run(() => unwrap(client.POST("/api/v1/skills", { body: { name: skill.name, description: null, categoryId: skill.categoryId } })), "Навык добавлен"); setSkill({ ...skill, name: "" }); reloadAll(); }}>Добавить навык</Button></div>
      </Card>
      <Card>
        <SectionTitle>Профессии</SectionTitle>
        <ul className="mb-4 divide-y divide-line text-sm">{(profs.data ?? []).map((p) => (
          <li key={p.id} className="flex items-center justify-between py-2"><span>{p.name}</span>
            <Remove label={p.name ?? ""} run={() => unwrap(client.DELETE("/api/v1/professions/{id}", { params: { path: { id: p.id } } }))} /></li>))}</ul>
        <div className="flex gap-2"><Input aria-label="Новая профессия" placeholder="Новая профессия" value={prof} onChange={(e) => setProf(e.target.value)} />
          <Button aria-label="Добавить профессию" disabled={!prof.trim()} onClick={async () => { await a.run(() => unwrap(client.POST("/api/v1/professions", { body: { name: prof, description: null } })), "Профессия добавлена"); setProf(""); reloadAll(); }}><Icon name="plus" size={16} /></Button></div>
      </Card>
      <Confirm open={!!del} busy={a.busy} title="Удалить запись?" confirmLabel="Удалить" onClose={() => setDel(null)}
        text={<>Запись «{del?.label}» будет удалена. Если на неё есть ссылки, сервер может отказать.</>}
        onConfirm={async () => { if (del) { await a.run(del.run, "Запись удалена"); setDel(null); reloadAll(); } }} />
    </div>
  );
}

function Companies() {
  const [page, setPage] = useState(1);
  const q = useLoad(() => unwrap(client.GET("/api/v1/companies", { params: { query: { Page: page, PageSize: 10 } } })), [page]);
  const a = useAction();
  return (
    <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
      {a.error && <div className="mb-3"><Alert>{a.error}</Alert></div>}
      {q.data?.items.length === 0 ? <Empty icon="briefcase">Компаний пока нет.</Empty> : (
        <ul className="space-y-2.5">{q.data?.items.map((c) => (
          <li key={c.id} className="flex flex-wrap items-center justify-between gap-3 rounded-lg border border-line bg-surface p-4">
            <div><div className="font-serif text-lg font-semibold">{c.name} {c.isVerified && <Badge tone="green">проверена</Badge>}</div><div className="text-sm text-muted">{[c.industry, c.location].filter(Boolean).join(" · ") || "Без описания"}</div></div>
            <Button variant={c.isVerified ? "secondary" : "primary"} onClick={async () => { await a.run(() => unwrap(client.PUT("/api/v1/companies/{id}/verification", { params: { path: { id: c.id } }, body: { isVerified: !c.isVerified } })), c.isVerified ? "Проверка снята" : "Компания подтверждена"); q.reload(); }}>{c.isVerified ? "Снять проверку" : "Подтвердить компанию"}</Button>
          </li>))}</ul>)}
      {q.data && <Pager page={q.data.page} totalPages={q.data.totalPages} onPage={setPage} />}
    </Loader>
  );
}

function Audit() {
  const [page, setPage] = useState(1);
  const [action, setAction] = useState("");
  const q = useLoad(() => unwrap(client.GET("/api/v1/admin/audit-logs", { params: { query: { Page: page, PageSize: 20, Action: action || undefined } } })), [page, action]);
  return (
    <Card>
      <div className="mb-4 max-w-sm"><Input type="search" aria-label="Фильтр" placeholder="Действие, например auth.login" value={action} onChange={(e) => { setAction(e.target.value); setPage(1); }} /></div>
      <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
        {q.data?.items.length === 0 ? <Empty icon="clock">Записей нет.</Empty> : (
          <Table head={["Время", "Действие", "Сущность", "Детали", "IP"]}>
            {q.data?.items.map((l) => (
              <tr key={l.id}><td className="whitespace-nowrap px-3 py-2.5 text-muted">{fmtDateTime(l.createdAt)}</td><td className="px-3 font-mono text-xs">{l.action}</td><td className="px-3">{l.entityType}</td><td className="max-w-xs truncate px-3 text-muted">{l.details}</td><td className="px-3 text-muted">{l.ipAddress}</td></tr>
            ))}
          </Table>
        )}
        {q.data && <Pager page={q.data.page} totalPages={q.data.totalPages} onPage={setPage} />}
      </Loader>
    </Card>
  );
}

export function AdminPage() {
  const [tab, setTab] = useState<Tab>("stats");
  return (
    <div>
      <PageHeader eyebrow="Администратор" title="Администрирование" subtitle="Пользователи, справочники и журнал действий." />
      <Tabs label="Разделы" value={tab} onChange={setTab} tabs={[
        { id: "stats", label: "Статистика" }, { id: "users", label: "Пользователи" }, { id: "catalog", label: "Справочники" }, { id: "companies", label: "Компании" }, { id: "audit", label: "Аудит" }]} />
      <div role="tabpanel">
        {tab === "stats" && <Stats />}{tab === "users" && <Users />}{tab === "catalog" && <Catalog />}{tab === "companies" && <Companies />}{tab === "audit" && <Audit />}
      </div>
    </div>
  );
}
