import { useState, type FormEvent } from "react";
import { Link, useParams } from "react-router-dom";
import { client, unwrap, type Schemas } from "../api/client";
import { useAiEnabled } from "../components/AiStatus";
import { AiNote, Alert, Badge, Button, Card, Empty, Field, Input, Loader, PageHeader, Pager, Select, Textarea } from "../components/ui";
import { useAction, useLoad } from "../lib/hooks";
import { applicationStatusLabel, employmentLabel, fmtDate, options, seniorityLabel, skillLevelLabel, vacancyStatusLabel, workFormatLabel } from "../lib/labels";
import { appTone } from "./VacanciesPages";

type Vacancy = Schemas["Vacancies.VacancyDto"];

function VacancyForm({ initial, companyId, onSaved, submitLabel }: { initial?: Vacancy; companyId?: string; onSaved: () => void; submitLabel: string }) {
  const a = useAction();
  const skills = useLoad(() => unwrap(client.GET("/api/v1/skills", { params: { query: { PageSize: 100 } } })), []);
  const [f, setF] = useState({
    title: initial?.title ?? "", description: initial?.description ?? "", requirements: initial?.requirements ?? "",
    seniority: initial?.seniority ?? ("Middle" as Schemas["Enums.SeniorityLevel"]), workFormat: initial?.workFormat ?? ("Remote" as Schemas["Enums.WorkFormat"]),
    employmentType: initial?.employmentType ?? ("FullTime" as Schemas["Enums.EmploymentType"]), location: initial?.location ?? "",
    salaryMin: initial?.salaryMin?.toString() ?? "", salaryMax: initial?.salaryMax?.toString() ?? "", salaryCurrency: initial?.salaryCurrency ?? "USD",
  });
  const [sel, setSel] = useState<Record<string, { required: boolean; level: Schemas["Enums.SkillLevel"] | "" }>>(
    Object.fromEntries((initial?.skills ?? []).map((s) => [s.skillId, { required: s.isRequired, level: s.minLevel ?? "" }])));
  const set = (k: keyof typeof f) => (e: { target: { value: string } }) => setF({ ...f, [k]: e.target.value });

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    const hasSalary = f.salaryMin !== "" || f.salaryMax !== "";
    const body = {
      title: f.title, description: f.description, requirements: f.requirements || null, professionId: null,
      seniority: f.seniority, workFormat: f.workFormat, employmentType: f.employmentType, location: f.location || null,
      salaryMin: f.salaryMin ? Number(f.salaryMin) : null, salaryMax: f.salaryMax ? Number(f.salaryMax) : null,
      salaryCurrency: hasSalary ? f.salaryCurrency : null,
      skills: Object.entries(sel).map(([skillId, s]) => ({ skillId, isRequired: s.required, minLevel: (s.level || null) as Schemas["Enums.SkillLevel"] })),
    };
    await a.run(async () => {
      if (initial) await unwrap(client.PUT("/api/v1/vacancies/{id}", { params: { path: { id: initial.id } }, body }));
      else await unwrap(client.POST("/api/v1/vacancies", { body: { ...body, companyId: companyId! } }));
      onSaved();
    }, initial ? "Вакансия сохранена." : "Вакансия создана как черновик.");
  };

  return (
    <form onSubmit={submit} className="space-y-3">
      {a.error && <Alert>{a.error}</Alert>}{a.ok && <Alert kind="success">{a.ok}</Alert>}
      <Field label="Должность"><Input required maxLength={200} value={f.title} onChange={set("title")} /></Field>
      <Field label="Описание"><Textarea required rows={5} value={f.description} onChange={set("description")} /></Field>
      <Field label="Требования"><Textarea rows={3} value={f.requirements} onChange={set("requirements")} /></Field>
      <div className="grid gap-3 sm:grid-cols-3">
        <Field label="Уровень"><Select value={f.seniority} onChange={(v) => v && setF({ ...f, seniority: v })} options={options(seniorityLabel)} /></Field>
        <Field label="Формат"><Select value={f.workFormat} onChange={(v) => v && setF({ ...f, workFormat: v })} options={options(workFormatLabel)} /></Field>
        <Field label="Занятость"><Select value={f.employmentType} onChange={(v) => v && setF({ ...f, employmentType: v })} options={options(employmentLabel)} /></Field>
        <Field label="Локация"><Input value={f.location} onChange={set("location")} /></Field>
        <Field label="Зарплата от / до">
          <div className="grid grid-cols-2 gap-2"><Input type="number" min={0} value={f.salaryMin} onChange={set("salaryMin")} /><Input type="number" min={0} value={f.salaryMax} onChange={set("salaryMax")} /></div>
        </Field>
        <Field label="Валюта"><Input maxLength={3} value={f.salaryCurrency} onChange={(e) => setF({ ...f, salaryCurrency: e.target.value.toUpperCase() })} /></Field>
      </div>
      <fieldset>
        <legend className="mb-1 text-sm font-medium text-slate-700">Требуемые навыки</legend>
        <div className="grid max-h-56 gap-1 overflow-auto rounded-lg border border-slate-200 p-2 sm:grid-cols-2">
          {(skills.data?.items ?? []).map((s) => {
            const cur = sel[s.id];
            return (
              <div key={s.id} className="flex items-center gap-2 text-sm">
                <input type="checkbox" id={`sk-${s.id}`} checked={!!cur} onChange={(e) => setSel((p) => { const n = { ...p }; if (e.target.checked) n[s.id] = { required: true, level: "" }; else delete n[s.id]; return n; })} />
                <label htmlFor={`sk-${s.id}`} className="flex-1">{s.name}</label>
                {cur && <>
                  <select aria-label="Минимальный уровень" className="rounded border border-slate-300 text-xs" value={cur.level} onChange={(e) => setSel({ ...sel, [s.id]: { ...cur, level: e.target.value as never } })}>
                    <option value="">любой</option>{options(skillLevelLabel).map((o) => <option key={o.value} value={o.value}>{`от ${o.label}`}</option>)}</select>
                  <label className="text-xs"><input type="checkbox" checked={cur.required} onChange={(e) => setSel({ ...sel, [s.id]: { ...cur, required: e.target.checked } })} /> обяз.</label>
                </>}
              </div>
            );
          })}
        </div>
      </fieldset>
      <Button type="submit" busy={a.busy}>{submitLabel}</Button>
    </form>
  );
}

