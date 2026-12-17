import { useEffect, useState } from "react";
import { apiRequest, getStoredToken, setStoredToken } from "../api";
import { useI18n } from "../i18n";
import type { ApiTokenInfo, AuthState, UserRecord } from "../types";

interface Props {
  auth: AuthState;
  onClose: () => void;
  onAuthChanged: () => Promise<void>;
  notify: (msg: string, isError?: boolean) => void;
}

type ModalTab = "login" | "register" | "token_login" | "my_tokens" | "users";

export function AuthModal({ auth, onClose, onAuthChanged, notify }: Props) {
  const { t, locale } = useI18n();
  const isAdmin = auth.role === "admin";
  const canManageTokens = auth.role === "contributor" || auth.role === "reviewer" || auth.role === "admin";

  const [tab, setTab] = useState<ModalTab>(auth.authenticated && canManageTokens ? "my_tokens" : "login");
  const [username, setUsername] = useState("");
  const [password, setPassword] = useState("");
  const [displayName, setDisplayName] = useState("");
  const [tokenInput, setTokenInput] = useState(getStoredToken());

  const [tokens, setTokens] = useState<ApiTokenInfo[]>([]);
  const [newTokenOwner, setNewTokenOwner] = useState(auth.owner_name || "");
  const [newTokenRole, setNewTokenRole] = useState<"contributor" | "reviewer" | "admin">("contributor");
  const [createdSecret, setCreatedSecret] = useState("");

  const [users, setUsers] = useState<UserRecord[]>([]);

  const loadTokens = async () => {
    if (!canManageTokens) return;
    try {
      const res = await apiRequest<{ tokens: ApiTokenInfo[] }>("/api/auth/tokens");
      setTokens(res.tokens);
    } catch {
      // ignore
    }
  };

  const loadUsers = async () => {
    if (!isAdmin) return;
    try {
      const res = await apiRequest<{ users: UserRecord[] }>("/api/users");
      setUsers(res.users);
    } catch {
      // ignore
    }
  };

  useEffect(() => {
    loadTokens();
    loadUsers();
  }, [canManageTokens, isAdmin]);

  const handleLogin = async () => {
    try {
      const res = await apiRequest<{ user: UserRecord; session_token: string }>("/api/auth/login", {
        method: "POST",
        body: JSON.stringify({ username, password }),
      });
      setStoredToken(res.session_token);
      await onAuthChanged();
      notify(`${locale === "zh" ? "欢迎回来" : "Welcome back"}, ${res.user.display_name}`);
      onClose();
    } catch (e) {
      notify((e as Error).message, true);
    }
  };

  const handleRegister = async () => {
    try {
      const res = await apiRequest<{ user: UserRecord; session_token: string }>("/api/auth/register", {
        method: "POST",
        body: JSON.stringify({ username, password, display_name: displayName }),
      });
      setStoredToken(res.session_token);
      await onAuthChanged();
      notify(`${locale === "zh" ? "注册成功" : "Registered"}, ${res.user.display_name}`);
      onClose();
    } catch (e) {
      notify((e as Error).message, true);
    }
  };

  const handleLogout = async () => {
    try {
      await apiRequest("/api/auth/logout", { method: "POST", body: "{}" });
    } catch {
      // ignore
    }
    setStoredToken("");
    setTokenInput("");
    await onAuthChanged();
    notify(locale === "zh" ? "已退出登录" : "Signed out");
  };

  const handleApplyToken = async () => {
    setStoredToken(tokenInput);
    await onAuthChanged();
    notify(t.auth.currentIdentity);
  };

  const handleIssueToken = async () => {
    try {
      const created = await apiRequest<ApiTokenInfo>("/api/auth/tokens", {
        method: "POST",
        body: JSON.stringify({
          owner_name: isAdmin ? newTokenOwner.trim() || auth.owner_name : auth.owner_name,
          role: newTokenRole,
        }),
      });
      setCreatedSecret(created.token || "");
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

  const handleUpdateUser = async (uid: number, patch: { role?: string; is_banned?: boolean }) => {
    try {
      await apiRequest(`/api/users/${uid}`, { method: "PATCH", body: JSON.stringify(patch) });
      await loadUsers();
      notify(locale === "zh" ? `用户 #${uid} 已更新` : `User #${uid} updated`);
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
          <div className="fact-box" style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
            <div>
              <strong>{t.auth.currentIdentity}:</strong> <code>{auth.owner_name || "-"}</code> ·{" "}
              <span className="badge b-blue">{t.auth.roleBadge[auth.role]}</span>
            </div>
            {auth.authenticated && auth.auth_via !== "local_open" && (
              <button className="btn btn-sm btn-ghost" onClick={handleLogout}>
                {t.actions.signOut}
              </button>
            )}
          </div>

          <div className="tab-pills">
            <button className={`btn btn-sm ${tab === "login" ? "btn-primary" : "btn-ghost"}`} onClick={() => setTab("login")}>
              {locale === "zh" ? "账号登录" : "Sign In"}
            </button>
            {auth.allow_registration !== false && (
              <button className={`btn btn-sm ${tab === "register" ? "btn-primary" : "btn-ghost"}`} onClick={() => setTab("register")}>
                {locale === "zh" ? "注册账号" : "Register"}
              </button>
            )}
            <button className={`btn btn-sm ${tab === "token_login" ? "btn-primary" : "btn-ghost"}`} onClick={() => setTab("token_login")}>
              Token
            </button>
            {canManageTokens && (
              <button className={`btn btn-sm ${tab === "my_tokens" ? "btn-primary" : "btn-ghost"}`} onClick={() => setTab("my_tokens")}>
                {locale === "zh" ? "Agent API 凭证" : "API Tokens"}
              </button>
            )}
            {isAdmin && (
              <button className={`btn btn-sm ${tab === "users" ? "btn-primary" : "btn-ghost"}`} onClick={() => setTab("users")}>
                {locale === "zh" ? `用户管理 (${users.length})` : `Users (${users.length})`}
              </button>
            )}
          </div>

          {tab === "login" && (
            <>
              <label className="full-label">
                {locale === "zh" ? "用户名" : "Username"}
                <input type="text" value={username} onChange={(e) => setUsername(e.target.value)} />
              </label>
              <label className="full-label">
                {locale === "zh" ? "密码" : "Password"}
                <input type="password" value={password} onChange={(e) => setPassword(e.target.value)} />
              </label>
              <button className="btn btn-primary" onClick={handleLogin}>
                {locale === "zh" ? "登录" : "Sign In"}
              </button>
            </>
          )}

          {tab === "register" && (
            <>
              <label className="full-label">
                {locale === "zh" ? "用户名 (3-32位字母/数字/_)" : "Username (3-32 chars)"}
                <input type="text" value={username} onChange={(e) => setUsername(e.target.value)} />
              </label>
              <label className="full-label">
                {locale === "zh" ? "显示昵称（可选）" : "Display Name (optional)"}
                <input type="text" value={displayName} onChange={(e) => setDisplayName(e.target.value)} />
              </label>
              <label className="full-label">
                {locale === "zh" ? "密码（至少 6 位）" : "Password (min 6 chars)"}
                <input type="password" value={password} onChange={(e) => setPassword(e.target.value)} />
              </label>
              <button className="btn btn-success" onClick={handleRegister}>
                {locale === "zh" ? "注册并登录（社区成员）" : "Register as Member"}
              </button>
            </>
          )}

          {tab === "token_login" && (
            <>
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
                <button className="btn btn-primary" onClick={handleApplyToken}>
                  {t.auth.applyToken}
                </button>
                <button className="btn btn-ghost" onClick={handleLogout}>
                  {t.auth.clearToken}
                </button>
              </div>
            </>
          )}

          {tab === "my_tokens" && canManageTokens && (
            <div>
              <div className="form-grid">
                <label>
                  {t.auth.ownerName}
                  <input
                    type="text"
                    disabled={!isAdmin}
                    value={isAdmin ? newTokenOwner : auth.owner_name}
                    onChange={(e) => setNewTokenOwner(e.target.value)}
                    placeholder="Codex-1 / Alice"
                  />
                </label>
                <label>
                  {t.auth.role}
                  <select
                    value={newTokenRole}
                    onChange={(e) => setNewTokenRole(e.target.value as "contributor" | "reviewer" | "admin")}
                  >
                    <option value="contributor">{t.auth.roleBadge.contributor}</option>
                    {(auth.role === "reviewer" || isAdmin) && (
                      <option value="reviewer">{t.auth.roleBadge.reviewer}</option>
                    )}
                    {isAdmin && <option value="admin">{t.auth.roleBadge.admin}</option>}
                  </select>
                </label>
              </div>
              <button className="btn btn-success btn-sm" onClick={handleIssueToken}>
                {t.actions.issueToken}
              </button>

              {createdSecret && (
                <div className="secret-box">
                  <div className="muted" style={{ marginBottom: 4 }}>{t.auth.createdSecretTip}</div>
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
                        <div className="muted">{t.auth.lastUsed}: {tk.last_used_at || "-"}</div>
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

          {tab === "users" && isAdmin && (
            <div className="activity-list" style={{ maxHeight: 340 }}>
              {users.length === 0 ? (
                <div className="muted">{locale === "zh" ? "暂无注册用户" : "No registered users"}</div>
              ) : (
                users.map((u) => (
                  <div
                    key={u.id}
                    className="activity-row"
                    style={{ display: "flex", justifyContent: "space-between", alignItems: "center", gap: 8 }}
                  >
                    <div>
                      <strong>{u.display_name}</strong> <code>@{u.username}</code>{" "}
                      {u.is_banned && <span className="badge b-red">BANNED</span>}
                      <div className="muted">{u.created_at}</div>
                    </div>
                    <div style={{ display: "flex", gap: 6, alignItems: "center" }}>
                      <select
                        value={u.role}
                        onChange={(e) => handleUpdateUser(u.id, { role: e.target.value })}
                      >
                        <option value="member">{t.auth.roleBadge.member}</option>
                        <option value="contributor">{t.auth.roleBadge.contributor}</option>
                        <option value="reviewer">{t.auth.roleBadge.reviewer}</option>
                        <option value="admin">{t.auth.roleBadge.admin}</option>
                      </select>
                      <button
                        className={`btn btn-sm ${u.is_banned ? "btn-success" : "btn-danger"}`}
                        onClick={() => handleUpdateUser(u.id, { is_banned: !u.is_banned })}
                      >
                        {u.is_banned ? (locale === "zh" ? "解封" : "Unban") : (locale === "zh" ? "封禁" : "Ban")}
                      </button>
                    </div>
                  </div>
                ))
              )}
            </div>
          )}
        </div>
      </div>
    </>
  );
}
