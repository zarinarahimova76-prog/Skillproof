import { useEffect, useState, type FormEvent } from "react";
import { client, unwrap, type Schemas } from "../api/client";
import { useAiEnabled } from "../components/AiStatus";
import { AiNote, Alert, Badge, Button, Card, Empty, Field, Input, Loader, PageHeader, ScoreBar, Select, Textarea } from "../components/ui";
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
    }, "Профиль сохранён.");
  };

  return (
    <Card>
      <h2 className="mb-3 font-semibold">Основное</h2>
      <form onSubmit={submit} className="space-y-3">
        {a.error && <Alert>{a.error}</Alert>}{a.ok && <Alert kind="success">{a.ok}</Alert>}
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
        <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={f.openToWork} onChange={(e) => set("openToWork", e.target.checked)} /> Открыт к предложениям</label>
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
      <h2 className="mb-1 font-semibold">Видимость для работодателей</h2>
      <p className="mb-3 text-sm text-slate-600">По умолчанию профиль скрыт. Чтобы работодатели находили вас в поиске, откройте профиль.</p>
      {a.error && <Alert>{a.error}</Alert>}{a.ok && <Alert kind="success">{a.ok}</Alert>}
      <div className="mt-2 grid gap-3 sm:grid-cols-2">
        <Field label="Кто видит профиль"><Select value={v} onChange={(x) => x && setV(x)} options={options(visibilityLabel)} /></Field>
        <label className="flex items-end gap-2 pb-2 text-sm"><input type="checkbox" checked={show} onChange={(e) => setShow(e.target.checked)} /> Показывать контакты в поиске</label>
      </div>
      <Button className="mt-3" busy={a.busy} onClick={() => a.run(async () => { await unwrap(client.PUT("/api/v1/candidates/me/visibility", { body: { visibility: v, showContacts: show } })); onSaved(); }, "Настройки видимости сохранены.")}>Сохранить</Button>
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
      <h2 className="mb-3 font-semibold">Навыки</h2>
      {a.error && <div className="mb-2"><Alert>{a.error}</Alert></div>}
      {p.skills.length === 0 ? <Empty>Добавьте навыки, чтобы потом подтвердить их заданиями</Empty> : (
        <ul className="mb-4 divide-y divide-slate-100">
          {p.skills.map((s) => (
            <li key={s.skillId} className="flex flex-wrap items-center justify-between gap-2 py-2 text-sm">
              <div><span className="font-medium">{s.skillName}</span> <span className="text-slate-500">· заявлен: {(s.declaredLevel ? skillLevelLabel[s.declaredLevel] : "—")}{s.yearsOfExperience != null ? `, ${s.yearsOfExperience} лет` : ""}</span></div>
              <div className="flex items-center gap-3">
                {s.isVerified ? <><Badge tone="green">✓ {skillLevelLabel[s.verifiedLevel!]}</Badge><ScoreBar value={s.verifiedScore ?? 0} /></> : <Badge>не подтверждён</Badge>}
                <button className="text-red-600 hover:underline" onClick={() => del(s.skillId)}>Удалить</button>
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
      <h2 className="mb-3 font-semibold">Опыт работы</h2>
      {a.error && <div className="mb-2"><Alert>{a.error}</Alert></div>}
      <ul className="mb-4 divide-y divide-slate-100 text-sm">
        {p.experiences.map((e) => (
          <li key={e.id} className="flex justify-between gap-3 py-2"><div><div className="font-medium">{e.position} — {e.companyName}</div><div className="text-slate-500">{fmtDate(e.startDate)} – {e.endDate ? fmtDate(e.endDate) : "по настоящее время"}</div>{e.description && <div className="text-slate-700">{e.description}</div>}</div>
            <button className="text-red-600 hover:underline" onClick={() => del(e.id)}>Удалить</button></li>
        ))}
        {p.experiences.length === 0 && <li className="py-2 text-slate-500">Пока пусто</li>}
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
      <h2 className="mb-3 font-semibold">Образование</h2>
      {a.error && <div className="mb-2"><Alert>{a.error}</Alert></div>}
      <ul className="mb-4 divide-y divide-slate-100 text-sm">
        {p.educations.map((e) => (
          <li key={e.id} className="flex justify-between gap-3 py-2"><div><div className="font-medium">{e.institution}</div><div className="text-slate-500">{educationLabel[e.level]}{e.fieldOfStudy ? ` · ${e.fieldOfStudy}` : ""} · {e.startYear}–{e.endYear ?? "…"}</div></div>
            <button className="text-red-600 hover:underline" onClick={() => del(e.id)}>Удалить</button></li>
        ))}
        {p.educations.length === 0 && <li className="py-2 text-slate-500">Пока пусто</li>}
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
    <Card className="border-violet-200 bg-gradient-to-br from-violet-50 to-white">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div><h2 className="font-semibold">✨ AI-подсказки по профилю</h2><p className="text-sm text-slate-600">Советы, как сделать профиль заметнее для работодателей</p></div>
        <Button variant="ai" busy={a.busy} disabled={!enabled} title={enabled ? undefined : "AI не настроен на сервере"}
          onClick={async () => setTips((await a.run(() => unwrap(client.POST("/api/v1/ai/profile/tips")))) ?? null)}>Получить советы</Button>
      </div>
      {!enabled && <p className="mt-2 text-xs text-slate-500">AI-функции отключены: на сервере не задан ключ ANTHROPIC_API_KEY.</p>}
      {a.error && <div className="mt-3"><Alert>{a.error}</Alert></div>}
      {tips && (
        <div className="mt-3 space-y-2">
          <ul className="space-y-2">{tips.tips.map((t, i) => (
            <li key={i} className="rounded-lg border border-violet-100 bg-white p-3 text-sm"><div className="mb-1 flex items-center gap-2"><Badge tone={tone(t.priority)}>{t.priority === "high" ? "важно" : t.priority === "low" ? "по желанию" : "полезно"}</Badge><span className="font-medium">{t.area}</span></div>{t.tip}</li>
          ))}</ul>
          <AiNote>{tips.notice}</AiNote>
        </div>
      )}
    </Card>
  );
}

export function ProfilePage() {
  const q = useLoad(() => unwrap(client.GET("/api/v1/candidates/me")), []);
  return (
    <div className="mx-auto max-w-4xl space-y-5">
      <PageHeader title="Мой профиль" subtitle="Заполненный профиль и подтверждённые навыки повышают шансы на приглашение" />
      <Loader loading={q.loading && !q.data} error={q.error} onRetry={q.reload}>
        {q.data && (<>
          <AiTipsCard />
          <VisibilityCard p={q.data} onSaved={q.reload} />
          <BasicForm p={q.data} onSaved={q.reload} />
          <SkillsCard p={q.data} onSaved={q.reload} />
          <ExperienceCard p={q.data} onSaved={q.reload} />
          <EducationCard p={q.data} onSaved={q.reload} />
        </>)}
      </Loader>
    </div>
  );
}
