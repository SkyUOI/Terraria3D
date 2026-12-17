import { useEffect, useState } from "react";
import { apiRequest } from "../api";
import { Badge } from "../components/Badge";
import { useI18n } from "../i18n";
import type { AuthState, EventRecord } from "../types";

export function EventsPage({
  auth,
  refreshKey,
  notify,
}: {
  auth: AuthState;
  refreshKey: number;
  notify: (msg: string, isError?: boolean) => void;
}) {
  const { t, locale, enumLabel, pickName } = useI18n();
  const [category, setCategory] = useState("");
  const [events, setEvents] = useState<EventRecord[]>([]);
  const [editing, setEditing] = useState<EventRecord | null>(null);
  const [isNew, setIsNew] = useState(false);

  const canEdit = auth.role === "reviewer" || auth.role === "admin";

  const load = async () => {
    const qs = category ? `?category=${encodeURIComponent(category)}` : "";
    const res = await apiRequest<{ events: EventRecord[] }>(`/api/events${qs}`);
    setEvents(res.events);
  };

  useEffect(() => {
    load().catch((e) => notify((e as Error).message, true));
  }, [category, refreshKey]);

  const openNew = () => {
    setIsNew(true);
    setEditing({
      key: "",
      name: "",
      name_en: "",
      category: "special",
      status: "not_started",
      completion_pct: 0,
      has_trigger: false,
      has_enemies: false,
      has_boss: false,
      has_drops: false,
      has_hud: false,
      has_save_sync: false,
      has_multiplayer: false,
      human_reviewed: false,
      human_playtested: false,
      scanned_code_files: [],
      scanned_test_files: [],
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
        await apiRequest("/api/events", { method: "POST", body: JSON.stringify(editing) });
      } else {
        await apiRequest(`/api/events/${encodeURIComponent(editing.key)}`, {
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

  const pill = (ok: boolean, lbl: string) => (
    <span className={`badge ${ok ? "b-green" : "b-gray"}`}>
      {ok ? "✓" : "·"} {lbl}
    </span>
  );

  return (
    <>
      <div className="section-toolbar">
        <div className="toolbar-left">
          <h2>{t.events.title}</h2>
          <select value={category} onChange={(e) => setCategory(e.target.value)}>
            <option value="">{t.events.allCategories}</option>
            {Object.keys(t.enums.event_category).map((k) => (
              <option key={k} value={k}>
                {enumLabel("event_category", k)}
              </option>
            ))}
          </select>
        </div>
        {canEdit && (
          <button className="btn btn-primary btn-sm" onClick={openNew}>
            {t.actions.newEvent}
          </button>
        )}
      </div>

      <div className="subsystem-grid">
        {events.map((ev) => {
          const gapText = locale === "en" ? ev.gaps_en || ev.gaps : ev.gaps || ev.gaps_en;
          return (
            <div key={ev.key} className="sub-card">
              <div className="sub-head">
                <div>
                  <h3>{pickName(ev.name, ev.name_en, ev.key)}</h3>
                  <div className="muted">
                    <code>{ev.key}</code> · <Badge group="event_category" value={ev.category} />
                  </div>
                </div>
                <Badge group="subsystem_status" value={ev.status} />
              </div>
              <div>
                <div className="bar-row-head">
                  <span className="muted">{t.events.completion}</span>
                  <strong>{ev.completion_pct}%</strong>
                </div>
                <div className="progress-track">
                  <div className="progress-fill" style={{ width: `${ev.completion_pct}%` }} />
                </div>
              </div>
              <div className="lock-pills">
                {pill(ev.has_trigger, t.events.checks.trigger)}
                {pill(ev.has_enemies, t.events.checks.enemies)}
                {pill(ev.has_boss, t.events.checks.boss)}
                {pill(ev.has_drops, t.events.checks.drops)}
                {pill(ev.has_hud, t.events.checks.hud)}
                {pill(ev.has_save_sync, t.events.checks.save)}
                {pill(ev.has_multiplayer, t.events.checks.mp)}
              </div>
              <div className="sub-checks">
                <span>
                  {t.events.humanReview}: {ev.human_reviewed ? `✅ ${t.events.passed}` : `⬜ ${t.events.pending}`}
                </span>
                <span>
                  {t.events.humanPlaytest}: {ev.human_playtested ? `✅ ${t.events.passed}` : `⬜ ${t.events.pending}`}
                </span>
              </div>
              <div className="muted">
                <strong>{t.events.scanned}:</strong> {ev.scanned_code_files.length} code / {ev.scanned_test_files.length} tests
              </div>
              <div className="muted">
                <strong>{t.events.gaps}:</strong> {gapText || t.events.none}
              </div>
              <div className="sub-footer">
                <span className="muted">{ev.updated_at}</span>
                {canEdit && (
                  <button
                    className="btn btn-sm btn-ghost"
                    onClick={() => {
                      setIsNew(false);
                      setEditing(ev);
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
              <h3>{isNew ? t.actions.newEvent : pickName(editing.name, editing.name_en, editing.key)}</h3>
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
                  {t.events.completion} (%)
                  <input
                    type="number"
                    min={0}
                    max={100}
                    value={editing.completion_pct}
                    onChange={(e) => setEditing({ ...editing, completion_pct: Number(e.target.value) })}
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
                  Category
                  <select
                    value={editing.category}
                    onChange={(e) => setEditing({ ...editing, category: e.target.value })}
                  >
                    {Object.keys(t.enums.event_category).map((k) => (
                      <option key={k} value={k}>
                        {enumLabel("event_category", k)}
                      </option>
                    ))}
                  </select>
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
              </div>
              <div className="lock-pills" style={{ marginBottom: 12, gap: 10 }}>
                {(
                  [
                    ["has_trigger", t.events.checks.trigger],
                    ["has_enemies", t.events.checks.enemies],
                    ["has_boss", t.events.checks.boss],
                    ["has_drops", t.events.checks.drops],
                    ["has_hud", t.events.checks.hud],
                    ["has_save_sync", t.events.checks.save],
                    ["has_multiplayer", t.events.checks.mp],
                    ["human_reviewed", t.events.humanReview],
                    ["human_playtested", t.events.humanPlaytest],
                  ] as const
                ).map(([field, lbl]) => (
                  <label key={field} className="checkbox-label">
                    <input
                      type="checkbox"
                      checked={editing[field]}
                      onChange={(e) => setEditing({ ...editing, [field]: e.target.checked })}
                    />
                    {lbl}
                  </label>
                ))}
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
