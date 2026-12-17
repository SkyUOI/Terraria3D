import { useEffect, useState } from "react";
import { apiRequest } from "../api";
import { Badge } from "../components/Badge";
import { NpcDrawer } from "../components/NpcDrawer";
import { useI18n } from "../i18n";
import type { AuthState, FacetsData, NpcRecord } from "../types";

export function NpcsPage({
  facets,
  auth,
  refreshKey,
  notify,
}: {
  facets: FacetsData | null;
  auth: AuthState;
  refreshKey: number;
  notify: (msg: string, isError?: boolean) => void;
}) {
  const { t, enumLabel, pickName } = useI18n();
  const [q, setQ] = useState("");
  const [role, setRole] = useState("");
  const [inGame, setInGame] = useState("");
  const [ai, setAi] = useState("");
  const [visual, setVisual] = useState("");
  const [review, setReview] = useState("");
  const [playtest, setPlaytest] = useState("");
  const [inGameOnly, setInGameOnly] = useState(false);
  const [page, setPage] = useState(0);
  const [total, setTotal] = useState(0);
  const [npcs, setNpcs] = useState<NpcRecord[]>([]);
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const limit = 50;

  const load = async () => {
    const params = new URLSearchParams({ limit: String(limit), offset: String(page * limit) });
    if (q.trim()) params.set("q", q.trim());
    if (role) params.set("role", role);
    if (inGame) params.set("in_game_status", inGame);
    if (ai) params.set("ai_status", ai);
    if (visual) params.set("visual_status", visual);
    if (review) params.set("human_review_status", review);
    if (playtest) params.set("human_playtest_status", playtest);
    if (inGameOnly) params.set("in_game_only", "1");
    const res = await apiRequest<{ total: number; npcs: NpcRecord[] }>(`/api/npcs?${params}`);
    setTotal(res.total);
    setNpcs(res.npcs);
  };

  useEffect(() => {
    const timer = setTimeout(() => {
      load().catch((e) => notify((e as Error).message, true));
    }, 150);
    return () => clearTimeout(timer);
  }, [q, role, inGame, ai, visual, review, playtest, inGameOnly, page, refreshKey]);

  const totalPages = Math.max(1, Math.ceil(total / limit));

  const reset = () => {
    setQ("");
    setRole("");
    setInGame("");
    setAi("");
    setVisual("");
    setReview("");
    setPlaytest("");
    setInGameOnly(false);
    setPage(0);
  };

  return (
    <>
      <div className="card filter-bar">
        <input
          type="text"
          value={q}
          onChange={(e) => {
            setQ(e.target.value);
            setPage(0);
          }}
          placeholder={t.npcs.searchPlaceholder}
        />
        <select
          value={role}
          onChange={(e) => {
            setRole(e.target.value);
            setPage(0);
          }}
        >
          <option value="">{t.npcs.allRoles}</option>
          {facets?.enums.npc_role.map((v) => (
            <option key={v} value={v}>
              {enumLabel("npc_role", v)}
            </option>
          ))}
        </select>
        <select
          value={inGame}
          onChange={(e) => {
            setInGame(e.target.value);
            setPage(0);
          }}
        >
          <option value="">{t.npcs.cols.inGame}: *</option>
          {facets?.enums.in_game_status.map((v) => (
            <option key={v} value={v}>
              {enumLabel("in_game_status", v)}
            </option>
          ))}
        </select>
        <select
          value={ai}
          onChange={(e) => {
            setAi(e.target.value);
            setPage(0);
          }}
        >
          <option value="">{t.npcs.cols.ai}: *</option>
          {facets?.enums.code_status.map((v) => (
            <option key={v} value={v}>
              {enumLabel("code_status", v)}
            </option>
          ))}
        </select>
        <select
          value={visual}
          onChange={(e) => {
            setVisual(e.target.value);
            setPage(0);
          }}
        >
          <option value="">{t.npcs.cols.visual}: *</option>
          {facets?.enums.npc_visual_status.map((v) => (
            <option key={v} value={v}>
              {enumLabel("npc_visual_status", v)}
            </option>
          ))}
        </select>
        <select
          value={review}
          onChange={(e) => {
            setReview(e.target.value);
            setPage(0);
          }}
        >
          <option value="">{t.npcs.cols.review}: *</option>
          {facets?.enums.human_review_status.map((v) => (
            <option key={v} value={v}>
              {enumLabel("human_review_status", v)}
            </option>
          ))}
        </select>
        <select
          value={playtest}
          onChange={(e) => {
            setPlaytest(e.target.value);
            setPage(0);
          }}
        >
          <option value="">{t.npcs.cols.playtest}: *</option>
          {facets?.enums.human_playtest_status.map((v) => (
            <option key={v} value={v}>
              {enumLabel("human_playtest_status", v)}
            </option>
          ))}
        </select>
        <label className="checkbox-label">
          <input
            type="checkbox"
            checked={inGameOnly}
            onChange={(e) => {
              setInGameOnly(e.target.checked);
              setPage(0);
            }}
          />
          {t.npcs.onlyInGame}
        </label>
        <button className="btn btn-sm btn-ghost" onClick={reset}>
          {t.actions.reset}
        </button>
      </div>

      <div className="card">
        <div className="table-meta">
          <span className="muted">{t.npcs.matchedCount.replace("{n}", String(total))}</span>
          <div className="pagination">
            <button
              className="btn btn-sm btn-ghost"
              disabled={page <= 0}
              onClick={() => setPage((p) => p - 1)}
            >
              {t.actions.prev}
            </button>
            <span className="muted">
              {page + 1} / {totalPages}
            </span>
            <button
              className="btn btn-sm btn-ghost"
              disabled={page + 1 >= totalPages}
              onClick={() => setPage((p) => p + 1)}
            >
              {t.actions.next}
            </button>
          </div>
        </div>

        <div className="table-wrap">
          <table className="data-table">
            <thead>
              <tr>
                <th>{t.npcs.cols.sprite}</th>
                <th>{t.npcs.cols.id}</th>
                <th>{t.npcs.cols.name}</th>
                <th>{t.npcs.cols.role}</th>
                <th>{t.npcs.cols.event}</th>
                <th>{t.npcs.cols.inGame}</th>
                <th>{t.npcs.cols.ai}</th>
                <th>{t.npcs.cols.visual}</th>
                <th>{t.npcs.cols.review}</th>
                <th>{t.npcs.cols.playtest}</th>
                <th>{t.npcs.cols.refs}</th>
              </tr>
            </thead>
            <tbody>
              {npcs.length === 0 ? (
                <tr>
                  <td colSpan={11} className="muted" style={{ textAlign: "center", padding: 24 }}>
                    {t.npcs.empty}
                  </td>
                </tr>
              ) : (
                npcs.map((n) => (
                  <tr key={n.id} onClick={() => setSelectedId(n.id)}>
                    <td>
                      <img
                        className="item-icon"
                        src={`/api/assets/npc-sprite/${n.id}`}
                        loading="lazy"
                        alt=""
                        onError={(e) => {
                          (e.currentTarget as HTMLImageElement).style.opacity = "0.15";
                        }}
                      />
                    </td>
                    <td>
                      <code>#{n.id}</code>
                    </td>
                    <td>
                      <strong>{pickName(n.zh_name, n.en_name, n.internal_name)}</strong>
                      <div className="muted">{n.internal_name}</div>
                    </td>
                    <td>
                      <Badge group="npc_role" value={n.role} />
                    </td>
                    <td className="muted">{n.event_key ? <code>{n.event_key}</code> : "-"}</td>
                    <td>
                      <Badge group="in_game_status" value={n.in_game_status} />
                    </td>
                    <td>
                      <Badge group="code_status" value={n.ai_status} />
                    </td>
                    <td>
                      <Badge group="npc_visual_status" value={n.visual_status} />
                    </td>
                    <td>
                      <Badge group="human_review_status" value={n.human_review_status} />
                    </td>
                    <td>
                      <Badge group="human_playtest_status" value={n.human_playtest_status} />
                    </td>
                    <td className="muted">
                      {n.scanned_code_files.length} / {n.scanned_test_files.length}
                    </td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </div>

      {selectedId !== null && facets && (
        <NpcDrawer
          npcId={selectedId}
          facets={facets}
          auth={auth}
          onClose={() => setSelectedId(null)}
          onSaved={() => load()}
          notify={notify}
        />
      )}
    </>
  );
}
