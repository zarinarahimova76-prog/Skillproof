import { useCallback, useEffect, useRef, useState } from "react";
import { errorText } from "../api/client";

export function useLoad<T>(fn: () => Promise<T>, deps: unknown[] = []) {
  const [data, setData] = useState<T | undefined>();
  const [error, setError] = useState<string | undefined>();
  const [loading, setLoading] = useState(true);
  const fnRef = useRef(fn);
  fnRef.current = fn;
  const [tick, setTick] = useState(0);
  const lastKey = useRef<string | undefined>(undefined);

  useEffect(() => {
    let cancelled = false;
    // Повторная загрузка с теми же параметрами (reload) идёт «тихо»: уже показанные данные и введённый пользователем текст не сбрасываются.
    const key = JSON.stringify(deps);
    const silent = lastKey.current === key;
    lastKey.current = key;
    if (!silent) setLoading(true);
    fnRef.current()
      .then((d) => { if (!cancelled) { setData(d); setError(undefined); } })
      .catch((e) => { if (!cancelled) setError(errorText(e)); })
      .finally(() => { if (!cancelled) setLoading(false); });
    return () => { cancelled = true; };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [...deps, tick]);

  const reload = useCallback(() => setTick((t) => t + 1), []);
  return { data, error, loading, reload, setData };
}

/** Выполняет действие с индикатором и сообщением об ошибке. */
export function useAction() {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | undefined>();
  const [ok, setOk] = useState<string | undefined>();
  const run = useCallback(async <T,>(fn: () => Promise<T>, success?: string): Promise<T | undefined> => {
    setBusy(true); setError(undefined); setOk(undefined);
    try {
      const r = await fn();
      if (success) { setOk(success); window.dispatchEvent(new CustomEvent("sp:toast", { detail: { kind: "success", text: success } })); }
      return r;
    } catch (e) {
      setError(errorText(e));
      return undefined;
    } finally {
      setBusy(false);
    }
  }, []);
  return { busy, error, ok, run, setError, setOk };
}
