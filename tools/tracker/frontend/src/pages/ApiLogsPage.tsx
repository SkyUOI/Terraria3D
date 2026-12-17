import { useEffect, useState } from "react";
import { apiRequest } from "../api";
import { useI18n } from "../i18n";
import type { ActivityRecord, ApiEndpointDoc } from "../types";

export function ApiLogsPage({
  refreshKey,
  notify,
}: {
  refreshKey: number;
  notify: (msg: string, isError?: boolean) => void;
}) {
  const { t } = useI18n();
  const [docs, setDocs] = useState<ApiEndpointDoc[]>([]);
  const [activity, setActivity] = useState<ActivityRecord[]>([]);

  const load = async () => {
    const [d, a] = await Promise.all([
      apiRequest<{ endpoints: ApiEndpointDoc[] }>("/api/docs"),
      apiRequest<{ activity: ActivityRecord[] }>("/api/activity?limit=60"),
    ]);
    setDocs(d.endpoints);
    setActivity(a.activity);
  };

  useEffect(() => {
    load().catch((e) => notify((e as Error).message, true));
  }, [refreshKey]);

  return (
    <div className="two-col">
      <div className="card">
        <div className="card-header">
          <h2>{t.api.endpointsTitle}</h2>
          <span className="muted">
            {t.api.baseUrl}: <code>{window.location.origin}</code>
          </span>
        </div>
        <div className="api-list">
          {docs.map((e) => (
            <div key={`${e.method}-${e.path}`} className="api-row">
              <span
                className={`badge ${
                  e.method === "GET" ? "b-blue" : e.method === "POST" ? "b-green" : "b-yellow"
                }`}
              >
                {e.method}
              </span>
              <code>{e.path}</code>
              <span className="muted">{e.desc}</span>
            </div>
          ))}
        </div>
      </div>

      <div className="card">
        <div className="card-header">
          <h2>{t.api.activityTitle}</h2>
          <button className="btn btn-sm btn-ghost" onClick={() => load()}>
            {t.actions.refresh}
          </button>
        </div>
        <div className="activity-list">
          {activity.length === 0 ? (
            <div className="muted">{t.api.noActivity}</div>
          ) : (
            activity.map((a) => (
              <div key={a.id} className="activity-row">
                <strong>{a.actor}</strong> · <code>{a.action}</code> · {a.target_type}:{a.target_id}
                <div className="muted">
                  {a.created_at} · {JSON.stringify(a.details)}
                </div>
              </div>
            ))
          )}
        </div>
      </div>
    </div>
  );
}
