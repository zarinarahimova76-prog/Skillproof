import { useState } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";
import { client, unwrap, type Schemas } from "../api/client";
import { Icon } from "../components/Icon";
import { Alert, Badge, Button, Card, Check, Empty, Field, Input, Loader, LinkButton, PageHeader, Pager, SectionTitle, Select, cx } from "../components/ui";
import { useAuth } from "../lib/auth";
import { Reveal } from "../lib/fx";
import { useAction, useLoad } from "../lib/hooks";
import { assignmentStatusLabel, difficultyLabel, fmtDate, options, taskStatusLabel } from "../lib/labels";
import { TaskLangSwitch, taskIn, taskText, termIn, titleIn, useTaskLang } from "../lib/taskLang";

export const diffTone = (d: Schemas["Enums.TaskDifficulty"]) => ({ Easy: "green", Medium: "blue", Hard: "amber", Expert: "red" } as const)[d];
const DIFF_N = { Easy: 1, Medium: 2, Hard: 3, Expert: 4 } as const;

/** Сложность: четыре точки и подпись. */
export function Difficulty({ value }: { value: Schemas["Enums.TaskDifficulty"] }) {
  const label = taskText[useTaskLang()].difficulty[value];
  return (
    <span className="inline-flex items-center gap-2 text-xs font-medium text-muted" role="img" aria-label={`Сложность: ${label}`}>
      <span className="flex gap-0.5">{[1, 2, 3, 4].map((i) => <span key={i} className={cx("h-1.5 w-3 rounded-[1px]", i <= DIFF_N[value] ? "bg-accent" : "bg-line")} />)}</span>
      {label}
    </span>
  );
}

