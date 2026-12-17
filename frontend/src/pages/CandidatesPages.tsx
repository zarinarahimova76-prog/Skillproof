import { useState } from "react";
import { Link, useParams } from "react-router-dom";
import { client, unwrap, type Schemas } from "../api/client";
import { Alert, Badge, Button, Card, Empty, Field, Input, Loader, PageHeader, Pager, ScoreBar, Select } from "../components/ui";
import { useAuth } from "../lib/auth";
import { useAction, useLoad } from "../lib/hooks";
import { difficultyLabel, educationLabel, fmtDate, options, skillLevelLabel } from "../lib/labels";

type Item = Schemas["Search.CandidateSearchItemDto"];

function FavButton({ id, fav, onChanged }: { id: string; fav: boolean; onChanged?: (v: boolean) => void }) {
  const { hasRole } = useAuth();
  const a = useAction();
  const [isFav, setIsFav] = useState(fav);
  if (!hasRole("Employer")) return null;
  const toggle = () => a.run(async () => {
    if (isFav) await unwrap(client.DELETE("/api/v1/favorites/{candidateProfileId}", { params: { path: { candidateProfileId: id } } }));
    else await unwrap(client.POST("/api/v1/favorites/{candidateProfileId}", { params: { path: { candidateProfileId: id } }, body: { note: null } }));
    setIsFav(!isFav); onChanged?.(!isFav);
  });
  return <Button variant={isFav ? "primary" : "secondary"} busy={a.busy} onClick={toggle} aria-pressed={isFav} title={a.error}>{isFav ? "★ В избранном" : "☆ В избранное"}</Button>;
}

function CandidateCard({ c, onFav }: { c: Item; onFav?: () => void }) {
  return (
    <Card>
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="min-w-0">
          <Link to={`/candidates/${c.profileId}`} className="text-lg font-semibold text-brand-700 hover:underline">{c.fullName}</Link>
          <div className="text-sm text-slate-600">{c.headline || c.professionName || "—"}</div>
          <div className="mt-1 text-xs text-slate-500">{[c.city, c.country].filter(Boolean).join(", ") || "Локация не указана"} · опыт {c.experienceYears} л. · {educationLabel[c.educationLevel]}</div>
        </div>
        <div className="flex flex-col items-end gap-2"><ScoreBar value={c.verifiedScore} /><FavButton id={c.profileId} fav={c.isFavorite} onChanged={() => onFav?.()} /></div>
      </div>
      <div className="mt-3 flex flex-wrap gap-1.5">
        {c.topSkills.length === 0 ? <span className="text-xs text-slate-400">Нет подтверждённых навыков</span> :
          c.topSkills.map((s) => <Badge key={s.skillId} tone="green">✓ {s.skillName} · {skillLevelLabel[s.level]}</Badge>)}
        {c.openToWork && <Badge tone="blue">Открыт к предложениям</Badge>}
      </div>
    </Card>
  );
}

