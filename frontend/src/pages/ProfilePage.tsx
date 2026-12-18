import { useEffect, useState, type FormEvent } from "react";
import { Link } from "react-router-dom";
import { client, unwrap, type Schemas } from "../api/client";
import { useAiEnabled } from "../components/AiStatus";
import { Icon } from "../components/Icon";
import { ProofProfile } from "../components/ProofProfile";
import { AiNote, Alert, Badge, Button, Card, Check, Empty, Field, Input, LinkButton, Loader, PageHeader, ProgressRing, ScoreBar, SectionTitle, Select, Tabs, Textarea, VerifiedBadge, cx } from "../components/ui";
import { useAuth } from "../lib/auth";
import { useAction, useLoad } from "../lib/hooks";
import { educationLabel, fmtDate, options, skillLevelLabel, visibilityLabel } from "../lib/labels";

type Profile = Schemas["Profiles.CandidateProfileDto"];

function BasicForm({ p, onSaved }: { p: Profile; onSaved: () => void }) {
  const { reloadUser } = useAuth();
  const a = useAction();
  const profs = useLoad(() => unwrap(client.GET("/api/v1/professions")), []);
  const [f, setF] = useState({ ...p });
  useEffect(() => setF({ ...p }), [p]);
  const set = <K extends keyof Profile>(k: K, v: Profile[K]) => setF((s) => ({ ...s, [k]: v }));
  const nul = (s: string) => (s.trim() === "" ? null : s.trim());

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    await a.run(async () => {
      await unwrap(client.PUT("/api/v1/candidates/me", { body: {
        firstName: f.firstName ?? "", lastName: f.lastName ?? "", headline: nul(f.headline ?? ""), summary: nul(f.summary ?? ""),
        professionId: f.professionId || null, country: nul(f.country ?? ""), city: nul(f.city ?? ""), educationLevel: f.educationLevel,
        experienceYears: Number(f.experienceYears) || 0, expectedSalary: f.expectedSalary ? Number(f.expectedSalary) : null,
        salaryCurrency: nul(f.salaryCurrency ?? ""), openToWork: f.openToWork, phone: nul(f.phone ?? ""),
        gitHubUrl: nul(f.gitHubUrl ?? ""), linkedInUrl: nul(f.linkedInUrl ?? "") } }));
      await reloadUser(); onSaved();
    }, "Профиль сохранён");
  };

  return (
    <Card>
      <SectionTitle>Основное</SectionTitle>
      <form onSubmit={submit} className="space-y-3">
        {a.error && <Alert>{a.error}</Alert>}
        <div className="grid gap-3 sm:grid-cols-2">
          <Field label="Имя"><Input required value={f.firstName ?? ""} onChange={(e) => set("firstName", e.target.value)} /></Field>
          <Field label="Фамилия"><Input required value={f.lastName ?? ""} onChange={(e) => set("lastName", e.target.value)} /></Field>
          <Field label="Заголовок профиля"><Input maxLength={200} value={f.headline ?? ""} onChange={(e) => set("headline", e.target.value)} placeholder="Backend-разработчик на .NET" /></Field>
          <Field label="Профессия"><Select value={f.professionId ?? ""} onChange={(v) => set("professionId", v || null)} placeholder="Не выбрана" options={(profs.data ?? []).map((x) => ({ value: x.id, label: x.name ?? "" }))} /></Field>
        </div>
        <Field label="О себе"><Textarea maxLength={5000} value={f.summary ?? ""} onChange={(e) => set("summary", e.target.value)} /></Field>
        <div className="grid gap-3 sm:grid-cols-3">
          <Field label="Страна"><Input value={f.country ?? ""} onChange={(e) => set("country", e.target.value)} /></Field>
          <Field label="Город"><Input value={f.city ?? ""} onChange={(e) => set("city", e.target.value)} /></Field>
          <Field label="Образование"><Select value={f.educationLevel} onChange={(v) => v && set("educationLevel", v)} options={options(educationLabel)} /></Field>
          <Field label="Опыт, лет"><Input type="number" min={0} max={60} value={f.experienceYears} onChange={(e) => set("experienceYears", Number(e.target.value))} /></Field>
          <Field label="Ожидаемая зарплата"><Input type="number" min={0} value={f.expectedSalary ?? ""} onChange={(e) => set("expectedSalary", e.target.value ? Number(e.target.value) : null)} /></Field>
          <Field label="Валюта (USD, EUR…)"><Input maxLength={3} value={f.salaryCurrency ?? ""} onChange={(e) => set("salaryCurrency", e.target.value.toUpperCase())} /></Field>
          <Field label="Телефон"><Input value={f.phone ?? ""} onChange={(e) => set("phone", e.target.value)} /></Field>
          <Field label="GitHub"><Input type="url" value={f.gitHubUrl ?? ""} onChange={(e) => set("gitHubUrl", e.target.value)} /></Field>
          <Field label="LinkedIn"><Input type="url" value={f.linkedInUrl ?? ""} onChange={(e) => set("linkedInUrl", e.target.value)} /></Field>
        </div>
        <Check label="Открыт к предложениям" checked={f.openToWork} onChange={(v) => set("openToWork", v)} />
        <Button type="submit" busy={a.busy}>Сохранить</Button>
      </form>
    </Card>
  );
}

