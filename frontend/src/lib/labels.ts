import type { Schemas } from "../api/client";

type E<K extends keyof Schemas> = Schemas[K];
const map = <T extends string>(o: Record<T, string>) => o;

export const difficultyLabel = map<E<"Enums.TaskDifficulty">>({ Easy: "Лёгкое", Medium: "Среднее", Hard: "Сложное", Expert: "Экспертное" });
export const skillLevelLabel = map<E<"Enums.SkillLevel">>({ Beginner: "Начальный", Intermediate: "Средний", Advanced: "Продвинутый", Expert: "Эксперт" });
export const taskStatusLabel = map<E<"Enums.PracticalTaskStatus">>({ Draft: "Черновик", Published: "Опубликовано", Archived: "В архиве" });
export const assignmentStatusLabel = map<E<"Enums.AssignmentStatus">>({
  Assigned: "Назначено", InProgress: "В работе", Submitted: "Отправлено", UnderReview: "На проверке",
  RevisionRequested: "Нужна доработка", Completed: "Завершено", Expired: "Просрочено", Cancelled: "Отменено",
});
export const submissionStatusLabel = map<E<"Enums.SubmissionStatus">>({
  Draft: "Черновик", Submitted: "Отправлено", UnderReview: "На проверке", RevisionRequested: "Нужна доработка", Assessed: "Оценено",
});
export const assessmentStatusLabel = map<E<"Enums.AssessmentStatus">>({ Draft: "Черновик", Completed: "Завершена", RevisionRequested: "Запрошена доработка" });
export const applicationStatusLabel = map<E<"Enums.ApplicationStatus">>({
  Pending: "Ожидает", Reviewing: "На рассмотрении", Shortlisted: "В шорт-листе", Interview: "Собеседование",
  Accepted: "Принят", Rejected: "Отклонён", Withdrawn: "Отозван",
});
export const vacancyStatusLabel = map<E<"Enums.VacancyStatus">>({ Draft: "Черновик", Published: "Опубликована", Closed: "Закрыта", Archived: "В архиве" });
export const seniorityLabel = map<E<"Enums.SeniorityLevel">>({ Intern: "Стажёр", Junior: "Junior", Middle: "Middle", Senior: "Senior", Lead: "Lead" });
export const workFormatLabel = map<E<"Enums.WorkFormat">>({ Office: "Офис", Remote: "Удалённо", Hybrid: "Гибрид" });
export const employmentLabel = map<E<"Enums.EmploymentType">>({ FullTime: "Полная занятость", PartTime: "Частичная", Contract: "Контракт", Internship: "Стажировка" });
export const educationLabel = map<E<"Enums.EducationLevel">>({
  None: "Нет", Secondary: "Среднее", Vocational: "Среднее специальное", Bachelor: "Бакалавр", Master: "Магистр", Doctorate: "Доктор наук",
});
export const visibilityLabel = map<E<"Enums.ProfileVisibility">>({ Private: "Скрыт", EmployersOnly: "Только работодателям", Public: "Публичный" });
export const memberRoleLabel = map<E<"Enums.CompanyMemberRole">>({ Recruiter: "Рекрутер", Manager: "Менеджер", Owner: "Владелец" });
export const roleLabel: Record<string, string> = { Admin: "Администратор", Candidate: "Кандидат", Employer: "Работодатель", Evaluator: "Оценщик" };

export const options = <T extends string>(m: Record<T, string>) => (Object.keys(m) as T[]).map((k) => ({ value: k, label: m[k] }));

export const fmtDate = (s?: string | null) => (s ? new Date(s).toLocaleDateString("ru-RU") : "—");
export const fmtDateTime = (s?: string | null) => (s ? new Date(s).toLocaleString("ru-RU", { dateStyle: "short", timeStyle: "short" }) : "—");
export const fmtSalary = (min?: number | null, max?: number | null, cur?: string | null) =>
  min == null && max == null ? "Зарплата не указана" : `${min ?? ""}${min != null && max != null ? "–" : ""}${max ?? ""} ${cur ?? ""}`.trim();
