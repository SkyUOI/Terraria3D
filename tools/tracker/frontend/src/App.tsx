import { useCallback, useEffect, useState } from "react";
import { apiRequest } from "./api";
import { AuthModal } from "./components/AuthModal";
import { useI18n } from "./i18n";
import { ApiLogsPage } from "./pages/ApiLogsPage";
import { EventsPage } from "./pages/EventsPage";
import { ItemsPage } from "./pages/ItemsPage";
import { NpcsPage } from "./pages/NpcsPage";
import { OverviewPage } from "./pages/OverviewPage";
import { ReviewsPage } from "./pages/ReviewsPage";
import { SubsystemsPage } from "./pages/SubsystemsPage";
import { TasksPage } from "./pages/TasksPage";
import type { AuthState, FacetsData, GitStatus } from "./types";

type TabId = "overview" | "items" | "npcs" | "events" | "subsystems" | "reviews" | "tasks" | "api";

const DEFAULT_AUTH: AuthState = {
  authenticated: false,
  user_id: null,
  owner_name: "",
  role: "public",
  auth_required: true,
  public_mode: false,
};

export function App() {
  const { locale, setLocale, t } = useI18n();
  const [tab, setTab] = useState<TabId>("overview");
  const [auth, setAuth] = useState<AuthState>(DEFAULT_AUTH);
  const [facets, setFacets] = useState<FacetsData | null>(null);
  const [gitStatus, setGitStatus] = useState<GitStatus | null>(null);
  const [showAuth, setShowAuth] = useState(false);
  const [refreshKey, setRefreshKey] = useState(0);
  const [toast, setToast] = useState<{ msg: string; isError: boolean } | null>(null);

  const notify = useCallback((msg: string, isError = false) => {
    setToast({ msg, isError });
  }, []);

  useEffect(() => {
    if (!toast) return;
    const timer = setTimeout(() => setToast(null), 3200);
    return () => clearTimeout(timer);
  }, [toast]);

  const loadAuth = useCallback(async () => {
    const me = await apiRequest<AuthState>("/api/auth/me");
    setAuth(me);
  }, []);

  const loadFacets = useCallback(async () => {
    const f = await apiRequest<FacetsData>("/api/items/facets");
    setFacets(f);
  }, []);

  useEffect(() => {
    loadAuth().catch((e) => notify((e as Error).message, true));
    loadFacets().catch((e) => notify((e as Error).message, true));
    apiRequest<GitStatus>("/api/git/status").then(setGitStatus).catch(() => {});
  }, [loadAuth, loadFacets, notify]);

  const isAdmin = auth.role === "admin";

  const handleGitPull = async () => {
    try {
      notify(locale === "zh" ? "正在拉取 Git 最新代码并同步..." : "Pulling Git & syncing...");
      const res = await apiRequest<{ commit: string; updated: boolean; error?: string }>("/api/git/pull", {
        method: "POST",
        body: JSON.stringify({ force_sync: true }),
      });
      if (res.error) {
        notify(res.error, true);
      } else {
        notify(`Git @ ${res.commit} (${res.updated ? "updated" : "synced"})`);
      }
      apiRequest<GitStatus>("/api/git/status").then(setGitStatus).catch(() => {});
      await loadFacets();
      setRefreshKey((k) => k + 1);
    } catch (e) {
      notify((e as Error).message, true);
    }
  };

  const handleSync = async () => {
    try {
      const res = await apiRequest<{ total: number; npcs?: { total: number }; events_scanned?: number }>(
        "/api/sync",
        { method: "POST", body: "{}" }
      );
      notify(`Sync: ${res.total} items · ${res.npcs?.total || 0} NPCs · ${res.events_scanned || 0} events`);
      await loadFacets();
      setRefreshKey((k) => k + 1);
    } catch (e) {
      notify((e as Error).message, true);
    }
  };

  const tabs: Array<[TabId, string]> = [
    ["overview", t.tabs.overview],
    ["items", t.tabs.items],
    ["npcs", t.tabs.npcs],
    ["events", t.tabs.events],
    ["subsystems", t.tabs.subsystems],
    ["reviews", t.tabs.reviews],
    ["tasks", t.tabs.tasks],
    ["api", t.tabs.api],
  ];

  return (
    <>
      <header className="topbar">
        <div className="brand">
          <span className="brand-dot" />
          <div>
            <h1>{t.brandTitle}</h1>
            <p className="subtitle">{t.brandSubtitle}</p>
          </div>
        </div>

        <nav className="tabs">
          {tabs.map(([id, label]) => (
            <button
              key={id}
              className={`tab ${tab === id ? "active" : ""}`}
              onClick={() => setTab(id)}
            >
              {label}
            </button>
          ))}
        </nav>

        <div className="topbar-actions">
          <div className="lang-switch" aria-label="Language">
            <button className={locale === "zh" ? "active" : ""} onClick={() => setLocale("zh")}>
              中文
            </button>
            <button className={locale === "en" ? "active" : ""} onClick={() => setLocale("en")}>
              EN
            </button>
          </div>

          {gitStatus?.commit && (
            <span className="muted" title={`${gitStatus.branch} @ ${gitStatus.commit}`}>
              <code>{gitStatus.branch}@{gitStatus.commit}</code>
            </span>
          )}

          {isAdmin && (
            <>
              <button className="btn btn-primary btn-sm" onClick={handleSync}>
                {t.actions.syncRepo}
              </button>
              <button className="btn btn-ghost btn-sm" onClick={handleGitPull}>
                {locale === "zh" ? "拉取 Git 同步" : "Git Pull"}
              </button>
            </>
          )}

          <button className="btn btn-sm" onClick={() => setShowAuth(true)}>
            {auth.authenticated ? `${auth.owner_name} (${t.auth.roleBadge[auth.role]})` : t.actions.signIn}
          </button>
        </div>
      </header>

      {auth.auth_required && !auth.authenticated && (
        <div className="readonly-banner">
          <span>{t.auth.readonlyBanner}</span>
          <button className="btn btn-sm btn-primary" onClick={() => setShowAuth(true)}>
            {t.actions.signIn}
          </button>
        </div>
      )}

      <main className="container">
        {tab === "overview" && <OverviewPage auth={auth} refreshKey={refreshKey} notify={notify} />}
        {tab === "items" && <ItemsPage facets={facets} auth={auth} refreshKey={refreshKey} notify={notify} />}
        {tab === "npcs" && <NpcsPage facets={facets} auth={auth} refreshKey={refreshKey} notify={notify} />}
        {tab === "events" && <EventsPage auth={auth} refreshKey={refreshKey} notify={notify} />}
        {tab === "subsystems" && <SubsystemsPage auth={auth} refreshKey={refreshKey} notify={notify} />}
        {tab === "reviews" && <ReviewsPage auth={auth} refreshKey={refreshKey} notify={notify} />}
        {tab === "tasks" && <TasksPage auth={auth} refreshKey={refreshKey} notify={notify} />}
        {tab === "api" && <ApiLogsPage refreshKey={refreshKey} notify={notify} />}
      </main>

      {showAuth && (
        <AuthModal
          auth={auth}
          onClose={() => setShowAuth(false)}
          onAuthChanged={async () => {
            await loadAuth();
            setRefreshKey((k) => k + 1);
          }}
          notify={notify}
        />
      )}

      {toast && <div className={`toast ${toast.isError ? "error" : ""}`}>{toast.msg}</div>}
    </>
  );
}
