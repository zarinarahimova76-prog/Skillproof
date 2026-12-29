import { useEffect, useRef, useState, type FormEvent } from "react";
import { Link, useNavigate, useSearchParams } from "react-router-dom";
import { client, unwrap } from "../api/client";
import { AuthShell } from "../components/AuthShell";
import { GoogleLogin } from "../components/GoogleLogin";
import { Alert, Button, Field, Input, Spinner } from "../components/ui";
import { useAction } from "../lib/hooks";
import { homeFor, useAuth } from "../lib/auth";

export function LoginPage() {
  const { login } = useAuth();
  const nav = useNavigate();
  const a = useAction();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    const u = await a.run(() => login(email.trim(), password));
    if (u) nav(homeFor(), { replace: true });
  };

  return (
    <AuthShell title="С возвращением" subtitle="Войдите, чтобы продолжить подтверждать навыки">
      <GoogleLogin />
      <form onSubmit={submit} className="space-y-4">
        {a.error && <Alert>{a.error}</Alert>}
        <Field label="E-mail"><Input type="email" required autoComplete="email" value={email} onChange={(e) => setEmail(e.target.value)} /></Field>
        <Field label="Пароль"><Input type="password" required autoComplete="current-password" value={password} onChange={(e) => setPassword(e.target.value)} /></Field>
        <Button type="submit" busy={a.busy} className="min-h-11 w-full">Войти</Button>
        <div className="flex justify-between text-sm">
          <Link className="font-medium text-accent-ink underline-offset-4 hover:underline" to="/forgot-password">Забыли пароль?</Link>
          <Link className="font-medium text-accent-ink underline-offset-4 hover:underline" to="/register">Регистрация</Link>
        </div>
      </form>
    </AuthShell>
  );
}

export function RegisterPage() {
  const a = useAction();
  const [kind, setKind] = useState<"candidate" | "employer">("candidate");
  const [f, setF] = useState({ firstName: "", lastName: "", email: "", password: "" });
  const [done, setDone] = useState<"" | "mail" | "ready">("");
  const set = (k: keyof typeof f) => (e: { target: { value: string } }) => setF({ ...f, [k]: e.target.value });

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    const path = kind === "candidate" ? "/api/v1/auth/register/candidate" : "/api/v1/auth/register/employer";
    const r = await a.run(() => unwrap(client.POST(path, { body: { ...f, email: f.email.trim() } })));
    if (r) setDone(r.requiresEmailConfirmation ? "mail" : "ready");
  };

  if (done === "ready") return (
    <AuthShell title="Аккаунт создан">
      <div className="space-y-4 text-sm">
        <Alert kind="success">Готово, теперь можно войти.</Alert>
        <Link to="/login" className="font-medium text-accent-ink underline-offset-4 hover:underline">Перейти ко входу</Link>
      </div>
    </AuthShell>
  );

  if (done) return (
    <AuthShell title="Проверьте почту">
      <div className="space-y-4 text-sm">
        <Alert kind="success">Мы отправили письмо со ссылкой подтверждения на {f.email}.</Alert>
        <p className="text-muted">Если SMTP на сервере не настроен, ссылка подтверждения записывается в лог API: <code className="rounded bg-sunken px-1.5 py-0.5 text-xs">docker compose logs api</code>.</p>
        <Link to="/login" className="font-medium text-accent-ink underline-offset-4 hover:underline">Перейти ко входу</Link>
      </div>
    </AuthShell>
  );

  return (
    <AuthShell title="Регистрация" subtitle="Создайте аккаунт кандидата или работодателя">
      <form onSubmit={submit} className="space-y-4">
        <div className="grid grid-cols-2 gap-2" role="radiogroup" aria-label="Тип аккаунта">
          {([["candidate", "Я кандидат", "Подтверждаю навыки"], ["employer", "Я работодатель", "Ищу специалистов"]] as const).map(([k, t, d]) => (
            <button key={k} type="button" role="radio" aria-checked={kind === k} onClick={() => setKind(k)}
              className={`rounded-lg border p-3 text-left transition-colors ${kind === k ? "border-accent bg-accent-soft" : "border-line-strong hover:bg-sunken"}`}>
              <span className="block text-sm font-semibold">{t}</span><span className="text-xs text-muted">{d}</span>
            </button>
          ))}
        </div>
        <GoogleLogin accountType={kind} />
        {a.error && <Alert>{a.error}</Alert>}
        <div className="grid grid-cols-2 gap-3">
          <Field label="Имя"><Input required maxLength={100} value={f.firstName} onChange={set("firstName")} /></Field>
          <Field label="Фамилия"><Input required maxLength={100} value={f.lastName} onChange={set("lastName")} /></Field>
        </div>
        <Field label="E-mail"><Input type="email" required value={f.email} onChange={set("email")} /></Field>
        <Field label="Пароль" hint="Не короче 8 символов, с заглавной и строчной буквой и цифрой">
          <Input type="password" required minLength={8} autoComplete="new-password" value={f.password} onChange={set("password")} />
        </Field>
        <Button type="submit" busy={a.busy} className="min-h-11 w-full">Создать аккаунт</Button>
        <p className="text-center text-sm">Уже есть аккаунт? <Link className="font-medium text-accent-ink underline-offset-4 hover:underline" to="/login">Войти</Link></p>
      </form>
    </AuthShell>
  );
}

