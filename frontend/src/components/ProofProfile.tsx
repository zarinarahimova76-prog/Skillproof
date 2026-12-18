import { useState, type ReactNode } from "react";
import type { Schemas } from "../api/client";
import { educationLabel, fmtDate, skillLevelLabel, difficultyLabel } from "../lib/labels";
import { Icon } from "./Icon";
import { Avatar, Badge, Button, Card, LevelMeter, ScoreBar, Seal, SectionTitle, Timeline } from "./ui";

export interface ProofSkill {
  skillId: string; skillName: string; categoryName: string; isVerified: boolean;
  verifiedLevel?: Schemas["Enums.SkillLevel"]; verifiedScore?: number | null;
  declaredLevel?: Schemas["Enums.SkillLevel"]; yearsOfExperience?: number | null;
}
export interface ProofResult { taskTitle: string; percent: number; completedAt?: string | null; difficulty?: Schemas["Enums.TaskDifficulty"] }
export interface ProofData {
  name: string; headline?: string | null; summary?: string | null; location?: string; openToWork: boolean;
  verifiedScore: number; experienceYears: number; educationLevel: Schemas["Enums.EducationLevel"];
  skills: ProofSkill[]; results: ProofResult[];
  experiences: { companyName: string; position: string; startDate: string; endDate?: string | null; description?: string | null }[];
  educations: { institution: string; level: Schemas["Enums.EducationLevel"]; fieldOfStudy?: string | null; startYear: number; endYear?: number | null }[];
}

function CopyLink() {
  const [done, setDone] = useState(false);
  return (
    <Button variant="secondary" onClick={async () => {
      try { await navigator.clipboard.writeText(window.location.href); setDone(true); setTimeout(() => setDone(false), 2000); } catch { /* нет доступа к буферу */ }
    }}><Icon name={done ? "check" : "copy"} size={15} />{done ? "Ссылка скопирована" : "Скопировать ссылку"}</Button>
  );
}

