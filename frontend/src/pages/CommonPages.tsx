import { useState, type FormEvent } from "react";
import { Link } from "react-router-dom";
import { client, unwrap } from "../api/client";
import { Alert, Badge, Button, Card, Empty, Field, Input, Loader, PageHeader, Pager } from "../components/ui";
import { useAuth } from "../lib/auth";
import { useAction, useLoad } from "../lib/hooks";
import { fmtDateTime, roleLabel } from "../lib/labels";

export function AccountPage() {
  const { user, logout } = useAuth();
  const a = useAction();
  const [cur, setCur] = useState("");
  const [next, setNext] = useState("");

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    const r = await a.run(() => unwrap(client.POST("/api/v1/auth/change-password", { body: { currentPassword: cur, newPassword: next } })), "Пароль изменён.");
    if (r !== undefined) { setCur(""); setNext(""); }
  };

  return (
    <div className="mx-auto max-w-xl space-y-5">
      <PageHeader title="Аккаунт" />
      <Card>
        <dl className="grid grid-cols-[8rem_1fr] gap-y-2 text-sm">
          <dt className="text-slate-500">Имя</dt><dd>{user?.firstName} {user?.lastName}</dd>
          <dt className="text-slate-500">E-mail</dt><dd>{user?.email} {user?.emailConfirmed ? <Badge tone="green">подтверждён</Badge> : <Badge tone="amber">не подтверждён</Badge>}</dd>
          <dt className="text-slate-500">Роли</dt><dd>{user?.roles.map((r) => roleLabel[r] ?? r).join(", ")}</dd>
        </dl>
      </Card>
      <Card>
        <h2 className="mb-3 font-semibold">Смена пароля</h2>
        <form onSubmit={submit} className="space-y-3">
          {a.error && <Alert>{a.error}</Alert>}
          {a.ok && <Alert kind="success">{a.ok}</Alert>}
          <Field label="Текущий пароль"><Input type="password" required autoComplete="current-password" value={cur} onChange={(e) => setCur(e.target.value)} /></Field>
          <Field label="Новый пароль"><Input type="password" required minLength={8} autoComplete="new-password" value={next} onChange={(e) => setNext(e.target.value)} /></Field>
          <Button type="submit" busy={a.busy}>Сменить пароль</Button>
        </form>
      </Card>
      <Card>
        <h2 className="mb-2 font-semibold">Сессии</h2>
        <p className="mb-3 text-sm text-slate-600">Завершить вход на всех устройствах (все refresh-токены будут отозваны).</p>
        <Button variant="danger" onClick={async () => { await client.POST("/api/v1/auth/logout-all"); await logout(); }}>Выйти везде</Button>
      </Card>
    </div>
  );
}

export function NotificationsPage() {
  const [page, setPage] = useState(1);
  const [unreadOnly, setUnreadOnly] = useState(false);
  const q = useLoad(() => unwrap(client.GET("/api/v1/notifications", { params: { query: { Page: page, PageSize: 20, UnreadOnly: unreadOnly } } })), [page, unreadOnly]);
  const a = useAction();
  const changed = () => window.dispatchEvent(new Event("sp:notifications-changed"));

  const read = async (id: string) => { await a.run(() => unwrap(client.POST("/api/v1/notifications/{id}/read", { params: { path: { id } } }))); changed(); q.reload(); };
  const readAll = async () => { await a.run(() => unwrap(client.POST("/api/v1/notifications/read-all"))); changed(); q.reload(); };

  return (
    <div className="mx-auto max-w-3xl">
      <PageHeader title="Уведомления" actions={<>
        <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={unreadOnly} onChange={(e) => { setUnreadOnly(e.target.checked); setPage(1); }} /> Только непрочитанные</label>
        <Button variant="secondary" onClick={readAll} busy={a.busy}>Прочитать все</Button>
      </>} />
      {a.error && <Alert>{a.error}</Alert>}
      <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
        {q.data && q.data.items.length === 0 ? <Empty>Уведомлений нет</Empty> : (
          <ul className="space-y-2">
            {q.data?.items.map((n) => (
              <li key={n.id} className={`rounded-xl border p-3 ${n.isRead ? "border-slate-200 bg-white" : "border-brand-100 bg-brand-50"}`}>
                <div className="flex items-start justify-between gap-3">
                  <div>
                    <div className="font-medium">{n.title}</div>
                    <div className="text-sm text-slate-700">{n.message}</div>
                    <div className="mt-1 text-xs text-slate-500">{fmtDateTime(n.createdAt)}</div>
                  </div>
                  {!n.isRead && <Button variant="ghost" onClick={() => read(n.id)}>Прочитано</Button>}
                </div>
              </li>
            ))}
          </ul>
        )}
        {q.data && <Pager page={q.data.page} totalPages={q.data.totalPages} onPage={setPage} />}
      </Loader>
      <p className="mt-6 text-center text-xs text-slate-400"><Link to="/">На главную</Link></p>
    </div>
  );
}
