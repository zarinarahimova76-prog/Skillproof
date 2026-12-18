import type { ReactNode } from "react";
import { Link } from "react-router-dom";
import { client, unwrap } from "../api/client";
import { Icon, type IconName } from "../components/Icon";
import { Badge, Empty, LevelMeter, LinkButton, ProgressRing, Seal, SkeletonList, Stat, cx } from "../components/ui";
import { useAuth } from "../lib/auth";
import { CountUp, Reveal } from "../lib/fx";
import { useLoad } from "../lib/hooks";
import { assignmentStatusLabel, skillLevelLabel } from "../lib/labels";
import { Difficulty } from "./TasksPages";

/** Тёмный баннер-герой с «меш»-градиентом. */
function Hero({ eyebrow, title, text, cta, aside }: { eyebrow: string; title: ReactNode; text: string; cta?: ReactNode; aside?: ReactNode }) {
  return (
    <section className="mesh grain relative mb-8 rounded-2xl p-6 text-white sm:p-9">
      <div className="grid-bg pointer-events-none absolute inset-0 -z-10" />
      <div className="flex flex-wrap items-center justify-between gap-8">
        <div className="max-w-xl">
          <div className="eyebrow mb-3 flex items-center gap-2 !text-signal"><span className="h-2 w-2 rounded-[2px] bg-signal" />{eyebrow}</div>
          <h1 className="text-4xl leading-[1.05] sm:text-5xl">{title}</h1>
          <p className="mt-4 text-[#b9cbc0]">{text}</p>
          {cta && <div className="mt-6 flex flex-wrap gap-3">{cta}</div>}
        </div>
        {aside}
      </div>
    </section>
  );
}

function Section({ title, aside, children }: { title: string; aside?: ReactNode; children: ReactNode }) {
  return (
    <section className="mt-10">
      <div className="mb-4 flex items-baseline justify-between gap-3"><h2 className="text-2xl">{title}</h2>{aside}</div>
      {children}
    </section>
  );
}

function Quick({ to, icon, title, text }: { to: string; icon: IconName; title: string; text: string }) {
  return (
    <Link to={to} className="lift group flex items-start gap-4 rounded-lg border border-line bg-surface p-5">
      <span className="grid h-11 w-11 shrink-0 place-items-center rounded-lg bg-accent-soft text-accent-ink transition-transform group-hover:scale-110 group-hover:-rotate-6"><Icon name={icon} size={20} /></span>
      <span><span className="block font-serif text-lg font-semibold">{title}</span><span className="text-sm text-muted">{text}</span></span>
    </Link>
  );
}

