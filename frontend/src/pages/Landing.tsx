import type { ReactNode } from "react";
import { Link } from "react-router-dom";
import { Icon } from "../components/Icon";
import { ThemeToggle } from "../components/Layout";
import { LevelMeter, LinkButton, Seal, Wordmark } from "../components/ui";

const SKILLS = ["ASP.NET Core", "React", "TypeScript", "PostgreSQL", "Docker", "Python", "Kubernetes", "UX-дизайн", "Go", "QA-автоматизация", "SQL"];
const SCORES = [{ name: "Корректность", got: 27, max: 30 }, { name: "Качество кода", got: 36, max: 40 }, { name: "Тесты", got: 28, max: 30 }];
const TOTAL = SCORES.reduce((a, s) => a + s.got, 0);

function Scores() {
  return (
    <dl className="space-y-3 text-sm">
      {SCORES.map((s) => (
        <div key={s.name}>
          <div className="flex justify-between gap-3"><dt>{s.name}</dt><dd className="num font-semibold">{s.got} из {s.max}</dd></div>
          <div className="mt-1.5 h-1.5 overflow-hidden rounded-full bg-sunken"><div className="h-full rounded-full bg-accent" style={{ width: `${(s.got / s.max) * 100}%` }} /></div>
        </div>
      ))}
    </dl>
  );
}

/** Пример сертификата: бумажный лист с рамкой и крупной печатью. */
function Certificate() {
  return (
    <figure className="mx-auto w-full max-w-md lg:max-w-none">
      <div className="paper relative rounded-md p-3 shadow-[0_36px_60px_-24px_rgb(0_0_0/.65)] sm:rotate-2">
        <div className="border border-accent/45 px-5 pb-5 pt-7 outline outline-1 outline-offset-4 outline-accent/20 sm:px-8 sm:pb-7 sm:pt-9">
          <p className="text-sm text-muted">Навык подтверждён</p>
          <p className="mt-1 pr-20 font-serif text-4xl font-semibold leading-none sm:pr-28 sm:text-5xl">ASP.NET Core</p>
          <p className="mt-3 text-sm text-muted">Задание «REST API для каталога»</p>
          <div className="absolute right-6 top-7 rotate-[-10deg] sm:right-9 sm:top-9">
            <span className="hidden sm:block"><Seal size={116} animate label="Печать подтверждения" /></span>
            <span className="sm:hidden"><Seal size={76} animate label="Печать подтверждения" /></span>
          </div>
          <div className="mt-9 flex flex-wrap items-end justify-between gap-4">
            <div><p className="num text-7xl font-semibold leading-[.8] text-accent">{TOTAL}%</p><p className="mt-3 text-sm text-muted">результат</p></div>
            <LevelMeter level="Advanced" label="Продвинутый" />
          </div>
          <div className="mt-7 border-t border-line pt-5"><Scores /></div>
        </div>
      </div>
      <figcaption className="mt-7 text-center text-[13px] text-[#a9bdb1]">Пример: так выглядит подтверждённый навык</figcaption>
    </figure>
  );
}

function Step({ title, text, children }: { title: string; text: string; children: ReactNode }) {
  return (
    <li className="flex flex-col">
      <div className="flex min-h-[15.5rem] flex-1 flex-col justify-center rounded-xl bg-sunken p-5 sm:p-6">{children}</div>
      <h3 className="mt-6 text-2xl">{title}</h3>
      <p className="mt-2 text-base text-muted">{text}</p>
    </li>
  );
}

function Steps() {
  const sheet = "rounded-lg border border-line bg-surface p-5";
  return (
    <ol className="mt-12 grid gap-12 lg:grid-cols-3 lg:gap-8">
      <Step title="Берёте задание" text="Реальная задача с критериями, сроком и понятным результатом. Никаких тестов на зубрёжку.">
        <div className={sheet}>
          <p className="font-serif text-lg font-semibold leading-snug">REST API для каталога</p>
          <p className="mt-1 flex items-center gap-1.5 text-sm text-muted"><Icon name="clock" size={15} /> 7 дней на решение</p>
          <ul className="mt-4 space-y-2 border-t border-line pt-4 text-sm">
            {["Поиск и фильтры", "Понятные ошибки", "Покрытие тестами"].map((c) => <li key={c} className="flex items-center gap-2"><Icon name="check" size={16} className="text-accent" />{c}</li>)}
          </ul>
        </div>
      </Step>
      <Step title="Эксперт проверяет" text="Оценщик смотрит решение по каждому критерию и пишет комментарии. AI лишь готовит черновик, решает человек.">
        <div className={sheet}>
          <Scores />
          <p className="mt-4 border-t border-line pt-4 text-sm">«Чистые границы слоёв. Добавьте тест на пустой список».</p>
        </div>
      </Step>
      <Step title="Получаете печать" text="Навык получает уровень, балл и печать. Это видят работодатели, когда ищут специалиста.">
        <div className={`${sheet} flex flex-col items-center py-7 text-center`}>
          <Seal size={92} label="Печать подтверждения" />
          <p className="mt-4 font-serif text-2xl font-semibold leading-tight">ASP.NET Core</p>
          <div className="mt-3"><LevelMeter level="Advanced" label="Продвинутый" /></div>
        </div>
      </Step>
    </ol>
  );
}

const PROFILE = [["ASP.NET Core", "Advanced", "Продвинутый"], ["PostgreSQL", "Intermediate", "Средний"], ["Docker", "Intermediate", "Средний"]];

