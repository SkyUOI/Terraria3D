import { useEffect, useState } from "react";
import { apiRequest, getStoredToken, setStoredToken } from "../api";
import { useI18n } from "../i18n";
import type { ApiTokenInfo, AuthState } from "../types";

interface Props {
  auth: AuthState;
  onClose: () => void;
  onAuthChanged: () => Promise<void>;
  notify: (msg: string, isError?: boolean) => void;
}

export function AuthModal({ auth, onClose, onAuthChanged, notify }: Props) {
  const { t } = useI18n();
  const [tokenInput, setTokenInput] = useState(getStoredToken());
  const [tokens, setTokens] = useState<ApiTokenInfo[]>([]);
  const [ownerName, setOwnerName] = useState("");
  const [role, setRole] = useState<"contributor" | "reviewer" | "admin">("contributor");
  const [createdSecret, setCreatedSecret] = useState("");

  const isAdmin = auth.role === "admin";

  const loadTokens = async () => {
    if (!isAdmin) return;
    try {
      const res = await apiRequest<{ tokens: ApiTokenInfo[] }>("/api/auth/tokens");
      setTokens(res.tokens);
    } catch {
      // ignore if not authorized yet
    }
  };

  useEffect(() => {
    loadTokens();
  }, [isAdmin]);

  const handleApply = async () => {
    setStoredToken(tokenInput);
    await onAuthChanged();
    notify(t.auth.currentIdentity);
  };

  const handleClear = async () => {
    setTokenInput("");
    setStoredToken("");
    await onAuthChanged();
  };

  const handleIssue = async () => {
    if (!ownerName.trim()) return;
    try {
      const created = await apiRequest<ApiTokenInfo>("/api/auth/tokens", {
        method: "POST",
        body: JSON.stringify({ owner_name: ownerName.trim(), role }),
      });
      setCreatedSecret(created.token || "");
      setOwnerName("");
      await loadTokens();
      notify(`${t.actions.issueToken}: ${created.owner_name}`);
    } catch (e) {
      notify((e as Error).message, true);
    }
  };

  const handleRevoke = async (id: number) => {
    try {
      await apiRequest(`/api/auth/tokens/${id}/revoke`, { method: "POST", body: "{}" });
      await loadTokens();
      notify(`Token #${id} ${t.auth.revoked}`);
    } catch (e) {
      notify((e as Error).message, true);
    }
  };

  return (
    <>
      <div className="backdrop" onClick={onClose} />
      <div className="modal">
        <div className="modal-header">
          <h3>{t.auth.modalTitle}</h3>
          <button className="btn btn-sm btn-ghost" onClick={onClose}>
            {t.actions.close}
          </button>
        </div>
        <div className="modal-body">
          <div className="fact-box">
            <div className="fact-row">
              <strong>{t.auth.currentIdentity}:</strong>{" "}
              <code>{auth.owner_name || "-"}</code> ·{" "}
              <span className="badge b-blue">{t.auth.roleBadge[auth.role]}</span> ·{" "}
              <span className="muted">
                {auth.auth_required ? t.auth.publicReadonly : t.auth.localOpen}
              </span>
            </div>
          </div>

          <label className="full-label">
            {t.auth.tokenInputLabel}
            <input
              type="password"
              value={tokenInput}
              onChange={(e) => setTokenInput(e.target.value)}
              placeholder={t.auth.tokenPlaceholder}
            />
          </label>
          <div className="drawer-actions">
            <button className="btn btn-primary" onClick={handleApply}>
              {t.auth.applyToken}
            </button>
            <button className="btn btn-ghost" onClick={handleClear}>
              {t.auth.clearToken}
            </button>
          </div>

          {isAdmin && (
            <div className="related-box">
              <h4 style={{ margin: "0 0 10px" }}>{t.auth.tokenMgmtTitle}</h4>
              <div className="form-grid">
                <label>
                  {t.auth.ownerName}
                  <input
                    type="text"
                    value={ownerName}
                    onChange={(e) => setOwnerName(e.target.value)}
                    placeholder="Codex-1 / Alice"
                  />
                </label>
                <label>
                  {t.auth.role}
                  <select
                    value={role}
                    onChange={(e) => setRole(e.target.value as "contributor" | "reviewer" | "admin")}
                  >
                    <option value="contributor">{t.auth.roleBadge.contributor}</option>
                    <option value="reviewer">{t.auth.roleBadge.reviewer}</option>
                    <option value="admin">{t.auth.roleBadge.admin}</option>
                  </select>
                </label>
              </div>
              <button className="btn btn-success btn-sm" onClick={handleIssue}>
                {t.actions.issueToken}
              </button>

              {createdSecret && (
                <div className="secret-box">
                  <div className="muted" style={{ marginBottom: 4 }}>
                    {t.auth.createdSecretTip}
                  </div>
                  <code>{createdSecret}</code>
                </div>
              )}

              <div className="activity-list" style={{ marginTop: 12, maxHeight: 220 }}>
                {tokens.length === 0 ? (
                  <div className="muted">{t.auth.noTokens}</div>
                ) : (
                  tokens.map((tk) => (
                    <div
                      key={tk.id}
                      className="activity-row"
                      style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}
                    >
                      <div>
                        <strong>{tk.owner_name}</strong> · <code>{tk.token_prefix}...</code> ·{" "}
                        <span className={`badge ${tk.revoked ? "b-red" : "b-green"}`}>
                          {tk.revoked ? t.auth.revoked : t.auth.roleBadge[tk.role]}
                        </span>
                        <div className="muted">
                          {t.auth.lastUsed}: {tk.last_used_at || "-"}
                        </div>
                      </div>
                      {!tk.revoked && (
                        <button className="btn btn-sm btn-danger" onClick={() => handleRevoke(tk.id)}>
                          {t.actions.revoke}
                        </button>
                      )}
                    </div>
                  ))
                )}
              </div>
            </div>
          )}
        </div>
      </div>
    </>
  );
}
