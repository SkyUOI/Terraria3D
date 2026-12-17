import { useEffect, useState } from "react";
import { apiRequest } from "../api";
import { useI18n } from "../i18n";
import type { Dict } from "../i18n/zh";
import type { AuthState, OverviewData } from "../types";

const BAR_COLORS: Record<string, string> = {
  not_added: "#3a4559",
  registered_stub: "#d29922",
  obtainable: "#4c9aff",
  complete: "#2ea043",
  none: "#3a4559",
  generic_reuse: "#2ec4b6",
  simplified: "#4c9aff",
  vanilla_faithful: "#2ea043",
  billboard_2d: "#d29922",
  experimental_glb: "#9b72f2",
  voxel_mapped: "#2ec4b6",
  integrated_3d: "#4c9aff",
  polished: "#2ea043",
  hd2d_sprite: "#2ec4b6",
  model_3d: "#4c9aff",
  unreviewed: "#3a4559",
  needs_revision: "#e5534b",
  approved: "#2ea043",
  untested: "#3a4559",
  has_issues: "#e5534b",
  verified: "#2ea043",
};

function pct(n: number, d: number): string {
  return d ? `${((n / d) * 100).toFixed(1)}%` : "0%";
}

function TrackBars({
  total,
  tracks,
}: {
  total: number;
  tracks: Array<{ title: string; enumGroup: keyof Dict["enums"]; counts: Record<string, number> }>;
}) {
  const { t, enumLabel } = useI18n();
  return (
    <div className="bar-list">
      {tracks.map((tr) => {
        const keys = Object.keys(t.enums[tr.enumGroup]);
        return (
          <div key={tr.title}>
            <div className="bar-row-head">
              <strong>{tr.title}</strong>
              <span className="muted">{total}</span>
            </div>
            <div className="stacked-bar">
              {keys.map((k) => {
                const v = tr.counts[k] || 0;
                const w = total ? (v / total) * 100 : 0;
                if (w <= 0) return null;
                return (
                  <div
                    key={k}
                    className="stacked-seg"
                    style={{ width: `${w}%`, background: BAR_COLORS[k] || "#666" }}
                    title={`${enumLabel(tr.enumGroup, k)}: ${v}`}
                  />
                );
              })}
            </div>
            <div className="bar-legend">
              {keys.map((k) => (
                <span key={k} className="legend-item">
                  <span className="legend-dot" style={{ background: BAR_COLORS[k] || "#666" }} />
                  {enumLabel(tr.enumGroup, k)} {tr.counts[k] || 0}
                </span>
              ))}
            </div>
          </div>
        );
      })}
    </div>
  );
}

