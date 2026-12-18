import { useState } from "react";
import { Link, useParams } from "react-router-dom";
import { client, unwrap, type Schemas } from "../api/client";
import { Icon } from "../components/Icon";
import { ProofProfile } from "../components/ProofProfile";
import { Alert, Avatar, Badge, Button, Check, Empty, Field, Input, Loader, PageHeader, Pager, ScoreBar, Select, VerifiedBadge, cx } from "../components/ui";
import { useAuth } from "../lib/auth";
import { useAction, useLoad } from "../lib/hooks";
import { educationLabel, options, skillLevelLabel } from "../lib/labels";

type Item = Schemas["Search.CandidateSearchItemDto"];

export function FavButton({ id, fav, onChanged }: { id: string; fav: boolean; onChanged?: (v: boolean) => void }) {
  const { hasRole } = useAuth();
  const a = useAction();
  const [isFav, setIsFav] = useState(fav);
  if (!hasRole("Employer")) return null;
  const toggle = () => a.run(async () => {
    if (isFav) await unwrap(client.DELETE("/api/v1/favorites/{candidateProfileId}", { params: { path: { candidateProfileId: id } } }));
    else await unwrap(client.POST("/api/v1/favorites/{candidateProfileId}", { params: { path: { candidateProfileId: id } }, body: { note: null } }));
    setIsFav(!isFav); onChanged?.(!isFav);
  }, isFav ? "Убрано из избранного" : "Добавлено в избранное");
  return (
    <Button variant={isFav ? "primary" : "secondary"} busy={a.busy} onClick={toggle} aria-pressed={isFav} aria-label={isFav ? "Убрать из избранного" : "Добавить в избранное"}>
      <Icon name="star" size={15} className={isFav ? "fill-current" : ""} />{isFav ? "В избранном" : "В избранное"}
    </Button>
  );
}

export function CandidateCard({ c, onFav }: { c: Item; onFav?: () => void }) {
  return (
    <li className="rounded-lg border border-line bg-surface p-4 transition-colors hover:border-accent sm:p-5">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div className="flex min-w-0 items-start gap-4">
          <Avatar name={c.fullName ?? ""} size={48} />
          <div className="min-w-0">
            <Link to={`/candidates/${c.profileId}`} className="font-serif text-xl font-semibold hover:text-accent-ink hover:underline">{c.fullName}</Link>
            <div className="text-sm text-muted">{c.headline || c.professionName || "—"}</div>
            <div className="mt-1 text-xs text-muted">{[c.city, c.country].filter(Boolean).join(", ") || "Локация не указана"} · опыт {c.experienceYears} л. · {educationLabel[c.educationLevel]}</div>
          </div>
        </div>
        <div className="flex flex-col items-end gap-2.5"><ScoreBar value={c.verifiedScore} /><FavButton id={c.profileId} fav={c.isFavorite} onChanged={() => onFav?.()} /></div>
      </div>
      <div className="mt-4 flex flex-wrap gap-2">
        {c.topSkills.length === 0 ? <span className="text-xs text-muted">Подтверждённых навыков пока нет</span> :
          c.topSkills.map((s) => <VerifiedBadge key={s.skillId}>{s.skillName} · {skillLevelLabel[s.level]}</VerifiedBadge>)}
        {c.openToWork && <Badge tone="blue">Открыт к предложениям</Badge>}
      </div>
    </li>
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
      <PageHeader eyebrow="Работодателям" title="Поиск кандидатов" subtitle="Видны только кандидаты, открывшие профиль для работодателей. Ищите по подтверждённым навыкам." />
      <div className="grid gap-8 lg:grid-cols-[19rem_1fr]">
        <aside className="h-fit space-y-4 rounded-lg border border-line bg-surface p-4 lg:sticky lg:top-24">
          <Field label="Имя или заголовок"><Input type="search" value={f.search} onChange={(e) => upd({ search: e.target.value })} /></Field>
          <Field label="Город"><Input value={f.city} onChange={(e) => upd({ city: e.target.value })} /></Field>
          <div className="grid grid-cols-2 gap-3">
            <Field label="Балл от, %"><Input type="number" min={0} max={100} value={f.minScore} onChange={(e) => upd({ minScore: e.target.value })} /></Field>
            <Field label="Опыт от, лет"><Input type="number" min={0} value={f.minYears} onChange={(e) => upd({ minYears: e.target.value })} /></Field>
          </div>
          <Field label="Мин. уровень навыка"><Select value={f.minLevel} onChange={(v) => upd({ minLevel: v })} placeholder="Любой" options={options(skillLevelLabel)} /></Field>
          <Field label="Сортировка"><Select value={f.sortBy} onChange={(v) => upd({ sortBy: v || "verifiedScore" })} options={[{ value: "verifiedScore", label: "По баллу навыков" }, { value: "experience", label: "По опыту" }, { value: "name", label: "По имени" }]} /></Field>
          <fieldset>
            <legend className="mb-2 text-sm font-medium">Навыки</legend>
            <div className="flex flex-wrap gap-1.5">
              {(skills.data?.items ?? []).map((s) => {
                const on = f.skillIds.includes(s.id);
                return <button key={s.id} type="button" aria-pressed={on} onClick={() => upd({ skillIds: on ? f.skillIds.filter((x) => x !== s.id) : [...f.skillIds, s.id] })}
                  className={cx("rounded-full border px-2.5 py-1 text-xs font-medium transition-colors", on ? "border-accent bg-accent text-on-accent" : "border-line-strong hover:bg-sunken")}>{s.name}</button>;
              })}
            </div>
          </fieldset>
          <div className="space-y-2 border-t border-line pt-4">
            <Check label="Только подтверждённые навыки" checked={f.verifiedOnly} onChange={(v) => upd({ verifiedOnly: v })} />
            <Check label="Все выбранные навыки" checked={f.matchAll} onChange={(v) => upd({ matchAll: v })} />
          </div>
        </aside>
        <div>
          <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
            {q.data?.items.length === 0 ? <Empty icon="search">Кандидаты не найдены. Ослабьте фильтры: возможно, кандидаты ещё не открыли профили.</Empty> : (
              <ul className="grid gap-3">{q.data?.items.map((c) => <CandidateCard key={c.profileId} c={c} />)}</ul>
            )}
            {q.data && <><p className="mt-4 text-center text-xs text-muted">Найдено: <span className="num font-semibold text-ink">{q.data.totalCount}</span></p><Pager page={q.data.page} totalPages={q.data.totalPages} onPage={setPage} /></>}
          </Loader>
        </div>
      </div>
    </div>
  );
}