export function ConfirmEmailPage() {
  const [params] = useSearchParams();
  const [state, setState] = useState<"loading" | "ok" | "error">("loading");
  const [msg, setMsg] = useState("");
  const started = useRef(false);

  useEffect(() => {
    if (started.current) return;
    started.current = true;
    const userId = params.get("userId");
    const token = params.get("token");
    if (!userId || !token) { setState("error"); setMsg("В ссылке нет данных для подтверждения."); return; }
    unwrap(client.POST("/api/v1/auth/confirm-email", { body: { userId, token } }))
      .then(() => setState("ok"))
      .catch((e) => { setState("error"); setMsg(e instanceof Error ? e.message : "Ошибка"); });
  }, [params]);

  return (
    <AuthShell title="Подтверждение e-mail">
      {state === "loading" && <div className="flex justify-center"><Spinner className="h-8 w-8" /></div>}
      {state === "ok" && <div className="space-y-4"><Alert kind="success">E-mail подтверждён. Теперь можно войти.</Alert><Link className="font-medium text-accent-ink underline-offset-4 hover:underline" to="/login">Войти</Link></div>}
      {state === "error" && <div className="space-y-4"><Alert>{msg}</Alert><Link className="font-medium text-accent-ink underline-offset-4 hover:underline" to="/login">Ко входу</Link></div>}
    </AuthShell>
  );
}

export function ForgotPasswordPage() {
  const a = useAction();
  const [email, setEmail] = useState("");
  const submit = async (e: FormEvent) => {
    e.preventDefault();
    await a.run(() => unwrap(client.POST("/api/v1/auth/forgot-password", { body: { email: email.trim() } })),
      "Если такой аккаунт существует, мы отправили письмо со ссылкой для сброса пароля.");
  };
  return (
    <AuthShell title="Сброс пароля">
      <form onSubmit={submit} className="space-y-4">
        {a.error && <Alert>{a.error}</Alert>}
        {a.ok && <Alert kind="success">{a.ok}</Alert>}
        <Field label="E-mail"><Input type="email" required value={email} onChange={(e) => setEmail(e.target.value)} /></Field>
        <Button type="submit" busy={a.busy} className="w-full">Отправить ссылку</Button>
        <Link className="block text-center text-sm font-medium text-accent-ink underline-offset-4 hover:underline" to="/login">Назад ко входу</Link>
      </form>
    </AuthShell>
  );
}

export function ResetPasswordPage() {
  const [params] = useSearchParams();
  const a = useAction();
  const [email, setEmail] = useState(params.get("email") ?? "");
  const [token, setToken] = useState(params.get("token") ?? "");
  const [password, setPassword] = useState("");
  const nav = useNavigate();
  const submit = async (e: FormEvent) => {
    e.preventDefault();
    const ok = await a.run(() => unwrap(client.POST("/api/v1/auth/reset-password", { body: { email: email.trim(), token, newPassword: password } })), "Пароль изменён.");
    if (ok !== undefined) setTimeout(() => nav("/login"), 1200);
  };
  return (
    <AuthShell title="Новый пароль">
      <form onSubmit={submit} className="space-y-4">
        {a.error && <Alert>{a.error}</Alert>}
        {a.ok && <Alert kind="success">{a.ok}</Alert>}
        <Field label="E-mail"><Input type="email" required value={email} onChange={(e) => setEmail(e.target.value)} /></Field>
        <Field label="Код из письма"><Input required value={token} onChange={(e) => setToken(e.target.value)} /></Field>
        <Field label="Новый пароль"><Input type="password" required minLength={8} value={password} onChange={(e) => setPassword(e.target.value)} /></Field>
        <Button type="submit" busy={a.busy} className="w-full">Сменить пароль</Button>
      </form>
    </AuthShell>
  );
}
