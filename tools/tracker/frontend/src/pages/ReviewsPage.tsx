import { useEffect, useState } from "react";
import { apiRequest } from "../api";
import { useI18n } from "../i18n";
import type { AuthState, ReviewRecord } from "../types";

export function ReviewsPage({
  auth,
  refreshKey,
  notify,
}: {
  auth: AuthState;
  refreshKey: number;
  notify: (msg: string, isError?: boolean) => void;
}) {
  const { locale, pickName } = useI18n();
  const [statusFilter, setStatusFilter] = useState("pending");
  const [reviews, setReviews] = useState<ReviewRecord[]>([]);
  const canTriage = auth.role === "reviewer" || auth.role === "admin";

  const load = async () => {
    const qs = statusFilter ? `?status=${encodeURIComponent(statusFilter)}` : "";
    const res = await apiRequest<{ reviews: ReviewRecord[] }>(`/api/reviews${qs}`);
    setReviews(res.reviews);
  };

  useEffect(() => {
    load().catch((e) => notify((e as Error).message, true));
  }, [statusFilter, refreshKey]);

  const triage = async (id: number, status: string, createRev = false) => {
    try {
      const updated = await apiRequest<ReviewRecord>(`/api/reviews/${id}`, {
        method: "PATCH",
        body: JSON.stringify({ status, create_revision_task: createRev }),
      });
      notify(
        updated.linked_task_id
          ? locale === "zh"
            ? `已采纳并创建返修单 ${updated.linked_task_id}`
            : `Accepted & created ${updated.linked_task_id}`
          : `Review #${id} -> ${status}`
      );
      load();
    } catch (e) {
      notify((e as Error).message, true);
    }
  };

  return (
    <>
      <div className="section-toolbar">
        <div className="toolbar-left">
          <h2>{locale === "zh" ? "社区模型与玩法 Review 审阅队列" : "Community Review Triage Queue"}</h2>
          <select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
            <option value="pending">{locale === "zh" ? "待审阅 (pending)" : "Pending"}</option>
            <option value="accepted">{locale === "zh" ? "已采纳 (accepted)" : "Accepted"}</option>
            <option value="resolved">{locale === "zh" ? "已修复 (resolved)" : "Resolved"}</option>
            <option value="dismissed">{locale === "zh" ? "已忽略 (dismissed)" : "Dismissed"}</option>
            <option value="">{locale === "zh" ? "全部" : "All"}</option>
          </select>
        </div>
      </div>

      <div className="card">
        {reviews.length === 0 ? (
          <div className="muted" style={{ padding: 20, textAlign: "center" }}>
            {locale === "zh" ? "当前筛选下暂无社区 Review" : "No reviews matching filter"}
          </div>
        ) : (
          reviews.map((r) => {
            const targetName = pickName(
              r.target_zh_name || "",
              r.target_en_name || "",
              r.target_internal_name || `#${r.target_id}`
            );
            return (
              <div key={r.id} className="review-item">
                <div className="review-head">
                  <div style={{ display: "flex", alignItems: "center", gap: 8 }}>
                    <img
                      className="item-icon"
                      src={
                        r.target_type === "item"
                          ? `/api/assets/item-icon/${r.target_id}`
                          : `/api/assets/npc-sprite/${r.target_id}`
                      }
                      alt=""
                      onError={(e) => {
                        (e.currentTarget as HTMLImageElement).style.opacity = "0.15";
                      }}
                    />
                    <strong>
                      [{r.target_type.toUpperCase()} #{r.target_id}] {targetName}
                    </strong>
                    <span className="badge b-blue">{r.verdict}</span>
                    <span className="badge b-purple">{r.status}</span>
                  </div>
                  <span className="muted">
                    by <strong>{r.author_name}</strong> · {r.created_at}
                  </span>
                </div>
                {r.tags.length > 0 && (
                  <div className="lock-pills" style={{ marginBottom: 6 }}>
                    {r.tags.map((tg) => (
                      <span key={tg} className="lock-pill">
                        {tg}
                      </span>
                    ))}
                  </div>
                )}
                <div style={{ whiteSpace: "pre-wrap", marginBottom: 6 }}>{r.comment}</div>
                {r.linked_task_id && (
                  <div className="muted">
                    {locale === "zh" ? "关联返修任务: " : "Revision task: "}
                    <code>{r.linked_task_id}</code>
                  </div>
                )}
                {canTriage && r.status === "pending" && (
                  <div className="task-actions">
                    <button className="btn btn-sm btn-danger" onClick={() => triage(r.id, "accepted", true)}>
                      {locale === "zh" ? "采纳并建返修单 (REV)" : "Accept & Create REV"}
                    </button>
                    <button className="btn btn-sm btn-success" onClick={() => triage(r.id, "resolved", false)}>
                      {locale === "zh" ? "标记已解决" : "Resolve"}
                    </button>
                    <button className="btn btn-sm btn-ghost" onClick={() => triage(r.id, "dismissed", false)}>
                      {locale === "zh" ? "忽略" : "Dismiss"}
                    </button>
                  </div>
                )}
              </div>
            );
          })
        )}
      </div>
    </>
  );
}
