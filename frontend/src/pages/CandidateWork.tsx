import { useEffect, useState } from "react";
import { Link, useParams } from "react-router-dom";
import { client, downloadFile, unwrap, uploadFile, type Schemas } from "../api/client";
import { Alert, Badge, Button, Card, Empty, Field, Input, Loader, PageHeader, Pager, ScoreBar, Select, Textarea } from "../components/ui";
import { useAction, useLoad } from "../lib/hooks";
import { assessmentStatusLabel, assignmentStatusLabel, difficultyLabel, fmtDate, fmtDateTime, options, skillLevelLabel, submissionStatusLabel } from "../lib/labels";
import { diffTone } from "./TasksPages";

const assignmentTone = (s: Schemas["Enums.AssignmentStatus"]) =>
  s === "Completed" ? "green" : s === "Expired" || s === "Cancelled" ? "red" : s === "RevisionRequested" ? "amber" : "blue";

export function MyAssignmentsPage() {
  const [page, setPage] = useState(1);
  const [status, setStatus] = useState<Schemas["Enums.AssignmentStatus"] | "">("");
  const q = useLoad(() => unwrap(client.GET("/api/v1/assignments/mine", { params: { query: { Page: page, PageSize: 12, Status: status || undefined } } })), [page, status]);
  return (
    <div>
      <PageHeader title="Мои задания и решения" actions={<div className="w-56"><Select value={status} onChange={(v) => { setStatus(v); setPage(1); }} placeholder="Все статусы" options={options(assignmentStatusLabel)} /></div>} />
      <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
        {q.data?.items.length === 0 ? <Empty>Вы ещё не брали заданий. <Link className="text-brand-700 underline" to="/tasks">Открыть каталог</Link></Empty> : (
          <div className="grid gap-3">
            {q.data?.items.map((a) => (
              <Link key={a.id} to={`/my/assignments/${a.id}`}>
                <Card className="transition hover:border-brand-500">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <div>
                      <div className="font-semibold">{a.taskTitle}</div>
                      <div className="mt-1 flex flex-wrap items-center gap-2 text-xs text-slate-500">
                        <Badge tone={diffTone(a.difficulty)}>{difficultyLabel[a.difficulty]}</Badge>
                        <span>Срок: {fmtDate(a.dueAt)}</span><span>Попыток: {a.submissionsCount}</span>
                      </div>
                    </div>
                    <div className="flex items-center gap-3">
                      {a.finalPercent != null && <ScoreBar value={a.finalPercent} />}
                      <Badge tone={assignmentTone(a.status)}>{assignmentStatusLabel[a.status]}</Badge>
                    </div>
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

function SubmissionEditor({ s, onChanged }: { s: Schemas["Submissions.SubmissionDto"]; onChanged: () => void }) {
  const a = useAction();
  const editable = s.status === "Draft";
  const [content, setContent] = useState(s.content ?? "");
  const [url, setUrl] = useState("");
  const [title, setTitle] = useState("");
  useEffect(() => setContent(s.content ?? ""), [s.content]);

  const save = () => a.run(async () => { await unwrap(client.PUT("/api/v1/submissions/{id}", { params: { path: { id: s.id } }, body: { content } })); onChanged(); }, "Черновик сохранён.");
  const submit = () => a.run(async () => {
    await unwrap(client.PUT("/api/v1/submissions/{id}", { params: { path: { id: s.id } }, body: { content } }));
    await unwrap(client.POST("/api/v1/submissions/{id}/submit", { params: { path: { id: s.id } } }));
    onChanged();
  }, "Решение отправлено на проверку.");
  const persist = () => unwrap(client.PUT("/api/v1/submissions/{id}", { params: { path: { id: s.id } }, body: { content } }));
  const addLink = () => a.run(async () => {
    await persist();
    await unwrap(client.POST("/api/v1/submissions/{id}/links", { params: { path: { id: s.id } }, body: { url, title: title || null } }));
    setUrl(""); setTitle(""); onChanged();
  });
  const upload = (f?: File | null) => f && a.run(async () => { await persist(); await uploadFile(`/api/v1/submissions/${s.id}/files`, f); onChanged(); });
  const remove = (aid: string) => a.run(async () => { await unwrap(client.DELETE("/api/v1/submissions/{id}/attachments/{attachmentId}", { params: { path: { id: s.id, attachmentId: aid } } })); onChanged(); });

  return (
    <Card>
      <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
        <h3 className="font-semibold">Попытка №{s.version}</h3>
        <div className="flex items-center gap-2">
          {s.assessmentPercent != null && <ScoreBar value={s.assessmentPercent} />}
          <Badge tone={s.status === "Assessed" ? "green" : s.status === "RevisionRequested" ? "amber" : "slate"}>{submissionStatusLabel[s.status]}</Badge>
        </div>
      </div>
      {a.error && <div className="mb-3"><Alert>{a.error}</Alert></div>}
      {a.ok && <div className="mb-3"><Alert kind="success">{a.ok}</Alert></div>}
      {s.reviewerComment && <div className="mb-3"><Alert kind={s.status === "RevisionRequested" ? "warn" : "info"}><b>Комментарий проверяющего:</b> {s.reviewerComment}</Alert></div>}

      {editable ? (
        <Field label="Текст решения" hint="Опишите решение, ссылки на репозиторий/демо можно добавить ниже">
          <Textarea rows={8} value={content} maxLength={50000} onChange={(e) => setContent(e.target.value)} />
        </Field>
      ) : <pre className="whitespace-pre-wrap rounded-lg bg-slate-50 p-3 text-sm">{s.content || "(без текста)"}</pre>}

      <div className="mt-4">
        <h4 className="mb-2 text-sm font-medium">Вложения</h4>
        {s.attachments.length === 0 ? <p className="text-sm text-slate-500">Нет вложений</p> : (
          <ul className="space-y-1 text-sm">
            {s.attachments.map((at) => (
              <li key={at.id} className="flex items-center justify-between gap-2 rounded-lg bg-slate-50 px-3 py-1.5">
                {at.type === "Link"
                  ? <a className="truncate text-brand-700 underline" href={at.url ?? "#"} target="_blank" rel="noreferrer noopener">{at.fileName || at.url}</a>
                  : <button className="truncate text-left text-brand-700 underline" onClick={() => downloadFile(`/api/v1/submissions/${s.id}/attachments/${at.id}/download`, at.fileName ?? "file")}>{at.fileName} ({Math.ceil(at.sizeBytes / 1024)} КБ)</button>}
                {editable && <button className="text-red-600 hover:underline" onClick={() => remove(at.id)}>Удалить</button>}
              </li>
            ))}
          </ul>
        )}
        {editable && (
          <div className="mt-3 grid gap-3 sm:grid-cols-2">
            <div className="space-y-2">
              <Input placeholder="https://github.com/..." value={url} onChange={(e) => setUrl(e.target.value)} />
              <Input placeholder="Название ссылки (необязательно)" value={title} onChange={(e) => setTitle(e.target.value)} />
              <Button variant="secondary" disabled={!url} onClick={addLink}>Добавить ссылку</Button>
            </div>
            <div>
              <Field label="Файл" hint="pdf, png, jpg, zip, docx, xlsx, txt, md, json, csv — до 10 МБ">
                <input type="file" className="block w-full text-sm" onChange={(e) => { upload(e.target.files?.[0]); e.target.value = ""; }} />
              </Field>
            </div>
          </div>
        )}
      </div>

      {editable && (
        <div className="mt-5 flex flex-wrap gap-2">
          <Button variant="secondary" onClick={save} busy={a.busy}>Сохранить черновик</Button>
          <Button onClick={submit} busy={a.busy} disabled={!content.trim() && s.attachments.length === 0}>Отправить на проверку</Button>
        </div>
      )}
      {s.assessmentId && s.status === "Assessed" && <p className="mt-3 text-sm"><Link className="text-brand-700 underline" to="/my/results">Подробная оценка — в разделе «Оценки и навыки»</Link></p>}
    </Card>
  );
}

export function AssignmentPage() {
  const { id = "" } = useParams();
  const asg = useLoad(() => unwrap(client.GET("/api/v1/assignments/{id}", { params: { path: { id } } })), [id]);
  const subs = useLoad(() => unwrap(client.GET("/api/v1/assignments/{id}/submissions", { params: { path: { id } } })), [id]);
  const a = useAction();
  const reloadAll = () => { asg.reload(); subs.reload(); };
  const as = asg.data;
  const list = (subs.data ?? []) as Schemas["Submissions.SubmissionDto"][];
  const canStart = as && ["Assigned", "InProgress", "RevisionRequested"].includes(as.status) && list.every((s) => s.status !== "Draft");

  const newDraft = () => a.run(async () => { await unwrap(client.POST("/api/v1/assignments/{id}/submissions", { params: { path: { id } }, body: { content: "" } })); reloadAll(); });
  const cancel = () => a.run(async () => { await unwrap(client.POST("/api/v1/assignments/{id}/cancel", { params: { path: { id } } })); reloadAll(); });
  const restart = () => a.run(async () => { await unwrap(client.POST("/api/v1/assignments/{id}/restart", { params: { path: { id } } })); reloadAll(); });

  return (
    <div className="mx-auto max-w-3xl space-y-4">
      <Loader loading={asg.loading} error={asg.error} onRetry={asg.reload}>
        {as && (
          <>
            <PageHeader title={as.taskTitle ?? "Задание"} subtitle={`Срок сдачи: ${fmtDateTime(as.dueAt)}`}
              actions={<><Badge tone={assignmentTone(as.status)}>{assignmentStatusLabel[as.status]}</Badge>
                <Link className="text-sm text-brand-700 underline" to={`/tasks/${as.taskId}`}>Условие</Link></>} />
            {a.error && <Alert>{a.error}</Alert>}
            {as.status === "Expired" && <Alert kind="warn">Срок истёк. Вы можете перезапустить задание.</Alert>}
            <div className="flex flex-wrap gap-2">
              {canStart && <Button onClick={newDraft} busy={a.busy}>{list.length ? "Новая попытка" : "Начать решение"}</Button>}
              {as.status === "Expired" && <Button onClick={restart} busy={a.busy}>Перезапустить</Button>}
              {["Assigned", "InProgress"].includes(as.status) && <Button variant="secondary" onClick={cancel} busy={a.busy}>Отказаться от задания</Button>}
            </div>
          </>
        )}
      </Loader>
      <Loader loading={subs.loading} error={subs.error} onRetry={subs.reload}>
        {[...list].sort((x, y) => y.version - x.version).map((s) => <SubmissionEditor key={s.id} s={s} onChanged={reloadAll} />)}
      </Loader>
    </div>
  );
}

function AssessmentDetail({ id }: { id: string }) {
  const q = useLoad(() => unwrap(client.GET("/api/v1/assessments/{id}", { params: { path: { id } } })), [id]);
  return (
    <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
      {q.data && (
        <div className="mt-3 space-y-3 border-t border-slate-100 pt-3 text-sm">
          <table className="w-full">
            <thead><tr className="text-left text-xs text-slate-500"><th className="py-1">Критерий</th><th>Балл</th><th>Комментарий</th></tr></thead>
            <tbody>{q.data.scores.map((s) => (
              <tr key={s.criterionId} className="border-t border-slate-100 align-top"><td className="py-1.5 pr-2">{s.name}</td>
                <td className="whitespace-nowrap pr-2 tabular-nums">{s.score ?? 0} / {s.maxScore}</td><td className="text-slate-600">{s.comment}</td></tr>))}</tbody>
          </table>
          {q.data.skillScores.length > 0 && <div className="flex flex-wrap gap-2">{q.data.skillScores.map((k) => <Badge key={k.skillId} tone="violet">{k.skillName}: {Math.round(k.percent)}%</Badge>)}</div>}
          {q.data.comment && <p className="rounded-lg bg-slate-50 p-3"><b>Комментарий:</b> {q.data.comment}</p>}
          <p className="text-xs text-slate-500">Оценщик: {q.data.evaluatorName}</p>
        </div>
      )}
    </Loader>
  );
}

export function MyResultsPage() {
  const [page, setPage] = useState(1);
  const [open, setOpen] = useState<string | null>(null);
  const skills = useLoad(() => unwrap(client.GET("/api/v1/candidates/me/verified-skills")), []);
  const asm = useLoad(() => unwrap(client.GET("/api/v1/assessments/mine", { params: { query: { Page: page, PageSize: 10 } } })), [page]);
  const verified = (skills.data ?? []) as Schemas["Profiles.CandidateSkillDto"][];

  return (
    <div className="space-y-6">
      <PageHeader title="Оценки и подтверждённые навыки" />
      <section>
        <h2 className="mb-3 text-lg font-semibold">Подтверждённые навыки</h2>
        <Loader loading={skills.loading} error={skills.error} onRetry={skills.reload}>
          {verified.length === 0 ? <Empty>Пока нет подтверждённых навыков. Выполните задание и получите оценку от эксперта.</Empty> : (
            <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
              {verified.map((s) => (
                <Card key={s.skillId}>
                  <div className="flex items-start justify-between"><div className="font-semibold">{s.skillName}</div><Badge tone="green">✓ {skillLevelLabel[s.verifiedLevel!]}</Badge></div>
                  <div className="mt-2"><ScoreBar value={s.verifiedScore ?? 0} /></div>
                  <p className="mt-2 text-xs text-slate-500">Заданий: {s.verifiedTasksCount} · {s.categoryName} · с {fmtDate(s.verifiedAt)}</p>
                </Card>
              ))}
            </div>
          )}
        </Loader>
      </section>
      <section>
        <h2 className="mb-3 text-lg font-semibold">История оценок</h2>
        <Loader loading={asm.loading} error={asm.error} onRetry={asm.reload}>
          {asm.data?.items.length === 0 ? <Empty>Оценок пока нет</Empty> : (
            <div className="space-y-3">
              {asm.data?.items.map((a) => (
                <Card key={a.id}>
                  <button className="flex w-full flex-wrap items-center justify-between gap-2 text-left" onClick={() => setOpen(open === a.id ? null : a.id)} aria-expanded={open === a.id}>
                    <div><div className="font-semibold">{a.taskTitle}</div><div className="text-xs text-slate-500">{fmtDateTime(a.completedAt)}</div></div>
                    <div className="flex items-center gap-3"><ScoreBar value={a.percent} /><Badge tone={a.status === "Completed" ? "green" : "amber"}>{assessmentStatusLabel[a.status]}</Badge></div>
                  </button>
                  {open === a.id && <AssessmentDetail id={a.id} />}
                </Card>
              ))}
            </div>
          )}
          {asm.data && <Pager page={asm.data.page} totalPages={asm.data.totalPages} onPage={setPage} />}
        </Loader>
      </section>
    </div>
  );
}