/** Профиль-доказательство: подтверждённые навыки, история проверок, опыт. Используется и работодателем, и в предпросмотре кандидата. */
export function ProofProfile({ d, actions, contacts, share = true }: { d: ProofData; actions?: ReactNode; contacts?: ReactNode; share?: boolean }) {
  const verified = d.skills.filter((s) => s.isVerified).sort((a, b) => (b.verifiedScore ?? 0) - (a.verifiedScore ?? 0));
  const declared = d.skills.filter((s) => !s.isVerified);
  const results = [...d.results].sort((a, b) => (b.completedAt ?? "").localeCompare(a.completedAt ?? ""));

  return (
    <article className="space-y-8">
      <header className="rounded-xl border border-line bg-surface p-6 sm:p-8">
        <div className="flex flex-wrap items-start justify-between gap-6">
          <div className="flex min-w-0 items-start gap-5">
            <Avatar name={d.name} size={72} />
            <div className="min-w-0">
              <h1 className="text-3xl sm:text-4xl">{d.name}</h1>
              {d.headline && <p className="mt-1.5 text-lg text-muted">{d.headline}</p>}
              <div className="mt-3 flex flex-wrap items-center gap-x-4 gap-y-1.5 text-sm text-muted">
                {d.location && <span className="inline-flex items-center gap-1.5">{d.location}</span>}
                <span>опыт <span className="num font-semibold text-ink">{d.experienceYears}</span> л.</span>
                {d.educationLevel !== "None" && <span>{educationLabel[d.educationLevel]}</span>}
                {d.openToWork && <Badge tone="green">Открыт к предложениям</Badge>}
              </div>
            </div>
          </div>
          <div className="flex flex-col items-end gap-3">
            <div className="flex items-center gap-4 rounded-lg bg-sunken px-4 py-3">
              <Seal size={44} label="" />
              <div>
                <div className="eyebrow">Индекс доказательств</div>
                <div className="num text-3xl font-semibold leading-none">{Math.round(d.verifiedScore)}<span className="text-base text-muted">%</span></div>
                <div className="mt-1 text-xs text-muted">подтверждено навыков: <span className="num font-semibold text-ink">{verified.length}</span></div>
              </div>
            </div>
            <div className="flex flex-wrap justify-end gap-2">{actions}{share && <CopyLink />}</div>
          </div>
        </div>
        {d.summary && <p className="mt-6 max-w-3xl whitespace-pre-wrap border-t border-line pt-5 leading-relaxed">{d.summary}</p>}
      </header>

      <div className="grid gap-8 lg:grid-cols-[1fr_20rem]">
        <div className="space-y-8">
          <section aria-labelledby="pp-verified">
            <SectionTitle><span id="pp-verified">Подтверждённые навыки</span></SectionTitle>
            {verified.length === 0 ? <p className="rounded-lg border border-dashed border-line-strong p-6 text-sm text-muted">Подтверждённых навыков пока нет.</p> : (
              <ul className="grid gap-4 sm:grid-cols-2">
                {verified.map((s) => (
                  <li key={s.skillId} className="rounded-lg border border-line bg-surface p-5">
                    <div className="flex items-start justify-between gap-3">
                      <div><div className="font-serif text-lg font-semibold leading-tight">{s.skillName}</div><div className="mt-0.5 text-xs text-muted">{s.categoryName}</div></div>
                      <Seal size={34} animate />
                    </div>
                    <div className="mt-4 space-y-2.5">
                      <LevelMeter level={s.verifiedLevel} label={s.verifiedLevel ? skillLevelLabel[s.verifiedLevel] : undefined} />
                      <ScoreBar value={s.verifiedScore ?? 0} />
                    </div>
                  </li>
                ))}
              </ul>
            )}
          </section>

          {results.length > 0 && (
            <section aria-labelledby="pp-hist">
              <SectionTitle><span id="pp-hist">История подтверждений</span></SectionTitle>
              <Card>
                <Timeline items={results.map((r, i) => ({
                  id: String(i), date: fmtDate(r.completedAt),
                  title: r.taskTitle,
                  meta: <span className="flex flex-wrap items-center gap-3">{r.difficulty && <span>{difficultyLabel[r.difficulty]}</span>}<ScoreBar value={r.percent} compact /></span>,
                }))} />
              </Card>
            </section>
          )}

          {declared.length > 0 && (
            <section aria-labelledby="pp-decl">
              <SectionTitle><span id="pp-decl">Заявлено, но не подтверждено</span></SectionTitle>
              <div className="flex flex-wrap gap-2">
                {declared.map((s) => <span key={s.skillId} className="rounded-full border border-dashed border-line-strong px-3 py-1 text-sm text-muted">{s.skillName}{s.declaredLevel ? ` · ${skillLevelLabel[s.declaredLevel]}` : ""}</span>)}
              </div>
            </section>
          )}

          {d.experiences.length > 0 && (
            <section aria-labelledby="pp-exp">
              <SectionTitle><span id="pp-exp">Опыт работы</span></SectionTitle>
              <Card>
                <Timeline items={d.experiences.map((e, i) => ({
                  id: String(i), date: `${fmtDate(e.startDate)} – ${e.endDate ? fmtDate(e.endDate) : "по настоящее время"}`,
                  title: `${e.position}, ${e.companyName}`, meta: e.description,
                }))} />
              </Card>
            </section>
          )}
        </div>

        <aside className="space-y-5 lg:sticky lg:top-24 lg:self-start">
          {contacts && <Card><h2 className="eyebrow mb-3">Контакты</h2>{contacts}</Card>}
          {d.educations.length > 0 && (
            <Card>
              <h2 className="eyebrow mb-3">Образование</h2>
              <ul className="space-y-3 text-sm">
                {d.educations.map((e, i) => (
                  <li key={i}><div className="font-medium">{e.institution}</div>
                    <div className="text-muted">{educationLabel[e.level]}{e.fieldOfStudy ? `, ${e.fieldOfStudy}` : ""} · {e.startYear}–{e.endYear ?? "…"}</div></li>
                ))}
              </ul>
            </Card>
          )}
        </aside>
      </div>
    </article>
  );
}
