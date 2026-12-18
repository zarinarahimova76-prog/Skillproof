import { useEffect, useState, type FormEvent } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";
import { client, downloadFile, unwrap, type Schemas } from "../api/client";
import { useAiEnabled } from "../components/AiStatus";
import { Icon } from "../components/Icon";
import { AiNote, Alert, Badge, Button, Card, Confirm, Empty, Field, Input, Loader, LinkButton, PageHeader, Pager, ScoreBar, SectionTitle, Select, Textarea, cx } from "../components/ui";
import { useAction, useLoad } from "../lib/hooks";
import { assessmentStatusLabel, difficultyLabel, fmtDateTime, options, submissionStatusLabel } from "../lib/labels";
import { Difficulty } from "./TasksPages";

export function EvaluatorPage() {
  const nav = useNavigate();
  const [page, setPage] = useState(1);
  const queue = useLoad(() => unwrap(client.GET("/api/v1/submissions/review-queue", { params: { query: { Page: page, PageSize: 10 } } })), [page]);
  const mine = useLoad(() => unwrap(client.GET("/api/v1/assessments/evaluated", { params: { query: { Page: 1, PageSize: 10 } } })), []);
  const a = useAction();

  const open = async (it: Schemas["Submissions.ReviewQueueItemDto"]) => {
    if (it.assessmentId) return nav(`/evaluator/assessments/${it.assessmentId}`);
    const asm = await a.run(() => unwrap(client.POST("/api/v1/submissions/{id}/review", { params: { path: { id: it.submissionId } } })));
    if (asm) nav(`/evaluator/assessments/${asm.id}`);
  };

  return (
    <div className="space-y-10">
      <PageHeader eyebrow="Оценщик" title="Проверка решений" subtitle="Оценивайте работы кандидатов по критериям и создавайте задания."
        actions={<LinkButton variant="primary" to="/evaluator/tasks/new"><Icon name="plus" size={16} />Новое задание</LinkButton>} />
      {a.error && <Alert>{a.error}</Alert>}
      <section>
        <SectionTitle aside={queue.data && <span className="text-sm text-muted">в очереди: <span className="num font-semibold text-ink">{queue.data.totalCount}</span></span>}>Очередь проверки</SectionTitle>
        <Loader loading={queue.loading} error={queue.error} onRetry={queue.reload}>
          {queue.data?.items.length === 0 ? <Empty icon="check">Очередь пуста: все присланные решения проверены.</Empty> : (
            <ul className="space-y-2.5">
              {queue.data?.items.map((it) => (
                <li key={it.submissionId} className="flex flex-wrap items-center justify-between gap-4 rounded-lg border border-line bg-surface p-4 sm:p-5">
                  <div className="min-w-0">
                    <div className="font-serif text-lg font-semibold">{it.taskTitle}</div>
                    <div className="mt-1 flex flex-wrap items-center gap-x-3 gap-y-1 text-sm text-muted">
                      <span>{it.candidateName}</span><span>попытка №{it.version}</span><span>{fmtDateTime(it.submittedAt)}</span><Difficulty value={it.difficulty} />
                    </div>
                  </div>
                  <div className="flex items-center gap-3">
                    <Badge tone={it.assessmentId ? "blue" : "amber"}>{submissionStatusLabel[it.status]}</Badge>
                    <Button onClick={() => open(it)} busy={a.busy}>{it.assessmentId ? "Продолжить" : "Взять на проверку"}</Button>
                  </div>
                </li>
              ))}
            </ul>
          )}
          {queue.data && <Pager page={queue.data.page} totalPages={queue.data.totalPages} onPage={setPage} />}
        </Loader>
      </section>
      <section>
        <SectionTitle>Мои оценки</SectionTitle>
        <Loader loading={mine.loading} error={mine.error} onRetry={mine.reload}>
          {mine.data?.items.length === 0 ? <Empty icon="clock">Оценок пока нет.</Empty> : (
            <ul className="space-y-2.5">{mine.data?.items.map((x) => (
              <li key={x.id}>
                <Link to={`/evaluator/assessments/${x.id}`} className="flex flex-wrap items-center justify-between gap-3 rounded-lg border border-line bg-surface p-4 transition-colors hover:border-accent">
                  <div><div className="font-medium">{x.taskTitle}</div><div className="text-sm text-muted">{x.candidateName}</div></div>
                  <div className="flex items-center gap-3"><ScoreBar value={x.percent} compact /><Badge tone={x.status === "Completed" ? "green" : "amber"}>{assessmentStatusLabel[x.status]}</Badge></div>
                </Link>
              </li>))}</ul>
          )}
        </Loader>
      </section>
    </div>
  );
}

