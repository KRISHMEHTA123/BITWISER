import { useEffect, useRef } from "react";
import { useMetricsStore } from "../store/metricsStore";
import type { WsSnapshot } from "../types/metrics";

const INITIAL_BACKOFF_MS = 1000;
const MAX_BACKOFF_MS = 15000;

function getWebSocketUrl(): string {
  const protocol = window.location.protocol === "https:" ? "wss:" : "ws:";
  return `${protocol}//${window.location.host}/ws/metrics`;
}

export function useMetricsSocket(): void {
  const setStatus = useMetricsStore((s) => s.setStatus);
  const ingestSnapshot = useMetricsStore((s) => s.ingestSnapshot);

  const backoffRef = useRef<number>(INITIAL_BACKOFF_MS);
  const timerRef = useRef<number | null>(null);
  const wsRef = useRef<WebSocket | null>(null);

  useEffect(() => {
    let unmounted = false;

    const connect = () => {
      if (unmounted) return;
      setStatus(backoffRef.current === INITIAL_BACKOFF_MS ? "connecting" : "reconnecting");

      const ws = new WebSocket(getWebSocketUrl());
      wsRef.current = ws;

      ws.onopen = () => {
        if (unmounted) return;
        backoffRef.current = INITIAL_BACKOFF_MS;
        setStatus("connected", null);
      };

      ws.onmessage = (event) => {
        if (unmounted) return;
        try {
          const data = JSON.parse(event.data as string) as WsSnapshot;
          if (data.type === "snapshot") {
            ingestSnapshot(data);
          }
        } catch {
          // Ignore malformed frames
        }
      };

      ws.onerror = () => {
        if (unmounted) return;
        setStatus("reconnecting", "Connection error — retrying…");
      };

      ws.onclose = () => {
        if (unmounted) return;
        const delay = backoffRef.current;
        backoffRef.current = Math.min(MAX_BACKOFF_MS, delay * 2);
        setStatus("reconnecting", `Disconnected — reconnecting in ${Math.round(delay / 1000)}s`);
        timerRef.current = window.setTimeout(connect, delay);
      };
    };

    connect();

    return () => {
      unmounted = true;
      if (timerRef.current !== null) {
        window.clearTimeout(timerRef.current);
      }
      wsRef.current?.close();
    };
  }, [ingestSnapshot, setStatus]);
}