export function TasksPage() {
  const { hasRole } = useAuth();
  const staff = hasRole("Evaluator", "Admin");
  const lang = useTaskLang();
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState("");
  const [difficulty, setDifficulty] = useState<Schemas["Enums.TaskDifficulty"] | "">("");
  const [skillId, setSkillId] = useState("");
  const [status, setStatus] = useState<Schemas["Enums.PracticalTaskStatus"] | "">("");
  const [mine, setMine] = useState(false);

  const skills = useLoad(() => unwrap(client.GET("/api/v1/skills", { params: { query: { PageSize: 100 } } })), []);
  const q = useLoad(() => unwrap(client.GET("/api/v1/tasks", { params: { query: {
    Page: page, PageSize: 12, Search: search || undefined, Difficulty: difficulty || undefined, SkillId: skillId || undefined,
    Status: staff ? status || undefined : undefined, MineOnly: staff ? mine : undefined } } })), [page, search, difficulty, skillId, status, mine]);
  const reset = (fn: () => void) => { fn(); setPage(1); };

  return (
    <div>
      <PageHeader eyebrow="Каталог" title="Практические задания" subtitle="Выполните задание, эксперт оценит работу, и навык получит печать подтверждения."
        actions={staff ? <LinkButton variant="primary" to="/evaluator/tasks/new"><Icon name="plus" size={16} />Новое задание</LinkButton> : undefined} />
      <div className="mb-4 flex flex-wrap items-center gap-3"><span className="text-sm text-muted">Язык заданий</span><TaskLangSwitch /></div>
      <div className="mb-6 grid gap-3 rounded-lg border border-line bg-surface p-4 sm:grid-cols-2 lg:grid-cols-4">
        <Field label="Поиск"><Input type="search" value={search} onChange={(e) => reset(() => setSearch(e.target.value))} placeholder="Название или описание" /></Field>
        <Field label="Сложность"><Select value={difficulty} onChange={(v) => reset(() => setDifficulty(v))} placeholder="Любая" options={options(difficultyLabel)} /></Field>
        <Field label="Навык">
          <Select value={skillId} onChange={(v) => reset(() => setSkillId(v))} placeholder="Любой" options={(skills.data?.items ?? []).map((s) => ({ value: s.id, label: s.name ?? "" }))} />
        </Field>
        {staff
          ? <Field label="Статус"><Select value={status} onChange={(v) => reset(() => setStatus(v))} placeholder="Любой" options={options(taskStatusLabel)} /></Field>
          : <div />}
        {staff && <div className="sm:col-span-2 lg:col-span-4"><Check label="Только мои задания" checked={mine} onChange={(v) => reset(() => setMine(v))} /></div>}
      </div>
      <Loader loading={q.loading} error={q.error} onRetry={q.reload} rows={4}>
        {q.data?.items.length === 0 ? <Empty icon="search">Заданий не найдено. Попробуйте изменить фильтры.</Empty> : (
          <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
            {q.data?.items.map((t, i) => (
              <Reveal as="li" key={t.id} delay={(i % 6) * 70}>
                <Link to={`/tasks/${t.id}`} className="group flex h-full flex-col rounded-lg border border-line bg-surface p-5 lift hover:border-accent">
                  <div className="flex items-center justify-between gap-2">
                    <Difficulty value={t.difficulty} />
                    {staff && <Badge tone={t.status === "Published" ? "green" : "slate"}>{taskStatusLabel[t.status]}</Badge>}
                  </div>
                  <h3 className="mt-3 text-xl leading-snug group-hover:text-accent-ink" lang={lang}>{titleIn(lang, t.title, t.titles)}</h3>
                  <div className="mt-3 flex flex-wrap gap-1.5">{t.skillNames.map((s) => <Badge key={s} tone="slate">{termIn(lang, s)}</Badge>)}</div>
                  <div className="mt-auto flex items-center justify-between pt-5 text-xs text-muted">
                    <span className="inline-flex items-center gap-1"><Icon name="clock" size={13} />{t.durationDays} {taskText[lang].daysToDo}</span>
                    <span>{fmtDate(t.publishedAt ?? t.createdAt)}</span>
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

export function TaskDetailPage() {
  const { id = "" } = useParams();
  const { hasRole } = useAuth();
  const nav = useNavigate();
  const q = useLoad(() => unwrap(client.GET("/api/v1/tasks/{id}", { params: { path: { id } } })), [id]);
  const a = useAction();
  const lang = useTaskLang();
  const t = q.data;
  const tr = t && taskIn(lang, t);
  const text = taskText[lang];
  const mine = useLoad(async () => hasRole("Candidate")
    ? unwrap(client.GET("/api/v1/assignments/mine", { params: { query: { Page: 1, PageSize: 100 } } }))
    : null, [id]);
  const existing = mine.data?.items.find((x) => x.taskId === id);

  const take = async () => {
    const asg = await a.run(() => unwrap(client.POST("/api/v1/tasks/{id}/assignments", { params: { path: { id } } })));
    if (asg) nav(`/my/assignments/${asg.id}`);
  };
  const act = async (kind: "publish" | "archive") => {
    const path = kind === "publish" ? "/api/v1/tasks/{id}/publish" : "/api/v1/tasks/{id}/archive";
    await a.run(() => unwrap(client.POST(path, { params: { path: { id } } })), kind === "publish" ? "Задание опубликовано" : "Задание отправлено в архив");
    q.reload();
  };

  return (
    <div className="mx-auto max-w-5xl">
      <Link to="/tasks" className="mb-4 inline-flex items-center gap-1 text-sm text-muted hover:text-ink">← Все задания</Link>
      <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
        {t && tr && (
          <>
            <PageHeader eyebrow={t.professionName ? termIn(lang, t.professionName) : "Практическое задание"} title={tr.title} subtitle={`Автор: ${t.authorName ?? "—"}`}
              actions={<>{t.status !== "Published" && <Badge tone="slate">{taskStatusLabel[t.status]}</Badge>}<Difficulty value={t.difficulty} /></>} />
            <div className="mb-5"><TaskLangSwitch /></div>
            {tr.shown !== lang && <div className="mb-4"><Alert kind="info">{text.noTranslation}</Alert></div>}
            {a.error && <div className="mb-4"><Alert>{a.error}</Alert></div>}
            <div className="grid gap-6 lg:grid-cols-[1fr_18rem]">
              <div className="space-y-6" lang={tr.shown}>
                <Card><SectionTitle>{text.description}</SectionTitle><p className="whitespace-pre-wrap leading-relaxed">{tr.description}</p></Card>
                {tr.instructions && <Card><SectionTitle>{text.instructions}</SectionTitle><p className="whitespace-pre-wrap leading-relaxed">{tr.instructions}</p></Card>}
                <Card>
                  <SectionTitle aside={<span className="text-sm text-muted">{text.max} <span className="num font-semibold text-ink">{t.totalMaxScore}</span> {text.points}</span>}>{text.criteria}</SectionTitle>
                  <ul className="divide-y divide-line">
                    {tr.criteria.map((c) => (
                      <li key={c.id} className="flex items-start justify-between gap-4 py-3">
                        <div className="min-w-0">
                          <div className="font-medium">{c.name}</div>
                          {c.description && <div className="mt-0.5 text-sm text-muted">{c.description}</div>}
                          {c.skillName && <div className="mt-1.5"><Badge>{termIn(lang, c.skillName)}</Badge></div>}
                        </div>
                        <span className="num shrink-0 text-lg font-semibold">{c.maxScore}<span className="ml-0.5 text-xs font-normal text-muted">{text.pt}</span></span>
                      </li>
                    ))}
                  </ul>
                </Card>
              </div>
              <aside className="lg:sticky lg:top-24 lg:self-start">
                <Card>
                  <dl className="space-y-4 text-sm">
                    <div><dt className="eyebrow">{text.due}</dt><dd className="num mt-1 text-2xl font-semibold">{t.durationDays} <span className="font-sans text-sm font-normal text-muted">{text.days}</span></dd></div>
                    <div><dt className="eyebrow">{text.skills}</dt><dd className="mt-1.5 flex flex-wrap gap-1.5">{t.skills.map((s) => <Badge key={s.skillId} tone="green">{termIn(lang, s.name)}</Badge>)}</dd></div>
                    <div><dt className="eyebrow">{text.published}</dt><dd className="mt-1">{fmtDate(t.publishedAt)}</dd></div>
                  </dl>
                  {hasRole("Candidate") && existing && (
                    <div className="mt-5">
                      <p className="mb-2 text-sm text-muted">Вы уже взяли это задание: {assignmentStatusLabel[existing.status].toLowerCase()}.</p>
                      <LinkButton to={`/my/assignments/${existing.id}`} className="min-h-11 w-full">{text.open}</LinkButton>
                    </div>
                  )}
                  {hasRole("Candidate") && !existing && !mine.loading && t.status === "Published" && <Button className="mt-5 min-h-11 w-full" onClick={take} busy={a.busy}>{text.take}</Button>}
                  {hasRole("Evaluator", "Admin") && (
                    <div className="mt-5 flex flex-col gap-2">
                      {t.status === "Draft" && <Button onClick={() => act("publish")} busy={a.busy}>Опубликовать</Button>}
                      {t.status === "Published" && <Button variant="secondary" onClick={() => act("archive")} busy={a.busy}>В архив</Button>}
                      {t.status === "Archived" && <p className="text-xs text-muted">Задание в архиве.</p>}
                    </div>
                  )}
                </Card>
              </aside>
            </div>
          </>
        )}
      </Loader>
    </div>
  );
}
