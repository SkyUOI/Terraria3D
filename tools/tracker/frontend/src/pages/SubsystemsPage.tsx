import { useEffect, useState } from "react";
import { apiRequest } from "../api";
import { Badge } from "../components/Badge";
import { useI18n } from "../i18n";
import type { AuthState, SubsystemRecord } from "../types";

export function SubsystemsPage({
  auth,
  refreshKey,
  notify,
}: {
  auth: AuthState;
  refreshKey: number;
  notify: (msg: string, isError?: boolean) => void;
}) {
  const { t, locale, enumLabel, pickName } = useI18n();
  const [subsystems, setSubsystems] = useState<SubsystemRecord[]>([]);
  const [editing, setEditing] = useState<SubsystemRecord | null>(null);
  const [isNew, setIsNew] = useState(false);

  const canEdit = auth.role === "reviewer" || auth.role === "admin";

  const load = async () => {
    const res = await apiRequest<{ subsystems: SubsystemRecord[] }>("/api/subsystems");
    setSubsystems(res.subsystems);
  };

  useEffect(() => {
    load().catch((e) => notify((e as Error).message, true));
  }, [refreshKey]);

  const openNew = () => {
    setIsNew(true);
    setEditing({
      key: "",
      name: "",
      name_en: "",
      area: "Gameplay",
      status: "not_started",
      completion_pct: 0,
      human_reviewed: false,
      human_playtested: false,
      owner_files: [],
      vanilla_refs: [],
      gaps: "",
      gaps_en: "",
      notes: "",
      updated_at: "",
    });
  };

  const save = async () => {
    if (!editing) return;
    try {
      if (isNew) {
        await apiRequest("/api/subsystems", { method: "POST", body: JSON.stringify(editing) });
      } else {
        await apiRequest(`/api/subsystems/${encodeURIComponent(editing.key)}`, {
          method: "PATCH",
          body: JSON.stringify(editing),
        });
      }
      setEditing(null);
      notify(t.actions.save);
      load();
    } catch (e) {
      notify((e as Error).message, true);
    }
  };

  return (
    <>
      <div className="section-toolbar">
        <h2>{t.subsystems.title}</h2>
        {canEdit && (
          <button className="btn btn-primary btn-sm" onClick={openNew}>
            {t.actions.newSubsystem}
          </button>
        )}
      </div>

      <div className="subsystem-grid">
        {subsystems.map((s) => {
          const gapText = locale === "en" ? s.gaps_en || s.gaps : s.gaps || s.gaps_en;
          return (
            <div key={s.key} className="sub-card">
              <div className="sub-head">
                <div>
                  <h3>{pickName(s.name, s.name_en, s.key)}</h3>
                  <div className="muted">
                    <code>{s.key}</code> · {s.area}
                  </div>
                </div>
                <Badge group="subsystem_status" value={s.status} />
              </div>
              <div>
                <div className="bar-row-head">
                  <span className="muted">{t.subsystems.completion}</span>
                  <strong>{s.completion_pct}%</strong>
                </div>
                <div className="progress-track">
                  <div className="progress-fill" style={{ width: `${s.completion_pct}%` }} />
                </div>
              </div>
              <div className="sub-checks">
                <span>
                  {t.events.humanReview}: {s.human_reviewed ? `✅ ${t.events.passed}` : `⬜ ${t.events.pending}`}
                </span>
                <span>
                  {t.events.humanPlaytest}: {s.human_playtested ? `✅ ${t.events.passed}` : `⬜ ${t.events.pending}`}
                </span>
              </div>
              <div className="muted">
                <strong>{t.subsystems.gaps}:</strong> {gapText || t.events.none}
              </div>
              <div className="lock-pills">
                {s.owner_files.map((f) => (
                  <span key={f} className="lock-pill">
                    {f}
                  </span>
                ))}
              </div>
              <div className="sub-footer">
                <span className="muted">{s.updated_at}</span>
                {canEdit && (
                  <button
                    className="btn btn-sm btn-ghost"
                    onClick={() => {
                      setIsNew(false);
                      setEditing(s);
                    }}
                  >
                    {t.actions.edit}
                  </button>
                )}
              </div>
            </div>
          );
        })}
      </div>

      {editing && (
        <>
          <div className="backdrop" onClick={() => setEditing(null)} />
          <div className="modal">
            <div className="modal-header">
              <h3>{isNew ? t.actions.newSubsystem : pickName(editing.name, editing.name_en, editing.key)}</h3>
              <button className="btn btn-sm btn-ghost" onClick={() => setEditing(null)}>
                {t.actions.close}
              </button>
            </div>
            <div className="modal-body">
              <div className="form-grid">
                <label>
                  Key
                  <input
                    type="text"
                    disabled={!isNew}
                    value={editing.key}
                    onChange={(e) => setEditing({ ...editing, key: e.target.value })}
                  />
                </label>
                <label>
                  Area
                  <input
                    type="text"
                    value={editing.area}
                    onChange={(e) => setEditing({ ...editing, area: e.target.value })}
                  />
                </label>
                <label>
                  Name (ZH)
                  <input
                    type="text"
                    value={editing.name}
                    onChange={(e) => setEditing({ ...editing, name: e.target.value })}
                  />
                </label>
                <label>
                  Name (EN)
                  <input
                    type="text"
                    value={editing.name_en}
                    onChange={(e) => setEditing({ ...editing, name_en: e.target.value })}
                  />
                </label>
                <label>
                  Status
                  <select
                    value={editing.status}
                    onChange={(e) => setEditing({ ...editing, status: e.target.value })}
                  >
                    {Object.keys(t.enums.subsystem_status).map((k) => (
                      <option key={k} value={k}>
                        {enumLabel("subsystem_status", k)}
                      </option>
                    ))}
                  </select>
                </label>
                <label>
                  {t.subsystems.completion} (%)
                  <input
                    type="number"
                    min={0}
                    max={100}
                    value={editing.completion_pct}
                    onChange={(e) => setEditing({ ...editing, completion_pct: Number(e.target.value) })}
                  />
                </label>
              </div>
              <div className="lock-pills" style={{ marginBottom: 12, gap: 12 }}>
                <label className="checkbox-label">
                  <input
                    type="checkbox"
                    checked={editing.human_reviewed}
                    onChange={(e) => setEditing({ ...editing, human_reviewed: e.target.checked })}
                  />
                  {t.events.humanReview}
                </label>
                <label className="checkbox-label">
                  <input
                    type="checkbox"
                    checked={editing.human_playtested}
                    onChange={(e) => setEditing({ ...editing, human_playtested: e.target.checked })}
                  />
                  {t.events.humanPlaytest}
                </label>
              </div>
              <label className="full-label">
                Gaps (ZH)
                <textarea
                  rows={2}
                  value={editing.gaps}
                  onChange={(e) => setEditing({ ...editing, gaps: e.target.value })}
                />
              </label>
              <label className="full-label">
                Gaps (EN)
                <textarea
                  rows={2}
                  value={editing.gaps_en}
                  onChange={(e) => setEditing({ ...editing, gaps_en: e.target.value })}
                />
              </label>
              <div className="drawer-actions">
                <button className="btn btn-primary" onClick={save}>
                  {t.actions.save}
                </button>
              </div>
            </div>
          </div>
        </>
      )}
    </>
  );
}