function VisibilityCard({ p, onSaved }: { p: Profile; onSaved: () => void }) {
  const a = useAction();
  const [v, setV] = useState(p.visibility);
  const [show, setShow] = useState(p.showContacts);
  return (
    <Card>
      <SectionTitle>Видимость для работодателей</SectionTitle>
      <p className="mb-3 text-sm text-muted">По умолчанию профиль скрыт. Чтобы работодатели находили вас в поиске, откройте профиль.</p>
      {a.error && <Alert>{a.error}</Alert>}
      <div className="mt-2 grid gap-3 sm:grid-cols-2">
        <Field label="Кто видит профиль"><Select value={v} onChange={(x) => x && setV(x)} options={options(visibilityLabel)} /></Field>
        <div className="flex items-end pb-2"><Check label="Показывать контакты в поиске" checked={show} onChange={setShow} /></div>
      </div>
      <Button className="mt-3" busy={a.busy} onClick={() => a.run(async () => { await unwrap(client.PUT("/api/v1/candidates/me/visibility", { body: { visibility: v, showContacts: show } })); onSaved(); }, "Настройки видимости сохранены")}>Сохранить</Button>
    </Card>
  );
}

function SkillsCard({ p, onSaved }: { p: Profile; onSaved: () => void }) {
  const a = useAction();
  const all = useLoad(() => unwrap(client.GET("/api/v1/skills", { params: { query: { PageSize: 100 } } })), []);
  const [skillId, setSkillId] = useState("");
  const [level, setLevel] = useState<Schemas["Enums.SkillLevel"]>("Intermediate");
  const [years, setYears] = useState("");
  const free = (all.data?.items ?? []).filter((s) => !p.skills.some((x) => x.skillId === s.id));

  const add = () => a.run(async () => {
    await unwrap(client.POST("/api/v1/candidates/me/skills", { body: { skillId, declaredLevel: level, yearsOfExperience: years ? Number(years) : null } }));
    setSkillId(""); setYears(""); onSaved();
  });
  const del = (id: string) => a.run(async () => { await unwrap(client.DELETE("/api/v1/candidates/me/skills/{skillId}", { params: { path: { skillId: id } } })); onSaved(); });

  return (
    <Card>
      <SectionTitle>Навыки</SectionTitle>
      {a.error && <div className="mb-2"><Alert>{a.error}</Alert></div>}
      {p.skills.length === 0 ? <Empty icon="shield">Добавьте навыки, которыми владеете. Подтвердить их можно заданиями из каталога.</Empty> : (
        <ul className="mb-4 divide-y divide-line">
          {p.skills.map((s) => (
            <li key={s.skillId} className="flex flex-wrap items-center justify-between gap-2 py-2 text-sm">
              <div><span className="font-medium">{s.skillName}</span> <span className="text-muted">· заявлен: {(s.declaredLevel ? skillLevelLabel[s.declaredLevel] : "—")}{s.yearsOfExperience != null ? `, ${s.yearsOfExperience} лет` : ""}</span></div>
              <div className="flex items-center gap-3">
                {s.isVerified ? <><VerifiedBadge>{skillLevelLabel[s.verifiedLevel!]}</VerifiedBadge><ScoreBar value={s.verifiedScore ?? 0} compact /></> : <Badge>не подтверждён</Badge>}
                <button className="text-danger hover:underline" onClick={() => del(s.skillId)}>Удалить</button>
              </div>
            </li>
          ))}
        </ul>
      )}
      <div className="grid gap-3 sm:grid-cols-4">
        <div className="sm:col-span-2"><Select value={skillId} onChange={setSkillId} placeholder="Выберите навык" options={free.map((s) => ({ value: s.id, label: s.name ?? "" }))} /></div>
        <Select value={level} onChange={(v) => v && setLevel(v)} options={options(skillLevelLabel)} />
        <Input type="number" min={0} max={60} placeholder="Лет опыта" value={years} onChange={(e) => setYears(e.target.value)} />
      </div>
      <Button className="mt-3" variant="secondary" disabled={!skillId} onClick={add} busy={a.busy}>Добавить навык</Button>
    </Card>
  );
}

