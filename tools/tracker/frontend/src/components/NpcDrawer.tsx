import { useEffect, useState } from "react";
import { apiRequest } from "../api";
import { useI18n } from "../i18n";
import type { AuthState, FacetsData, ModelInfo, NpcRecord } from "../types";
import { ModelViewer3D } from "./ModelViewer3D";
import { ReviewSection } from "./ReviewSection";

interface Props {
  npcId: number;
  facets: FacetsData;
  auth: AuthState;
  onClose: () => void;
  onSaved: () => void;
  notify: (msg: string, isError?: boolean) => void;
}

export function NpcDrawer({ npcId, facets, auth, onClose, onSaved, notify }: Props) {
  const { t, locale, enumLabel, pickName } = useI18n();
  const [npc, setNpc] = useState<NpcRecord | null>(null);
  const [modelInfo, setModelInfo] = useState<ModelInfo | null>(null);
  const [form, setForm] = useState({
    role: "enemy",
    event_key: "",
    in_game_status: "not_added",
    ai_status: "none",
    visual_status: "none",
    human_review_status: "unreviewed",
    human_playtest_status: "untested",
    deviations: "",
    review_notes: "",
    playtest_notes: "",
  });

  const canContribute = auth.role === "contributor" || auth.role === "reviewer" || auth.role === "admin";
  const canReview = auth.role === "reviewer" || auth.role === "admin";

  const load = async () => {
    const [data, mi] = await Promise.all([
      apiRequest<NpcRecord>(`/api/npcs/${npcId}`),
      apiRequest<ModelInfo>(`/api/assets/npc-model-info/${npcId}`).catch(() => null),
    ]);
    setNpc(data);
    setModelInfo(mi);
    setForm({
      role: data.role,
      event_key: data.event_key || "",
      in_game_status: data.in_game_status,
      ai_status: data.ai_status,
      visual_status: data.visual_status,
      human_review_status: data.human_review_status,
      human_playtest_status: data.human_playtest_status,
      deviations: data.deviations || "",
      review_notes: data.review_notes || "",
      playtest_notes: data.playtest_notes || "",
    });
  };

  useEffect(() => {
    load().catch((e) => notify((e as Error).message, true));
  }, [npcId]);

  const save = async (extra: Record<string, unknown> = {}) => {
    if (!npc) return;
    try {
      const payload: Record<string, unknown> = {
        role: form.role,
        event_key: form.event_key.trim(),
        in_game_status: form.in_game_status,
        ai_status: form.ai_status,
        visual_status: form.visual_status,
        deviations: form.deviations,
      };
      if (canReview) {
        payload.human_review_status = form.human_review_status;
        payload.human_playtest_status = form.human_playtest_status;
        payload.review_notes = form.review_notes;
        payload.playtest_notes = form.playtest_notes;
      }
      Object.assign(payload, extra);
      const updated = await apiRequest<NpcRecord>(`/api/npcs/${npc.id}`, {
        method: "PATCH",
        body: JSON.stringify(payload),
      });
      if (updated.created_revision_task_id) {
        notify(`${t.actions.rejectRevision}: ${updated.created_revision_task_id}`);
      } else {
        notify(`NPC #${updated.id} ${t.actions.save}`);
      }
      await load();
      onSaved();
    } catch (e) {
      notify((e as Error).message, true);
    }
  };

  if (!npc) return null;

  return (
    <>
      <div className="backdrop" onClick={onClose} />
      <aside className="drawer">
        <div className="drawer-header">
          <div className="drawer-title-row">
            <img
              className="item-icon-lg"
              src={`/api/assets/npc-sprite/${npc.id}`}
              alt=""
              onError={(e) => {
                (e.currentTarget as HTMLImageElement).style.opacity = "0.15";
              }}
            />
            <div>
              <h3>
                #{npc.id} {pickName(npc.zh_name, npc.en_name, npc.internal_name)}
              </h3>
              <div className="muted">
                {npc.internal_name} · {npc.zh_name} / {npc.en_name}
              </div>
            </div>
          </div>
          <button className="btn btn-sm btn-ghost" onClick={onClose}>
            {t.actions.close}
          </button>
        </div>

        <div className="drawer-body">
          <div className="viewer-wrap">
            {modelInfo?.has_glb ? (
              <ModelViewer3D glbUrl={modelInfo.glb_url} sourceLabel={modelInfo.source} />
            ) : (
              <div
                className="viewer-card"
                style={{
                  display: "flex",
                  flexDirection: "column",
                  alignItems: "center",
                  justifyContent: "center",
                  gap: 6,
                  height: 150,
                  padding: "0 16px",
                  textAlign: "center",
                }}
              >
                <span className="muted">
                  {locale === "zh"
                    ? "暂无可预览的独立 3D .glb 模型"
                    : "No standalone 3D .glb preview available yet"}
                </span>
                <span className="muted" style={{ fontSize: 11.5, opacity: 0.75 }}>
                  {locale === "zh"
                    ? `当前视觉状态：${enumLabel("npc_visual_status", npc.visual_status)}`
                    : `Current visual: ${enumLabel("npc_visual_status", npc.visual_status)}`}
                </span>
              </div>
            )}
            <div className="ref-icon-card">
              <img
                className="ref-icon-img"
                src={`/api/assets/npc-sprite/${npc.id}`}
                alt=""
                onError={(e) => {
                  (e.currentTarget as HTMLImageElement).style.opacity = "0.15";
                }}
              />
              <span className="muted">{locale === "zh" ? "原版 2D 精灵" : "Vanilla 2D"}</span>
            </div>
          </div>

          <div className="fact-box">
            <div className="fact-row">
              <strong>
                {t.items.drawer.codeRefs} ({npc.scanned_code_files.length}):
              </strong>{" "}
              {npc.scanned_code_files.length
                ? npc.scanned_code_files.map((f) => <code key={f}>{f} </code>)
                : "-"}
            </div>
            <div className="fact-row">
              <strong>
                {t.items.drawer.testRefs} ({npc.scanned_test_files.length}):
              </strong>{" "}
              {npc.scanned_test_files.length
                ? npc.scanned_test_files.map((f) => <code key={f}>{f} </code>)
                : "-"}
            </div>
          </div>

          <div className="form-grid">
            <label>
              {t.npcs.cols.role}
              <select
                disabled={!canContribute}
                value={form.role}
                onChange={(e) => setForm({ ...form, role: e.target.value })}
              >
                {facets.enums.npc_role.map((v) => (
                  <option key={v} value={v}>
                    {enumLabel("npc_role", v)}
                  </option>
                ))}
              </select>
            </label>
            <label>
              {t.npcs.cols.event}
              <input
                type="text"
                disabled={!canContribute}
                value={form.event_key}
                onChange={(e) => setForm({ ...form, event_key: e.target.value })}
              />
            </label>
            <label>
              {t.npcs.cols.inGame}
              <select
                disabled={!canContribute}
                value={form.in_game_status}
                onChange={(e) => setForm({ ...form, in_game_status: e.target.value })}
              >
                {facets.enums.in_game_status.map((v) => (
                  <option key={v} value={v}>
                    {enumLabel("in_game_status", v)}
                  </option>
                ))}
              </select>
            </label>
            <label>
              {t.npcs.cols.ai}
              <select
                disabled={!canContribute}
                value={form.ai_status}
                onChange={(e) => setForm({ ...form, ai_status: e.target.value })}
              >
                {facets.enums.code_status.map((v) => (
                  <option key={v} value={v}>
                    {enumLabel("code_status", v)}
                  </option>
                ))}
              </select>
            </label>
            <label>
              {t.npcs.cols.visual}
              <select
                disabled={!canContribute}
                value={form.visual_status}
                onChange={(e) => setForm({ ...form, visual_status: e.target.value })}
              >
                {facets.enums.npc_visual_status.map((v) => (
                  <option key={v} value={v}>
                    {enumLabel("npc_visual_status", v)}
                  </option>
                ))}
              </select>
            </label>
            <label>
              {t.npcs.cols.review}
              <select
                disabled={!canReview}
                value={form.human_review_status}
                onChange={(e) => setForm({ ...form, human_review_status: e.target.value })}
              >
                {facets.enums.human_review_status.map((v) => (
                  <option key={v} value={v}>
                    {enumLabel("human_review_status", v)}
                  </option>
                ))}
              </select>
            </label>
            <label>
              {t.npcs.cols.playtest}
              <select
                disabled={!canReview}
                value={form.human_playtest_status}
                onChange={(e) => setForm({ ...form, human_playtest_status: e.target.value })}
              >
                {facets.enums.human_playtest_status.map((v) => (
                  <option key={v} value={v}>
                    {enumLabel("human_playtest_status", v)}
                  </option>
                ))}
              </select>
            </label>
          </div>

          <label className="full-label">
            {t.items.drawer.deviations}
            <textarea
              rows={3}
              disabled={!canContribute}
              value={form.deviations}
              onChange={(e) => setForm({ ...form, deviations: e.target.value })}
            />
          </label>
          <label className="full-label">
            {t.items.drawer.reviewNotes}
            <textarea
              rows={2}
              disabled={!canReview}
              value={form.review_notes}
              onChange={(e) => setForm({ ...form, review_notes: e.target.value })}
            />
          </label>
          <label className="full-label">
            {t.items.drawer.playtestNotes}
            <textarea
              rows={2}
              disabled={!canReview}
              value={form.playtest_notes}
              onChange={(e) => setForm({ ...form, playtest_notes: e.target.value })}
            />
          </label>

          {canContribute && (
            <div className="drawer-actions">
              <button className="btn btn-primary" onClick={() => save()}>
                {t.actions.save}
              </button>
              {canReview && (
                <>
                  <button
                    className="btn btn-success"
                    onClick={() => save({ human_review_status: "approved" })}
                  >
                    {t.actions.approveReview}
                  </button>
                  <button
                    className="btn btn-success"
                    onClick={() => save({ human_playtest_status: "verified" })}
                  >
                    {t.actions.verifyPlaytest}
                  </button>
                  <button
                    className="btn btn-danger"
                    onClick={() =>
                      save({ human_review_status: "needs_revision", create_revision_task: true })
                    }
                  >
                    {t.actions.rejectRevision}
                  </button>
                </>
              )}
            </div>
          )}

          <ReviewSection
            targetType="npc"
            targetId={npc.id}
            auth={auth}
            notify={notify}
            onTriaged={() => {
              load();
              onSaved();
            }}
          />

          <div className="related-box">
            <div className="muted" style={{ marginBottom: 6 }}>
              {t.items.drawer.relatedTasks} ({npc.related_tasks?.length || 0})
            </div>
            {npc.related_tasks && npc.related_tasks.length > 0 ? (
              npc.related_tasks.map((tk) => (
                <div key={tk.id} className="activity-row">
                  <code>{tk.id}</code> [{tk.status}] {tk.title}
                </div>
              ))
            ) : (
              <div className="muted">{t.items.drawer.noRelatedTasks}</div>
            )}
          </div>
        </div>
      </aside>
    </>
  );
}
