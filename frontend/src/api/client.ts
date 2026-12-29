import createClient, { type Middleware } from "openapi-fetch";
import type { components, paths } from "./schema";

export type Schemas = components["schemas"];
export type Role = "Admin" | "Candidate" | "Employer" | "Evaluator";

// ---------- хранение токенов ----------
const ACCESS = "sp.access";
const REFRESH = "sp.refresh";
export const tokens = {
  get access() { return localStorage.getItem(ACCESS); },
  get refresh() { return localStorage.getItem(REFRESH); },
  set(a: string, r: string) { localStorage.setItem(ACCESS, a); localStorage.setItem(REFRESH, r); },
  clear() { localStorage.removeItem(ACCESS); localStorage.removeItem(REFRESH); },
};

export const SESSION_EXPIRED = "sp:session-expired";

// ---------- обновление access-токена по refresh-токену (один запрос на всех) ----------
let refreshing: Promise<boolean> | null = null;

async function refreshTokens(): Promise<boolean> {
  const refresh = tokens.refresh;
  if (!refresh) return false;
  refreshing ??= (async () => {
    try {
      const res = await fetch("/api/v1/auth/refresh", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ refreshToken: refresh }),
      });
      if (!res.ok) return false;
      const data = (await res.json()) as Schemas["Auth.AuthResponse"];
      tokens.set(data.accessToken!, data.refreshToken!);
      return true;
    } catch {
      return false;
    } finally {
      setTimeout(() => { refreshing = null; }, 0);
    }
  })();
  return refreshing;
}

const isAuthPath = (url: string) => /\/auth\/(login|google|refresh|register)/.test(url);
const copies = new Map<string, Request>();

const authMiddleware: Middleware = {
  async onRequest({ request, id }) {
    copies.set(id, request.clone());
    const t = tokens.access;
    if (t) request.headers.set("Authorization", `Bearer ${t}`);
    return request;
  },
  async onResponse({ request, response, id }) {
    const original = copies.get(id);
    copies.delete(id);
    if (response.status !== 401 || !original || isAuthPath(request.url) || !tokens.refresh) return response;
    if (await refreshTokens()) {
      original.headers.set("Authorization", `Bearer ${tokens.access}`);
      return fetch(original);
    }
    tokens.clear();
    window.dispatchEvent(new Event(SESSION_EXPIRED));
    return response;
  },
};

export const client = createClient<paths>({ baseUrl: "" });
client.use(authMiddleware);

// ---------- ошибки ----------
export class ApiError extends Error {
  constructor(public status: number, message: string, public code?: string, public fields?: Record<string, string[]>) {
    super(message);
  }
}

const STATUS_TEXT: Record<number, string> = {
  401: "Требуется вход в систему.",
  403: "Недостаточно прав для этого действия.",
  404: "Ничего не найдено.",
  409: "Конфликт данных: возможно, запись уже изменена или существует.",
  429: "Слишком много запросов. Подождите минуту. Если не поможет, дневной лимит исчерпан, повторите завтра.",
  502: "AI-сервис вернул ошибку. Повторите попытку позже.",
  503: "Функция временно недоступна.",
};

/** Сообщения сервера, которые люди видят при входе и регистрации. */
const AUTH_TEXT: Record<string, string> = {
  "Invalid email or password.": "Неверный e-mail или пароль. Если вы ещё не регистрировались, сначала создайте аккаунт.",
  "Account is temporarily locked. Try again later.": "Слишком много неверных паролей. Вход закрыт на 15 минут, попробуйте позже.",
  "Account is deactivated.": "Аккаунт отключён администратором.",
  "Email address is not confirmed.": "E-mail не подтверждён. Откройте ссылку из письма.",
  "A user with this email already exists.": "Аккаунт с таким e-mail уже есть. Войдите в него.",
  "An account with this email already exists. Sign in with your password.": "Аккаунт с таким e-mail уже есть. Войдите по паролю.",
  "Google sign-in failed. Try again.": "Не удалось войти через Google. Попробуйте ещё раз.",
  "Invalid or expired reset token.": "Ссылка устарела или уже использована. Запросите новую.",
};

export function toApiError(status: number, body: unknown): ApiError {
  const p = (body ?? {}) as { detail?: string; title?: string; code?: string; errors?: Record<string, string[]> };
  let msg = STATUS_TEXT[status] ?? p.detail ?? p.title ?? "Не удалось выполнить запрос.";
  if (p.code === "ai_unavailable") msg = "AI-функции не настроены на сервере (нет ключа ANTHROPIC_API_KEY).";
  else if (p.code === "email_unavailable") msg = "Сброс пароля пока недоступен: на сайте не настроена отправка писем.";
  else if (p.errors && Object.keys(p.errors).length) msg = Object.values(p.errors).flat().join(" ");
  else if ([400, 401, 422].includes(status) && p.detail) msg = p.detail;
  if (p.detail && AUTH_TEXT[p.detail]) msg = AUTH_TEXT[p.detail];
  return new ApiError(status, msg, p.code, p.errors);
}

/** Разворачивает ответ openapi-fetch: возвращает data или бросает ApiError. */
export async function unwrap<T>(p: Promise<{ data?: T; error?: unknown; response: Response }>): Promise<T> {
  try {
    const { data, error, response } = await p;
    if (!response.ok) throw toApiError(response.status, error);
    return data as T;
  } catch (e) {
    if (e instanceof ApiError) throw e;
    throw new ApiError(0, "Нет связи с сервером. Проверьте подключение.");
  }
}

export function errorText(e: unknown): string {
  return e instanceof Error ? e.message : "Произошла ошибка.";
}

// ---------- запросы вне openapi-fetch (файлы) ----------
export async function authFetch(input: string, init: RequestInit = {}): Promise<Response> {
  const send = () => {
    const h = new Headers(init.headers);
    if (tokens.access) h.set("Authorization", `Bearer ${tokens.access}`);
    return fetch(input, { ...init, headers: h });
  };
  let res = await send();
  if (res.status === 401 && tokens.refresh && (await refreshTokens())) res = await send();
  return res;
}

export async function uploadFile<T>(url: string, file: File): Promise<T> {
  const form = new FormData();
  form.append("file", file);
  const res = await authFetch(url, { method: "POST", body: form });
  const body = await res.json().catch(() => null);
  if (!res.ok) throw toApiError(res.status, body);
  return body as T;
}

export async function downloadFile(url: string, fallbackName: string) {
  const res = await authFetch(url);
  if (!res.ok) throw toApiError(res.status, await res.json().catch(() => null));
  const blob = await res.blob();
  const a = document.createElement("a");
  a.href = URL.createObjectURL(blob);
  a.download = fallbackName;
  a.click();
  URL.revokeObjectURL(a.href);
}