function CompanyCreate({ onCreated }: { onCreated: () => void }) {
  const a = useAction();
  const [f, setF] = useState({ name: "", industry: "", location: "", website: "", description: "" });
  const submit = async (e: FormEvent) => {
    e.preventDefault();
    await a.run(async () => {
      await unwrap(client.POST("/api/v1/companies", { body: { name: f.name, industry: f.industry || null, location: f.location || null, website: f.website || null, description: f.description || null, employeesCount: null } }));
      onCreated();
    });
  };
  return (
    <Card>
      <h2 className="mb-1 font-semibold">Создайте компанию</h2>
      <p className="mb-3 text-sm text-slate-600">Вакансии публикуются от имени компании.</p>
      <form onSubmit={submit} className="space-y-3">
        {a.error && <Alert>{a.error}</Alert>}
        <div className="grid gap-3 sm:grid-cols-2">
          <Field label="Название"><Input required value={f.name} onChange={(e) => setF({ ...f, name: e.target.value })} /></Field>
          <Field label="Отрасль"><Input value={f.industry} onChange={(e) => setF({ ...f, industry: e.target.value })} /></Field>
          <Field label="Город"><Input value={f.location} onChange={(e) => setF({ ...f, location: e.target.value })} /></Field>
          <Field label="Сайт"><Input type="url" value={f.website} onChange={(e) => setF({ ...f, website: e.target.value })} /></Field>
        </div>
        <Field label="О компании"><Textarea rows={3} value={f.description} onChange={(e) => setF({ ...f, description: e.target.value })} /></Field>
        <Button type="submit" busy={a.busy}>Создать компанию</Button>
      </form>
    </Card>
  );
}

