import { useEffect, useState } from "react";
import { apiRequest } from "../api";
import { useI18n } from "../i18n";
import type { AuthState, FacetsData, ItemRecord, ModelInfo } from "../types";
import { ModelViewer3D } from "./ModelViewer3D";
import { ReviewSection } from "./ReviewSection";

interface Props {
  itemId: number;
  facets: FacetsData;
  auth: AuthState;
  onClose: () => void;
  onSaved: () => void;
  notify: (msg: string, isError?: boolean) => void;
}

export function ItemDrawer({ itemId, facets, auth, onClose, onSaved, notify }: Props) {
  const { t, locale, enumLabel, pickName } = useI18n();
  const [item, setItem] = useState<ItemRecord | null>(null);
  const [modelInfo, setModelInfo] = useState<ModelInfo | null>(null);
  const [form, setForm] = useState({
    in_game_status: "not_added",
    code_status: "none",
    model_status: "none",
    human_review_status: "unreviewed",
    human_playtest_status: "untested",
    subsystem_key: "",
    deviations: "",
    review_notes: "",
    playtest_notes: "",
  });

  const canContribute = auth.role === "contributor" || auth.role === "reviewer" || auth.role === "admin";
  const canReview = auth.role === "reviewer" || auth.role === "admin";

  const load = async () => {
    const [data, mInfo] = await Promise.all([
      apiRequest<ItemRecord>(`/api/items/${itemId}`),
      apiRequest<ModelInfo>(`/api/assets/model-info/${itemId}`).catch(() => null),
    ]);
    setItem(data);
    setModelInfo(mInfo);
    setForm({
      in_game_status: data.in_game_status,
      code_status: data.code_status,
      model_status: data.model_status,
      human_review_status: data.human_review_status,
      human_playtest_status: data.human_playtest_status,
      subsystem_key: data.subsystem_key || "",
      deviations: data.deviations || "",
      review_notes: data.review_notes || "",
      playtest_notes: data.playtest_notes || "",
    });
  };

  useEffect(() => {
    load().catch((e) => notify((e as Error).message, true));
  }, [itemId]);

  const save = async (extra: Record<string, unknown> = {}) => {
    if (!item) return;
    try {
      const payload: Record<string, unknown> = {
        in_game_status: form.in_game_status,
        code_status: form.code_status,
        model_status: form.model_status,
        subsystem_key: form.subsystem_key.trim(),
        deviations: form.deviations,
      };
      if (canReview) {
        payload.human_review_status = form.human_review_status;
        payload.human_playtest_status = form.human_playtest_status;
        payload.review_notes = form.review_notes;
        payload.playtest_notes = form.playtest_notes;
      }
      Object.assign(payload, extra);
      const updated = await apiRequest<ItemRecord>(`/api/items/${item.id}`, {
        method: "PATCH",
        body: JSON.stringify(payload),
      });
      if (updated.created_revision_task_id) {
        notify(`${t.actions.rejectRevision}: ${updated.created_revision_task_id}`);
      } else {
        notify(`#${updated.id} ${t.actions.save}`);
      }
      await load();
      onSaved();
    } catch (e) {
      notify((e as Error).message, true);
    }
  };

  if (!item) return null;

  return (
    <>
      <div className="backdrop" onClick={onClose} />
      <aside className="drawer">
        <div className="drawer-header">
          <div className="drawer-title-row">
            <img
              className="item-icon-lg"
              src={`/api/assets/item-icon/${item.id}`}
              alt=""
              onError={(e) => {
                (e.currentTarget as HTMLImageElement).style.opacity = "0.15";
              }}
            />
            <div>
              <h3>
                #{item.id} {pickName(item.zh_name, item.en_name, item.internal_name)}
              </h3>
              <div className="muted">
                {item.internal_name} · {item.zh_name} / {item.en_name} · {item.category}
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
              <div className="viewer-card" style={{ display: "flex", alignItems: "center", justifyContent: "center", height: 150 }}>
                <span className="muted">
                  {locale === "zh" ? "暂无可预览的 3D .glb 模型" : "No 3D .glb preview available yet"}
                </span>
              </div>
            )}
            <div className="ref-icon-card">
              <img
                className="ref-icon-img"
                src={`/api/assets/item-icon/${item.id}`}
                alt=""
                onError={(e) => {
                  (e.currentTarget as HTMLImageElement).style.opacity = "0.15";
                }}
              />
              <span className="muted">{locale === "zh" ? "原版 2D 贴图" : "Vanilla 2D"}</span>
            </div>
          </div>

          <div className="fact-box">
            <div className="fact-row">
              <strong>{t.items.drawer.facts}:</strong>{" "}
              {item.scanned_registered
                ? `${t.items.drawer.registered} (${item.scanned_register_source})`
                : t.items.drawer.notRegistered}{" "}
              · {item.scanned_has_icon ? t.items.drawer.hasIcon : t.items.drawer.noIcon} ·{" "}
              {item.scanned_has_drop_mesh ? t.items.drawer.hasMesh : t.items.drawer.noMesh}
            </div>
            <div className="fact-row">
              <strong>{t.items.drawer.csvLedger}:</strong> {item.csv_status || "-"}{" "}
              {item.csv_impl && <code>{item.csv_impl}</code>}{" "}
              {item.experimental_model && (
                <span>
                  · <code>{item.experimental_model}</code> ({item.experimental_tris ?? "?"} tris)
                </span>
              )}
            </div>
            <div className="fact-row">
              <strong>
                {t.items.drawer.codeRefs} ({item.scanned_code_files.length}):
              </strong>{" "}
              {item.scanned_code_files.length
                ? item.scanned_code_files.map((f) => <code key={f}>{f} </code>)
                : "-"}
            </div>
            <div className="fact-row">
              <strong>
                {t.items.drawer.testRefs} ({item.scanned_test_files.length}):
              </strong>{" "}
              {item.scanned_test_files.length
                ? item.scanned_test_files.map((f) => <code key={f}>{f} </code>)
                : "-"}
            </div>
          </div>

          <div className="form-grid">
            <label>
              {t.items.cols.inGame}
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
              {t.items.cols.code}
              <select
                disabled={!canContribute}
                value={form.code_status}
                onChange={(e) => setForm({ ...form, code_status: e.target.value })}
              >
                {facets.enums.code_status.map((v) => (
                  <option key={v} value={v}>
                    {enumLabel("code_status", v)}
                  </option>
                ))}
              </select>
            </label>
            <label>
              {t.items.cols.model}
              <select
                disabled={!canContribute}
                value={form.model_status}
                onChange={(e) => setForm({ ...form, model_status: e.target.value })}
              >
                {facets.enums.model_status.map((v) => (
                  <option key={v} value={v}>
                    {enumLabel("model_status", v)}
                  </option>
                ))}
              </select>
            </label>
            <label>
              {t.items.cols.review}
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
              {t.items.cols.playtest}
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
            <label>
              {t.items.drawer.subsystem}
              <input
                type="text"
                disabled={!canContribute}
                value={form.subsystem_key}
                onChange={(e) => setForm({ ...form, subsystem_key: e.target.value })}
              />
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
            targetType="item"
            targetId={item.id}
            auth={auth}
            notify={notify}
            onTriaged={() => {
              load();
              onSaved();
            }}
          />

          <div className="related-box">
            <div className="muted" style={{ marginBottom: 6 }}>
              {t.items.drawer.relatedTasks} ({item.related_tasks?.length || 0})
            </div>
            {item.related_tasks && item.related_tasks.length > 0 ? (
              item.related_tasks.map((tk) => (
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