function CandidateHome() {
  const { user } = useAuth();
  const me = useLoad(() => unwrap(client.GET("/api/v1/candidates/me")), []);
  const asg = useLoad(() => unwrap(client.GET("/api/v1/assignments/mine", { params: { query: { Page: 1, PageSize: 50 } } })), []);
  const apps = useLoad(() => unwrap(client.GET("/api/v1/applications/mine", { params: { query: { Page: 1, PageSize: 1 } } })), []);
  const tasks = useLoad(() => unwrap(client.GET("/api/v1/tasks", { params: { query: { Page: 1, PageSize: 3 } } })), []);
  const p = me.data;
  const active = (asg.data?.items ?? []).filter((a) => ["Assigned", "InProgress", "RevisionRequested", "Submitted", "UnderReview"].includes(a.status));
  const revision = active.find((a) => a.status === "RevisionRequested");
  const working = active.find((a) => a.status === "InProgress" || a.status === "Assigned");

  let next = { text: "Найдите вакансию, на которую у вас уже есть подтверждения.", label: "Открыть вакансии", to: "/vacancies" };
  if (p) {
    if (p.skills.length === 0) next = { text: "Добавьте навыки в профиль: так мы поймём, какие задания вам подойдут.", label: "Заполнить профиль", to: "/profile" };
    else if (revision) next = { text: "Эксперт попросил доработать решение. Это быстрый путь к печати.", label: "Доработать решение", to: `/my/assignments/${revision.id}` };
    else if (working) next = { text: "У вас есть задание в работе. Отправьте решение на проверку.", label: "Продолжить решение", to: `/my/assignments/${working.id}` };
    else if (p.verifiedSkillsCount === 0) next = { text: "Выберите первое задание. После проверки навык получит печать подтверждения.", label: "Выбрать задание", to: "/tasks" };
    else if (p.visibility === "Private") next = { text: "Профиль скрыт. Откройте его работодателям, чтобы вас находили.", label: "Открыть профиль", to: "/profile" };
  }
  const verified = (p?.skills ?? []).filter((s) => s.isVerified);

  return (
    <>
      <Hero eyebrow="Ваш путь" title={<>Здравствуйте, <span className="gradient-text">{user?.firstName}</span></>} text={next.text}
        cta={<><LinkButton variant="signal" to={next.to} className="min-h-11 px-5 text-base">{next.label} <Icon name="arrow" size={16} /></LinkButton><LinkButton variant="ghost" to="/profile/preview" className="min-h-11 text-white hover:bg-white/10">Как меня видят</LinkButton></>}
        aside={p && (
          <div className="flex items-center gap-6">
            <ProgressRing value={p.verifiedScore} label={<div><div className="num text-4xl font-semibold text-white"><CountUp value={Math.round(p.verifiedScore)} /><span className="text-lg text-[#9fb3a8]">%</span></div><div className="text-[11px] uppercase tracking-widest text-[#9fb3a8]">индекс</div></div>} />
          </div>
        )} />

      <div className="grid gap-4 sm:grid-cols-3">
        <Reveal><Stat value={<CountUp value={p?.verifiedSkillsCount ?? 0} />} label="подтверждённых навыков" /></Reveal>
        <Reveal delay={80}><Stat value={<CountUp value={active.length} />} label="заданий в работе" /></Reveal>
        <Reveal delay={160}><Stat value={<CountUp value={apps.data?.totalCount ?? 0} />} label="откликов на вакансии" /></Reveal>
      </div>

      <Section title="Паспорт навыков" aside={<Link to="/my/results" className="text-sm font-semibold text-accent-ink hover:underline">Все навыки →</Link>}>
        {me.loading ? <SkeletonList rows={1} /> : verified.length === 0 ? (
          <Empty icon="shield" action={<LinkButton variant="primary" to="/tasks">Выбрать задание</LinkButton>}>Здесь появятся ваши подтверждённые навыки с печатями.</Empty>
        ) : (
          <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
            {verified.slice(0, 3).map((s, i) => (
              <Reveal as="li" key={s.skillId} delay={i * 90} className="cert rounded-lg border p-5">
                <div className="flex items-start justify-between gap-3"><div className="font-serif text-xl font-semibold leading-tight">{s.skillName}</div><Seal size={38} animate /></div>
                <div className="mt-4"><LevelMeter level={s.verifiedLevel} label={s.verifiedLevel ? skillLevelLabel[s.verifiedLevel] : undefined} /></div>
              </Reveal>
            ))}
          </ul>
        )}
      </Section>

      <Section title="Задания для вас" aside={<Link to="/tasks" className="text-sm font-semibold text-accent-ink hover:underline">Весь каталог →</Link>}>
        {tasks.loading ? <SkeletonList rows={1} /> : (
          <ul className="grid gap-4 sm:grid-cols-3">
            {(tasks.data?.items ?? []).map((t, i) => (
              <Reveal as="li" key={t.id} delay={i * 90}>
                <Link to={`/tasks/${t.id}`} className="lift flex h-full flex-col rounded-lg border border-line bg-surface p-5">
                  <Difficulty value={t.difficulty} />
                  <div className="mt-3 font-serif text-lg font-semibold leading-snug">{t.title}</div>
                  <div className="mt-auto flex flex-wrap gap-1.5 pt-4">{t.skillNames.slice(0, 3).map((s) => <Badge key={s}>{s}</Badge>)}</div>
                </Link>
              </Reveal>
            ))}
          </ul>
        )}
      </Section>

      {active.length > 0 && (
        <Section title="В работе">
          <ul className="grid gap-3">
            {active.slice(0, 4).map((a) => (
              <li key={a.id}><Link to={`/my/assignments/${a.id}`} className="lift flex flex-wrap items-center justify-between gap-3 rounded-lg border border-line bg-surface p-4">
                <span className="font-medium">{a.taskTitle}</span><Badge tone={a.status === "RevisionRequested" ? "amber" : "blue"}>{assignmentStatusLabel[a.status]}</Badge></Link></li>
            ))}
          </ul>
        </Section>
      )}
    </>
  );
}

