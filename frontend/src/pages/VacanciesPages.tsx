import { useState } from "react";
import { Link, useParams } from "react-router-dom";
import { client, unwrap, type Schemas } from "../api/client";
import { Alert, Badge, Button, Card, Empty, Field, Input, Loader, PageHeader, Pager, Select, Textarea } from "../components/ui";
import { useAuth } from "../lib/auth";
import { useAction, useLoad } from "../lib/hooks";
import { applicationStatusLabel, employmentLabel, fmtDate, fmtSalary, options, seniorityLabel, skillLevelLabel, vacancyStatusLabel, workFormatLabel } from "../lib/labels";

export const appTone = (s: Schemas["Enums.ApplicationStatus"]) =>
  ({ Pending: "slate", Reviewing: "blue", Shortlisted: "violet", Interview: "violet", Accepted: "green", Rejected: "red", Withdrawn: "amber" } as const)[s];

export function VacanciesPage() {
  const { hasRole } = useAuth();
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState("");
  const [seniority, setSeniority] = useState<Schemas["Enums.SeniorityLevel"] | "">("");
  const [format, setFormat] = useState<Schemas["Enums.WorkFormat"] | "">("");
  const [salaryFrom, setSalaryFrom] = useState("");
  const q = useLoad(() => unwrap(client.GET("/api/v1/vacancies", { params: { query: {
    Page: page, PageSize: 10, Search: search || undefined, Seniority: seniority || undefined, WorkFormat: format || undefined,
    SalaryFrom: salaryFrom ? Number(salaryFrom) : undefined } } })), [page, search, seniority, format, salaryFrom]);
  const reset = (fn: () => void) => { fn(); setPage(1); };

  return (
    <div>
      <PageHeader title="Вакансии" subtitle="Компании, которые ценят подтверждённые навыки"
        actions={hasRole("Employer") ? <Link className="rounded-lg bg-brand-600 px-3.5 py-2 text-sm font-medium text-white hover:bg-brand-700" to="/employer">Мои вакансии</Link> : undefined} />
      <Card className="mb-4">
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <Field label="Поиск"><Input value={search} onChange={(e) => reset(() => setSearch(e.target.value))} placeholder="Должность, компания" /></Field>
          <Field label="Уровень"><Select value={seniority} onChange={(v) => reset(() => setSeniority(v))} placeholder="Любой" options={options(seniorityLabel)} /></Field>
          <Field label="Формат"><Select value={format} onChange={(v) => reset(() => setFormat(v))} placeholder="Любой" options={options(workFormatLabel)} /></Field>
          <Field label="Зарплата от"><Input type="number" min={0} value={salaryFrom} onChange={(e) => reset(() => setSalaryFrom(e.target.value))} /></Field>
        </div>
      </Card>
      <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
        {q.data?.items.length === 0 ? <Empty>Вакансий не найдено</Empty> : (
          <div className="grid gap-3">
            {q.data?.items.map((v) => (
              <Link key={v.id} to={`/vacancies/${v.id}`}>
                <Card className="transition hover:border-brand-500">
                  <div className="flex flex-wrap items-start justify-between gap-2">
                    <div><h3 className="font-semibold">{v.title}</h3><p className="text-sm text-slate-600">{v.companyName}{v.location ? ` · ${v.location}` : ""}</p></div>
                    <div className="text-right text-sm font-medium">{fmtSalary(v.salaryMin, v.salaryMax, v.salaryCurrency)}</div>
                  </div>
                  <div className="mt-2 flex flex-wrap gap-1.5">
                    <Badge tone="blue">{seniorityLabel[v.seniority]}</Badge><Badge>{workFormatLabel[v.workFormat]}</Badge><Badge>{employmentLabel[v.employmentType]}</Badge>
                    {v.skillNames.map((s) => <Badge key={s} tone="violet">{s}</Badge>)}
                  </div>
                </Card>
              </Link>
            ))}
          </div>
        )}
        {q.data && <Pager page={q.data.page} totalPages={q.data.totalPages} onPage={setPage} />}
      </Loader>
    </div>
  );
}

