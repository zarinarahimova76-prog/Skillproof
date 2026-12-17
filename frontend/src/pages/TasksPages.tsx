import { useState } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";
import { client, unwrap, type Schemas } from "../api/client";
import { Alert, Badge, Button, Card, Empty, Field, grid2, Input, Loader, PageHeader, Pager, Select } from "../components/ui";
import { useAuth } from "../lib/auth";
import { useAction, useLoad } from "../lib/hooks";
import { difficultyLabel, fmtDate, options, taskStatusLabel } from "../lib/labels";

export const diffTone = (d: Schemas["Enums.TaskDifficulty"]) => ({ Easy: "green", Medium: "blue", Hard: "amber", Expert: "red" } as const)[d];

export function TasksPage() {
  const { hasRole } = useAuth();
  const staff = hasRole("Evaluator", "Admin");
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

  return (
    <div>
      <PageHeader title="Каталог практических заданий" subtitle="Выполните задание — эксперт оценит работу, а навык станет подтверждённым"
        actions={staff ? <Link className="rounded-lg bg-brand-600 px-3.5 py-2 text-sm font-medium text-white hover:bg-brand-700" to="/evaluator/tasks/new">+ Новое задание</Link> : undefined} />
      <Card className="mb-4">
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <Field label="Поиск"><Input value={search} onChange={(e) => { setSearch(e.target.value); setPage(1); }} placeholder="Название или описание" /></Field>
          <Field label="Сложность"><Select value={difficulty} onChange={(v) => { setDifficulty(v); setPage(1); }} placeholder="Любая" options={options(difficultyLabel)} /></Field>
          <Field label="Навык">
            <Select value={skillId} onChange={(v) => { setSkillId(v); setPage(1); }} placeholder="Любой"
              options={(skills.data?.items ?? []).map((s) => ({ value: s.id, label: s.name ?? "" }))} />
          </Field>
          {staff && (
            <Field label="Статус"><Select value={status} onChange={(v) => { setStatus(v); setPage(1); }} placeholder="Любой" options={options(taskStatusLabel)} /></Field>
          )}
        </div>
        {staff && <label className="mt-3 flex items-center gap-2 text-sm"><input type="checkbox" checked={mine} onChange={(e) => { setMine(e.target.checked); setPage(1); }} /> Только мои задания</label>}
      </Card>
      <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
        {q.data?.items.length === 0 ? <Empty>Заданий не найдено. Измените фильтры.</Empty> : (
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
            {q.data?.items.map((t) => (
              <Link key={t.id} to={`/tasks/${t.id}`} className="group">
                <Card className="h-full transition group-hover:border-brand-500 group-hover:shadow-md">
                  <div className="mb-2 flex flex-wrap gap-2">
                    <Badge tone={diffTone(t.difficulty)}>{difficultyLabel[t.difficulty]}</Badge>
                    {staff && <Badge tone={t.status === "Published" ? "green" : "slate"}>{taskStatusLabel[t.status]}</Badge>}
                  </div>
                  <h3 className="font-semibold group-hover:text-brand-700">{t.title}</h3>
                  <div className="mt-2 flex flex-wrap gap-1">{t.skillNames.map((s) => <Badge key={s} tone="violet">{s}</Badge>)}</div>
                  <p className="mt-3 text-xs text-slate-500">Срок: {t.durationDays} дн. · {fmtDate(t.publishedAt ?? t.createdAt)}</p>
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

export function TaskDetailPage() {
  const { id = "" } = useParams();
  const { hasRole } = useAuth();
  const nav = useNavigate();
  const q = useLoad(() => unwrap(client.GET("/api/v1/tasks/{id}", { params: { path: { id } } })), [id]);
  const a = useAction();
  const t = q.data;

  const take = async () => {
    const asg = await a.run(() => unwrap(client.POST("/api/v1/tasks/{id}/assignments", { params: { path: { id } } })));
    if (asg) nav(`/my/assignments/${asg.id}`);
  };
  const act = async (kind: "publish" | "archive") => {
    const path = kind === "publish" ? "/api/v1/tasks/{id}/publish" : "/api/v1/tasks/{id}/archive";
    await a.run(() => unwrap(client.POST(path, { params: { path: { id } } })));
    q.reload();
  };

  return (
    <div className="mx-auto max-w-4xl">
      <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
        {t && (
          <>
            <PageHeader title={t.title ?? ""} subtitle={`Автор: ${t.authorName ?? "—"}${t.professionName ? " · " + t.professionName : ""}`}
              actions={<>
                <Badge tone={diffTone(t.difficulty)}>{difficultyLabel[t.difficulty]}</Badge>
                <Badge tone={t.status === "Published" ? "green" : "slate"}>{taskStatusLabel[t.status]}</Badge>
              </>} />
            {a.error && <div className="mb-3"><Alert>{a.error}</Alert></div>}
            <div className="grid gap-4 lg:grid-cols-3">
              <div className="space-y-4 lg:col-span-2">
                <Card><h2 className="mb-2 font-semibold">Описание</h2><p className="whitespace-pre-wrap text-sm text-slate-700">{t.description}</p></Card>
                {t.instructions && <Card><h2 className="mb-2 font-semibold">Инструкции</h2><p className="whitespace-pre-wrap text-sm text-slate-700">{t.instructions}</p></Card>}
                <Card>
                  <h2 className="mb-3 font-semibold">Критерии оценки (максимум {t.totalMaxScore} баллов)</h2>
                  <ul className="divide-y divide-slate-100 text-sm">
                    {t.criteria.map((c) => (
                      <li key={c.id} className="flex items-start justify-between gap-3 py-2">
                        <div><div className="font-medium">{c.name}</div>{c.description && <div className="text-slate-600">{c.description}</div>}{c.skillName && <Badge tone="violet">{c.skillName}</Badge>}</div>
                        <span className="shrink-0 tabular-nums text-slate-700">до {c.maxScore}</span>
                      </li>
                    ))}
                  </ul>
                </Card>
              </div>
              <div className="space-y-4">
                <Card>
                  <dl className={`${grid2} !grid-cols-1 gap-2 text-sm`}>
                    <div><dt className="text-slate-500">Срок выполнения</dt><dd>{t.durationDays} дн.</dd></div>
                    <div><dt className="text-slate-500">Проверяемые навыки</dt><dd className="mt-1 flex flex-wrap gap-1">{t.skills.map((s) => <Badge key={s.skillId} tone="violet">{s.name}</Badge>)}</dd></div>
                    <div><dt className="text-slate-500">Опубликовано</dt><dd>{fmtDate(t.publishedAt)}</dd></div>
                  </dl>
                  {hasRole("Candidate") && t.status === "Published" && <Button className="mt-4 w-full" onClick={take} busy={a.busy}>Взять задание</Button>}
                  {hasRole("Evaluator", "Admin") && (
                    <div className="mt-4 flex flex-col gap-2">
                      {t.status === "Draft" && <Button onClick={() => act("publish")} busy={a.busy}>Опубликовать</Button>}
                      {t.status === "Published" && <Button variant="secondary" onClick={() => act("archive")} busy={a.busy}>В архив</Button>}
                      {t.status === "Archived" && <p className="text-xs text-slate-500">Задание в архиве.</p>}
                    </div>
                  )}
                </Card>
              </div>
            </div>
          </>
        )}
      </Loader>
    </div>
  );
}