function ExperienceCard({ p, onSaved }: { p: Profile; onSaved: () => void }) {
  const a = useAction();
  const [f, setF] = useState({ companyName: "", position: "", startDate: "", endDate: "", description: "" });
  const add = () => a.run(async () => {
    await unwrap(client.POST("/api/v1/candidates/me/experiences", { body: { companyName: f.companyName, position: f.position, startDate: f.startDate, endDate: f.endDate || null, description: f.description || null } }));
    setF({ companyName: "", position: "", startDate: "", endDate: "", description: "" }); onSaved();
  });
  const del = (id: string) => a.run(async () => { await unwrap(client.DELETE("/api/v1/candidates/me/experiences/{id}", { params: { path: { id } } })); onSaved(); });
  return (
    <Card>
      <SectionTitle>Опыт работы</SectionTitle>
      {a.error && <div className="mb-2"><Alert>{a.error}</Alert></div>}
      <ul className="mb-4 divide-y divide-line text-sm">
        {p.experiences.map((e) => (
          <li key={e.id} className="flex justify-between gap-3 py-2"><div><div className="font-medium">{e.position} — {e.companyName}</div><div className="text-muted">{fmtDate(e.startDate)} – {e.endDate ? fmtDate(e.endDate) : "по настоящее время"}</div>{e.description && <div className="text-ink">{e.description}</div>}</div>
            <button className="text-danger hover:underline" onClick={() => del(e.id)}>Удалить</button></li>
        ))}
        {p.experiences.length === 0 && <li className="py-2 text-muted">Пока пусто</li>}
      </ul>
      <div className="grid gap-3 sm:grid-cols-2">
        <Input placeholder="Компания" value={f.companyName} onChange={(e) => setF({ ...f, companyName: e.target.value })} />
        <Input placeholder="Должность" value={f.position} onChange={(e) => setF({ ...f, position: e.target.value })} />
        <Field label="Начало"><Input type="date" value={f.startDate} onChange={(e) => setF({ ...f, startDate: e.target.value })} /></Field>
        <Field label="Окончание"><Input type="date" value={f.endDate} onChange={(e) => setF({ ...f, endDate: e.target.value })} /></Field>
      </div>
      <Textarea className="mt-3" rows={2} placeholder="Чем занимались" value={f.description} onChange={(e) => setF({ ...f, description: e.target.value })} />
      <Button className="mt-3" variant="secondary" disabled={!f.companyName || !f.position || !f.startDate} onClick={add} busy={a.busy}>Добавить опыт</Button>
    </Card>
  );
}

function EducationCard({ p, onSaved }: { p: Profile; onSaved: () => void }) {
  const a = useAction();
  const [f, setF] = useState({ institution: "", level: "Bachelor" as Schemas["Enums.EducationLevel"], fieldOfStudy: "", startYear: "", endYear: "" });
  const add = () => a.run(async () => {
    await unwrap(client.POST("/api/v1/candidates/me/educations", { body: { institution: f.institution, level: f.level, fieldOfStudy: f.fieldOfStudy || null, startYear: Number(f.startYear), endYear: f.endYear ? Number(f.endYear) : null } }));
    setF({ ...f, institution: "", fieldOfStudy: "", startYear: "", endYear: "" }); onSaved();
  });
  const del = (id: string) => a.run(async () => { await unwrap(client.DELETE("/api/v1/candidates/me/educations/{id}", { params: { path: { id } } })); onSaved(); });
  return (
    <Card>
      <SectionTitle>Образование</SectionTitle>
      {a.error && <div className="mb-2"><Alert>{a.error}</Alert></div>}
      <ul className="mb-4 divide-y divide-line text-sm">
        {p.educations.map((e) => (
          <li key={e.id} className="flex justify-between gap-3 py-2"><div><div className="font-medium">{e.institution}</div><div className="text-muted">{educationLabel[e.level]}{e.fieldOfStudy ? ` · ${e.fieldOfStudy}` : ""} · {e.startYear}–{e.endYear ?? "…"}</div></div>
            <button className="text-danger hover:underline" onClick={() => del(e.id)}>Удалить</button></li>
        ))}
        {p.educations.length === 0 && <li className="py-2 text-muted">Пока пусто</li>}
      </ul>
      <div className="grid gap-3 sm:grid-cols-2">
        <Input placeholder="Учебное заведение" value={f.institution} onChange={(e) => setF({ ...f, institution: e.target.value })} />
        <Select value={f.level} onChange={(v) => v && setF({ ...f, level: v })} options={options(educationLabel)} />
        <Input placeholder="Специальность" value={f.fieldOfStudy} onChange={(e) => setF({ ...f, fieldOfStudy: e.target.value })} />
        <div className="grid grid-cols-2 gap-3">
          <Input type="number" placeholder="Год начала" value={f.startYear} onChange={(e) => setF({ ...f, startYear: e.target.value })} />
          <Input type="number" placeholder="Год окончания" value={f.endYear} onChange={(e) => setF({ ...f, endYear: e.target.value })} />
        </div>
      </div>
      <Button className="mt-3" variant="secondary" disabled={!f.institution || !f.startYear} onClick={add} busy={a.busy}>Добавить образование</Button>
    </Card>
  );
}

