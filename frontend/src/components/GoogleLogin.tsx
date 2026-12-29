import { useEffect, useRef, useState } from "react";
import { useNavigate } from "react-router-dom";
import { ApiError, client, unwrap } from "../api/client";
import { homeFor, useAuth, type AccountType } from "../lib/auth";
import { useAction } from "../lib/hooks";
import { Alert, Button } from "./ui";

interface GoogleId {
  initialize(o: { client_id: string; callback: (r: { credential: string }) => void }): void;
  renderButton(el: HTMLElement, o: Record<string, string | number>): void;
}
declare global {
  interface Window { google?: { accounts: { id: GoogleId } } }
}

let script: Promise<GoogleId> | null = null;
function loadGoogle(): Promise<GoogleId> {
  script ??= new Promise<GoogleId>((resolve, reject) => {
    const s = document.createElement("script");
    s.src = "https://accounts.google.com/gsi/client";
    s.async = true;
    s.onload = () => (window.google ? resolve(window.google.accounts.id) : reject(new Error("google")));
    s.onerror = () => { script = null; s.remove(); reject(new Error("google")); };
    document.head.append(s);
  });
  return script;
}

/** Кнопка «Продолжить с Google». Не показывается, если вход через Google на сервере не настроен. */
export function GoogleLogin({ accountType }: { accountType?: AccountType }) {
  const { loginWithGoogle } = useAuth();
  const nav = useNavigate();
  const a = useAction();
  const box = useRef<HTMLDivElement>(null);
  const [clientId, setClientId] = useState<string | null>(null);
  const [credential, setCredential] = useState<string | null>(null);

  const signIn = (token: string, type?: AccountType) => a.run(async () => {
    try {
      await loginWithGoogle(token, type);
      nav(homeFor(), { replace: true });
    } catch (e) {
      if (e instanceof ApiError && e.code === "account_type_required") setCredential(token);
      else { setCredential(null); throw e; }
    }
  });
  const onCredential = useRef(signIn);
  useEffect(() => { onCredential.current = (token) => signIn(token, accountType); });

  useEffect(() => {
    let cancelled = false;
    unwrap(client.GET("/api/v1/auth/config"))
      .then((c) => { if (!cancelled) setClientId(c.googleClientId ?? null); })
      .catch(() => { /* вход по паролю остаётся доступен */ });
    return () => { cancelled = true; };
  }, []);

  useEffect(() => {
    if (!clientId || credential) return;
    let cancelled = false;
    loadGoogle().then((google) => {
      const el = box.current;
      if (cancelled || !el) return;
      google.initialize({ client_id: clientId, callback: (r) => void onCredential.current(r.credential) });
      el.replaceChildren();
      google.renderButton(el, { theme: "outline", size: "large", text: "continue_with", locale: "ru", width: Math.min(400, Math.max(200, el.clientWidth)) });
    }).catch(() => { if (!cancelled) setClientId(null); });
    return () => { cancelled = true; };
  }, [clientId, credential]);

  if (!clientId) return null;

  if (credential) return (
    <div className="mb-6 space-y-3 rounded-lg border border-line-strong p-4">
      <p className="font-semibold">Вы здесь впервые. Кто вы?</p>
      {a.error && <Alert>{a.error}</Alert>}
      <div className="grid gap-2 sm:grid-cols-2">
        <Button type="button" busy={a.busy} onClick={() => signIn(credential, "candidate")}>Я кандидат</Button>
        <Button type="button" busy={a.busy} onClick={() => signIn(credential, "employer")}>Я работодатель</Button>
      </div>
    </div>
  );

  return (
    <div className="mb-6 space-y-5">
      {a.error && <Alert>{a.error}</Alert>}
      <div ref={box} className="flex min-h-11 justify-center" style={{ colorScheme: "light" }} />
      <div className="flex items-center gap-3 text-sm text-muted"><span className="h-px flex-1 bg-line" />или по e-mail<span className="h-px flex-1 bg-line" /></div>
    </div>
  );
}