export function LandingPage() {
  const wrap = "mx-auto w-full max-w-6xl px-4 sm:px-6";
  return (
    <div className="min-h-screen bg-bg">
      <div className="mesh text-white">
        <header className={`${wrap} flex items-center justify-between py-4`}>
          <Link to="/" aria-label="SkillProof"><Wordmark className="text-white" /></Link>
          <nav className="flex items-center gap-1" aria-label="Вход">
            <ThemeToggle className="!text-[#b9cbc0] hover:!bg-white/10 hover:!text-white" />
            <Link to="/login" className="rounded-md px-3 py-2.5 text-sm font-medium text-[#d5e3da] hover:bg-white/10">Войти</Link>
            <LinkButton to="/register" variant="signal" className="min-h-10 max-sm:!hidden">Регистрация</LinkButton>
          </nav>
        </header>
        <section className={`${wrap} grid grid-cols-1 items-center gap-14 pb-16 pt-10 lg:grid-cols-[1.1fr_.9fr] lg:gap-16 lg:pb-24 lg:pt-14`}>
          <div>
            <h1 className="text-balance text-[2.4rem] leading-[1.05] sm:text-6xl lg:text-[4.25rem]">Навык — это не заявление. Это доказательство.</h1>
            <p className="mt-6 max-w-xl text-lg text-[#c3d3c9]">Выполните реальное задание, получите оценку эксперта и покажите работодателю профиль, где каждый навык подтверждён печатью.</p>
            <div className="mt-8 flex flex-wrap gap-3">
              <LinkButton to="/register" variant="signal" className="min-h-12 px-6 text-base">Получить первую печать <Icon name="arrow" size={17} /></LinkButton>
              <LinkButton to="/login" variant="ghost" className="min-h-12 border border-white/25 px-6 text-base text-white hover:bg-white/10">Войти</LinkButton>
            </div>
          </div>
          <Certificate />
        </section>
      </div>

      <section className="border-b border-line bg-surface py-9">
        <div className={`${wrap} grid gap-x-12 gap-y-4 lg:grid-cols-[14rem_1fr] lg:items-baseline`}>
          <h2 className="font-sans text-base font-medium tracking-normal text-muted">Что можно подтвердить</h2>
          <ul className="flex flex-wrap gap-x-7 gap-y-2 font-serif text-xl font-semibold sm:text-2xl">{SKILLS.map((s) => <li key={s}>{s}</li>)}</ul>
        </div>
      </section>

      <section className={`${wrap} py-20 lg:py-24`}>
        <h2 className="max-w-2xl text-balance text-4xl sm:text-5xl">Три шага от «умею» до «доказано»</h2>
        <Steps />
      </section>

      <section className="border-t border-line bg-surface">
        <div className={`${wrap} grid gap-12 py-20 lg:grid-cols-2 lg:gap-16 lg:py-24`}>
          <div className="mesh flex flex-col justify-between gap-10 rounded-2xl p-6 text-white ring-1 ring-white/10 sm:p-9">
            <div>
              <h2 className="text-4xl">Кандидатам</h2>
              <p className="mt-4 text-base text-[#c3d3c9]">Соберите профиль из подтверждённых навыков и откройте его работодателям. Подсказки AI помогут сделать его заметнее.</p>
              <LinkButton to="/register" variant="signal" className="mt-6 min-h-11 px-5">Создать профиль <Icon name="arrow" size={15} /></LinkButton>
            </div>
            <ul className="paper divide-y divide-line rounded-lg px-5" aria-label="Пример профиля">
              {PROFILE.map(([name, level, label]) => (
                <li key={name} className="flex flex-wrap items-center gap-x-3 gap-y-1.5 py-3.5"><Seal size={30} label="" /><span className="flex-1 font-serif text-lg font-semibold leading-tight">{name}</span><span className="max-sm:w-full max-sm:pl-[42px]"><LevelMeter level={level} label={label} /></span></li>
              ))}
            </ul>
          </div>
          <div className="flex flex-col justify-center divide-y divide-line">
            <div className="pb-10">
              <h2 className="text-4xl">Работодателям</h2>
              <p className="mt-4 text-base text-muted">Ищите по уровню и баллам навыков. Подбор по вакансии показывает, чем кандидат подтвердил пригодность.</p>
              <LinkButton to="/register" variant="primary" className="mt-6 min-h-11 px-5">Найти кандидатов <Icon name="arrow" size={15} /></LinkButton>
            </div>
            <div className="pt-10">
              <h2 className="text-4xl">Экспертам</h2>
              <p className="mt-4 text-base text-muted">Создавайте задания и проверяйте решения по критериям. Окончательное слово всегда за вами.</p>
            </div>
          </div>
        </div>
      </section>

      <section className="bg-signal text-[#0a1f17]">
        <div className={`${wrap} flex flex-col items-start justify-between gap-8 py-14 sm:flex-row sm:items-center lg:py-16`}>
          <div>
            <h2 className="text-balance text-4xl sm:text-5xl">Первая печать — за одно задание</h2>
            <p className="mt-3 max-w-lg text-lg">Создайте аккаунт и выберите задание по своему навыку.</p>
          </div>
          <LinkButton to="/register" variant="ghost" className="min-h-13 shrink-0 bg-[#0a1f17] px-8 !text-lg text-white hover:bg-[#12362a]">Начать бесплатно</LinkButton>
        </div>
      </section>

      <footer className="bg-forest text-[#a9bdb1]">
        <div className={`${wrap} flex flex-wrap items-center justify-between gap-5 py-8 text-sm`}>
          <Wordmark className="text-white [--accent:#4ade9b] [--on-accent:#05241a]" />
          <nav aria-label="Подвал" className="flex flex-wrap gap-x-6"><Link to="/privacy" className="py-2 hover:text-white">Конфиденциальность</Link><Link to="/login" className="py-2 hover:text-white">Войти</Link><Link to="/register" className="py-2 hover:text-white">Регистрация</Link></nav>
        </div>
      </footer>
    </div>
  );
}
