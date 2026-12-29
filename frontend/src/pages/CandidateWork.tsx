import { useEffect, useState } from "react";
import { Link, useParams } from "react-router-dom";
import { client, downloadFile, unwrap, uploadFile, type Schemas } from "../api/client";
import { useAiEnabled } from "../components/AiStatus";
import { Icon } from "../components/Icon";
import { AiNote, Alert, Badge, Button, Card, Confirm, Empty, Field, Input, LevelMeter, Loader, LinkButton, PageHeader, Pager, ScoreBar, Seal, SectionTitle, Select, Textarea, cx } from "../components/ui";
import { SealCelebration } from "../lib/fx";
import { useAction, useLoad } from "../lib/hooks";
import { assessmentStatusLabel, assignmentStatusLabel, fmtDate, fmtDateTime, options, skillLevelLabel, submissionStatusLabel } from "../lib/labels";
import { titleIn, useTaskLang } from "../lib/taskLang";
import { Difficulty } from "./TasksPages";

const assignmentTone = (s: Schemas["Enums.AssignmentStatus"]) =>
  s === "Completed" ? "green" : s === "Expired" || s === "Cancelled" ? "red" : s === "RevisionRequested" ? "amber" : "blue";

const STEPS: { key: Schemas["Enums.AssignmentStatus"][]; label: string }[] = [
  { key: ["Assigned"], label: "Взято" },
  { key: ["InProgress", "RevisionRequested"], label: "В работе" },
  { key: ["Submitted"], label: "Отправлено" },
  { key: ["UnderReview"], label: "Проверка" },
  { key: ["Completed"], label: "Подтверждено" },
];

function Stepper({ status }: { status: Schemas["Enums.AssignmentStatus"] }) {
  const cur = STEPS.findIndex((s) => s.key.includes(status));
  if (cur < 0) return null;
  return (
    <ol className="mb-6 grid grid-cols-5 gap-1" aria-label="Ход выполнения">
      {STEPS.map((s, i) => (
        <li key={s.label} aria-current={i === cur ? "step" : undefined} className="text-center">
          <div className={cx("h-1 rounded-full", i <= cur ? "bg-accent" : "bg-line")} />
          <div className={cx("mt-1.5 text-[11px] sm:text-xs", i === cur ? "font-semibold text-ink" : "text-muted")}>{s.label}</div>
        </li>
      ))}
    </ol>
  );
}

export function MyAssignmentsPage() {
  const lang = useTaskLang();
  const [page, setPage] = useState(1);
  const [status, setStatus] = useState<Schemas["Enums.AssignmentStatus"] | "">("");
  const q = useLoad(() => unwrap(client.GET("/api/v1/assignments/mine", { params: { query: { Page: page, PageSize: 12, Status: status || undefined } } })), [page, status]);
  return (
    <div>
      <PageHeader eyebrow="Кандидат" title="Мои решения" subtitle="Задания, которые вы взяли, и их статус."
        actions={<div className="w-56"><Select aria-label="Статус" value={status} onChange={(v) => { setStatus(v); setPage(1); }} placeholder="Все статусы" options={options(assignmentStatusLabel)} /></div>} />
      <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
        {q.data?.items.length === 0 ? (
          <Empty icon="file" action={<LinkButton variant="primary" to="/tasks">Открыть каталог</LinkButton>}>Вы ещё не брали заданий. Выберите первое, чтобы получить печать подтверждения.</Empty>
        ) : (
          <ul className="grid gap-3">
            {q.data?.items.map((a) => (
              <li key={a.id}>
                <Link to={`/my/assignments/${a.id}`} className="flex flex-wrap items-center justify-between gap-4 rounded-lg border border-line bg-surface p-4 lift hover:border-accent sm:p-5">
                  <div className="min-w-0">
                    <div className="font-serif text-lg font-semibold" lang={lang}>{titleIn(lang, a.taskTitle, a.taskTitles)}</div>
                    <div className="mt-1.5 flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-muted">
                      <Difficulty value={a.difficulty} /><span>Срок: {fmtDate(a.dueAt)}</span><span>Попыток: {a.submissionsCount}</span>
                    </div>
                  </div>
                  <div className="flex items-center gap-4">
                    {a.finalPercent != null && <ScoreBar value={a.finalPercent} compact />}
                    <Badge tone={assignmentTone(a.status)}>{assignmentStatusLabel[a.status]}</Badge>
                  </div>
                </Link>
              </li>
            ))}
          </ul>
        )}
        {q.data && <Pager page={q.data.page} totalPages={q.data.totalPages} onPage={setPage} />}
      </Loader>
    </div>
  );
}