function EmployerHome() {
  const { user } = useAuth();
  const vac = useLoad(() => unwrap(client.GET("/api/v1/vacancies/mine", { params: { query: { Page: 1, PageSize: 50 } } })), []);
  const fav = useLoad(() => unwrap(client.GET("/api/v1/favorites", { params: { query: { Page: 1, PageSize: 1 } } })), []);
  const top = useLoad(() => unwrap(client.GET("/api/v1/candidates", { params: { query: { Page: 1, PageSize: 3, SortBy: "verifiedScore", Descending: true, VerifiedSkillsOnly: true } } })), []);
  const items = vac.data?.items ?? [];
  const totalApps = items.reduce((s, v) => s + (v.applicationsCount ?? 0), 0);
  const open = items.filter((v) => v.status === "Published").length;
  return (
    <>
      <Hero eyebrow="Найм по доказательствам" title={<>Добрый день, <span className="gradient-text">{user?.firstName}</span></>}
        text="Ищите кандидатов по подтверждённым навыкам и смотрите, чем именно они доказали уровень."
        cta={<><LinkButton variant="signal" to="/candidates" className="min-h-11 px-5 text-base"><Icon name="search" size={16} />Найти кандидатов</LinkButton><LinkButton variant="ghost" to="/employer" className="min-h-11 text-white hover:bg-white/10">Мои вакансии</LinkButton></>} />
      <div className="grid gap-4 sm:grid-cols-3">
        <Reveal><Stat value={<CountUp value={open} />} label="открытых вакансий" /></Reveal>
        <Reveal delay={80}><Stat value={<CountUp value={totalApps} />} label="откликов всего" /></Reveal>
        <Reveal delay={160}><Stat value={<CountUp value={fav.data?.totalCount ?? 0} />} label="в избранном" /></Reveal>
      </div>
      <Section title="Лучшие кандидаты сейчас" aside={<Link to="/candidates" className="text-sm font-semibold text-accent-ink hover:underline">Весь поиск →</Link>}>
        {top.loading ? <SkeletonList rows={2} /> : (top.data?.items.length ?? 0) === 0 ? (
          <Empty icon="search">Пока нет кандидатов с открытым профилем и подтверждёнными навыками.</Empty>
        ) : (
          <ul className="grid gap-4 sm:grid-cols-3">
            {top.data?.items.map((c, i) => (
              <Reveal as="li" key={c.profileId} delay={i * 90}>
                <Link to={`/candidates/${c.profileId}`} className="cert lift block rounded-lg border p-5">
                  <div className="flex items-start justify-between gap-2"><div className="font-serif text-xl font-semibold leading-tight">{c.fullName}</div><Seal size={34} /></div>
                  <div className="mt-1 text-sm text-muted">{c.headline || c.professionName || "—"}</div>
                  <div className="num mt-4 text-3xl font-semibold text-accent">{Math.round(c.verifiedScore)}<span className="text-base text-muted">%</span></div>
                  <div className="mt-2 flex flex-wrap gap-1.5">{c.topSkills.slice(0, 2).map((s) => <Badge key={s.skillId} tone="green">{s.skillName}</Badge>)}</div>
                </Link>
              </Reveal>
            ))}
          </ul>
        )}
      </Section>
    </>
  );
}