export function EmployerPage() {
  const me = useLoad(() => unwrap(client.GET("/api/v1/employers/me")), []);
  const [page, setPage] = useState(1);
  const vac = useLoad(() => unwrap(client.GET("/api/v1/vacancies/mine", { params: { query: { Page: page, PageSize: 10 } } })), [page]);
  const [creating, setCreating] = useState(false);
  const [companyId, setCompanyId] = useState("");
  const companies = me.data?.companies ?? [];
  const cid = companyId || companies[0]?.companyId;

  return (
    <div className="mx-auto max-w-4xl space-y-5">
      <PageHeader title="Кабинет работодателя" subtitle={me.data ? `${me.data.firstName} ${me.data.lastName}` : undefined}
        actions={companies.length > 0 ? <Button onClick={() => setCreating((c) => !c)}>{creating ? "Скрыть форму" : "+ Новая вакансия"}</Button> : undefined} />
      <Loader loading={me.loading} error={me.error} onRetry={me.reload}>
        {companies.length === 0 ? <CompanyCreate onCreated={me.reload} /> : (
          <>
            <Card>
              <h2 className="mb-2 font-semibold">Мои компании</h2>
              <div className="flex flex-wrap gap-2">{companies.map((c) => <Badge key={c.companyId} tone="blue">{c.companyName} · {c.role}</Badge>)}</div>
            </Card>
            {creating && (
              <Card>
                <h2 className="mb-3 font-semibold">Новая вакансия</h2>
                {companies.length > 1 && <div className="mb-3 max-w-xs"><Field label="Компания"><Select value={cid} onChange={setCompanyId} options={companies.map((c) => ({ value: c.companyId, label: c.companyName ?? "" }))} /></Field></div>}
                <VacancyForm companyId={cid} submitLabel="Создать черновик" onSaved={() => { setCreating(false); vac.reload(); }} />
              </Card>
            )}
          </>
        )}
      </Loader>
      <section>
        <h2 className="mb-3 text-lg font-semibold">Мои вакансии</h2>
        <Loader loading={vac.loading} error={vac.error} onRetry={vac.reload}>
          {vac.data?.items.length === 0 ? <Empty>Вакансий пока нет</Empty> : (
            <div className="space-y-2">
              {vac.data?.items.map((v) => (
                <Link key={v.id} to={`/employer/vacancies/${v.id}`}>
                  <Card className="mb-2 transition hover:border-brand-500">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <div><div className="font-semibold">{v.title}</div><div className="text-xs text-slate-500">{v.companyName} · {fmtDate(v.publishedAt)}</div></div>
                      <div className="flex items-center gap-2"><Badge>{`Откликов: ${v.applicationsCount ?? 0}`}</Badge><Badge tone={v.status === "Published" ? "green" : "slate"}>{vacancyStatusLabel[v.status]}</Badge></div>
                    </div>
                  </Card>
                </Link>
              ))}
            </div>
          )}
          {vac.data && <Pager page={vac.data.page} totalPages={vac.data.totalPages} onPage={setPage} />}
        </Loader>
      </section>
    </div>
  );
}

function AiMatch({ vacancyId }: { vacancyId: string }) {
  const enabled = useAiEnabled();
  const a = useAction();
  const [res, setRes] = useState<Schemas["Ai.AiCandidateMatchResultDto"] | null>(null);
  return (
    <Card className="border-violet-200 bg-gradient-to-br from-violet-50 to-white">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div><h2 className="font-semibold">✨ AI-подбор кандидатов</h2><p className="text-sm text-slate-600">Ранжирование по подтверждённым навыкам с коротким объяснением</p></div>
        <Button variant="ai" busy={a.busy} disabled={!enabled} onClick={async () => setRes((await a.run(() => unwrap(client.POST("/api/v1/ai/vacancies/{vacancyId}/match-candidates", { params: { path: { vacancyId } } })))) ?? null)}>Подобрать кандидатов</Button>
      </div>
      {!enabled && <p className="mt-2 text-xs text-slate-500">AI-функции отключены: на сервере не задан ключ ANTHROPIC_API_KEY.</p>}
      {a.error && <div className="mt-3"><Alert>{a.error}</Alert></div>}
      {res && (
        <div className="mt-3 space-y-2">
          {res.matches.length === 0 ? <p className="text-sm text-slate-600">{res.notice}</p> : res.matches.map((m) => (
            <div key={m.candidateProfileId} className="flex flex-wrap items-start justify-between gap-2 rounded-lg border border-violet-100 bg-white p-3 text-sm">
              <div><div className="font-medium">#{m.rank} <Link className="text-brand-700 underline" to={`/candidates/${m.candidateProfileId}`}>{m.candidateName}</Link></div>
                {m.headline && <div className="text-slate-500">{m.headline}</div>}<div className="mt-1 text-slate-700">{m.reason}</div></div>
              <Badge tone={m.matchScore >= 75 ? "green" : m.matchScore >= 50 ? "blue" : "amber"}>{m.matchScore}% соответствие</Badge>
            </div>
          ))}
          <p className="text-xs text-slate-500">Рассмотрено кандидатов: {res.considered}</p>
          <AiNote>{res.notice}</AiNote>
        </div>
      )}
    </Card>
  );
}

