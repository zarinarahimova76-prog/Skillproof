import { Link } from "react-router-dom";
import { Icon, type IconName } from "../components/Icon";
import { ThemeToggle } from "../components/Layout";
import { LinkButton, Seal, Wordmark, cx } from "../components/ui";
import { CountUp, Reveal, Tilt } from "../lib/fx";

const SKILLS = ["ASP.NET Core", "React", "TypeScript", "PostgreSQL", "Docker", "Python", "Kubernetes", "UX-дизайн", "Data Science", "Go", "Kotlin", "DevOps", "QA-автоматизация", "SQL", "Swift", "Product Analytics"];

function Certificate() {
  return (
    <Tilt className="relative mx-auto w-full max-w-md">
      <div className="absolute -inset-6 -z-10 rounded-[2rem] bg-[radial-gradient(circle_at_50%_40%,rgb(214_255_74/.28),transparent_65%)] blur-2xl" />
      <div className="cert rounded-2xl border p-7 text-ink shadow-[0_40px_80px_-30px_rgb(0_0_0/.6)]" style={{ background: "linear-gradient(160deg,#fdfcf8 55%,#dcf1e5)" }}>
        <div className="flex items-start justify-between gap-4">
          <div>
            <div className="eyebrow !text-[#56615a]">Сертификат навыка</div>
            <div className="mt-1.5 font-serif text-3xl font-semibold leading-none">ASP.NET Core</div>
            <div className="mt-2 text-sm text-[#56615a]">Backend · задание «REST API»</div>
          </div>
          <Seal size={72} animate />
        </div>
        <div className="mt-7 grid grid-cols-2 gap-6">
          <div>
            <div className="eyebrow mb-2 !text-[#56615a]">Уровень</div>
            <div className="flex gap-1">{[0, 1, 2, 3].map((i) => <span key={i} className={cx("h-2.5 w-7 rounded-[2px]", i < 3 ? "seg-fill bg-[#0a6b4c]" : "bg-[#d9d3c3]")} style={{ animationDelay: `${0.5 + i * 0.25}s` }} />)}</div>
            <div className="mt-2 text-sm font-medium">Продвинутый</div>
          </div>
          <div>
            <div className="eyebrow mb-1 !text-[#56615a]">Результат</div>
            <div className="num text-5xl font-semibold leading-none text-[#0a6b4c]"><CountUp value={91} duration={1800} /><span className="text-xl text-[#56615a]">%</span></div>
          </div>
        </div>
        <div className="mt-7 space-y-3 border-t border-[#d9d3c3] pt-5 text-sm">
          {[["Корректность", "9 / 10", 90], ["Качество кода", "18 / 20", 90], ["Тесты", "9 / 10", 90]].map(([n, v, w], i) => (
            <div key={n as string}>
              <div className="flex justify-between"><span>{n}</span><span className="num font-semibold">{v}</span></div>
              <div className="mt-1.5 h-1.5 overflow-hidden rounded-full bg-[#ece8dc]"><div className="seg-fill h-full rounded-full bg-[#0a6b4c]" style={{ width: `${w}%`, animationDelay: `${0.9 + i * 0.2}s`, animationDuration: "1s" }} /></div>
            </div>
          ))}
        </div>
        <div className="mt-6 flex items-center justify-between text-xs text-[#56615a]"><span>Проверено экспертом</span><span className="font-mono">SP-2026-0417</span></div>
      </div>
      <span className="absolute -left-10 bottom-24 hidden rounded-full border border-white/20 bg-white/10 px-3 py-1.5 text-xs font-medium text-white backdrop-blur md:block" style={{ ["--r" as string]: "-6deg", animation: "floaty 6s ease-in-out infinite" }}>✓ Проверено человеком</span>
      <span className="absolute -right-4 bottom-16 hidden rounded-full bg-signal px-3 py-1.5 text-xs font-bold text-[#0a1f17] md:block" style={{ ["--r" as string]: "5deg", animation: "floaty 7s ease-in-out -2s infinite" }}>+1 печать</span>
    </Tilt>
  );
}