export function CandidatesPage() {
  const [page, setPage] = useState(1);
  const [f, setF] = useState({ search: "", skillIds: [] as string[], matchAll: true, verifiedOnly: true, minLevel: "" as Schemas["Enums.SkillLevel"] | "", minScore: "", minYears: "", city: "", sortBy: "verifiedScore" });
  const skills = useLoad(() => unwrap(client.GET("/api/v1/skills", { params: { query: { PageSize: 100 } } })), []);
  const q = useLoad(() => unwrap(client.GET("/api/v1/candidates", { params: { query: {
    Page: page, PageSize: 10, Search: f.search || undefined, SkillIds: f.skillIds.length ? f.skillIds : undefined, MatchAllSkills: f.matchAll,
    VerifiedSkillsOnly: f.verifiedOnly, MinSkillLevel: f.minLevel || undefined, MinVerifiedScore: f.minScore ? Number(f.minScore) : undefined,
    MinExperienceYears: f.minYears ? Number(f.minYears) : undefined, City: f.city || undefined, SortBy: f.sortBy, Descending: true } } })),
  [page, JSON.stringify(f)]);
  const upd = (p: Partial<typeof f>) => { setF({ ...f, ...p }); setPage(1); };

  return (
    <div>
      <PageHeader title="Поиск кандидатов" subtitle="Видны только кандидаты, открывшие профиль работодателям" />
      <Card className="mb-4">
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <Field label="Имя или заголовок"><Input value={f.search} onChange={(e) => upd({ search: e.target.value })} /></Field>
          <Field label="Город"><Input value={f.city} onChange={(e) => upd({ city: e.target.value })} /></Field>
          <Field label="Мин. балл навыков, %"><Input type="number" min={0} max={100} value={f.minScore} onChange={(e) => upd({ minScore: e.target.value })} /></Field>
          <Field label="Мин. опыт, лет"><Input type="number" min={0} value={f.minYears} onChange={(e) => upd({ minYears: e.target.value })} /></Field>
          <Field label="Мин. уровень навыка"><Select value={f.minLevel} onChange={(v) => upd({ minLevel: v })} placeholder="Любой" options={options(skillLevelLabel)} /></Field>
          <Field label="Сортировка"><Select value={f.sortBy} onChange={(v) => upd({ sortBy: v || "verifiedScore" })} options={[{ value: "verifiedScore", label: "По баллу навыков" }, { value: "experience", label: "По опыту" }, { value: "name", label: "По имени" }]} /></Field>
          <div className="flex items-end gap-4 pb-2 text-sm sm:col-span-2">
            <label className="flex items-center gap-2"><input type="checkbox" checked={f.verifiedOnly} onChange={(e) => upd({ verifiedOnly: e.target.checked })} /> Только подтверждённые навыки</label>
            <label className="flex items-center gap-2"><input type="checkbox" checked={f.matchAll} onChange={(e) => upd({ matchAll: e.target.checked })} /> Все выбранные навыки</label>
          </div>
        </div>
        <fieldset className="mt-3">
          <legend className="mb-1 text-sm font-medium text-slate-700">Навыки</legend>
          <div className="flex flex-wrap gap-2">
            {(skills.data?.items ?? []).map((s) => {
              const on = f.skillIds.includes(s.id);
              return <button key={s.id} type="button" aria-pressed={on} onClick={() => upd({ skillIds: on ? f.skillIds.filter((x) => x !== s.id) : [...f.skillIds, s.id] })}
                className={`rounded-full border px-3 py-1 text-xs font-medium ${on ? "border-brand-600 bg-brand-600 text-white" : "border-slate-300 bg-white text-slate-700 hover:bg-slate-50"}`}>{s.name}</button>;
            })}
          </div>
        </fieldset>
      </Card>
      <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
        {q.data?.items.length === 0 ? <Empty>Кандидаты не найдены. Возможно, они ещё не открыли профили для работодателей.</Empty> : (
          <div className="grid gap-3">{q.data?.items.map((c) => <CandidateCard key={c.profileId} c={c} />)}</div>
        )}
        {q.data && <><p className="mt-3 text-center text-xs text-slate-500">Найдено: {q.data.totalCount}</p><Pager page={q.data.page} totalPages={q.data.totalPages} onPage={setPage} /></>}
      </Loader>
    </div>
  );
}