function AiTipsCard() {
  const enabled = useAiEnabled();
  const a = useAction();
  const [tips, setTips] = useState<Schemas["Ai.AiProfileTipsDto"] | null>(null);
  const tone = (p?: string | null) => (p === "high" ? "red" : p === "low" ? "slate" : "amber");
  return (
    <Card className="border-accent/40 bg-accent-soft/40">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div><SectionTitle>Подсказки AI по профилю</SectionTitle><p className="-mt-2 text-sm text-muted">Советы, как сделать профиль заметнее для работодателей.</p></div>
        <Button variant="ai" busy={a.busy} disabled={!enabled} title={enabled ? undefined : "AI не настроен на сервере"}
          onClick={async () => setTips((await a.run(() => unwrap(client.POST("/api/v1/ai/profile/tips")))) ?? null)}>Получить советы</Button>
      </div>
      {!enabled && <p className="mt-2 text-xs text-muted">AI-функции отключены: на сервере не задан ключ ANTHROPIC_API_KEY.</p>}
      {a.error && <div className="mt-3"><Alert>{a.error}</Alert></div>}
      {tips && (
        <div className="mt-4 space-y-3">
          <ul className="space-y-2">{tips.tips.map((t, i) => (
            <li key={i} className="rounded-md border border-line bg-surface p-3 text-sm"><div className="mb-1 flex items-center gap-2"><Badge tone={tone(t.priority)}>{t.priority === "high" ? "важно" : t.priority === "low" ? "по желанию" : "полезно"}</Badge><span className="font-medium">{t.area}</span></div>{t.tip}</li>
          ))}</ul>
          <AiNote>{tips.notice}</AiNote>
        </div>
      )}
    </Card>
  );
}

function Overview({ p, go }: { p: Profile; go: (t: Tab) => void }) {
  const checks: { ok: boolean; label: string; tab: Tab }[] = [
    { ok: !!p.headline, label: "Заголовок профиля", tab: "basic" },
    { ok: !!p.summary, label: "Рассказ о себе", tab: "basic" },
    { ok: !!p.professionId, label: "Профессия", tab: "basic" },
    { ok: !!p.city || !!p.country, label: "Локация", tab: "basic" },
    { ok: p.skills.length > 0, label: "Добавлены навыки", tab: "skills" },
    { ok: p.verifiedSkillsCount > 0, label: "Есть подтверждённый навык", tab: "skills" },
    { ok: p.experiences.length > 0, label: "Опыт работы", tab: "career" },
    { ok: p.visibility !== "Private", label: "Профиль открыт работодателям", tab: "visibility" },
  ];
  const done = checks.filter((c) => c.ok).length;
  return (
    <div className="space-y-6">
      <section className="mesh grain relative rounded-2xl p-6 text-white sm:p-8">
        <div className="grid-bg pointer-events-none absolute inset-0 -z-10" />
        <div className="flex flex-wrap items-center gap-8">
          <ProgressRing value={(done / checks.length) * 100} size={120} label={<div className="num text-4xl font-semibold">{done}<span className="text-lg text-[#9fb3a8]">/{checks.length}</span></div>} />
          <div className="min-w-0 flex-1">
            <div className="eyebrow mb-2 !text-signal">Готовность профиля</div>
            <h2 className="text-3xl leading-tight sm:text-4xl">{done === checks.length ? "Профиль готов на 100%" : "Ещё немного, и профиль заиграет"}</h2>
            <p className="mt-2 text-[#b9cbc0]">Заполненный профиль с подтверждёнными навыками чаще попадает в выдачу работодателей.</p>
          </div>
        </div>
      </section>
      <Card>
        <ul className="mt-5 grid gap-2 sm:grid-cols-2">
          {checks.map((c) => (
            <li key={c.label}>
              <button type="button" onClick={() => go(c.tab)} className="flex w-full items-center gap-2.5 rounded-md px-2 py-1.5 text-left text-sm hover:bg-sunken">
                <span className={cx("grid h-5 w-5 shrink-0 place-items-center rounded-full border", c.ok ? "border-accent bg-accent text-on-accent" : "border-line-strong")}>{c.ok && <Icon name="check" size={12} strokeWidth={3} />}</span>
                <span className={c.ok ? "text-muted line-through decoration-line-strong" : "font-medium"}>{c.label}</span>
              </button>
            </li>
          ))}
        </ul>
      </Card>
      <AiTipsCard />
    </div>
  );
}

