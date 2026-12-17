import { useEffect, useState, type FormEvent } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";
import { client, downloadFile, unwrap, type Schemas } from "../api/client";
import { useAiEnabled } from "../components/AiStatus";
import { AiNote, Alert, Badge, Button, Card, Empty, Field, Input, Loader, PageHeader, Pager, ScoreBar, Select, Textarea } from "../components/ui";
import { useAction, useLoad } from "../lib/hooks";
import { assessmentStatusLabel, difficultyLabel, fmtDateTime, options, submissionStatusLabel } from "../lib/labels";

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
    <div className="space-y-6">
      <PageHeader title="Панель оценщика" subtitle="Проверяйте решения кандидатов и создавайте задания"
        actions={<Link className="rounded-lg bg-brand-600 px-3.5 py-2 text-sm font-medium text-white hover:bg-brand-700" to="/evaluator/tasks/new">+ Новое задание</Link>} />
      {a.error && <Alert>{a.error}</Alert>}
      <section>
        <h2 className="mb-3 text-lg font-semibold">Очередь проверки</h2>
        <Loader loading={queue.loading} error={queue.error} onRetry={queue.reload}>
          {queue.data?.items.length === 0 ? <Empty>Очередь пуста — все решения проверены 🎉</Empty> : (
            <div className="space-y-2">
              {queue.data?.items.map((it) => (
                <Card key={it.submissionId}>
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <div><div className="font-semibold">{it.taskTitle}</div>
                      <div className="text-sm text-slate-600">{it.candidateName} · попытка №{it.version} · {fmtDateTime(it.submittedAt)}</div></div>
                    <div className="flex items-center gap-2"><Badge>{difficultyLabel[it.difficulty]}</Badge><Badge tone={it.assessmentId ? "blue" : "amber"}>{submissionStatusLabel[it.status]}</Badge>
                      <Button onClick={() => open(it)} busy={a.busy}>{it.assessmentId ? "Продолжить" : "Взять на проверку"}</Button></div>
                  </div>
                </Card>
              ))}
            </div>
          )}
          {queue.data && <Pager page={queue.data.page} totalPages={queue.data.totalPages} onPage={setPage} />}
        </Loader>
      </section>
      <section>
        <h2 className="mb-3 text-lg font-semibold">Мои оценки</h2>
        <Loader loading={mine.loading} error={mine.error} onRetry={mine.reload}>
          {mine.data?.items.length === 0 ? <Empty>Оценок пока нет</Empty> : (
            <div className="space-y-2">{mine.data?.items.map((x) => (
              <Link key={x.id} to={`/evaluator/assessments/${x.id}`}><Card className="mb-2 transition hover:border-brand-500">
                <div className="flex flex-wrap items-center justify-between gap-2"><div><div className="font-medium">{x.taskTitle}</div><div className="text-sm text-slate-600">{x.candidateName}</div></div>
                  <div className="flex items-center gap-3"><ScoreBar value={x.percent} /><Badge tone={x.status === "Completed" ? "green" : "amber"}>{assessmentStatusLabel[x.status]}</Badge></div></div>
              </Card></Link>))}</div>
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

  useEffect(() => {
    if (!asm) return;
    setScores(Object.fromEntries(asm.scores.map((s) => [s.criterionId, { score: s.score != null ? String(s.score) : "", comment: s.comment ?? "" }])));
    setComment(asm.comment ?? "");
  }, [asm]);

  const editable = asm?.status === "Draft";
  const total = asm ? asm.scores.reduce((sum, s) => sum + (Number(scores[s.criterionId]?.score) || 0), 0) : 0;
  const max = asm ? asm.scores.reduce((sum, s) => sum + s.maxScore, 0) : 0;
  const payload = () => ({ comment: comment || null, scores: asm!.scores.map((s) => ({ criterionId: s.criterionId, score: Number(scores[s.criterionId]?.score) || 0, comment: scores[s.criterionId]?.comment || null })) });

  const suggest = async () => {
    const d = await ai.run(() => unwrap(client.POST("/api/v1/ai/assessments/{assessmentId}/suggest", { params: { path: { assessmentId: id } } })));
    if (!d) return;
    setScores((cur) => { const n = { ...cur }; for (const s of d.scores) n[s.criterionId] = { score: String(s.score), comment: s.comment ?? "" }; return n; });
    if (d.comment) setComment(d.comment);
    setAiInfo(d.notice ?? null);
  };
  const save = () => a.run(async () => { await unwrap(client.PUT("/api/v1/assessments/{id}/scores", { params: { path: { id } }, body: payload() })); q.reload(); }, "Баллы сохранены.");
  const complete = () => a.run(async () => {
    await unwrap(client.PUT("/api/v1/assessments/{id}/scores", { params: { path: { id } }, body: payload() }));
    await unwrap(client.POST("/api/v1/assessments/{id}/complete", { params: { path: { id } }, body: { comment: comment || null } }));
    q.reload();
  }, "Оценка завершена. Навыки кандидата обновлены.");
  const revise = () => a.run(async () => {
    if (!comment.trim()) throw new Error("Для запроса доработки напишите комментарий кандидату.");
    await unwrap(client.POST("/api/v1/assessments/{id}/request-revision", { params: { path: { id } }, body: { comment } }));
    q.reload();
  }, "Кандидату отправлен запрос на доработку.");

  return (
    <div className="mx-auto max-w-4xl space-y-4">
      <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
        {asm && (<>
          <PageHeader title={asm.taskTitle ?? "Оценка"} subtitle={`Попытка №${asm.submissionVersion} · ${fmtDateTime(asm.createdAt)}`}
            actions={<><Badge tone={asm.status === "Completed" ? "green" : "amber"}>{assessmentStatusLabel[asm.status]}</Badge><Link className="text-sm text-brand-700 underline" to="/evaluator">К очереди</Link></>} />
          <Card>
            <h2 className="mb-2 font-semibold">Решение кандидата</h2>
            <Loader loading={sub.loading} error={sub.error}>
              <pre className="max-h-96 overflow-auto whitespace-pre-wrap rounded-lg bg-slate-50 p-3 text-sm">{sub.data?.content || "(без текста)"}</pre>
              {sub.data && sub.data.attachments.length > 0 && (
                <ul className="mt-3 space-y-1 text-sm">{sub.data.attachments.map((at) => (
                  <li key={at.id}>{at.type === "Link"
                    ? <a className="text-brand-700 underline" href={at.url ?? "#"} target="_blank" rel="noreferrer noopener">🔗 {at.fileName || at.url}</a>
                    : <button className="text-brand-700 underline" onClick={() => downloadFile(`/api/v1/submissions/${sub.data!.id}/attachments/${at.id}/download`, at.fileName ?? "file")}>📎 {at.fileName}</button>}</li>))}</ul>)}
            </Loader>
          </Card>

          <Card>
            <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
              <h2 className="font-semibold">Оценка по критериям</h2>
              {editable && <Button variant="ai" busy={ai.busy} disabled={!enabled} onClick={suggest} title={enabled ? "Заполнить форму черновиком от AI" : "AI не настроен на сервере"}>✨ AI-черновик оценки</Button>}
            </div>
            {!enabled && editable && <p className="mb-2 text-xs text-slate-500">AI-функции отключены: на сервере не задан ключ ANTHROPIC_API_KEY.</p>}
            {ai.error && <div className="mb-3"><Alert>{ai.error}</Alert></div>}
            {aiInfo && <div className="mb-3"><AiNote>{aiInfo} Проверьте и при необходимости исправьте баллы перед сохранением.</AiNote></div>}
            {a.error && <div className="mb-3"><Alert>{a.error}</Alert></div>}{a.ok && <div className="mb-3"><Alert kind="success">{a.ok}</Alert></div>}
            <div className="space-y-3">
              {asm.scores.map((s) => (
                <div key={s.criterionId} className="rounded-lg border border-slate-200 p-3">
                  <div className="flex flex-wrap items-start justify-between gap-2"><div><div className="font-medium">{s.name}</div>{s.description && <div className="text-sm text-slate-600">{s.description}</div>}</div>
                    <div className="flex items-center gap-2 text-sm"><Input aria-label={`Балл: ${s.name}`} className="w-24" type="number" min={0} max={s.maxScore} step="0.5" disabled={!editable}
                      value={scores[s.criterionId]?.score ?? ""} onChange={(e) => setScores({ ...scores, [s.criterionId]: { ...scores[s.criterionId], score: e.target.value } })} /> / {s.maxScore}</div></div>
                  <Input className="mt-2" placeholder="Комментарий по критерию" disabled={!editable} value={scores[s.criterionId]?.comment ?? ""}
                    onChange={(e) => setScores({ ...scores, [s.criterionId]: { ...scores[s.criterionId], comment: e.target.value } })} />
                </div>
              ))}
            </div>
            <p className="mt-3 text-sm font-medium">Итого: {total} / {max} ({max ? Math.round((total / max) * 100) : 0}%)</p>
            <div className="mt-3"><Field label="Общий комментарий кандидату"><Textarea rows={4} disabled={!editable} value={comment} onChange={(e) => setComment(e.target.value)} /></Field></div>
            {editable && (
              <div className="mt-4 flex flex-wrap gap-2">
                <Button variant="secondary" onClick={save} busy={a.busy}>Сохранить черновик</Button>
                <Button onClick={complete} busy={a.busy}>Завершить оценку</Button>
                <Button variant="danger" onClick={revise} busy={a.busy}>Запросить доработку</Button>
              </div>
            )}
            {asm.status === "Completed" && <div className="mt-4"><ScoreBar value={asm.percent} />{asm.skillScores.length > 0 && <div className="mt-2 flex flex-wrap gap-2">{asm.skillScores.map((k) => <Badge key={k.skillId} tone="violet">{k.skillName}: {Math.round(k.percent)}%</Badge>)}</div>}</div>}
          </Card>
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
      criteria: crit.filter((c) => c.name.trim()).map((c) => ({ name: c.name, description: c.description || null, maxScore: Number(c.maxScore) || 1, skillId: c.skillId || null })) } })));
    if (t) nav(`/tasks/${t.id}`);
  };

  const generate = async () => {
    const t = await gen.run(() => unwrap(client.POST("/api/v1/ai/tasks/generate", { body: { skillId: aiSkill, difficulty: aiDiff, topic: aiTopic || null, professionId: null } })));
    if (t) nav(`/tasks/${t.id}`);
  };

  return (
    <div className="mx-auto max-w-3xl space-y-5">
      <PageHeader title="Новое задание" subtitle="Задание создаётся черновиком; после проверки его нужно опубликовать" />
      <Card className="border-violet-200 bg-gradient-to-br from-violet-50 to-white">
        <h2 className="font-semibold">✨ Сгенерировать задание с помощью AI</h2>
        <p className="mb-3 text-sm text-slate-600">AI создаст черновик с критериями оценки. Вы сможете проверить его и опубликовать.</p>
        {!enabled && <p className="mb-2 text-xs text-slate-500">AI-функции отключены: на сервере не задан ключ ANTHROPIC_API_KEY.</p>}
        {gen.error && <div className="mb-3"><Alert>{gen.error}</Alert></div>}
        <div className="grid gap-3 sm:grid-cols-3">
          <Field label="Навык"><Select value={aiSkill} onChange={setAiSkill} placeholder="Выберите" options={skillOptions} /></Field>
          <Field label="Сложность"><Select value={aiDiff} onChange={(v) => v && setAiDiff(v)} options={options(difficultyLabel)} /></Field>
          <Field label="Тема (необязательно)"><Input value={aiTopic} maxLength={300} onChange={(e) => setAiTopic(e.target.value)} /></Field>
        </div>
        <Button className="mt-3" variant="ai" disabled={!enabled || !aiSkill} busy={gen.busy} onClick={generate}>Сгенерировать черновик</Button>
        {gen.busy && <p className="mt-2 text-xs text-slate-500">Генерация может занять до минуты…</p>}
      </Card>

      <Card>
        <h2 className="mb-3 font-semibold">Создать вручную</h2>
        <form onSubmit={submit} className="space-y-3">
          {a.error && <Alert>{a.error}</Alert>}
          <Field label="Название"><Input required maxLength={200} value={f.title} onChange={(e) => setF({ ...f, title: e.target.value })} /></Field>
          <Field label="Описание"><Textarea required rows={5} value={f.description} onChange={(e) => setF({ ...f, description: e.target.value })} /></Field>
          <Field label="Инструкции"><Textarea rows={4} value={f.instructions} onChange={(e) => setF({ ...f, instructions: e.target.value })} /></Field>
          <div className="grid gap-3 sm:grid-cols-3">
            <Field label="Сложность"><Select value={f.difficulty} onChange={(v) => v && setF({ ...f, difficulty: v })} options={options(difficultyLabel)} /></Field>
            <Field label="Срок, дней"><Input type="number" min={1} max={90} value={f.durationDays} onChange={(e) => setF({ ...f, durationDays: e.target.value })} /></Field>
            <Field label="Профессия"><Select value={f.professionId} onChange={(v) => setF({ ...f, professionId: v })} placeholder="Не выбрана" options={(profs.data ?? []).map((p) => ({ value: p.id, label: p.name ?? "" }))} /></Field>
          </div>
          <fieldset><legend className="mb-1 text-sm font-medium text-slate-700">Проверяемые навыки</legend>
            <div className="flex flex-wrap gap-2">{skillOptions.map((s) => { const on = skillIds.includes(s.value); return (
              <button key={s.value} type="button" aria-pressed={on} onClick={() => setSkillIds(on ? skillIds.filter((x) => x !== s.value) : [...skillIds, s.value])}
                className={`rounded-full border px-3 py-1 text-xs font-medium ${on ? "border-brand-600 bg-brand-600 text-white" : "border-slate-300 bg-white"}`}>{s.label}</button>); })}</div></fieldset>
          <fieldset className="space-y-2"><legend className="mb-1 text-sm font-medium text-slate-700">Критерии оценки</legend>
            {crit.map((c, i) => (
              <div key={i} className="grid gap-2 rounded-lg border border-slate-200 p-2 sm:grid-cols-[1fr_6rem_12rem_auto]">
                <Input placeholder="Название критерия" value={c.name} onChange={(e) => setRow(i, { name: e.target.value })} />
                <Input type="number" min={1} max={100} aria-label="Максимум баллов" value={c.maxScore} onChange={(e) => setRow(i, { maxScore: e.target.value })} />
                <Select value={c.skillId} onChange={(v) => setRow(i, { skillId: v })} placeholder="Навык" options={skillOptions.filter((s) => skillIds.includes(s.value))} />
                <button type="button" className="text-red-600" aria-label="Удалить критерий" onClick={() => setCrit(crit.filter((_, j) => j !== i))}>✕</button>
                <Input className="sm:col-span-4" placeholder="Описание критерия" value={c.description} onChange={(e) => setRow(i, { description: e.target.value })} />
              </div>))}
            <Button variant="secondary" onClick={() => setCrit([...crit, { name: "", description: "", maxScore: "10", skillId: "" }])}>+ Критерий</Button>
          </fieldset>
          <Button type="submit" busy={a.busy}>Создать черновик</Button>
        </form>
      </Card>
    </div>
  );
}