/** Предварительная проверка решения ИИ: до отправки эксперту и пока решение ждёт проверки. */
function AiCheck({ submissionId, disabled, before }: { submissionId: string; disabled?: boolean; before?: () => Promise<unknown> }) {
  const a = useAction();
  const [r, setR] = useState<Schemas["Ai.AiSolutionCheckDto"]>();
  const check = async () => {
    const d = await a.run(async () => {
      await before?.();
      return unwrap(client.POST("/api/v1/ai/submissions/{submissionId}/check", { params: { path: { submissionId } } }));
    });
    if (d) setR(d);
  };
  return (
    <section aria-label="Проверка ИИ" className="mt-6 border-t border-line pt-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="min-w-0"><h4 className="font-medium">Проверка ИИ</h4><p className="text-sm text-muted">Покажет слабые места до оценки эксперта. На итоговый балл не влияет.</p></div>
        <Button variant="ai" busy={a.busy} disabled={disabled} onClick={check}>{r ? "Проверить ещё раз" : "Проверить с ИИ"}</Button>
      </div>
      <div aria-live="polite">
        {a.busy && <p className="mt-3 text-sm text-muted">ИИ читает решение. Это может занять до минуты.</p>}
        {a.error && <div className="mt-3"><Alert>{a.error}</Alert></div>}
        {r && !a.busy && (
          <div className="mt-4 space-y-3 text-sm">
            <ScoreBar value={r.percent} />
            {r.comment && <p className="whitespace-pre-wrap rounded-md bg-sunken p-3">{r.comment}</p>}
            <ul className="divide-y divide-line">
              {r.scores.map((s) => (
                <li key={s.criterionId} className="flex items-start justify-between gap-4 py-2.5">
                  <div className="min-w-0"><div className="font-medium">{s.name}</div>{s.comment && <div className="text-muted">{s.comment}</div>}</div>
                  <span className="num shrink-0 text-base font-semibold">{s.score}<span className="text-xs font-normal text-muted"> / {s.maxScore}</span></span>
                </li>
              ))}
            </ul>
            <AiNote>{r.notice}</AiNote>
          </div>
        )}
      </div>
    </section>
  );
}