export function VacancyDetailPage() {
  const { id = "" } = useParams();
  const { hasRole } = useAuth();
  const q = useLoad(() => unwrap(client.GET("/api/v1/vacancies/{id}", { params: { path: { id } } })), [id]);
  const a = useAction();
  const [letter, setLetter] = useState("");
  const v = q.data;

  const apply = () => a.run(async () => { await unwrap(client.POST("/api/v1/vacancies/{id}/applications", { params: { path: { id } }, body: { coverLetter: letter || null } })); setLetter(""); }, "Отклик отправлен! Следить за статусом можно в разделе «Мои отклики».");

  return (
    <div className="mx-auto max-w-3xl">
      <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
        {v && (
          <div className="space-y-4">
            <PageHeader title={v.title ?? ""} subtitle={`${v.companyName}${v.companyVerified ? " ✓" : ""}${v.location ? " · " + v.location : ""}`}
              actions={<Badge tone={v.status === "Published" ? "green" : "slate"}>{vacancyStatusLabel[v.status]}</Badge>} />
            <Card>
              <div className="mb-3 flex flex-wrap gap-1.5">
                <Badge tone="blue">{seniorityLabel[v.seniority]}</Badge><Badge>{workFormatLabel[v.workFormat]}</Badge><Badge>{employmentLabel[v.employmentType]}</Badge>
                {v.professionName && <Badge>{v.professionName}</Badge>}
              </div>
              <p className="mb-3 text-lg font-semibold">{fmtSalary(v.salaryMin, v.salaryMax, v.salaryCurrency)}</p>
              <h2 className="mb-1 font-semibold">Описание</h2><p className="whitespace-pre-wrap text-sm text-slate-700">{v.description}</p>
              {v.requirements && <><h2 className="mb-1 mt-4 font-semibold">Требования</h2><p className="whitespace-pre-wrap text-sm text-slate-700">{v.requirements}</p></>}
              {v.skills.length > 0 && <><h2 className="mb-2 mt-4 font-semibold">Навыки</h2><div className="flex flex-wrap gap-1.5">{v.skills.map((s) => <Badge key={s.skillId} tone={s.isRequired ? "violet" : "slate"}>{s.name}{s.minLevel ? ` · от ${skillLevelLabel[s.minLevel]}` : ""}{s.isRequired ? "" : " (желательно)"}</Badge>)}</div></>}
              <p className="mt-4 text-xs text-slate-500">Опубликовано {fmtDate(v.publishedAt)}</p>
            </Card>
            {hasRole("Candidate") && v.status === "Published" && (
              <Card>
                <h2 className="mb-2 font-semibold">Откликнуться</h2>
                {a.error && <div className="mb-2"><Alert>{a.error}</Alert></div>}{a.ok && <div className="mb-2"><Alert kind="success">{a.ok}</Alert></div>}
                <Textarea rows={4} maxLength={4000} placeholder="Сопроводительное письмо (необязательно)" value={letter} onChange={(e) => setLetter(e.target.value)} />
                <Button className="mt-3" onClick={apply} busy={a.busy}>Отправить отклик</Button>
              </Card>
            )}
            {hasRole("Employer", "Admin") && <LinkToManage id={v.id} />}
          </div>
        )}
      </Loader>
    </div>
  );
}

function LinkToManage({ id }: { id: string }) {
  return <p className="text-sm"><Link className="text-brand-700 underline" to={`/employer/vacancies/${id}`}>Управление вакансией и откликами →</Link></p>;
}

export function MyApplicationsPage() {
  const [page, setPage] = useState(1);
  const q = useLoad(() => unwrap(client.GET("/api/v1/applications/mine", { params: { query: { Page: page, PageSize: 10 } } })), [page]);
  const a = useAction();
  const withdraw = async (id: string) => { if (confirm("Отозвать отклик?")) { await a.run(() => unwrap(client.POST("/api/v1/applications/{id}/withdraw", { params: { path: { id } } }))); q.reload(); } };
  return (
    <div className="mx-auto max-w-3xl">
      <PageHeader title="Мои отклики" />
      {a.error && <Alert>{a.error}</Alert>}
      <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
        {q.data?.items.length === 0 ? <Empty>Откликов пока нет. <Link className="text-brand-700 underline" to="/vacancies">Найти вакансию</Link></Empty> : (
          <div className="space-y-3">
            {q.data?.items.map((x) => (
              <Card key={x.id}>
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div><Link className="font-semibold hover:text-brand-700" to={`/vacancies/${x.vacancyId}`}>{x.vacancyTitle}</Link><div className="text-sm text-slate-600">{x.companyName} · отклик от {fmtDate(x.appliedAt)}</div></div>
                  <div className="flex items-center gap-2"><Badge tone={appTone(x.status)}>{applicationStatusLabel[x.status]}</Badge>
                    {!["Withdrawn", "Accepted", "Rejected"].includes(x.status) && <Button variant="ghost" onClick={() => withdraw(x.id)}>Отозвать</Button>}</div>
                </div>
                {x.employerNote && <p className="mt-2 rounded-lg bg-slate-50 p-2 text-sm"><b>Комментарий работодателя:</b> {x.employerNote}</p>}
              </Card>
            ))}
          </div>
        )}
        {q.data && <Pager page={q.data.page} totalPages={q.data.totalPages} onPage={setPage} />}
      </Loader>
    </div>
  );
}