export function AssessmentPage() {
  const { id = "" } = useParams();
  const enabled = useAiEnabled();
  const q = useLoad(() => unwrap(client.GET("/api/v1/assessments/{id}", { params: { path: { id } } })), [id]);
  const asm = q.data;
  const sub = useLoad(() => asm ? unwrap(client.GET("/api/v1/submissions/{id}", { params: { path: { id: asm.submissionId } } })) : Promise.resolve(undefined), [asm?.submissionId]);
  const a = useAction();
  const ai = useAction();
  const [scores, setScores] = useState<Record<string, { score: string; comment: string }>>({});
  const [comment, setComment] = useState("");
  const [aiInfo, setAiInfo] = useState<string | null>(null);
  const [askRevise, setAskRevise] = useState(false);

  useEffect(() => {
    if (!asm) return;
    setScores(Object.fromEntries(asm.scores.map((s) => [s.criterionId, { score: s.score != null ? String(s.score) : "", comment: s.comment ?? "" }])));
    setComment(asm.comment ?? "");
  }, [asm]);

  const editable = asm?.status === "Draft";
  const total = asm ? asm.scores.reduce((sum, s) => sum + (Number(scores[s.criterionId]?.score) || 0), 0) : 0;
  const max = asm ? asm.scores.reduce((sum, s) => sum + s.maxScore, 0) : 0;
  const pct = max ? Math.round((total / max) * 100) : 0;
  const payload = () => ({ comment: comment || null, scores: asm!.scores.map((s) => ({ criterionId: s.criterionId, score: Number(scores[s.criterionId]?.score) || 0, comment: scores[s.criterionId]?.comment || null })) });

  const suggest = async () => {
    const d = await ai.run(() => unwrap(client.POST("/api/v1/ai/assessments/{assessmentId}/suggest", { params: { path: { assessmentId: id } } })));
    if (!d) return;
    setScores((cur) => { const n = { ...cur }; for (const s of d.scores) n[s.criterionId] = { score: String(s.score), comment: s.comment ?? "" }; return n; });
    if (d.comment) setComment(d.comment);
    setAiInfo(d.notice ?? null);
  };
  const save = () => a.run(async () => { await unwrap(client.PUT("/api/v1/assessments/{id}/scores", { params: { path: { id } }, body: payload() })); q.reload(); }, "Баллы сохранены");
  const complete = () => a.run(async () => {
    await unwrap(client.PUT("/api/v1/assessments/{id}/scores", { params: { path: { id } }, body: payload() }));
    await unwrap(client.POST("/api/v1/assessments/{id}/complete", { params: { path: { id } }, body: { comment: comment || null } }));
    q.reload();
  }, "Оценка завершена, навыки кандидата обновлены");
  const revise = async () => {
    await a.run(async () => {
      if (!comment.trim()) throw new Error("Для запроса доработки напишите комментарий кандидату.");
      await unwrap(client.POST("/api/v1/assessments/{id}/request-revision", { params: { path: { id } }, body: { comment } }));
      q.reload();
    }, "Кандидату отправлен запрос на доработку");
    setAskRevise(false);
  };

  return (
    <div>
      <Link to="/evaluator" className="mb-4 inline-flex items-center gap-1 text-sm text-muted hover:text-ink">← К очереди</Link>
      <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
        {asm && (<>
          <PageHeader eyebrow="Оценка решения" title={asm.taskTitle ?? "Оценка"} subtitle={`Попытка №${asm.submissionVersion} · ${fmtDateTime(asm.createdAt)}`}
            actions={<Badge tone={asm.status === "Completed" ? "green" : "amber"}>{assessmentStatusLabel[asm.status]}</Badge>} />
          <div className="grid gap-6 lg:grid-cols-2">
            <section aria-label="Решение кандидата" className="lg:sticky lg:top-24 lg:max-h-[calc(100vh-7rem)] lg:self-start lg:overflow-auto">
              <Card>
                <SectionTitle>Решение кандидата</SectionTitle>
                <Loader loading={sub.loading} error={sub.error} rows={1}>
                  <pre className="whitespace-pre-wrap rounded-md bg-sunken p-4 font-sans text-sm leading-relaxed">{sub.data?.content || "(без текста)"}</pre>
                  {sub.data && sub.data.attachments.length > 0 && (
                    <ul className="mt-4 space-y-1.5 text-sm">{sub.data.attachments.map((at) => (
                      <li key={at.id} className="flex items-center gap-2 rounded-md border border-line bg-bg px-3 py-2"><Icon name={at.type === "Link" ? "link" : "file"} size={15} className="shrink-0 text-muted" />
                        {at.type === "Link"
                          ? <a className="truncate font-medium text-accent-ink underline-offset-2 hover:underline" href={at.url ?? "#"} target="_blank" rel="noreferrer noopener">{at.fileName || at.url}</a>
                          : <button type="button" className="truncate font-medium text-accent-ink underline-offset-2 hover:underline" onClick={() => downloadFile(`/api/v1/submissions/${sub.data!.id}/attachments/${at.id}/download`, at.fileName ?? "file")}>{at.fileName}</button>}</li>))}</ul>)}
                </Loader>
              </Card>
            </section>

            <section aria-label="Оценка по критериям">
              <Card>
                <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
                  <h2 className="text-lg">Оценка по критериям</h2>
                  {editable && <Button variant="ai" busy={ai.busy} disabled={!enabled} onClick={suggest} title={enabled ? "Заполнить форму черновиком от AI" : "AI не настроен на сервере"}>AI-черновик оценки</Button>}
                </div>
                {!enabled && editable && <p className="mb-3 text-xs text-muted">AI-функции отключены: на сервере не задан ключ ANTHROPIC_API_KEY.</p>}
                {ai.error && <div className="mb-3"><Alert>{ai.error}</Alert></div>}
                {aiInfo && <div className="mb-3"><AiNote>{aiInfo} Проверьте и при необходимости исправьте баллы перед сохранением.</AiNote></div>}
                {a.error && <div className="mb-3"><Alert>{a.error}</Alert></div>}
                <ul className="space-y-3">
                  {asm.scores.map((s) => {
                    const val = Number(scores[s.criterionId]?.score) || 0;
                    return (
                      <li key={s.criterionId} className="rounded-md border border-line p-3.5">
                        <div className="flex flex-wrap items-start justify-between gap-3">
                          <div className="min-w-0 flex-1"><div className="font-medium">{s.name}</div>{s.description && <div className="text-sm text-muted">{s.description}</div>}</div>
                          <div className="flex items-center gap-2 text-sm">
                            <Input aria-label={`Балл: ${s.name}`} className="num w-20 text-center" type="number" min={0} max={s.maxScore} step="0.5" disabled={!editable}
                              value={scores[s.criterionId]?.score ?? ""} onChange={(e) => setScores({ ...scores, [s.criterionId]: { ...scores[s.criterionId], score: e.target.value } })} />
                            <span className="text-muted">/ {s.maxScore}</span>
                          </div>
                        </div>
                        <div className="mt-2.5 h-1 overflow-hidden rounded-full bg-sunken"><div className={cx("h-full rounded-full transition-[width]", val > s.maxScore ? "bg-danger" : "bg-accent")} style={{ width: `${Math.min(100, (val / s.maxScore) * 100)}%` }} /></div>
                        <Input className="mt-3" placeholder="Комментарий по критерию" aria-label={`Комментарий: ${s.name}`} disabled={!editable} value={scores[s.criterionId]?.comment ?? ""}
                          onChange={(e) => setScores({ ...scores, [s.criterionId]: { ...scores[s.criterionId], comment: e.target.value } })} />
                      </li>
                    );
                  })}
                </ul>
                <div className="mt-5 flex items-baseline justify-between border-t border-line pt-4">
                  <span className="eyebrow">Итого</span>
                  <span className="num text-2xl font-semibold">{total}<span className="text-base text-muted"> / {max}</span> <span className="text-accent">{pct}%</span></span>
                </div>
                <div className="mt-4"><Field label="Общий комментарий кандидату"><Textarea rows={4} disabled={!editable} value={comment} onChange={(e) => setComment(e.target.value)} /></Field></div>
                {editable && (
                  <div className="mt-5 flex flex-wrap gap-2">
                    <Button variant="secondary" onClick={save} busy={a.busy}>Сохранить черновик</Button>
                    <Button onClick={complete} busy={a.busy}>Завершить оценку</Button>
                    <Button variant="ghost" className="text-danger" onClick={() => setAskRevise(true)}>Запросить доработку</Button>
                  </div>
                )}
                {asm.status === "Completed" && asm.skillScores.length > 0 && <div className="mt-4 flex flex-wrap gap-2">{asm.skillScores.map((k) => <Badge key={k.skillId} tone="green">{k.skillName}: {Math.round(k.percent)}%</Badge>)}</div>}
              </Card>
            </section>
          </div>
          <Confirm open={askRevise} title="Запросить доработку?" confirmLabel="Запросить" busy={a.busy} onClose={() => setAskRevise(false)} onConfirm={revise}
            text="Кандидат получит ваш общий комментарий и сможет отправить новую попытку. Текущая оценка будет закрыта." />
        </>)}
      </Loader>
    </div>
  );
}

