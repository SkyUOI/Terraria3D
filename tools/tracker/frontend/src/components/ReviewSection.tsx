import { useEffect, useState } from "react";
import { apiRequest } from "../api";
import { useI18n } from "../i18n";
import type { AuthState, ReviewRecord } from "../types";

interface Props {
  targetType: "item" | "npc";
  targetId: number;
  auth: AuthState;
  notify: (msg: string, isError?: boolean) => void;
  onTriaged?: () => void;
}

const VERDICT_META = {
  looks_good: { zh: "满意 / 通过", en: "Looks Good", cls: "b-green" },
  needs_fix: { zh: "模型/视觉需返修", en: "Needs Visual Fix", cls: "b-yellow" },
  gameplay_bug: { zh: "玩法/逻辑问题", en: "Gameplay Bug", cls: "b-red" },
} as const;

const STATUS_META = {
  pending: { zh: "待审阅", en: "Pending", cls: "b-purple" },
  accepted: { zh: "已采纳", en: "Accepted", cls: "b-blue" },
  resolved: { zh: "已修复", en: "Resolved", cls: "b-green" },
  dismissed: { zh: "已忽略", en: "Dismissed", cls: "b-gray" },
} as const;

const QUICK_TAGS_ZH = ["比例", "配色", "背面细节", "贴图清晰度", "朝向/枢轴", "玩法手感"];
const QUICK_TAGS_EN = ["Scale", "Palette", "Back Detail", "Texture", "Pivot", "Gameplay"];

export function ReviewSection({ targetType, targetId, auth, notify, onTriaged }: Props) {
  const { locale } = useI18n();
  const [reviews, setReviews] = useState<ReviewRecord[]>([]);
  const [verdict, setVerdict] = useState<"looks_good" | "needs_fix" | "gameplay_bug">("needs_fix");
  const [selectedTags, setSelectedTags] = useState<string[]>([]);
  const [comment, setComment] = useState("");

  const canPost = auth.authenticated && auth.role !== "public";
  const canTriage = auth.role === "reviewer" || auth.role === "admin";
  const quickTags = locale === "zh" ? QUICK_TAGS_ZH : QUICK_TAGS_EN;

  const load = async () => {
    const res = await apiRequest<{ reviews: ReviewRecord[] }>(
      `/api/reviews?target_type=${targetType}&target_id=${targetId}`
    );
    setReviews(res.reviews);
  };

  useEffect(() => {
    load().catch((e) => notify((e as Error).message, true));
  }, [targetType, targetId]);

  const toggleTag = (tag: string) => {
    setSelectedTags((prev) => (prev.includes(tag) ? prev.filter((x) => x !== tag) : [...prev, tag]));
  };

  const submit = async () => {
    if (!comment.trim()) return;
    try {
      await apiRequest("/api/reviews", {
        method: "POST",
        body: JSON.stringify({
          target_type: targetType,
          target_id: targetId,
          verdict,
          tags: selectedTags,
          comment: comment.trim(),
        }),
      });
      setComment("");
      setSelectedTags([]);
      notify(locale === "zh" ? "已提交社区 Review" : "Review submitted");
      await load();
    } catch (e) {
      notify((e as Error).message, true);
    }
  };

  const triage = async (reviewId: number, status: string, createRev = false) => {
    try {
      const updated = await apiRequest<ReviewRecord>(`/api/reviews/${reviewId}`, {
        method: "PATCH",
        body: JSON.stringify({ status, create_revision_task: createRev }),
      });
      notify(
        updated.linked_task_id
          ? locale === "zh"
            ? `已采纳并创建返修单 ${updated.linked_task_id}`
            : `Accepted & created ${updated.linked_task_id}`
          : locale === "zh"
            ? `Review #${reviewId} -> ${status}`
            : `Review #${reviewId} -> ${status}`
      );
      await load();
      onTriaged?.();
    } catch (e) {
      notify((e as Error).message, true);
    }
  };

  return (
    <div className="related-box">
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 8 }}>
        <strong>
          {locale === "zh" ? "社区 Review 反馈" : "Community Reviews"} ({reviews.length})
        </strong>
      </div>

      {canPost ? (
        <div className="fact-box" style={{ marginBottom: 12 }}>
          <div style={{ display: "flex", gap: 6, marginBottom: 8, flexWrap: "wrap" }}>
            {(["looks_good", "needs_fix", "gameplay_bug"] as const).map((v) => (
              <button
                key={v}
                className={`btn btn-sm ${verdict === v ? "btn-primary" : "btn-ghost"}`}
                onClick={() => setVerdict(v)}
              >
                {VERDICT_META[v][locale]}
              </button>
            ))}
          </div>
          <div className="lock-pills" style={{ marginBottom: 8 }}>
            {quickTags.map((tg) => (
              <button
                key={tg}
                type="button"
                className={`btn btn-sm ${selectedTags.includes(tg) ? "btn-primary" : "btn-ghost"}`}
                onClick={() => toggleTag(tg)}
              >
                {tg}
              </button>
            ))}
          </div>
          <textarea
            rows={2}
            style={{ width: "100%", marginBottom: 8 }}
            value={comment}
            onChange={(e) => setComment(e.target.value)}
            placeholder={
              locale === "zh"
                ? "写下你对 3D 模型比例、背面细节、配色或游戏手感的建议..."
                : "Share feedback on 3D proportions, back detail, palette, or gameplay..."
            }
          />
          <button className="btn btn-sm btn-primary" onClick={submit} disabled={!comment.trim()}>
            {locale === "zh" ? "提交 Review" : "Submit Review"}
          </button>
        </div>
      ) : (
        <div className="muted" style={{ marginBottom: 10 }}>
          {locale === "zh"
            ? "登录后即可发表模型或玩法 Review（防恶意刷屏）。"
            : "Sign in to submit model or gameplay reviews."}
        </div>
      )}

      {reviews.length === 0 ? (
        <div className="muted">{locale === "zh" ? "暂无社区 Review" : "No reviews yet"}</div>
      ) : (
        reviews.map((r) => (
          <div key={r.id} className="review-item">
            <div className="review-head">
              <div>
                <strong>{r.author_name}</strong>{" "}
                <span className={`badge ${VERDICT_META[r.verdict].cls}`}>
                  {VERDICT_META[r.verdict][locale]}
                </span>{" "}
                <span className={`badge ${STATUS_META[r.status].cls}`}>
                  {STATUS_META[r.status][locale]}
                </span>
              </div>
              <span className="muted">{r.created_at}</span>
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
                {locale === "zh" ? "已转返修任务: " : "Linked revision task: "}
                <code>{r.linked_task_id}</code>
              </div>
            )}
            {canTriage && r.status === "pending" && (
              <div className="task-actions">
                <button className="btn btn-sm btn-danger" onClick={() => triage(r.id, "accepted", true)}>
                  {locale === "zh" ? "采纳并建返修单" : "Accept & Create REV"}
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
        ))
      )}
    </div>
  );
}
