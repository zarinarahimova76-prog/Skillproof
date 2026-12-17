import { useState, type FormEvent } from "react";
import { client, unwrap } from "../api/client";
import { Alert, Badge, Button, Card, Empty, Input, Loader, PageHeader, Pager, Select } from "../components/ui";
import { useAction, useLoad } from "../lib/hooks";
import { fmtDateTime, roleLabel } from "../lib/labels";

const TABS = ["Статистика", "Пользователи", "Справочники", "Компании", "Аудит"] as const;
type Tab = (typeof TABS)[number];

function Stats() {
  const q = useLoad(() => unwrap(client.GET("/api/v1/admin/stats")), []);
  const labels: [string, string][] = [["users", "Пользователи"], ["candidates", "Кандидаты"], ["employers", "Работодатели"], ["evaluators", "Оценщики"], ["companies", "Компании"],
    ["publishedTasks", "Опубликованные задания"], ["pendingReviews", "Ожидают проверки"], ["completedAssessments", "Завершённые оценки"], ["verifiedSkills", "Подтверждённые навыки"],
    ["publishedVacancies", "Открытые вакансии"], ["jobApplications", "Отклики"]];
  return (
    <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
        {labels.map(([k, l]) => <Card key={k}><div className="text-3xl font-bold text-brand-700">{(q.data as Record<string, number> | undefined)?.[k] ?? 0}</div><div className="text-sm text-slate-600">{l}</div></Card>)}
      </div>
    </Loader>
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
    const r = await c.run(() => unwrap(client.POST("/api/v1/admin/users", { body: f })), "Сотрудник создан.");
    if (r) { setF({ ...f, email: "", password: "", firstName: "", lastName: "" }); q.reload(); }
  };

  return (
    <div className="space-y-4">
      <Card>
        <h2 className="mb-3 font-semibold">Создать оценщика / администратора</h2>
        <form onSubmit={create} className="grid gap-3 sm:grid-cols-3">
          <Input placeholder="Имя" required value={f.firstName} onChange={(e) => setF({ ...f, firstName: e.target.value })} />
          <Input placeholder="Фамилия" required value={f.lastName} onChange={(e) => setF({ ...f, lastName: e.target.value })} />
          <Select value={f.role} onChange={(v) => setF({ ...f, role: v })} options={[{ value: "Evaluator", label: "Оценщик" }, { value: "Admin", label: "Администратор" }]} />
          <Input type="email" placeholder="E-mail" required value={f.email} onChange={(e) => setF({ ...f, email: e.target.value })} />
          <Input type="password" placeholder="Пароль" required minLength={8} value={f.password} onChange={(e) => setF({ ...f, password: e.target.value })} />
          <Button type="submit" busy={c.busy}>Создать</Button>
        </form>
        {c.error && <div className="mt-2"><Alert>{c.error}</Alert></div>}{c.ok && <div className="mt-2"><Alert kind="success">{c.ok}</Alert></div>}
      </Card>
      <Card>
        <div className="mb-3 max-w-sm"><Input placeholder="Поиск по имени или e-mail" value={search} onChange={(e) => { setSearch(e.target.value); setPage(1); }} /></div>
        {a.error && <div className="mb-2"><Alert>{a.error}</Alert></div>}
        <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
          <div className="overflow-x-auto"><table className="w-full text-left text-sm">
            <thead className="text-xs text-slate-500"><tr><th className="py-2">Пользователь</th><th>Роли</th><th>Последний вход</th><th>Статус</th><th /></tr></thead>
            <tbody>{q.data?.items.map((u) => (
              <tr key={u.id} className="border-t border-slate-100">
                <td className="py-2"><div className="font-medium">{u.firstName} {u.lastName}</div><div className="text-xs text-slate-500">{u.email}</div></td>
                <td>{u.roles.map((r) => roleLabel[r] ?? r).join(", ")}</td><td>{fmtDateTime(u.lastLoginAt)}</td>
                <td>{u.isActive ? <Badge tone="green">активен</Badge> : <Badge tone="red">заблокирован</Badge>}</td>
                <td className="text-right"><Button variant="ghost" onClick={async () => { await a.run(() => unwrap(client.PUT("/api/v1/admin/users/{id}/active", { params: { path: { id: u.id } }, body: { isActive: !u.isActive } }))); q.reload(); }}>{u.isActive ? "Заблокировать" : "Разблокировать"}</Button></td>
              </tr>))}</tbody></table></div>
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
  const reloadAll = () => { cats.reload(); skills.reload(); profs.reload(); };
  const catOpts = (cats.data ?? []).map((c) => ({ value: c.id, label: c.name ?? "" }));

  return (
    <div className="grid gap-4 lg:grid-cols-3">
      {a.error && <div className="lg:col-span-3"><Alert>{a.error}</Alert></div>}
      <Card>
        <h2 className="mb-3 font-semibold">Категории</h2>
        <ul className="mb-3 space-y-1 text-sm">{(cats.data ?? []).map((c) => (
          <li key={c.id} className="flex justify-between"><span>{c.name} <span className="text-slate-400">({c.skillsCount})</span></span>
            <button className="text-red-600 hover:underline" onClick={async () => { if (confirm("Удалить категорию?")) { await a.run(() => unwrap(client.DELETE("/api/v1/skill-categories/{id}", { params: { path: { id: c.id } } }))); reloadAll(); } }}>удалить</button></li>))}</ul>
        <div className="flex gap-2"><Input placeholder="Новая категория" value={cat} onChange={(e) => setCat(e.target.value)} />
          <Button disabled={!cat.trim()} onClick={async () => { await a.run(() => unwrap(client.POST("/api/v1/skill-categories", { body: { name: cat, description: null } }))); setCat(""); reloadAll(); }}>+</Button></div>
      </Card>
      <Card>
        <h2 className="mb-3 font-semibold">Навыки</h2>
        <ul className="mb-3 max-h-64 space-y-1 overflow-auto text-sm">{(skills.data?.items ?? []).map((s) => (
          <li key={s.id} className="flex justify-between"><span>{s.name} <span className="text-slate-400">· {s.categoryName}</span>{!s.isActive && <Badge tone="red">выкл.</Badge>}</span>
            <button className="text-red-600 hover:underline" onClick={async () => { await a.run(() => unwrap(client.DELETE("/api/v1/skills/{id}", { params: { path: { id: s.id } } }))); reloadAll(); }}>удалить</button></li>))}</ul>
        <div className="space-y-2"><Input placeholder="Название навыка" value={skill.name} onChange={(e) => setSkill({ ...skill, name: e.target.value })} />
          <Select value={skill.categoryId} onChange={(v) => setSkill({ ...skill, categoryId: v })} placeholder="Категория" options={catOpts} />
          <Button disabled={!skill.name.trim() || !skill.categoryId} onClick={async () => { await a.run(() => unwrap(client.POST("/api/v1/skills", { body: { name: skill.name, description: null, categoryId: skill.categoryId } }))); setSkill({ ...skill, name: "" }); reloadAll(); }}>Добавить навык</Button></div>
      </Card>
      <Card>
        <h2 className="mb-3 font-semibold">Профессии</h2>
        <ul className="mb-3 space-y-1 text-sm">{(profs.data ?? []).map((p) => (
          <li key={p.id} className="flex justify-between"><span>{p.name}</span>
            <button className="text-red-600 hover:underline" onClick={async () => { await a.run(() => unwrap(client.DELETE("/api/v1/professions/{id}", { params: { path: { id: p.id } } }))); reloadAll(); }}>удалить</button></li>))}</ul>
        <div className="flex gap-2"><Input placeholder="Новая профессия" value={prof} onChange={(e) => setProf(e.target.value)} />
          <Button disabled={!prof.trim()} onClick={async () => { await a.run(() => unwrap(client.POST("/api/v1/professions", { body: { name: prof, description: null } }))); setProf(""); reloadAll(); }}>+</Button></div>
      </Card>
    </div>
  );
}

function Companies() {
  const [page, setPage] = useState(1);
  const q = useLoad(() => unwrap(client.GET("/api/v1/companies", { params: { query: { Page: page, PageSize: 10 } } })), [page]);
  const a = useAction();
  return (
    <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
      {a.error && <Alert>{a.error}</Alert>}
      {q.data?.items.length === 0 ? <Empty>Компаний пока нет</Empty> : (
        <div className="space-y-2">{q.data?.items.map((c) => (
          <Card key={c.id}><div className="flex flex-wrap items-center justify-between gap-2">
            <div><div className="font-semibold">{c.name} {c.isVerified && <Badge tone="green">проверена</Badge>}</div><div className="text-sm text-slate-600">{[c.industry, c.location].filter(Boolean).join(" · ")}</div></div>
            <Button variant={c.isVerified ? "secondary" : "primary"} onClick={async () => { await a.run(() => unwrap(client.PUT("/api/v1/companies/{id}/verification", { params: { path: { id: c.id } }, body: { isVerified: !c.isVerified } }))); q.reload(); }}>{c.isVerified ? "Снять проверку" : "Подтвердить компанию"}</Button>
          </div></Card>))}</div>)}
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
      <div className="mb-3 max-w-sm"><Input placeholder="Фильтр по действию, например auth.login" value={action} onChange={(e) => { setAction(e.target.value); setPage(1); }} /></div>
      <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
        <div className="overflow-x-auto"><table className="w-full text-left text-sm">
          <thead className="text-xs text-slate-500"><tr><th className="py-2">Время</th><th>Действие</th><th>Сущность</th><th>Детали</th><th>IP</th></tr></thead>
          <tbody>{q.data?.items.map((l) => (<tr key={l.id} className="border-t border-slate-100"><td className="whitespace-nowrap py-1.5">{fmtDateTime(l.createdAt)}</td><td className="font-mono text-xs">{l.action}</td><td>{l.entityType}</td><td className="max-w-xs truncate">{l.details}</td><td>{l.ipAddress}</td></tr>))}</tbody></table></div>
        {q.data && <Pager page={q.data.page} totalPages={q.data.totalPages} onPage={setPage} />}
      </Loader>
    </Card>
  );
}

export function AdminPage() {
  const [tab, setTab] = useState<Tab>("Статистика");
  return (
    <div>
      <PageHeader title="Администрирование" />
      <div className="mb-5 flex flex-wrap gap-1 rounded-lg bg-slate-100 p-1" role="tablist">
        {TABS.map((t) => <button key={t} role="tab" aria-selected={tab === t} onClick={() => setTab(t)} className={`rounded-md px-4 py-1.5 text-sm font-medium ${tab === t ? "bg-white shadow-sm" : "text-slate-600"}`}>{t}</button>)}
      </div>
      {tab === "Статистика" && <Stats />}{tab === "Пользователи" && <Users />}{tab === "Справочники" && <Catalog />}{tab === "Компании" && <Companies />}{tab === "Аудит" && <Audit />}
    </div>
  );
}