export function CandidateDetailPage() {
  const { id = "" } = useParams();
  const q = useLoad(() => unwrap(client.GET("/api/v1/candidates/{id}", { params: { path: { id } } })), [id]);
  const c = q.data;
  return (
    <div className="mx-auto max-w-5xl">
      <Link to="/candidates" className="mb-4 inline-flex items-center gap-1 text-sm text-muted hover:text-ink">← К поиску</Link>
      <Loader loading={q.loading} error={q.error} onRetry={q.reload} rows={2}>
        {c && (
          <ProofProfile
            d={{ name: c.fullName ?? "", headline: c.headline ?? c.professionName, summary: c.summary, openToWork: c.openToWork, verifiedScore: c.verifiedScore,
              location: [c.city, c.country].filter(Boolean).join(", ") || undefined, experienceYears: c.experienceYears, educationLevel: c.educationLevel,
              skills: c.skills, results: c.completedTasks, experiences: c.experiences, educations: c.educations }}
            actions={<FavButton id={c.profileId} fav={c.isFavorite} />}
            contacts={c.contacts && (c.contacts.email || c.contacts.phone || c.contacts.gitHubUrl || c.contacts.linkedInUrl) ? (
              <ul className="space-y-1.5 break-all text-sm">
                {c.contacts.email && <li>{c.contacts.email}</li>}{c.contacts.phone && <li>{c.contacts.phone}</li>}
                {c.contacts.gitHubUrl && <li><a className="font-medium text-accent-ink underline-offset-2 hover:underline" href={c.contacts.gitHubUrl} target="_blank" rel="noreferrer noopener">GitHub</a></li>}
                {c.contacts.linkedInUrl && <li><a className="font-medium text-accent-ink underline-offset-2 hover:underline" href={c.contacts.linkedInUrl} target="_blank" rel="noreferrer noopener">LinkedIn</a></li>}
              </ul>
            ) : <p className="text-sm text-muted">Кандидат скрыл контакты. Они станут доступны после его отклика на вашу вакансию.</p>}
          />
        )}
      </Loader>
    </div>
  );
}

export function FavoritesPage() {
  const [page, setPage] = useState(1);
  const q = useLoad(() => unwrap(client.GET("/api/v1/favorites", { params: { query: { Page: page, PageSize: 10 } } })), [page]);
  return (
    <div>
      <PageHeader eyebrow="Работодателям" title="Избранные кандидаты" />
      <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
        {q.data?.items.length === 0 ? <Empty icon="star" action={<Link className="text-sm font-semibold text-accent-ink hover:underline" to="/candidates">Перейти к поиску</Link>}>В избранном пока никого. Добавляйте сюда сильных кандидатов, чтобы вернуться к ним позже.</Empty> : (
          <ul className="grid gap-3">{q.data?.items.map((f) => (
            <div key={f.candidateProfileId} className="contents">
              <CandidateCard c={f.candidate} onFav={q.reload} />
              {f.note && <li className="-mt-1"><Alert kind="info">Заметка: {f.note}</Alert></li>}
            </div>))}</ul>
        )}
        {q.data && <Pager page={q.data.page} totalPages={q.data.totalPages} onPage={setPage} />}
      </Loader>
    </div>
  );
}