interface CritRow { name: string; description: string; maxScore: string; skillId: string }

export function TaskEditorPage() {
  const nav = useNavigate();
  const enabled = useAiEnabled();
  const skills = useLoad(() => unwrap(client.GET("/api/v1/skills", { params: { query: { PageSize: 100 } } })), []);
  const profs = useLoad(() => unwrap(client.GET("/api/v1/professions")), []);
  const a = useAction();
  const gen = useAction();
  const [f, setF] = useState({ title: "", description: "", instructions: "", difficulty: "Medium" as Schemas["Enums.TaskDifficulty"], durationDays: "7", professionId: "" });
  const [skillIds, setSkillIds] = useState<string[]>([]);
  const [crit, setCrit] = useState<CritRow[]>([{ name: "", description: "", maxScore: "10", skillId: "" }]);
  const [aiSkill, setAiSkill] = useState("");
  const [aiDiff, setAiDiff] = useState<Schemas["Enums.TaskDifficulty"]>("Medium");
  const [aiTopic, setAiTopic] = useState("");

  const skillOptions = (skills.data?.items ?? []).map((s) => ({ value: s.id, label: s.name ?? "" }));
  const setRow = (i: number, p: Partial<CritRow>) => setCrit((c) => c.map((r, j) => (j === i ? { ...r, ...p } : r)));

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    const t = await a.run(() => unwrap(client.POST("/api/v1/tasks", { body: {
      title: f.title, description: f.description, instructions: f.instructions || null, difficulty: f.difficulty, professionId: f.professionId || null,
      durationDays: Number(f.durationDays) || 7, skillIds,
      criteria: crit.filter((c) => c.name.trim()).map((c) => ({ name: c.name, description: c.description || null, maxScore: Number(c.maxScore) || 1, skillId: c.skillId || null })) } })), "Черновик задания создан");
    if (t) nav(`/tasks/${t.id}`);
  };

  const generate = async () => {
    const t = await gen.run(() => unwrap(client.POST("/api/v1/ai/tasks/generate", { body: { skillId: aiSkill, difficulty: aiDiff, topic: aiTopic || null, professionId: null } })), "Черновик сгенерирован");
    if (t) nav(`/tasks/${t.id}`);
  };

  return (
    <div className="mx-auto max-w-3xl space-y-6">
      <PageHeader eyebrow="Оценщик" title="Новое задание" subtitle="Задание создаётся черновиком. После проверки его нужно опубликовать." />
      <Card className="border-accent/40 bg-accent-soft/40">
        <SectionTitle>Сгенерировать задание с помощью AI</SectionTitle>
        <p className="-mt-2 mb-4 text-sm text-muted">AI создаст черновик с критериями оценки. Вы сможете проверить его и опубликовать.</p>
        {!enabled && <p className="mb-3 text-xs text-muted">AI-функции отключены: на сервере не задан ключ ANTHROPIC_API_KEY.</p>}
        {gen.error && <div className="mb-3"><Alert>{gen.error}</Alert></div>}
        <div className="grid gap-3 sm:grid-cols-3">
          <Field label="Навык"><Select value={aiSkill} onChange={setAiSkill} placeholder="Выберите" options={skillOptions} /></Field>
          <Field label="Сложность"><Select value={aiDiff} onChange={(v) => v && setAiDiff(v)} options={options(difficultyLabel)} /></Field>
          <Field label="Тема (необязательно)"><Input value={aiTopic} maxLength={300} onChange={(e) => setAiTopic(e.target.value)} /></Field>
        </div>
        <Button className="mt-4" variant="ai" disabled={!enabled || !aiSkill} busy={gen.busy} onClick={generate}>Сгенерировать черновик</Button>
        {gen.busy && <p className="mt-2 text-xs text-muted">Генерация может занять до минуты…</p>}
      </Card>

      <Card>
        <SectionTitle>Создать вручную</SectionTitle>
        <form onSubmit={submit} className="space-y-4">
          {a.error && <Alert>{a.error}</Alert>}
          <Field label="Название"><Input required maxLength={200} value={f.title} onChange={(e) => setF({ ...f, title: e.target.value })} /></Field>
          <Field label="Описание"><Textarea required rows={5} value={f.description} onChange={(e) => setF({ ...f, description: e.target.value })} /></Field>
          <Field label="Инструкции"><Textarea rows={4} value={f.instructions} onChange={(e) => setF({ ...f, instructions: e.target.value })} /></Field>
          <div className="grid gap-3 sm:grid-cols-3">
            <Field label="Сложность"><Select value={f.difficulty} onChange={(v) => v && setF({ ...f, difficulty: v })} options={options(difficultyLabel)} /></Field>
            <Field label="Срок, дней"><Input type="number" min={1} max={90} value={f.durationDays} onChange={(e) => setF({ ...f, durationDays: e.target.value })} /></Field>
            <Field label="Профессия"><Select value={f.professionId} onChange={(v) => setF({ ...f, professionId: v })} placeholder="Не выбрана" options={(profs.data ?? []).map((p) => ({ value: p.id, label: p.name ?? "" }))} /></Field>
          </div>
          <fieldset><legend className="mb-2 text-sm font-medium">Проверяемые навыки</legend>
            <div className="flex flex-wrap gap-1.5">{skillOptions.map((s) => { const on = skillIds.includes(s.value); return (
              <button key={s.value} type="button" aria-pressed={on} onClick={() => setSkillIds(on ? skillIds.filter((x) => x !== s.value) : [...skillIds, s.value])}
                className={cx("rounded-full border px-3 py-1 text-xs font-medium transition-colors", on ? "border-accent bg-accent text-on-accent" : "border-line-strong hover:bg-sunken")}>{s.label}</button>); })}</div></fieldset>
          <fieldset className="space-y-2.5"><legend className="mb-2 text-sm font-medium">Критерии оценки</legend>
            {crit.map((c, i) => (
              <div key={i} className="grid gap-2 rounded-md border border-line p-3 sm:grid-cols-[1fr_6rem_12rem_auto]">
                <Input placeholder="Название критерия" aria-label="Название критерия" value={c.name} onChange={(e) => setRow(i, { name: e.target.value })} />
                <Input type="number" min={1} max={100} aria-label="Максимум баллов" value={c.maxScore} onChange={(e) => setRow(i, { maxScore: e.target.value })} />
                <Select aria-label="Навык критерия" value={c.skillId} onChange={(v) => setRow(i, { skillId: v })} placeholder="Навык" options={skillOptions.filter((s) => skillIds.includes(s.value))} />
                <button type="button" className="rounded-md p-2 text-muted hover:text-danger" aria-label="Удалить критерий" onClick={() => setCrit(crit.filter((_, j) => j !== i))}><Icon name="trash" size={16} /></button>
                <Input className="sm:col-span-4" placeholder="Описание критерия" aria-label="Описание критерия" value={c.description} onChange={(e) => setRow(i, { description: e.target.value })} />
              </div>))}
            <Button variant="secondary" onClick={() => setCrit([...crit, { name: "", description: "", maxScore: "10", skillId: "" }])}><Icon name="plus" size={15} />Критерий</Button>
          </fieldset>
          <Button type="submit" busy={a.busy}>Создать черновик</Button>
        </form>
      </Card>
    </div>
  );
}
