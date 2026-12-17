import { useEffect, useState } from "react";
import { apiRequest } from "../api";
import { Badge } from "../components/Badge";
import { ItemDrawer } from "../components/ItemDrawer";
import { useI18n } from "../i18n";
import type { AuthState, FacetsData, ItemRecord } from "../types";

export function ItemsPage({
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
  const [category, setCategory] = useState("");
  const [inGame, setInGame] = useState("");
  const [code, setCode] = useState("");
  const [model, setModel] = useState("");
  const [review, setReview] = useState("");
  const [playtest, setPlaytest] = useState("");
  const [regOnly, setRegOnly] = useState(false);
  const [meshOnly, setMeshOnly] = useState(false);
  const [page, setPage] = useState(0);
  const [total, setTotal] = useState(0);
  const [items, setItems] = useState<ItemRecord[]>([]);
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const limit = 50;

  const load = async () => {
    const params = new URLSearchParams({ limit: String(limit), offset: String(page * limit) });
    if (q.trim()) params.set("q", q.trim());
    if (category) params.set("category", category);
    if (inGame) params.set("in_game_status", inGame);
    if (code) params.set("code_status", code);
    if (model) params.set("model_status", model);
    if (review) params.set("human_review_status", review);
    if (playtest) params.set("human_playtest_status", playtest);
    if (regOnly) params.set("registered_only", "1");
    if (meshOnly) params.set("has_mesh_only", "1");
    const res = await apiRequest<{ total: number; items: ItemRecord[] }>(`/api/items?${params}`);
    setTotal(res.total);
    setItems(res.items);
  };

  useEffect(() => {
    const timer = setTimeout(() => {
      load().catch((e) => notify((e as Error).message, true));
    }, 150);
    return () => clearTimeout(timer);
  }, [q, category, inGame, code, model, review, playtest, regOnly, meshOnly, page, refreshKey]);

  const totalPages = Math.max(1, Math.ceil(total / limit));

  const reset = () => {
    setQ("");
    setCategory("");
    setInGame("");
    setCode("");
    setModel("");
    setReview("");
    setPlaytest("");
    setRegOnly(false);
    setMeshOnly(false);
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
          placeholder={t.items.searchPlaceholder}
        />
        <select
          value={category}
          onChange={(e) => {
            setCategory(e.target.value);
            setPage(0);
          }}
        >
          <option value="">{t.items.allCategories}</option>
          {facets?.categories.map((c) => (
            <option key={c.name} value={c.name}>
              {c.name} ({c.count})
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
          <option value="">{t.items.cols.inGame}: *</option>
          {facets?.enums.in_game_status.map((v) => (
            <option key={v} value={v}>
              {enumLabel("in_game_status", v)}
            </option>
          ))}
        </select>
        <select
          value={code}
          onChange={(e) => {
            setCode(e.target.value);
            setPage(0);
          }}
        >
          <option value="">{t.items.cols.code}: *</option>
          {facets?.enums.code_status.map((v) => (
            <option key={v} value={v}>
              {enumLabel("code_status", v)}
            </option>
          ))}
        </select>
        <select
          value={model}
          onChange={(e) => {
            setModel(e.target.value);
            setPage(0);
          }}
        >
          <option value="">{t.items.cols.model}: *</option>
          {facets?.enums.model_status.map((v) => (
            <option key={v} value={v}>
              {enumLabel("model_status", v)}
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
          <option value="">{t.items.cols.review}: *</option>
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
          <option value="">{t.items.cols.playtest}: *</option>
          {facets?.enums.human_playtest_status.map((v) => (
            <option key={v} value={v}>
              {enumLabel("human_playtest_status", v)}
            </option>
          ))}
        </select>
        <label className="checkbox-label">
          <input
            type="checkbox"
            checked={regOnly}
            onChange={(e) => {
              setRegOnly(e.target.checked);
              setPage(0);
            }}
          />
          {t.items.onlyRegistered}
        </label>
        <label className="checkbox-label">
          <input
            type="checkbox"
            checked={meshOnly}
            onChange={(e) => {
              setMeshOnly(e.target.checked);
              setPage(0);
            }}
          />
          {t.items.onlyMesh}
        </label>
        <button className="btn btn-sm btn-ghost" onClick={reset}>
          {t.actions.reset}
        </button>
      </div>

      <div className="card">
        <div className="table-meta">
          <span className="muted">{t.items.matchedCount.replace("{n}", String(total))}</span>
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
                <th>{t.items.cols.icon}</th>
                <th>{t.items.cols.id}</th>
                <th>{t.items.cols.name}</th>
                <th>{t.items.cols.category}</th>
                <th>{t.items.cols.inGame}</th>
                <th>{t.items.cols.code}</th>
                <th>{t.items.cols.model}</th>
                <th>{t.items.cols.review}</th>
                <th>{t.items.cols.playtest}</th>
                <th>{t.items.cols.refs}</th>
              </tr>
            </thead>
            <tbody>
              {items.length === 0 ? (
                <tr>
                  <td colSpan={10} className="muted" style={{ textAlign: "center", padding: 24 }}>
                    {t.items.empty}
                  </td>
                </tr>
              ) : (
                items.map((it) => (
                  <tr key={it.id} onClick={() => setSelectedId(it.id)}>
                    <td>
                      <img
                        className="item-icon"
                        src={`/api/assets/item-icon/${it.id}`}
                        loading="lazy"
                        alt=""
                        onError={(e) => {
                          (e.currentTarget as HTMLImageElement).style.opacity = "0.15";
                        }}
                      />
                    </td>
                    <td>
                      <code>#{it.id}</code>
                    </td>
                    <td>
                      <strong>{pickName(it.zh_name, it.en_name, it.internal_name)}</strong>
                      <div className="muted">{it.internal_name}</div>
                    </td>
                    <td>{it.category}</td>
                    <td>
                      <Badge group="in_game_status" value={it.in_game_status} />
                    </td>
                    <td>
                      <Badge group="code_status" value={it.code_status} />
                    </td>
                    <td>
                      <Badge group="model_status" value={it.model_status} />
                    </td>
                    <td>
                      <Badge group="human_review_status" value={it.human_review_status} />
                    </td>
                    <td>
                      <Badge group="human_playtest_status" value={it.human_playtest_status} />
                    </td>
                    <td className="muted">
                      {it.scanned_code_files.length} / {it.scanned_test_files.length}
                    </td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </div>

      {selectedId !== null && facets && (
        <ItemDrawer
          itemId={selectedId}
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
