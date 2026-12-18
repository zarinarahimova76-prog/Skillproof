import { Link } from "react-router-dom";
import { ThemeToggle } from "../components/Layout";
import { Icon, type IconName } from "../components/Icon";
import { LevelMeter, LinkButton, ScoreBar, Seal, Timeline, VerifiedBadge, Wordmark } from "../components/ui";

const STEPS: { n: string; title: string; text: string }[] = [
  { n: "01", title: "Практическое задание", text: "Берёте реальную задачу из каталога: с критериями оценки, сроком и понятным результатом." },
  { n: "02", title: "Проверка экспертом", text: "Оценщик смотрит решение по каждому критерию и ставит баллы с комментариями." },
  { n: "03", title: "Печать подтверждения", text: "Навык получает уровень и печать. Это доказательство, на которое можно сослаться." },
];

const AUDIENCE: { icon: IconName; title: string; text: string; cta: string }[] = [
  { icon: "user", title: "Кандидатам", text: "Соберите профиль из подтверждённых навыков и откройте его работодателям. Подсказки AI помогут сделать его заметнее.", cta: "Создать профиль" },
  { icon: "briefcase", title: "Работодателям", text: "Ищите по уровню и баллам навыков, а не по заявлениям. Подбор по вакансии показывает, чем кандидат подтвердил пригодность.", cta: "Найти кандидатов" },
  { icon: "shield", title: "Оценщикам", text: "Создавайте задания и проверяйте решения. Окончательное слово всегда за вами, AI лишь готовит черновик.", cta: "Стать оценщиком" },
];

export function LandingPage() {
  return (
    <div className="min-h-screen">
      <header className="mx-auto flex h-16 max-w-6xl items-center justify-between px-4">
        <Link to="/" aria-label="SkillProof"><Wordmark /></Link>
        <nav className="flex items-center gap-1" aria-label="Вход">
          <ThemeToggle />
          <Link to="/login" className="rounded-md px-3 py-2 text-sm font-medium hover:bg-sunken">Войти</Link>
          <LinkButton to="/register" variant="primary" className="hidden sm:inline-flex">Регистрация</LinkButton>
        </nav>
      </header>

      <main>
        <section className="mx-auto grid max-w-6xl gap-12 px-4 pb-16 pt-10 lg:grid-cols-[1.05fr_.95fr] lg:items-center lg:pt-16">
          <div className="page-enter">
            <div className="eyebrow mb-4">Платформа подтверждённых навыков</div>
            <h1 className="text-[2.6rem] leading-[1.05] sm:text-6xl">Навык — это не заявление.<br /><span className="text-accent">Это доказательство.</span></h1>
            <p className="mt-6 max-w-xl text-lg text-muted">
              Выполняйте практические задания, получайте проверку от экспертов и собирайте профиль, в котором у каждого навыка есть печать, уровень и история подтверждения.
            </p>
            <div className="mt-8 flex flex-wrap gap-3">
              <LinkButton to="/register" variant="primary" className="min-h-11 px-5 text-base">Подтвердить навык <Icon name="arrow" size={16} /></LinkButton>
              <LinkButton to="/login" variant="secondary" className="min-h-11 px-5 text-base">У меня есть аккаунт</LinkButton>
            </div>
          </div>

          <figure className="page-enter relative" style={{ animationDelay: ".1s" }} aria-label="Пример карточки подтверждённого навыка">
            <div className="rounded-xl border border-line-strong bg-surface p-6 shadow-[0_1px_0_var(--line),0_18px_40px_-24px_rgb(0_0_0/.35)]">
              <div className="flex items-start justify-between gap-4">
                <div>
                  <div className="eyebrow">Пример карточки</div>
                  <div className="mt-1 font-serif text-2xl font-semibold">ASP.NET Core</div>
                </div>
                <Seal size={56} animate />
              </div>
              <div className="mt-5 grid gap-4 sm:grid-cols-2">
                <div><div className="eyebrow mb-1.5">Уровень</div><LevelMeter level="Advanced" label="Продвинутый" /></div>
                <div><div className="eyebrow mb-1.5">Результат</div><ScoreBar value={91} /></div>
              </div>
              <div className="mt-6 border-t border-line pt-5">
                <div className="eyebrow mb-3">История подтверждения</div>
                <Timeline items={[
                  { id: "1", date: "Задание принято", title: "REST API для учёта задач" },
                  { id: "2", date: "Проверено экспертом", title: "Корректность 9/10 · Качество кода 18/20" },
                  { id: "3", date: "Навык подтверждён", title: <VerifiedBadge>Продвинутый</VerifiedBadge> },
                ]} />
              </div>
            </div>
          </figure>
        </section>

        <section className="border-y border-line bg-sunken/50">
          <div className="mx-auto max-w-6xl px-4 py-16">
            <div className="eyebrow mb-2">Как это работает</div>
            <h2 className="max-w-xl text-3xl sm:text-4xl">Три шага от «умею» до «доказано»</h2>
            <ol className="mt-10 grid gap-px overflow-hidden rounded-xl border border-line bg-line md:grid-cols-3">
              {STEPS.map((s) => (
                <li key={s.n} className="bg-surface p-6">
                  <div className="num text-5xl font-semibold text-accent/70">{s.n}</div>
                  <h3 className="mt-4 text-xl">{s.title}</h3>
                  <p className="mt-2 text-muted">{s.text}</p>
                </li>
              ))}
            </ol>
          </div>
        </section>

        <section className="mx-auto max-w-6xl px-4 py-16">
          <div className="eyebrow mb-2">Для кого</div>
          <h2 className="max-w-xl text-3xl sm:text-4xl">Одна платформа — три роли</h2>
          <div className="mt-10 grid gap-5 md:grid-cols-3">
            {AUDIENCE.map((a) => (
              <article key={a.title} className="flex flex-col rounded-lg border border-line bg-surface p-6">
                <Icon name={a.icon} size={22} className="text-accent" />
                <h3 className="mt-4 text-xl">{a.title}</h3>
                <p className="mt-2 flex-1 text-muted">{a.text}</p>
                <Link to="/register" className="mt-5 inline-flex items-center gap-1.5 text-sm font-semibold text-accent-ink hover:underline">{a.cta} <Icon name="arrow" size={14} /></Link>
              </article>
            ))}
          </div>
        </section>

        <section className="mx-auto max-w-6xl px-4 pb-20">
          <div className="flex flex-col items-start justify-between gap-6 rounded-xl bg-[#0f1f18] p-8 text-[#eceee6] sm:flex-row sm:items-center sm:p-10">
            <div>
              <h2 className="text-3xl">Первая печать — за одно задание</h2>
              <p className="mt-2 text-[#9fb3a8]">Регистрация занимает минуту. Подтверждение e-mail — и можно брать задания.</p>
            </div>
            <LinkButton to="/register" variant="primary" className="min-h-11 shrink-0 px-6 text-base">Начать бесплатно</LinkButton>
          </div>
        </section>
      </main>
      <footer className="border-t border-line py-6 text-center text-xs text-muted">SkillProof · навыки, подтверждённые делом</footer>
    </div>
  );
}
