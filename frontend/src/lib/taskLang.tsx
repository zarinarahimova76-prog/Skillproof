import { useSyncExternalStore } from "react";
import type { Schemas } from "../api/client";
import { cx } from "../components/ui";
import { difficultyLabel } from "./labels";

/** Язык заданий. Остальной сайт на русском; если перевода задания нет, показываем русский текст. */
export type TaskLang = "ru" | "tg" | "en";
const KEY = "sp.taskLang";
const NAMES: Record<TaskLang, string> = { ru: "Русский", tg: "Тоҷикӣ", en: "English" };

const read = (): TaskLang => {
  try { const v = localStorage.getItem(KEY); return v === "tg" || v === "en" ? v : "ru"; } catch { return "ru"; }
};
let current = read();
const listeners = new Set<() => void>();
const subscribe = (fn: () => void) => { listeners.add(fn); return () => { listeners.delete(fn); }; };
const setLang = (l: TaskLang) => {
  current = l;
  try { localStorage.setItem(KEY, l); } catch { /* приватный режим */ }
  listeners.forEach((fn) => fn());
};
export const useTaskLang = () => useSyncExternalStore(subscribe, () => current);

export function TaskLangSwitch() {
  const lang = useTaskLang();
  return (
    <div role="group" aria-label="Язык заданий" className="inline-flex rounded-md border border-line-strong bg-surface p-0.5">
      {(Object.keys(NAMES) as TaskLang[]).map((l) => (
        <button key={l} type="button" lang={l} aria-pressed={l === lang} onClick={() => setLang(l)}
          className={cx("min-h-9 rounded px-3 text-sm font-medium", l === lang ? "bg-accent text-on-accent" : "text-muted hover:text-ink")}>{NAMES[l]}</button>
      ))}
    </div>
  );
}

type Title = { language: string; title: string };
export const titleIn = (lang: TaskLang, title: string, titles: Title[]) => titles.find((t) => t.language === lang)?.title ?? title;

/** Текст задания на выбранном языке. shown: язык, на котором он показан на самом деле. */
export function taskIn(lang: TaskLang, t: Schemas["Tasks.PracticalTaskDto"]) {
  const tr = t.translations.find((x) => x.language === lang);
  return {
    shown: tr ? lang : ("ru" as TaskLang),
    title: tr?.title ?? t.title,
    description: tr?.description ?? t.description,
    instructions: tr ? tr.instructions : t.instructions,
    criteria: t.criteria.map((c, i) => ({ ...c, name: tr?.criteria[i]?.name ?? c.name, description: tr?.criteria[i]?.description ?? c.description })),
  };
}

export const taskText = {
  ru: {
    description: "Описание", instructions: "Инструкции", criteria: "Критерии оценки", max: "максимум", points: "баллов", pt: "б.",
    due: "Срок выполнения", days: "дн.", daysToDo: "дн. на выполнение", skills: "Подтверждаемые навыки", published: "Опубликовано",
    take: "Взять задание", open: "Открыть моё решение", difficulty: difficultyLabel, noTranslation: "",
  },
  tg: {
    description: "Тавсиф", instructions: "Дастурҳо", criteria: "Меъёрҳои баҳогузорӣ", max: "ҳадди аксар", points: "хол", pt: "хол",
    due: "Муҳлати иҷро", days: "рӯз", daysToDo: "рӯз барои иҷро", skills: "Маҳоратҳои тасдиқшаванда", published: "Нашр шуд",
    take: "Гирифтани супориш", open: "Кушодани ҳалли ман", difficulty: { Easy: "Осон", Medium: "Миёна", Hard: "Душвор", Expert: "Экспертӣ" },
    noTranslation: "Ин супориш ҳоло танҳо бо забони русӣ ҳаст.",
  },
  en: {
    description: "Description", instructions: "Instructions", criteria: "Assessment criteria", max: "maximum", points: "points", pt: "pts",
    due: "Time to complete", days: "days", daysToDo: "days to complete", skills: "Skills you can verify", published: "Published",
    take: "Take the task", open: "Open my solution", difficulty: { Easy: "Easy", Medium: "Medium", Hard: "Hard", Expert: "Expert" },
    noTranslation: "This task is only available in Russian for now.",
  },
} as const;

const TERMS: Record<string, { tg: string; en: string }> = {
  "HTML и CSS": { tg: "HTML ва CSS", en: "HTML and CSS" },
  "Анализ данных": { tg: "Таҳлили маълумот", en: "Data analysis" },
  "Тестирование ПО": { tg: "Санҷиши барномаҳо", en: "Software testing" },
  "UX-дизайн": { tg: "UX-дизайн", en: "UX design" },
  "Копирайтинг": { tg: "Копирайтинг", en: "Copywriting" },
  "Работа с клиентами": { tg: "Кор бо муштариён", en: "Customer service" },
  ".NET-разработчик": { tg: "Барномасози .NET", en: ".NET developer" },
  "Python-разработчик": { tg: "Барномасози Python", en: "Python developer" },
  "Frontend-разработчик": { tg: "Барномасози Frontend", en: "Frontend developer" },
  "Backend-разработчик": { tg: "Барномасози Backend", en: "Backend developer" },
  "Аналитик данных": { tg: "Таҳлилгари маълумот", en: "Data analyst" },
  "Тестировщик": { tg: "Санҷишгари барномаҳо", en: "Software tester" },
  "UX/UI-дизайнер": { tg: "Дизайнери UX/UI", en: "UX/UI designer" },
  "Копирайтер": { tg: "Копирайтер", en: "Copywriter" },
  "Специалист поддержки": { tg: "Мутахассиси дастгирӣ", en: "Support specialist" },
};
/** Название навыка или профессии на выбранном языке; незнакомые названия остаются как есть. */
export const termIn = (lang: TaskLang, name: string) => (lang === "ru" ? name : TERMS[name]?.[lang] ?? name);