export function OverviewPage({
  auth,
  refreshKey,
  notify,
}: {
  auth: AuthState;
  refreshKey: number;
  notify: (msg: string, isError?: boolean) => void;
}) {
  const { t } = useI18n();
  const [data, setData] = useState<OverviewData | null>(null);

  const load = async () => {
    const res = await apiRequest<OverviewData>("/api/overview");
    setData(res);
  };

  useEffect(() => {
    load().catch((e) => notify((e as Error).message, true));
  }, [refreshKey]);

  if (!data) return <div className="muted">...</div>;

  const it = data.items;
  const np = data.npcs;
  const ev = data.events;
  const sub = data.subsystems;
  const tk = data.tasks;

  const addedItems = it.total - (it.in_game_status.not_added || 0);
  const model3d =
    (it.model_status.integrated_3d || 0) +
    (it.model_status.voxel_mapped || 0) +
    (it.model_status.polished || 0);
  const addedNpcs = np.total - (np.in_game_status.not_added || 0);
  const canReap = auth.role === "reviewer" || auth.role === "admin";

  const handleReap = async () => {
    try {
      const res = await apiRequest<{ reaped_count: number }>("/api/tasks/reap-expired", {
        method: "POST",
        body: "{}",
      });
      notify(`${t.actions.reapExpired}: ${res.reaped_count}`);
      load();
    } catch (e) {
      notify((e as Error).message, true);
    }
  };

  return (
    <>
      <div className="kpi-grid">
        <div className="kpi-card">
          <div className="kpi-label">{t.overview.itemsAdded}</div>
          <div className="kpi-value">
            {addedItems} <span className="muted">/ {it.total}</span>
          </div>
          <div className="kpi-sub">
            {pct(addedItems, it.total)} · 3D {model3d}
          </div>
        </div>
        <div className="kpi-card">
          <div className="kpi-label">{t.overview.bossProgress}</div>
          <div className="kpi-value">
            {np.boss_in_game} <span className="muted">/ {np.boss_total}</span>
          </div>
          <div className="kpi-sub">
            {pct(np.boss_in_game, np.boss_total)} · Town {np.town_in_game}/{np.town_total}
          </div>
        </div>
        <div className="kpi-card">
          <div className="kpi-label">{t.overview.npcTotal}</div>
          <div className="kpi-value">
            {addedNpcs} <span className="muted">/ {np.total}</span>
          </div>
          <div className="kpi-sub">
            {pct(addedNpcs, np.total)} · HD-2D/3D{" "}
            {(np.visual_status.hd2d_sprite || 0) + (np.visual_status.model_3d || 0)}
          </div>
        </div>
        <div className="kpi-card">
          <div className="kpi-label">{t.overview.eventsAvg}</div>
          <div className="kpi-value">{ev.avg_completion_pct}%</div>
          <div className="kpi-sub">
            {ev.total} · {t.events.humanReview} {ev.human_reviewed} / {t.events.humanPlaytest}{" "}
            {ev.human_playtested}
          </div>
        </div>
        <div className="kpi-card">
          <div className="kpi-label">{t.overview.subsystemsAvg}</div>
          <div className="kpi-value">{sub.avg_completion_pct}%</div>
          <div className="kpi-sub">
            {sub.total} · {t.events.humanReview} {sub.human_reviewed} / {t.events.humanPlaytest}{" "}
            {sub.human_playtested}
          </div>
        </div>
        <div className="kpi-card">
          <div className="kpi-label">{t.overview.agentQueue}</div>
          <div className="kpi-value">{tk.active_agents.length}</div>
          <div className="kpi-sub">
            TODO {tk.by_status.todo || 0} · REVIEW {tk.by_status.in_review || 0} · DONE{" "}
            {tk.by_status.done || 0}
          </div>
        </div>
      </div>

      <div className="two-col">
        <div>
          <div className="card">
            <div className="card-header">
              <h2>{t.overview.itemFiveTracks}</h2>
              <span className="muted">
                {it.last_scanned_at
                  ? `${t.overview.lastScan}: ${it.last_scanned_at}`
                  : t.overview.notScanned}
              </span>
            </div>
            <TrackBars
              total={it.total}
              tracks={[
                { title: t.overview.tracks.in_game_status, enumGroup: "in_game_status", counts: it.in_game_status },
                { title: t.overview.tracks.code_status, enumGroup: "code_status", counts: it.code_status },
                { title: t.overview.tracks.model_status, enumGroup: "model_status", counts: it.model_status },
                { title: t.overview.tracks.human_review_status, enumGroup: "human_review_status", counts: it.human_review_status },
                { title: t.overview.tracks.human_playtest_status, enumGroup: "human_playtest_status", counts: it.human_playtest_status },
              ]}
            />
          </div>

          <div className="card">
            <div className="card-header">
              <h2>{t.overview.npcFiveTracks}</h2>
            </div>
            <TrackBars
              total={np.total}
              tracks={[
                { title: t.overview.tracks.in_game_status, enumGroup: "in_game_status", counts: np.in_game_status },
                { title: t.overview.tracks.ai_status, enumGroup: "code_status", counts: np.ai_status },
                { title: t.overview.tracks.visual_status, enumGroup: "npc_visual_status", counts: np.visual_status },
                { title: t.overview.tracks.human_review_status, enumGroup: "human_review_status", counts: np.human_review_status },
                { title: t.overview.tracks.human_playtest_status, enumGroup: "human_playtest_status", counts: np.human_playtest_status },
              ]}
            />
          </div>
        </div>

        <div className="card">
          <div className="card-header">
            <h2>{t.overview.activeAgents}</h2>
            {canReap && (
              <button className="btn btn-sm btn-ghost" onClick={handleReap}>
                {t.actions.reapExpired}
              </button>
            )}
          </div>
          <div className="agent-list">
            {tk.active_agents.length === 0 ? (
              <div className="muted">{t.overview.noActiveAgents}</div>
            ) : (
              tk.active_agents.map((a) => (
                <div key={a.task_id} className="agent-card">
                  <div className="agent-head">
                    <strong>
                      {a.claimed_by} · <code>{a.task_id}</code>
                    </strong>
                    <span className="muted">
                      {t.overview.leaseUntil} {a.lease_expires_at || "-"}
                    </span>
                  </div>
                  <div>
                    {a.title} {a.branch && <span className="muted">({a.branch})</span>}
                  </div>
                  <div className="lock-pills">
                    {a.owned_files.length ? (
                      a.owned_files.map((f) => (
                        <span key={f} className="lock-pill">
                          {f}
                        </span>
                      ))
                    ) : (
                      <span className="muted">{t.overview.noFileLocks}</span>
                    )}
                  </div>
                </div>
              ))
            )}
          </div>
        </div>
      </div>
    </>
  );
}