function SubmissionEditor({ s, aiEnabled, onChanged }: { s: Schemas["Submissions.SubmissionDto"]; aiEnabled: boolean; onChanged: () => void }) {
  const a = useAction();
  const editable = s.status === "Draft";
  const [content, setContent] = useState(s.content ?? "");
  const [url, setUrl] = useState("");
  const [title, setTitle] = useState("");
  useEffect(() => setContent(s.content ?? ""), [s.content]);

  const persist = () => unwrap(client.PUT("/api/v1/submissions/{id}", { params: { path: { id: s.id } }, body: { content } }));
  const save = () => a.run(async () => { await persist(); onChanged(); }, "Черновик сохранён");
  const submit = () => a.run(async () => {
    await persist();
    await unwrap(client.POST("/api/v1/submissions/{id}/submit", { params: { path: { id: s.id } } }));
    onChanged();
  }, "Решение отправлено на проверку");
  const addLink = () => a.run(async () => {
    await persist();
    await unwrap(client.POST("/api/v1/submissions/{id}/links", { params: { path: { id: s.id } }, body: { url, title: title || null } }));
    setUrl(""); setTitle(""); onChanged();
  });
  const upload = (f?: File | null) => f && a.run(async () => { await persist(); await uploadFile(`/api/v1/submissions/${s.id}/files`, f); onChanged(); });
  const remove = (aid: string) => a.run(async () => { await unwrap(client.DELETE("/api/v1/submissions/{id}/attachments/{attachmentId}", { params: { path: { id: s.id, attachmentId: aid } } })); onChanged(); });

  return (
    <Card>
      <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
        <h3 className="text-xl">Попытка <span className="num">№{s.version}</span></h3>
        <div className="flex items-center gap-3">
          {s.assessmentPercent != null && <ScoreBar value={s.assessmentPercent} compact />}
          <Badge tone={s.status === "Assessed" ? "green" : s.status === "RevisionRequested" ? "amber" : "slate"}>{submissionStatusLabel[s.status]}</Badge>
        </div>
      </div>
      {a.error && <div className="mb-3"><Alert>{a.error}</Alert></div>}
      {s.reviewerComment && <div className="mb-3"><Alert kind={s.status === "RevisionRequested" ? "warn" : "info"}><b>Комментарий проверяющего:</b> {s.reviewerComment}</Alert></div>}

      {editable ? (
        <Field label="Текст решения" hint="Опишите решение. Ссылки на репозиторий или демо можно добавить ниже.">
          <Textarea rows={9} value={content} maxLength={50000} onChange={(e) => setContent(e.target.value)} />
        </Field>
      ) : <pre className="whitespace-pre-wrap rounded-md bg-sunken p-4 font-sans text-sm">{s.content || "(без текста)"}</pre>}

      <div className="mt-5">
        <h4 className="eyebrow mb-2">Вложения</h4>
        {s.attachments.length === 0 ? <p className="text-sm text-muted">Вложений нет</p> : (
          <ul className="space-y-1.5 text-sm">
            {s.attachments.map((at) => (
              <li key={at.id} className="flex items-center justify-between gap-2 rounded-md border border-line bg-bg px-3 py-2">
                <span className="flex min-w-0 items-center gap-2"><Icon name={at.type === "Link" ? "link" : "file"} size={15} className="shrink-0 text-muted" />
                  {at.type === "Link"
                    ? <a className="truncate font-medium text-accent-ink underline-offset-2 hover:underline" href={at.url ?? "#"} target="_blank" rel="noreferrer noopener">{at.fileName || at.url}</a>
                    : <button type="button" className="truncate text-left font-medium text-accent-ink underline-offset-2 hover:underline" onClick={() => downloadFile(`/api/v1/submissions/${s.id}/attachments/${at.id}/download`, at.fileName ?? "file")}>{at.fileName} <span className="font-normal text-muted">({Math.ceil(at.sizeBytes / 1024)} КБ)</span></button>}
                </span>
                {editable && <button type="button" aria-label="Удалить вложение" className="rounded p-1 text-muted hover:text-danger" onClick={() => remove(at.id)}><Icon name="trash" size={15} /></button>}
              </li>
            ))}
          </ul>
        )}
        {editable && (
          <div className="mt-4 grid gap-4 sm:grid-cols-2">
            <div className="space-y-2">
              <Input aria-label="Ссылка" placeholder="https://github.com/..." value={url} onChange={(e) => setUrl(e.target.value)} />
              <Input aria-label="Название ссылки" placeholder="Название ссылки (необязательно)" value={title} onChange={(e) => setTitle(e.target.value)} />
              <Button variant="secondary" disabled={!url} onClick={addLink}>Добавить ссылку</Button>
            </div>
            <Field label="Файл" hint="pdf, png, jpg, zip, docx, xlsx, txt, md, json, csv, до 10 МБ">
              <input type="file" className="block w-full text-sm file:mr-3 file:rounded-md file:border file:border-line-strong file:bg-surface file:px-3 file:py-1.5 file:text-sm" onChange={(e) => { upload(e.target.files?.[0]); e.target.value = ""; }} />
            </Field>
          </div>
        )}
      </div>

      {aiEnabled && ["Draft", "Submitted", "UnderReview"].includes(s.status) &&
        <AiCheck submissionId={s.id} before={editable ? persist : undefined} disabled={!content.trim() && s.attachments.length === 0} />}

      {editable && (
        <div className="mt-6 flex flex-wrap gap-2 border-t border-line pt-5">
          <Button variant="secondary" onClick={save} busy={a.busy}>Сохранить черновик</Button>
          <Button onClick={submit} busy={a.busy} disabled={!content.trim() && s.attachments.length === 0}>Отправить на проверку</Button>
        </div>
      )}
      {s.assessmentId && s.status === "Assessed" && <p className="mt-4 text-sm"><Link className="font-medium text-accent-ink underline-offset-2 hover:underline" to="/my/results">Подробная оценка — в разделе «Навыки»</Link></p>}
    </Card>
  );
}