function ApplicationRow({ a, onChanged }: { a: Schemas["Applications.ApplicationDto"]; onChanged: () => void }) {
  const act = useAction();
  const [status, setStatus] = useState<Schemas["Enums.ApplicationStatus"]>(a.status);
  const [note, setNote] = useState(a.employerNote ?? "");
  const statuses = options(applicationStatusLabel).filter((o) => o.value !== "Withdrawn" && o.value !== "Pending");
  const final = ["Withdrawn", "Accepted", "Rejected"].includes(a.status);
  return (
    <Card>
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div>
          <Link className="font-semibold text-brand-700 underline" to={`/candidates/${a.candidateProfileId}`}>{a.candidateName}</Link>
          <div className="text-xs text-slate-500">Отклик {fmtDate(a.appliedAt)} · подтверждённых навыков: {a.candidateVerifiedSkillsCount} · балл {Math.round(a.candidateVerifiedScore)}%</div>
        </div>
        <Badge tone={appTone(a.status)}>{applicationStatusLabel[a.status]}</Badge>
      </div>
      {a.coverLetter && <p className="mt-2 whitespace-pre-wrap rounded-lg bg-slate-50 p-2 text-sm">{a.coverLetter}</p>}
      {!final && (
        <div className="mt-3 grid gap-2 sm:grid-cols-[12rem_1fr_auto]">
          <Select value={status} onChange={(v) => v && setStatus(v)} options={statuses} />
          <Input placeholder="Комментарий кандидату" value={note} onChange={(e) => setNote(e.target.value)} />
          <Button busy={act.busy} disabled={status === a.status && note === (a.employerNote ?? "")}
            onClick={() => act.run(async () => { await unwrap(client.PUT("/api/v1/applications/{id}/status", { params: { path: { id: a.id } }, body: { status, note: note || null } })); onChanged(); })}>Сменить статус</Button>
        </div>
      )}
      {act.error && <div className="mt-2"><Alert>{act.error}</Alert></div>}
    </Card>
  );
}

export function VacancyManagePage() {
  const { id = "" } = useParams();
  const v = useLoad(() => unwrap(client.GET("/api/v1/vacancies/{id}", { params: { path: { id } } })), [id]);
  const [page, setPage] = useState(1);
  const apps = useLoad(() => unwrap(client.GET("/api/v1/vacancies/{id}/applications", { params: { path: { id }, query: { Page: page, PageSize: 10 } } })), [id, page]);
  const [editing, setEditing] = useState(false);
  const a = useAction();
  const vac = v.data;

  const change = (kind: "publish" | "close" | "archive") => {
    const path = kind === "publish" ? "/api/v1/vacancies/{id}/publish" : kind === "close" ? "/api/v1/vacancies/{id}/close" : "/api/v1/vacancies/{id}/archive";
    return a.run(async () => { await unwrap(client.POST(path, { params: { path: { id } } })); v.reload(); });
  };

  return (
    <div className="mx-auto max-w-4xl space-y-5">
      <Loader loading={v.loading} error={v.error} onRetry={v.reload}>
        {vac && (<>
          <PageHeader title={vac.title ?? ""} subtitle={vac.companyName ?? ""} actions={<>
            <Badge tone={vac.status === "Published" ? "green" : "slate"}>{vacancyStatusLabel[vac.status]}</Badge>
            <Link className="text-sm text-brand-700 underline" to={`/vacancies/${vac.id}`}>Публичная страница</Link></>} />
          {a.error && <Alert>{a.error}</Alert>}
          <div className="flex flex-wrap gap-2">
            {vac.status === "Draft" && <Button onClick={() => change("publish")} busy={a.busy}>Опубликовать</Button>}
            {vac.status === "Published" && <Button variant="secondary" onClick={() => change("close")} busy={a.busy}>Закрыть набор</Button>}
            {vac.status !== "Archived" && vac.status !== "Published" && <Button variant="secondary" onClick={() => change("archive")} busy={a.busy}>В архив</Button>}
            {vac.status !== "Archived" && <Button variant="secondary" onClick={() => setEditing((e) => !e)}>{editing ? "Отмена" : "Редактировать"}</Button>}
          </div>
          {editing && <Card><VacancyForm initial={vac} submitLabel="Сохранить" onSaved={() => { setEditing(false); v.reload(); }} /></Card>}
          <AiMatch vacancyId={vac.id} />
          <section>
            <h2 className="mb-3 text-lg font-semibold">Отклики ({apps.data?.totalCount ?? 0})</h2>
            <Loader loading={apps.loading} error={apps.error} onRetry={apps.reload}>
              {apps.data?.items.length === 0 ? <Empty>Откликов пока нет</Empty> : <div className="space-y-3">{apps.data?.items.map((x) => <ApplicationRow key={x.id} a={x} onChanged={apps.reload} />)}</div>}
              {apps.data && <Pager page={apps.data.page} totalPages={apps.data.totalPages} onPage={setPage} />}
            </Loader>
          </section>
        </>)}
      </Loader>
    </div>
  );
}