type Tab = "overview" | "basic" | "skills" | "career" | "visibility";

export function ProfilePage() {
  const q = useLoad(() => unwrap(client.GET("/api/v1/candidates/me")), []);
  const [tab, setTab] = useState<Tab>("overview");
  return (
    <div className="mx-auto max-w-4xl">
      <PageHeader eyebrow="Кандидат" title="Мой профиль" subtitle="Здесь вы управляете тем, что видят работодатели."
        actions={<LinkButton variant="secondary" to="/profile/preview"><Icon name="external" size={15} />Как меня видят</LinkButton>} />
      <Loader loading={q.loading && !q.data} error={q.error} onRetry={q.reload}>
        {q.data && (<>
          <Tabs label="Разделы профиля" value={tab} onChange={setTab} tabs={[
            { id: "overview", label: "Обзор" }, { id: "basic", label: "Основное" }, { id: "skills", label: "Навыки" },
            { id: "career", label: "Опыт и образование" }, { id: "visibility", label: "Видимость" }]} />
          <div role="tabpanel" className="space-y-6">
            {tab === "overview" && <Overview p={q.data} go={setTab} />}
            {tab === "basic" && <BasicForm p={q.data} onSaved={q.reload} />}
            {tab === "skills" && <SkillsCard p={q.data} onSaved={q.reload} />}
            {tab === "career" && <><ExperienceCard p={q.data} onSaved={q.reload} /><EducationCard p={q.data} onSaved={q.reload} /></>}
            {tab === "visibility" && <VisibilityCard p={q.data} onSaved={q.reload} />}
          </div>
        </>)}
      </Loader>
    </div>
  );
}

/** Предпросмотр: так профиль выглядит для работодателя. */
export function ProfilePreviewPage() {
  const q = useLoad(() => unwrap(client.GET("/api/v1/candidates/me")), []);
  const asm = useLoad(() => unwrap(client.GET("/api/v1/assessments/mine", { params: { query: { Page: 1, PageSize: 50 } } })), []);
  const p = q.data;
  return (
    <div className="mx-auto max-w-5xl">
      <div className="mb-5 flex flex-wrap items-center justify-between gap-3">
        <Link to="/profile" className="inline-flex items-center gap-1 text-sm text-muted hover:text-ink">← К редактированию</Link>
        {p && <Alert kind={p.visibility === "Private" ? "warn" : "info"}>{p.visibility === "Private" ? "Профиль скрыт: работодатели его не видят. Откройте его на вкладке «Видимость»." : `Видимость: ${visibilityLabel[p.visibility]}. Так профиль видят работодатели.`}</Alert>}
      </div>
      <Loader loading={q.loading} error={q.error} onRetry={q.reload} rows={2}>
        {p && (
          <ProofProfile share={false}
            d={{ name: `${p.firstName} ${p.lastName}`, headline: p.headline ?? p.professionName, summary: p.summary, openToWork: p.openToWork, verifiedScore: p.verifiedScore,
              location: [p.city, p.country].filter(Boolean).join(", ") || undefined, experienceYears: p.experienceYears, educationLevel: p.educationLevel,
              skills: p.skills, experiences: p.experiences, educations: p.educations,
              results: (asm.data?.items ?? []).filter((a) => a.status === "Completed").map((a) => ({ taskTitle: a.taskTitle ?? "", percent: a.percent, completedAt: a.completedAt })) }}
            contacts={p.showContacts ? <ul className="space-y-1.5 break-all text-sm">{[p.email, p.phone, p.gitHubUrl, p.linkedInUrl].filter(Boolean).map((x) => <li key={x}>{x}</li>)}</ul>
              : <p className="text-sm text-muted">Контакты скрыты. Работодатель получит их после вашего отклика на вакансию.</p>} />
        )}
      </Loader>
    </div>
  );
}