const STEPS: { icon: IconName; title: string; text: string }[] = [
  { icon: "file", title: "Берёте задание", text: "Реальная задача с критериями, сроком и понятным результатом. Никаких тестов на зубрёжку." },
  { icon: "shield", title: "Эксперт проверяет", text: "Оценщик смотрит решение по каждому критерию и пишет комментарии. AI лишь готовит черновик, решает человек." },
  { icon: "check", title: "Получаете печать", text: "Навык получает уровень, балл и печать. Это доказательство, а не строчка в резюме." },
];

export function LandingPage() {
  return (
    <div className="min-h-screen bg-bg">
      <section className="mesh grain relative text-white">
        <div className="grid-bg pointer-events-none absolute inset-0 -z-10" />
        <header className="mx-auto flex h-18 max-w-6xl items-center justify-between px-4 py-4">
          <Link to="/" aria-label="SkillProof"><Wordmark className="text-white" /></Link>
          <nav className="flex items-center gap-1" aria-label="Вход">
            <ThemeToggle className="!text-[#b9cbc0] hover:!bg-white/10 hover:!text-white" />
            <Link to="/login" className="rounded-md px-3 py-2 text-sm font-medium text-[#d5e3da] hover:bg-white/10">Войти</Link>
            <LinkButton to="/register" variant="signal" className="hidden sm:inline-flex">Регистрация</LinkButton>
          </nav>
        </header>

        <div className="mx-auto grid max-w-6xl items-center gap-14 px-4 pb-24 pt-10 lg:grid-cols-[1.05fr_.95fr] lg:pb-32 lg:pt-16">
          <div className="page-enter">
            <div className="mb-5 inline-flex items-center gap-2 rounded-full border border-white/15 bg-white/5 px-3.5 py-1.5 text-xs font-medium text-[#d5e3da] backdrop-blur">
              <span className="h-2 w-2 rounded-full bg-signal" style={{ animation: "pulse-ring 1.8s ease-out infinite" }} />Платформа подтверждённых навыков
            </div>
            <h1 className="text-[2.9rem] leading-[1.02] sm:text-7xl">Навык — это не заявление.<br /><span className="gradient-text">Это доказательство.</span></h1>
            <p className="mt-7 max-w-xl text-lg text-[#b9cbc0]">Выполняйте реальные задания, получайте проверку экспертов и собирайте профиль, где у каждого навыка есть печать, уровень и история подтверждения.</p>
            <div className="mt-9 flex flex-wrap gap-3">
              <LinkButton to="/register" variant="signal" className="min-h-12 px-7 text-base">Получить первую печать <Icon name="arrow" size={17} /></LinkButton>
              <LinkButton to="/login" variant="ghost" className="min-h-12 px-6 text-base text-white hover:bg-white/10">Войти</LinkButton>
            </div>
            <dl className="mt-12 grid max-w-md grid-cols-3 gap-6 border-t border-white/10 pt-6">
              {[["4", "уровня навыка"], ["50%", "порог печати"], ["3", "роли в системе"]].map(([v, l]) => (
                <div key={l}><dt className="num text-3xl font-semibold text-signal">{v}</dt><dd className="mt-1 text-xs text-[#9fb3a8]">{l}</dd></div>
              ))}
            </dl>
          </div>
          <div className="page-enter" style={{ animationDelay: ".15s" }}><Certificate /></div>
        </div>
      </section>

      <div className="marquee overflow-hidden border-y border-line bg-sunken py-4" aria-hidden="true">
        <div className="marquee-track">
          {[...SKILLS, ...SKILLS].map((s, i) => (
            <span key={i} className="mx-3 inline-flex items-center gap-2 rounded-full border border-line-strong bg-surface px-4 py-1.5 text-sm font-medium"><Seal size={16} label="" />{s}</span>
          ))}
        </div>
      </div>

      <section className="mx-auto max-w-6xl px-4 py-24">
        <Reveal><div className="eyebrow mb-3">Как это работает</div><h2 className="max-w-2xl text-4xl sm:text-6xl">Три шага от «умею» до «доказано»</h2></Reveal>
        <ol className="relative mt-14 grid gap-6 md:grid-cols-3">
          <div className="absolute left-[16%] right-[16%] top-9 -z-0 hidden h-px bg-gradient-to-r from-transparent via-accent/60 to-transparent md:block" />
          {STEPS.map((s, i) => (
            <Reveal as="li" key={s.title} delay={i * 140} className="lift relative rounded-2xl border border-line bg-surface p-7">
              <span className="grid h-14 w-14 place-items-center rounded-2xl bg-forest text-signal shadow-lg"><Icon name={s.icon} size={24} /></span>
              <div className="num absolute right-6 top-5 text-6xl font-semibold text-accent/15">0{i + 1}</div>
              <h3 className="mt-6 text-2xl">{s.title}</h3>
              <p className="mt-3 text-muted">{s.text}</p>
            </Reveal>
          ))}
        </ol>
      </section>

      <section className="mx-auto max-w-6xl px-4 pb-24">
        <Reveal><div className="eyebrow mb-3">Для кого</div><h2 className="max-w-2xl text-4xl sm:text-6xl">Одна платформа, три роли</h2></Reveal>
        <div className="mt-12 grid gap-5 md:grid-cols-6">
          <Reveal className="lift mesh grain relative flex min-h-[20rem] flex-col justify-end rounded-2xl p-8 text-white md:col-span-3 md:row-span-2">
            <Icon name="user" size={30} className="text-signal" />
            <h3 className="mt-5 text-3xl">Кандидатам</h3>
            <p className="mt-3 max-w-sm text-[#b9cbc0]">Соберите профиль из подтверждённых навыков и откройте его работодателям. Подсказки AI помогут сделать его заметнее.</p>
            <LinkButton to="/register" variant="signal" className="mt-6 w-fit">Создать профиль <Icon name="arrow" size={15} /></LinkButton>
          </Reveal>
          <Reveal delay={120} className="lift rounded-2xl border border-line bg-surface p-7 md:col-span-3">
            <Icon name="briefcase" size={26} className="text-accent" />
            <h3 className="mt-4 text-2xl">Работодателям</h3>
            <p className="mt-2 text-muted">Ищите по уровню и баллам навыков. Подбор по вакансии показывает, чем кандидат подтвердил пригодность.</p>
            <Link to="/register" className="mt-4 inline-flex items-center gap-1.5 text-sm font-semibold text-accent-ink hover:underline">Найти кандидатов <Icon name="arrow" size={14} /></Link>
          </Reveal>
          <Reveal delay={240} className="lift rounded-2xl border border-line bg-surface p-7 md:col-span-3">
            <Icon name="shield" size={26} className="text-accent" />
            <h3 className="mt-4 text-2xl">Оценщикам</h3>
            <p className="mt-2 text-muted">Создавайте задания и проверяйте решения. Окончательное слово всегда за вами.</p>
          </Reveal>
        </div>
      </section>

      <section className="px-4 pb-24">
        <Reveal className="mesh grain relative mx-auto flex max-w-6xl flex-col items-start justify-between gap-8 rounded-3xl p-10 text-white sm:flex-row sm:items-center sm:p-14">
          <div>
            <h2 className="text-4xl sm:text-5xl">Первая печать — <span className="gradient-text">за одно задание</span></h2>
            <p className="mt-3 max-w-lg text-[#b9cbc0]">Регистрация занимает минуту. Подтвердите e-mail и берите задания.</p>
          </div>
          <LinkButton to="/register" variant="signal" className="min-h-14 shrink-0 px-9 text-lg">Начать бесплатно</LinkButton>
        </Reveal>
      </section>
      <footer className="border-t border-line py-8 text-center text-xs text-muted">SkillProof · навыки, подтверждённые делом</footer>
    </div>
  );
}
