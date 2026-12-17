import { client, unwrap } from "../api/client";
import { useLoad } from "../lib/hooks";

/** Включены ли AI-функции на сервере (наличие ключа). */
export function useAiEnabled(): boolean {
  const q = useLoad(() => unwrap(client.GET("/api/v1/ai/status")), []);
  return q.data?.enabled ?? false;
}
