import { useState, type FormEvent } from "react";
import { client, unwrap } from "../api/client";
import { Icon } from "../components/Icon";
import { Alert, Avatar, Badge, Button, Card, Check, Confirm, Empty, Field, Input, Loader, PageHeader, Pager, SectionTitle } from "../components/ui";
import { useAuth } from "../lib/auth";
import { useAction, useLoad } from "../lib/hooks";
import { fmtDateTime, roleLabel } from "../lib/labels";

export function AccountPage() {
  const { user, logout } = useAuth();
  const a = useAction();
  const [cur, setCur] = useState("");
  const [next, setNext] = useState("");
  const [confirm, setConfirm] = useState(false);
  const name = `${user?.firstName ?? ""} ${user?.lastName ?? ""}`.trim();

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    const r = await a.run(() => unwrap(client.POST("/api/v1/auth/change-password", { body: { currentPassword: cur, newPassword: next } })), "Пароль изменён");
    if (r !== undefined) { setCur(""); setNext(""); }
  };

  return (
    <div className="mx-auto max-w-2xl space-y-6">
      <PageHeader title="Аккаунт" eyebrow="Настройки" />
      <Card>
        <div className="flex items-center gap-4">
          <Avatar name={name} size={56} />
          <div className="min-w-0">
            <div className="font-serif text-xl font-semibold">{name}</div>
            <div className="truncate text-sm text-muted">{user?.email}</div>
            <div className="mt-1.5 flex flex-wrap gap-1.5">
              {user?.roles.map((r) => <Badge key={r}>{roleLabel[r] ?? r}</Badge>)}
              {user?.emailConfirmed ? <Badge tone="green">e-mail подтверждён</Badge> : <Badge tone="amber">e-mail не подтверждён</Badge>}
            </div>
          </div>
        </div>
      </Card>
      <Card>
        <SectionTitle>Смена пароля</SectionTitle>
        <form onSubmit={submit} className="space-y-3">
          {a.error && <Alert>{a.error}</Alert>}
          <Field label="Текущий пароль"><Input type="password" required autoComplete="current-password" value={cur} onChange={(e) => setCur(e.target.value)} /></Field>
          <Field label="Новый пароль" hint="Не короче 8 символов, с заглавной и строчной буквой и цифрой">
            <Input type="password" required minLength={8} autoComplete="new-password" value={next} onChange={(e) => setNext(e.target.value)} />
          </Field>
          <Button type="submit" busy={a.busy}>Сменить пароль</Button>
        </form>
      </Card>
      <Card>
        <SectionTitle>Сессии</SectionTitle>
        <p className="mb-4 text-sm text-muted">Завершить вход на всех устройствах. Все токены обновления будут отозваны.</p>
        <Button variant="danger" onClick={() => setConfirm(true)}>Выйти на всех устройствах</Button>
      </Card>
      <Confirm open={confirm} title="Выйти везде?" confirmLabel="Выйти везде" onClose={() => setConfirm(false)}
        text="Сессии на всех устройствах, включая это, будут завершены. Придётся войти заново."
        onConfirm={async () => { await client.POST("/api/v1/auth/logout-all"); await logout(); }} />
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
  const readAll = async () => { await a.run(() => unwrap(client.POST("/api/v1/notifications/read-all")), "Все уведомления прочитаны"); changed(); q.reload(); };

  return (
    <div className="mx-auto max-w-3xl">
      <PageHeader title="Уведомления" eyebrow="Лента событий" actions={<>
        <Check label="Только непрочитанные" checked={unreadOnly} onChange={(v) => { setUnreadOnly(v); setPage(1); }} />
        <Button variant="secondary" onClick={readAll} busy={a.busy}>Прочитать все</Button>
      </>} />
      {a.error && <Alert>{a.error}</Alert>}
      <Loader loading={q.loading} error={q.error} onRetry={q.reload}>
        {q.data && q.data.items.length === 0 ? <Empty icon="bell">{unreadOnly ? "Непрочитанных уведомлений нет" : "Пока тихо. Здесь появятся новости об оценках, откликах и заданиях."}</Empty> : (
          <ul className="divide-y divide-line overflow-hidden rounded-lg border border-line bg-surface">
            {q.data?.items.map((n) => (
              <li key={n.id} className="flex items-start gap-3 p-4">
                <span className={`mt-1.5 h-2 w-2 shrink-0 rounded-full ${n.isRead ? "bg-line-strong" : "bg-accent"}`} aria-label={n.isRead ? "Прочитано" : "Новое"} />
                <div className="min-w-0 flex-1">
                  <div className={n.isRead ? "font-medium text-muted" : "font-semibold"}>{n.title}</div>
                  <div className="text-sm text-muted">{n.message}</div>
                  <div className="mt-1 flex items-center gap-1 text-xs text-muted"><Icon name="clock" size={12} />{fmtDateTime(n.createdAt)}</div>
                </div>
                {!n.isRead && <Button variant="ghost" onClick={() => read(n.id)}>Прочитано</Button>}
              </li>
            ))}
          </ul>
        )}
        {q.data && <Pager page={q.data.page} totalPages={q.data.totalPages} onPage={setPage} />}
      </Loader>
    </div>
  );
}