export function AssignmentPage() {
  const { id = "" } = useParams();
  const asg = useLoad(() => unwrap(client.GET("/api/v1/assignments/{id}", { params: { path: { id } } })), [id]);
  const subs = useLoad(() => unwrap(client.GET("/api/v1/assignments/{id}/submissions", { params: { path: { id } } })), [id]);
  const a = useAction();
  const aiEnabled = useAiEnabled();
  const [confirm, setConfirm] = useState(false);
  const reloadAll = () => { asg.reload(); subs.reload(); };
  const as = asg.data;
  const lang = useTaskLang();
  const taskTitle = as && titleIn(lang, as.taskTitle, as.taskTitles);
  const list = (subs.data ?? []) as Schemas["Submissions.SubmissionDto"][];
  const sealKey = `sp.sealed.${id}`;
  const [celebrate, setCelebrate] = useState(false);
  useEffect(() => {
    if (as?.status === "Completed" && !localStorage.getItem(sealKey)) setCelebrate(true);
  }, [as?.status, sealKey]);
  const closeCelebrate = () => { localStorage.setItem(sealKey, "1"); setCelebrate(false); };
  const canStart = as && ["Assigned", "InProgress", "RevisionRequested"].includes(as.status) && list.every((s) => s.status !== "Draft");

  const newDraft = () => a.run(async () => { await unwrap(client.POST("/api/v1/assignments/{id}/submissions", { params: { path: { id }, }, body: { content: "" } })); reloadAll(); });
  const cancel = () => a.run(async () => { await unwrap(client.POST("/api/v1/assignments/{id}/cancel", { params: { path: { id } } })); setConfirm(false); reloadAll(); }, "Вы отказались от задания");
  const restart = () => a.run(async () => { await unwrap(client.POST("/api/v1/assignments/{id}/restart", { params: { path: { id } } })); reloadAll(); }, "Задание перезапущено");

  return (
    <div className="mx-auto max-w-3xl">
      {celebrate && <SealCelebration skill={taskTitle} onClose={closeCelebrate} />}
      <Link to="/my/assignments" className="mb-4 inline-flex items-center gap-1 text-sm text-muted hover:text-ink">← Мои решения</Link>
      <Loader loading={asg.loading} error={asg.error} onRetry={asg.reload}>
        {as && (
          <>
            <PageHeader eyebrow="Решение" title={taskTitle ?? "Задание"} subtitle={`Срок сдачи: ${fmtDateTime(as.dueAt)}`}
              actions={<><Badge tone={assignmentTone(as.status)}>{assignmentStatusLabel[as.status]}</Badge><LinkButton variant="ghost" to={`/tasks/${as.taskId}`}>Условие</LinkButton></>} />
            <Stepper status={as.status} />
            {a.error && <div className="mb-4"><Alert>{a.error}</Alert></div>}
            {as.status === "Expired" && <div className="mb-4"><Alert kind="warn">Срок истёк. Задание можно перезапустить.</Alert></div>}
            <div className="mb-5 flex flex-wrap gap-2">
              {canStart && <Button onClick={newDraft} busy={a.busy}>{list.length ? "Новая попытка" : "Начать решение"}</Button>}
              {as.status === "Expired" && <Button onClick={restart} busy={a.busy}>Перезапустить</Button>}
              {["Assigned", "InProgress"].includes(as.status) && <Button variant="ghost" onClick={() => setConfirm(true)}>Отказаться от задания</Button>}
            </div>
            <Confirm open={confirm} title="Отказаться от задания?" confirmLabel="Отказаться" busy={a.busy} onClose={() => setConfirm(false)} onConfirm={cancel}
              text="Задание уйдёт из вашего списка. Черновики решений не будут проверены." />
          </>
        )}
      </Loader>
      <Loader loading={subs.loading} error={subs.error} onRetry={subs.reload}>
        <div className="space-y-5">{[...list].sort((x, y) => y.version - x.version).map((s) => <SubmissionEditor key={s.id} s={s} aiEnabled={aiEnabled} onChanged={reloadAll} />)}</div>
      </Loader>
    </div>
  );
}