function EvaluatorHome() {
  const { user } = useAuth();
  const q = useLoad(() => unwrap(client.GET("/api/v1/submissions/review-queue", { params: { query: { Page: 1, PageSize: 4 } } })), []);
  const done = useLoad(() => unwrap(client.GET("/api/v1/assessments/evaluated", { params: { query: { Page: 1, PageSize: 1 } } })), []);
  const n = q.data?.totalCount ?? 0;
  return (
    <>
      <Hero eyebrow="Оценка" title={<>Здравствуйте, <span className="gradient-text">{user?.firstName}</span></>}
        text={n > 0 ? `В очереди ${n} ${n === 1 ? "решение" : "решений"}. Каждая ваша оценка превращается в печать подтверждения.` : "Очередь пуста: все присланные решения проверены."}
        cta={<><LinkButton variant="signal" to="/evaluator" className="min-h-11 px-5 text-base">Открыть очередь <Icon name="arrow" size={16} /></LinkButton><LinkButton variant="ghost" to="/evaluator/tasks/new" className="min-h-11 text-white hover:bg-white/10">Новое задание</LinkButton></>} />
      <div className="grid gap-4 sm:grid-cols-2">
        <Reveal><Stat value={<CountUp value={n} />} label="ждут проверки" /></Reveal>
        <Reveal delay={80}><Stat value={<CountUp value={done.data?.totalCount ?? 0} />} label="оценок выставлено" /></Reveal>
      </div>
      <Section title="Следующие в очереди">
        {q.loading ? <SkeletonList rows={2} /> : (q.data?.items.length ?? 0) === 0 ? <Empty icon="check">Очередь пуста.</Empty> : (
          <ul className="grid gap-3">{q.data?.items.map((it) => (
            <li key={it.submissionId}><Link to="/evaluator" className="lift flex flex-wrap items-center justify-between gap-3 rounded-lg border border-line bg-surface p-4">
              <span><span className="block font-serif text-lg font-semibold">{it.taskTitle}</span><span className="text-sm text-muted">{it.candidateName}</span></span><Difficulty value={it.difficulty} /></Link></li>
          ))}</ul>
        )}
      </Section>
    </>
  );
}

function AdminHome() {
  const { user } = useAuth();
  const q = useLoad(() => unwrap(client.GET("/api/v1/admin/stats")), []);
  const d = (q.data ?? {}) as Record<string, number>;
  const tiles: [string, string][] = [["users", "пользователей"], ["verifiedSkills", "подтверждённых навыков"], ["pendingReviews", "ждут проверки"], ["publishedVacancies", "открытых вакансий"]];
  return (
    <>
      <Hero eyebrow="Администрирование" title={<>Панель, <span className="gradient-text">{user?.firstName}</span></>} text="Состояние платформы: люди, проверки, вакансии."
        cta={<LinkButton variant="signal" to="/admin" className="min-h-11 px-5 text-base">Открыть админку <Icon name="arrow" size={16} /></LinkButton>} />
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        {tiles.map(([k, l], i) => <Reveal key={k} delay={i * 70}><Stat value={<CountUp value={d[k] ?? 0} />} label={l} /></Reveal>)}
      </div>
      <Section title="Быстрые переходы">
        <div className="grid gap-4 sm:grid-cols-3">
          <Quick to="/admin" icon="trend" title="Статистика и справочники" text="Навыки, категории, пользователи" />
          <Quick to="/evaluator" icon="check" title="Проверка решений" text="Очередь оценщика" />
          <Quick to="/candidates" icon="search" title="Кандидаты" text="Поиск по подтверждённым навыкам" />
        </div>
      </Section>
    </>
  );
}

export function DashboardPage() {
  const { hasRole } = useAuth();
  const body = hasRole("Admin") ? <AdminHome /> : hasRole("Evaluator") ? <EvaluatorHome /> : hasRole("Employer") ? <EmployerHome /> : <CandidateHome />;
  return <div className={cx("mx-auto")}>{body}</div>;
}
