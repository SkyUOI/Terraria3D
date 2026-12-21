import { useEffect, useState } from "react";
import { apiRequest } from "../api";
import { Badge } from "../components/Badge";
import { useI18n } from "../i18n";
import type { AuthState, TaskRecord } from "../types";

export function TasksPage({
  auth,
  refreshKey,
  notify,
}: {
  auth: AuthState;
  refreshKey: number;
  notify: (msg: string, isError?: boolean) => void;
}) {
  const { t, enumLabel } = useI18n();
  const [taskType, setTaskType] = useState("");
  const [difficultyFilter, setDifficultyFilter] = useState("");
  const [tasks, setTasks] = useState<TaskRecord[]>([]);
  const [showNew, setShowNew] = useState(false);
  const [claiming, setClaiming] = useState<TaskRecord | null>(null);

  const [newForm, setNewForm] = useState({
    id: "",
    title: "",
    description: "",
    task_type: "item_batch",
    difficulty: "medium",
    priority: 30,
    subsystem_key: "",
    event_key: "",
    item_ids: "",
    npc_ids: "",
    owned_files: "",
    acceptance_gate: "build + gdUnit4 + 3-res Vulkan",
  });

  const [claimForm, setClaimForm] = useState({
    agent_name: "",
    branch: "",
    owned_files: "",
    lease_minutes: 120,
  });

  const canContribute = auth.role === "contributor" || auth.role === "reviewer" || auth.role === "admin";
  const canReview = auth.role === "reviewer" || auth.role === "admin";

  const load = async () => {
    const params = new URLSearchParams();
    if (taskType) params.set("task_type", taskType);
    if (difficultyFilter) params.set("difficulty", difficultyFilter);
    const qs = params.toString() ? `?${params.toString()}` : "";
    const res = await apiRequest<{ tasks: TaskRecord[] }>(`/api/tasks${qs}`);
    setTasks(res.tasks);
  };

  useEffect(() => {
    load().catch((e) => notify((e as Error).message, true));
  }, [taskType, difficultyFilter, refreshKey]);

  const handleCreate = async () => {
    try {
      const payload = {
        id: newForm.id.trim() || undefined,
        title: newForm.title.trim(),
        description: newForm.description,
        task_type: newForm.task_type,
        difficulty: newForm.difficulty,
        priority: newForm.priority,
        subsystem_key: newForm.subsystem_key.trim(),
        event_key: newForm.event_key.trim(),
        item_ids: newForm.item_ids.split(",").map((x) => x.trim()).filter(Boolean).map(Number),
        npc_ids: newForm.npc_ids.split(",").map((x) => x.trim()).filter(Boolean).map(Number),
        owned_files: newForm.owned_files.split(",").map((x) => x.trim()).filter(Boolean),
        acceptance_gate: newForm.acceptance_gate.trim(),
      };
      const created = await apiRequest<TaskRecord>("/api/tasks", {
        method: "POST",
        body: JSON.stringify(payload),
      });
      setShowNew(false);
      notify(`${created.id}`);
      load();
    } catch (e) {
      notify((e as Error).message, true);
    }
  };

  const updateDifficulty = async (id: string, difficulty: string) => {
    try {
      await apiRequest<TaskRecord>(`/api/tasks/${encodeURIComponent(id)}`, {
        method: "PATCH",
        body: JSON.stringify({ difficulty }),
      });
      notify(`${id} -> ${enumLabel("task_difficulty", difficulty)}`);
      load();
    } catch (e) {
      notify((e as Error).message, true);
    }
  };

  const openClaim = (tk: TaskRecord) => {
    setClaiming(tk);
    setClaimForm({
      agent_name: auth.owner_name || "Codex-1",
      branch: `feat/${tk.id.toLowerCase()}`,
      owned_files: tk.owned_files.join(", "),
      lease_minutes: 120,
    });
  };

  const submitClaim = async () => {
    if (!claiming) return;
    try {
      await apiRequest(`/api/tasks/${encodeURIComponent(claiming.id)}/claim`, {
        method: "POST",
        body: JSON.stringify({
          agent_name: claimForm.agent_name.trim(),
          branch: claimForm.branch.trim(),
          owned_files: claimForm.owned_files.split(",").map((x) => x.trim()).filter(Boolean),
          lease_minutes: claimForm.lease_minutes,
        }),
      });
      setClaiming(null);
      notify(`${claiming.id}`);
      load();
    } catch (e) {
      notify((e as Error).message, true);
    }
  };

  const releaseTask = async (id: string) => {
    try {
      await apiRequest(`/api/tasks/${encodeURIComponent(id)}/release`, {
        method: "POST",
        body: JSON.stringify({ new_status: "todo" }),
      });
      notify(`${id} -> TODO`);
      load();
    } catch (e) {
      notify((e as Error).message, true);
    }
  };

  const completeTask = async (id: string, target_status: "in_review" | "done") => {
    try {
      await apiRequest(`/api/tasks/${encodeURIComponent(id)}/complete`, {
        method: "POST",
        body: JSON.stringify({ target_status }),
      });
      notify(`${id} -> ${target_status}`);
      load();
    } catch (e) {
      notify((e as Error).message, true);
    }
  };

  const cols: Array<[keyof typeof t.tasks.cols, string]> = [
    ["todo", t.tasks.cols.todo],
    ["in_progress", t.tasks.cols.in_progress],
    ["in_review", t.tasks.cols.in_review],
    ["done", t.tasks.cols.done],
  ];

  return (
    <>
      <div className="section-toolbar">
        <div className="toolbar-left">
          <h2>{t.tasks.title}</h2>
          <select value={taskType} onChange={(e) => setTaskType(e.target.value)}>
            <option value="">{t.tasks.allTypes}</option>
            {Object.keys(t.enums.task_type).map((k) => (
              <option key={k} value={k}>
                {enumLabel("task_type", k)}
              </option>
            ))}
          </select>
          <select value={difficultyFilter} onChange={(e) => setDifficultyFilter(e.target.value)}>
            <option value="">{t.tasks.allDifficulties}</option>
            {Object.keys(t.enums.task_difficulty).map((k) => (
              <option key={k} value={k}>
                {enumLabel("task_difficulty", k)}
              </option>
            ))}
          </select>
        </div>
        {canContribute && (
          <button className="btn btn-primary btn-sm" onClick={() => setShowNew(true)}>
            {t.actions.newTask}
          </button>
        )}
      </div>

      <div className="kanban-grid">
        {cols.map(([status, label]) => {
          const list = tasks.filter((x) => x.status === status);
          return (
            <div key={status} className="kanban-col">
              <div className="kanban-col-head">
                <span>{label}</span>
                <span className="badge b-gray">{list.length}</span>
              </div>
              {list.length === 0 ? (
                <div className="muted">{t.tasks.emptyCol}</div>
              ) : (
                list.map((tk) => (
                  <div key={tk.id} className="task-card">
                    <div className="task-top">
                      <code>{tk.id}</code>
                      <div style={{ display: "flex", alignItems: "center", gap: 4, flexWrap: "wrap" }}>
                        <Badge group="task_difficulty" value={tk.difficulty || "medium"} />
                        <span className="badge b-purple">
                          P{tk.priority} · {enumLabel("task_type", tk.task_type)}
                        </span>
                      </div>
                    </div>
                    <div className="task-title">{tk.title}</div>
                    {tk.description && (
                      <div className="task-desc">
                        {tk.description.slice(0, 140)}
                        {tk.description.length > 140 ? "..." : ""}
                      </div>
                    )}
                    {tk.claimed_by && (
                      <div className="muted">
                        {t.tasks.owner}: <strong>{tk.claimed_by}</strong> {tk.branch && `(${tk.branch})`}
                      </div>
                    )}
                    {tk.event_key && (
                      <div className="muted">
                        {t.tasks.event}: <code>{tk.event_key}</code>
                      </div>
                    )}
                    {tk.item_ids.length > 0 && (
                      <div className="muted">
                        {t.tasks.items}: {tk.item_ids.map((id) => `#${id}`).join(", ")}
                      </div>
                    )}
                    {tk.npc_ids.length > 0 && (
                      <div className="muted">
                        {t.tasks.npcs}: {tk.npc_ids.map((id) => `#${id}`).join(", ")}
                      </div>
                    )}
                    <div className="lock-pills">
                      {tk.owned_files.map((f) => (
                        <span key={f} className="lock-pill">
                          {f}
                        </span>
                      ))}
                    </div>
                    {canContribute && (
                      <div className="task-actions">
                        <select
                          aria-label={t.tasks.difficulty}
                          value={tk.difficulty || "medium"}
                          onChange={(e) => updateDifficulty(tk.id, e.target.value)}
                          style={{ padding: "2px 6px", fontSize: 11, height: 26 }}
                        >
                          {Object.keys(t.enums.task_difficulty).map((k) => (
                            <option key={k} value={k}>
                              {enumLabel("task_difficulty", k)}
                            </option>
                          ))}
                        </select>
                        {(tk.status === "todo" || tk.status === "blocked") && (
                          <button className="btn btn-sm btn-primary" onClick={() => openClaim(tk)}>
                            {t.actions.claim}
                          </button>
                        )}
                        {tk.status === "in_progress" && (
                          <>
                            <button
                              className="btn btn-sm btn-success"
                              onClick={() => completeTask(tk.id, "in_review")}
                            >
                              {t.actions.submitReview}
                            </button>
                            <button
                              className="btn btn-sm btn-ghost"
                              onClick={() => releaseTask(tk.id)}
                            >
                              {t.actions.release}
                            </button>
                          </>
                        )}
                        {tk.status === "in_review" && canReview && (
                          <>
                            <button
                              className="btn btn-sm btn-success"
                              onClick={() => completeTask(tk.id, "done")}
                            >
                              {t.actions.approveDone}
                            </button>
                            <button
                              className="btn btn-sm btn-danger"
                              onClick={() => releaseTask(tk.id)}
                            >
                              {t.actions.rejectToTodo}
                            </button>
                          </>
                        )}
                      </div>
                    )}
                  </div>
                ))
              )}
            </div>
          );
        })}
      </div>

      {showNew && (
        <>
          <div className="backdrop" onClick={() => setShowNew(false)} />
          <div className="modal">
            <div className="modal-header">
              <h3>{t.actions.newTask}</h3>
              <button className="btn btn-sm btn-ghost" onClick={() => setShowNew(false)}>
                {t.actions.close}
              </button>
            </div>
            <div className="modal-body">
              <div className="form-grid">
                <label>
                  ID
                  <input
                    type="text"
                    value={newForm.id}
                    onChange={(e) => setNewForm({ ...newForm, id: e.target.value })}
                    placeholder="Auto"
                  />
                </label>
                <label>
                  Priority (1-100)
                  <input
                    type="number"
                    min={1}
                    max={100}
                    value={newForm.priority}
                    onChange={(e) => setNewForm({ ...newForm, priority: Number(e.target.value) })}
                  />
                </label>
                <label>
                  Type
                  <select
                    value={newForm.task_type}
                    onChange={(e) => setNewForm({ ...newForm, task_type: e.target.value })}
                  >
                    {Object.keys(t.enums.task_type).map((k) => (
                      <option key={k} value={k}>
                        {enumLabel("task_type", k)}
                      </option>
                    ))}
                  </select>
                </label>
                <label>
                  {t.tasks.difficulty}
                  <select
                    value={newForm.difficulty}
                    onChange={(e) => setNewForm({ ...newForm, difficulty: e.target.value })}
                  >
                    {Object.keys(t.enums.task_difficulty).map((k) => (
                      <option key={k} value={k}>
                        {enumLabel("task_difficulty", k)}
                      </option>
                    ))}
                  </select>
                </label>
                <label>
                  Subsystem Key
                  <input
                    type="text"
                    value={newForm.subsystem_key}
                    onChange={(e) => setNewForm({ ...newForm, subsystem_key: e.target.value })}
                  />
                </label>
              </div>
              <label className="full-label">
                Title
                <input
                  type="text"
                  value={newForm.title}
                  onChange={(e) => setNewForm({ ...newForm, title: e.target.value })}
                />
              </label>
              <label className="full-label">
                Description
                <textarea
                  rows={3}
                  value={newForm.description}
                  onChange={(e) => setNewForm({ ...newForm, description: e.target.value })}
                />
              </label>
              <div className="form-grid">
                <label>
                  Item IDs (comma)
                  <input
                    type="text"
                    value={newForm.item_ids}
                    onChange={(e) => setNewForm({ ...newForm, item_ids: e.target.value })}
                  />
                </label>
                <label>
                  NPC IDs (comma)
                  <input
                    type="text"
                    value={newForm.npc_ids}
                    onChange={(e) => setNewForm({ ...newForm, npc_ids: e.target.value })}
                  />
                </label>
              </div>
              <label className="full-label">
                Event Key
                <input
                  type="text"
                  value={newForm.event_key}
                  onChange={(e) => setNewForm({ ...newForm, event_key: e.target.value })}
                />
              </label>
              <label className="full-label">
                owned_files (comma, lock boundaries)
                <input
                  type="text"
                  value={newForm.owned_files}
                  onChange={(e) => setNewForm({ ...newForm, owned_files: e.target.value })}
                />
              </label>
              <div className="drawer-actions">
                <button className="btn btn-primary" onClick={handleCreate}>
                  {t.actions.save}
                </button>
              </div>
            </div>
          </div>
        </>
      )}

      {claiming && (
        <>
          <div className="backdrop" onClick={() => setClaiming(null)} />
          <div className="modal">
            <div className="modal-header">
              <h3>
                {t.actions.claim} {claiming.id}
              </h3>
              <button className="btn btn-sm btn-ghost" onClick={() => setClaiming(null)}>
                {t.actions.close}
              </button>
            </div>
            <div className="modal-body">
              <label className="full-label">
                Agent / Owner
                <input
                  type="text"
                  disabled={auth.auth_required && auth.role !== "admin"}
                  value={claimForm.agent_name}
                  onChange={(e) => setClaimForm({ ...claimForm, agent_name: e.target.value })}
                />
              </label>
              <label className="full-label">
                Git Branch / Worktree
                <input
                  type="text"
                  value={claimForm.branch}
                  onChange={(e) => setClaimForm({ ...claimForm, branch: e.target.value })}
                />
              </label>
              <label className="full-label">
                owned_files (comma)
                <input
                  type="text"
                  value={claimForm.owned_files}
                  onChange={(e) => setClaimForm({ ...claimForm, owned_files: e.target.value })}
                />
              </label>
              <label className="full-label">
                Lease TTL (minutes)
                <input
                  type="number"
                  min={5}
                  max={1440}
                  value={claimForm.lease_minutes}
                  onChange={(e) => setClaimForm({ ...claimForm, lease_minutes: Number(e.target.value) })}
                />
              </label>
              <div className="drawer-actions">
                <button className="btn btn-primary" onClick={submitClaim}>
                  {t.actions.claim}
                </button>
              </div>
            </div>
          </div>
        </>
      )}
    </>
  );
}