function AssessmentDetail({ id }: { id: string }) {
  const q = useLoad(() => unwrap(client.GET("/api/v1/assessments/{id}", { params: { path: { id } } })), [id]);
  return (
    <Loader loading={q.loading} error={q.error} onRetry={q.reload} rows={1}>
      {q.data && (
        <div className="mt-4 space-y-4 border-t border-line pt-4 text-sm">
          <ul className="divide-y divide-line">
            {q.data.scores.map((s) => (
              <li key={s.criterionId} className="flex items-start justify-between gap-4 py-2.5">
                <div><div className="font-medium">{s.name}</div>{s.comment && <div className="text-muted">{s.comment}</div>}</div>
                <span className="num shrink-0 text-base font-semibold">{s.score ?? 0}<span className="text-xs font-normal text-muted"> / {s.maxScore}</span></span>
              </li>
            ))}
          </ul>
          {q.data.skillScores.length > 0 && <div className="flex flex-wrap gap-2">{q.data.skillScores.map((k) => <Badge key={k.skillId} tone="green">{k.skillName}: {Math.round(k.percent)}%</Badge>)}</div>}
          {q.data.comment && <p className="rounded-md bg-sunken p-3"><b>Комментарий:</b> {q.data.comment}</p>}
          <p className="text-xs text-muted">Оценщик: {q.data.evaluatorName}</p>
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
    <div className="space-y-10">
      <PageHeader eyebrow="Кандидат" title="Мои навыки" subtitle="Подтверждённые навыки и история проверок."
        actions={<LinkButton variant="secondary" to="/profile/preview">Как меня видят работодатели</LinkButton>} />
      <section>
        <SectionTitle aside={<span className="text-sm text-muted">Подтверждено: <span className="num font-semibold text-ink">{verified.length}</span></span>}>Паспорт навыков</SectionTitle>
        <Loader loading={skills.loading} error={skills.error} onRetry={skills.reload}>
          {verified.length === 0 ? (
            <Empty icon="shield" action={<LinkButton variant="primary" to="/tasks">Выбрать задание</LinkButton>}>Подтверждённых навыков пока нет. Выполните задание и получите оценку эксперта.</Empty>
          ) : (
            <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
              {verified.map((s) => (
                <li key={s.skillId} className="cert rounded-lg border p-5">
                  <div className="flex items-start justify-between gap-3">
                    <div><div className="font-serif text-xl font-semibold leading-tight">{s.skillName}</div><div className="mt-0.5 text-xs text-muted">{s.categoryName}</div></div>
                    <Seal size={40} animate />
                  </div>
                  <div className="mt-4 space-y-2.5">
                    <LevelMeter level={s.verifiedLevel} label={s.verifiedLevel ? skillLevelLabel[s.verifiedLevel] : undefined} />
                    <ScoreBar value={s.verifiedScore ?? 0} />
                  </div>
                  <p className="mt-4 border-t border-line pt-3 text-xs text-muted">Заданий: <span className="num font-semibold text-ink">{s.verifiedTasksCount}</span> · с {fmtDate(s.verifiedAt)}</p>
                </li>
              ))}
            </ul>
          )}
        </Loader>
      </section>
      <section>
        <SectionTitle>История оценок</SectionTitle>
        <Loader loading={asm.loading} error={asm.error} onRetry={asm.reload}>
          {asm.data?.items.length === 0 ? <Empty icon="clock">Оценок пока нет. Они появятся после проверки ваших решений.</Empty> : (
            <ul className="space-y-3">
              {asm.data?.items.map((a) => (
                <li key={a.id} className="rounded-lg border border-line bg-surface p-4 sm:p-5">
                  <button type="button" className="flex w-full flex-wrap items-center justify-between gap-3 text-left" onClick={() => setOpen(open === a.id ? null : a.id)} aria-expanded={open === a.id}>
                    <div><div className="font-serif text-lg font-semibold">{a.taskTitle}</div><div className="text-xs text-muted">{fmtDateTime(a.completedAt)}</div></div>
                    <div className="flex items-center gap-3"><ScoreBar value={a.percent} compact /><Badge tone={a.status === "Completed" ? "green" : "amber"}>{assessmentStatusLabel[a.status]}</Badge></div>
                  </button>
                  {open === a.id && <AssessmentDetail id={a.id} />}
                </li>
              ))}
            </ul>
          )}
          {asm.data && <Pager page={asm.data.page} totalPages={asm.data.totalPages} onPage={setPage} />}
        </Loader>
      </section>
    </div>
  );
}