export function CandidateDetailPage() {
  const { id = "" } = useParams();
  const q = useLoad(() => unwrap(client.GET("/api/v1/candidates/{id}", { params: { path: { id } } })), [id]);
  const c = q.data;
  return (
    <div className="mx-auto max-w-4xl space-y-4">
      <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
        {c && (<>
          <PageHeader title={c.fullName ?? ""} subtitle={c.headline ?? c.professionName ?? undefined} actions={<FavButton id={c.profileId} fav={c.isFavorite} />} />
          <div className="grid gap-4 lg:grid-cols-3">
            <div className="space-y-4 lg:col-span-2">
              {c.summary && <Card><h2 className="mb-1 font-semibold">О кандидате</h2><p className="whitespace-pre-wrap text-sm text-slate-700">{c.summary}</p></Card>}
              <Card>
                <h2 className="mb-3 font-semibold">Навыки</h2>
                <ul className="divide-y divide-slate-100 text-sm">{c.skills.map((s) => (
                  <li key={s.skillId} className="flex flex-wrap items-center justify-between gap-2 py-2">
                    <span className="font-medium">{s.skillName}</span>
                    {s.isVerified ? <span className="flex items-center gap-2"><Badge tone="green">✓ {skillLevelLabel[s.verifiedLevel!]}</Badge><ScoreBar value={s.verifiedScore ?? 0} /></span> : <Badge>заявлен: {(s.declaredLevel ? skillLevelLabel[s.declaredLevel] : "—")}</Badge>}
                  </li>))}
                  {c.skills.length === 0 && <li className="py-2 text-slate-500">Нет навыков</li>}</ul>
              </Card>
              {c.completedTasks.length > 0 && (
                <Card><h2 className="mb-3 font-semibold">Выполненные задания</h2>
                  <ul className="divide-y divide-slate-100 text-sm">{c.completedTasks.map((t, i) => (
                    <li key={i} className="flex flex-wrap items-center justify-between gap-2 py-2"><span>{t.taskTitle} <Badge>{difficultyLabel[t.difficulty]}</Badge></span><ScoreBar value={t.percent} /></li>))}</ul>
                </Card>)}
              {c.experiences.length > 0 && <Card><h2 className="mb-3 font-semibold">Опыт</h2><ul className="space-y-2 text-sm">{c.experiences.map((e, i) => (
                <li key={i}><div className="font-medium">{e.position} — {e.companyName}</div><div className="text-slate-500">{fmtDate(e.startDate)} – {e.endDate ? fmtDate(e.endDate) : "по н. в."}</div>{e.description && <div>{e.description}</div>}</li>))}</ul></Card>}
              {c.educations.length > 0 && <Card><h2 className="mb-3 font-semibold">Образование</h2><ul className="space-y-1 text-sm">{c.educations.map((e, i) => (
                <li key={i}>{e.institution} · {educationLabel[e.level]}{e.fieldOfStudy ? ` · ${e.fieldOfStudy}` : ""} · {e.startYear}–{e.endYear ?? "…"}</li>))}</ul></Card>}
            </div>
            <Card className="h-fit">
              <dl className="space-y-2 text-sm">
                <div><dt className="text-slate-500">Балл подтверждённых навыков</dt><dd><ScoreBar value={c.verifiedScore} /></dd></div>
                <div><dt className="text-slate-500">Локация</dt><dd>{[c.city, c.country].filter(Boolean).join(", ") || "—"}</dd></div>
                <div><dt className="text-slate-500">Опыт</dt><dd>{c.experienceYears} лет</dd></div>
                <div><dt className="text-slate-500">Образование</dt><dd>{educationLabel[c.educationLevel]}</dd></div>
                {c.openToWork && <Badge tone="blue">Открыт к предложениям</Badge>}
              </dl>
              <div className="mt-4 border-t border-slate-100 pt-3 text-sm">
                <h3 className="mb-1 font-medium">Контакты</h3>
                {c.contacts && (c.contacts.email || c.contacts.phone || c.contacts.gitHubUrl || c.contacts.linkedInUrl) ? (
                  <ul className="space-y-1 break-all">{c.contacts.email && <li>{c.contacts.email}</li>}{c.contacts.phone && <li>{c.contacts.phone}</li>}
                    {c.contacts.gitHubUrl && <li><a className="text-brand-700 underline" href={c.contacts.gitHubUrl} target="_blank" rel="noreferrer noopener">GitHub</a></li>}
                    {c.contacts.linkedInUrl && <li><a className="text-brand-700 underline" href={c.contacts.linkedInUrl} target="_blank" rel="noreferrer noopener">LinkedIn</a></li>}</ul>
                ) : <p className="text-slate-500">Кандидат скрыл контакты. Они станут доступны после его отклика на вашу вакансию.</p>}
              </div>
            </Card>
          </div>
        </>)}
      </Loader>
    </div>
  );
}

export function FavoritesPage() {
  const [page, setPage] = useState(1);
  const q = useLoad(() => unwrap(client.GET("/api/v1/favorites", { params: { query: { Page: page, PageSize: 10 } } })), [page]);
  return (
    <div>
      <PageHeader title="Избранные кандидаты" />
      <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
        {q.data?.items.length === 0 ? <Empty>В избранном пока никого. Найдите кандидатов в разделе «Кандидаты».</Empty> : (
          <div className="grid gap-3">{q.data?.items.map((f) => (
            <div key={f.candidateProfileId}>
              <CandidateCard c={f.candidate} onFav={q.reload} />
              {f.note && <div className="mt-1"><Alert kind="info">Заметка: {f.note}</Alert></div>}
            </div>))}</div>
        )}
        {q.data && <Pager page={q.data.page} totalPages={q.data.totalPages} onPage={setPage} />}
      </Loader>
    </div>
  );
}
