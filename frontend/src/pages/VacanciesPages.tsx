import { useState } from "react";
import { Link, useParams } from "react-router-dom";
import { client, unwrap, type Schemas } from "../api/client";
import { Icon } from "../components/Icon";
import { Alert, Badge, Button, Card, Confirm, Empty, Field, Input, LinkButton, Loader, PageHeader, Pager, SectionTitle, Select, Textarea } from "../components/ui";
import { useAuth } from "../lib/auth";
import { Reveal } from "../lib/fx";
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
      <PageHeader eyebrow="Работа" title="Вакансии" subtitle="Вакансии компаний на SkillProof и объявления с других сайтов."
        actions={hasRole("Employer") ? <LinkButton variant="primary" to="/employer">Мои вакансии</LinkButton> : undefined} />
      <div className="mb-6 grid gap-3 rounded-lg border border-line bg-surface p-4 sm:grid-cols-2 lg:grid-cols-4">
        <Field label="Поиск"><Input type="search" value={search} onChange={(e) => reset(() => setSearch(e.target.value))} placeholder="Должность, компания" /></Field>
        <Field label="Уровень"><Select value={seniority} onChange={(v) => reset(() => setSeniority(v))} placeholder="Любой" options={options(seniorityLabel)} /></Field>
        <Field label="Формат"><Select value={format} onChange={(v) => reset(() => setFormat(v))} placeholder="Любой" options={options(workFormatLabel)} /></Field>
        <Field label="Зарплата от"><Input type="number" min={0} value={salaryFrom} onChange={(e) => reset(() => setSalaryFrom(e.target.value))} /></Field>
      </div>
      <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
        {q.data?.items.length === 0 ? <Empty icon="briefcase">Вакансий не найдено. Попробуйте изменить фильтры.</Empty> : (
          <ul className="grid gap-3">
            {q.data?.items.map((v, i) => (
              <Reveal as="li" key={v.id} delay={(i % 6) * 70}>
                <Link to={`/vacancies/${v.id}`} className="group block rounded-lg border border-line bg-surface p-5 lift hover:border-accent">
                  <div className="flex flex-wrap items-start justify-between gap-3">
                    <div className="min-w-0">
                      <h3 className="text-xl group-hover:text-accent-ink">{v.title}</h3>
                      <p className="mt-0.5 text-sm text-muted">{v.companyName}{v.location ? ` · ${v.location}` : ""}</p>
                      {v.sourceName && <p className="mt-1 text-xs text-muted">Объявление с сайта {v.sourceName}</p>}
                    </div>
                    <div className="num text-lg font-semibold">{fmtSalary(v.salaryMin, v.salaryMax, v.salaryCurrency)}</div>
                  </div>
                  <div className="mt-4 flex flex-wrap items-center gap-1.5">
                    <Badge tone="blue">{seniorityLabel[v.seniority]}</Badge><Badge>{workFormatLabel[v.workFormat]}</Badge><Badge>{employmentLabel[v.employmentType]}</Badge>
                    {v.skillNames.map((s) => <Badge key={s} tone="green">{s}</Badge>)}
                  </div>
                </Link>
              </Reveal>
            ))}
          </ul>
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
  const [applied, setApplied] = useState(false);
  const v = q.data;

  const apply = () => a.run(async () => {
    await unwrap(client.POST("/api/v1/vacancies/{id}/applications", { params: { path: { id } }, body: { coverLetter: letter || null } }));
    setLetter(""); setApplied(true);
  }, "Отклик отправлен");

  return (
    <div className="mx-auto max-w-5xl">
      <Link to="/vacancies" className="mb-4 inline-flex items-center gap-1 text-sm text-muted hover:text-ink">← Все вакансии</Link>
      <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
        {v && (
          <>
            <PageHeader eyebrow={`${v.companyName}${v.companyVerified ? " · компания проверена" : ""}`} title={v.title ?? ""} subtitle={v.location ?? undefined}
              actions={v.status !== "Published" ? <Badge tone="slate">{vacancyStatusLabel[v.status]}</Badge> : undefined} />
            <div className="grid gap-6 lg:grid-cols-[1fr_20rem]">
              <div className="space-y-6">
                <Card>
                  <SectionTitle>О роли</SectionTitle>
                  <p className="whitespace-pre-wrap leading-relaxed">{v.description}</p>
                  {v.requirements && <><h3 className="mb-2 mt-6 text-lg">Требования</h3><p className="whitespace-pre-wrap leading-relaxed">{v.requirements}</p></>}
                </Card>
                {v.sourceUrl && (
                  <Card>
                    <SectionTitle>Как откликнуться</SectionTitle>
                    <p className="leading-relaxed">Это объявление мы нашли на сайте {v.sourceName} и кратко пересказали. Работодатель не зарегистрирован на SkillProof, поэтому откликаться нужно там. Вакансия могла закрыться, а условия измениться.</p>
                    <a href={v.sourceUrl} target="_blank" rel="noreferrer noopener" className="btn-glow mt-4 inline-flex min-h-11 items-center gap-2 rounded-md bg-accent px-4 font-semibold text-on-accent hover:bg-accent-strong">Открыть объявление на {v.sourceName}<Icon name="arrow" size={16} /></a>
                    <p className="mt-4 text-sm text-muted">Подготовьтесь к отклику: <Link className="font-medium text-accent-ink underline-offset-2 hover:underline" to="/tasks">выполните задание</Link> по нужному навыку и приложите ссылку на свой профиль.</p>
                  </Card>
                )}
                {hasRole("Candidate") && v.status === "Published" && !v.sourceUrl && (
                  <Card>
                    <SectionTitle>Откликнуться</SectionTitle>
                    {applied ? <Alert kind="success">Отклик отправлен. Следите за статусом в разделе «Отклики».</Alert> : (
                      <>
                        {a.error && <div className="mb-3"><Alert>{a.error}</Alert></div>}
                        <Textarea rows={5} maxLength={4000} aria-label="Сопроводительное письмо" placeholder="Сопроводительное письмо (необязательно)" value={letter} onChange={(e) => setLetter(e.target.value)} />
                        <Button className="mt-3" onClick={apply} busy={a.busy}>Отправить отклик</Button>
                      </>
                    )}
                  </Card>
                )}
                {hasRole("Employer", "Admin") && <Link className="inline-flex items-center gap-1.5 text-sm font-semibold text-accent-ink hover:underline" to={`/employer/vacancies/${v.id}`}>Управление вакансией и откликами <Icon name="arrow" size={14} /></Link>}
              </div>
              <aside className="lg:sticky lg:top-24 lg:self-start">
                <Card>
                  <div className="eyebrow">Зарплата</div>
                  <div className="num mt-1 text-2xl font-semibold">{fmtSalary(v.salaryMin, v.salaryMax, v.salaryCurrency)}</div>
                  <div className="mt-4 flex flex-wrap gap-1.5">
                    <Badge tone="blue">{seniorityLabel[v.seniority]}</Badge><Badge>{workFormatLabel[v.workFormat]}</Badge><Badge>{employmentLabel[v.employmentType]}</Badge>
                    {v.professionName && <Badge>{v.professionName}</Badge>}
                  </div>
                  {v.skills.length > 0 && (
                    <div className="mt-5 border-t border-line pt-4">
                      <div className="eyebrow mb-2.5">Нужные навыки</div>
                      <ul className="space-y-2 text-sm">
                        {v.skills.map((s) => (
                          <li key={s.skillId} className="flex items-baseline justify-between gap-2">
                            <span className="font-medium">{s.name}</span>
                            <span className="text-xs text-muted">{s.minLevel ? `от ${skillLevelLabel[s.minLevel]}` : "любой уровень"}{s.isRequired ? "" : " · желательно"}</span>
                          </li>
                        ))}
                      </ul>
                    </div>
                  )}
                  <p className="mt-5 text-xs text-muted">{v.sourceUrl ? `На сайте ${v.sourceName} примерно с` : "Опубликовано"} {fmtDate(v.publishedAt)}</p>
                </Card>
              </aside>
            </div>
          </>
        )}
      </Loader>
    </div>
  );
}

export function MyApplicationsPage() {
  const [page, setPage] = useState(1);
  const q = useLoad(() => unwrap(client.GET("/api/v1/applications/mine", { params: { query: { Page: page, PageSize: 10 } } })), [page]);
  const a = useAction();
  const [target, setTarget] = useState<string | null>(null);
  const withdraw = async () => {
    if (!target) return;
    await a.run(() => unwrap(client.POST("/api/v1/applications/{id}/withdraw", { params: { path: { id: target } } })), "Отклик отозван");
    setTarget(null); q.reload();
  };
  return (
    <div className="mx-auto max-w-3xl">
      <PageHeader eyebrow="Кандидат" title="Мои отклики" subtitle="Статус каждого отклика и комментарии работодателей." />
      {a.error && <div className="mb-3"><Alert>{a.error}</Alert></div>}
      <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
        {q.data?.items.length === 0 ? <Empty icon="briefcase" action={<LinkButton variant="primary" to="/vacancies">Найти вакансию</LinkButton>}>Откликов пока нет. Подтверждённые навыки повышают шансы.</Empty> : (
          <ul className="space-y-3">
            {q.data?.items.map((x) => (
              <li key={x.id} className="rounded-lg border border-line bg-surface p-5">
                <div className="flex flex-wrap items-center justify-between gap-3">
                  <div>
                    <Link className="font-serif text-lg font-semibold hover:text-accent-ink hover:underline" to={`/vacancies/${x.vacancyId}`}>{x.vacancyTitle}</Link>
                    <div className="text-sm text-muted">{x.companyName} · отклик от {fmtDate(x.appliedAt)}</div>
                  </div>
                  <div className="flex items-center gap-2">
                    <Badge tone={appTone(x.status)}>{applicationStatusLabel[x.status]}</Badge>
                    {!["Withdrawn", "Accepted", "Rejected"].includes(x.status) && <Button variant="ghost" onClick={() => setTarget(x.id)}>Отозвать</Button>}
                  </div>
                </div>
                {x.employerNote && <p className="mt-3 rounded-md bg-sunken p-3 text-sm"><b>Комментарий работодателя:</b> {x.employerNote}</p>}
              </li>
            ))}
          </ul>
        )}
        {q.data && <Pager page={q.data.page} totalPages={q.data.totalPages} onPage={setPage} />}
      </Loader>
      <Confirm open={!!target} title="Отозвать отклик?" confirmLabel="Отозвать" busy={a.busy} onClose={() => setTarget(null)} onConfirm={withdraw}
        text="Работодатель больше не увидит этот отклик в активных. Откликнуться повторно будет нельзя." />
    </div>
  );
}
