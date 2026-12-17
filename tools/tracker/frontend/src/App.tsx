import { useCallback, useEffect, useState } from "react";
import { apiRequest } from "./api";
import { AuthModal } from "./components/AuthModal";
import { useI18n } from "./i18n";
import { ApiLogsPage } from "./pages/ApiLogsPage";
import { EventsPage } from "./pages/EventsPage";
import { GITHUB_URL, HomePage } from "./pages/HomePage";
import { ItemsPage } from "./pages/ItemsPage";
import { NpcsPage } from "./pages/NpcsPage";
import { OverviewPage } from "./pages/OverviewPage";
import { ReviewsPage } from "./pages/ReviewsPage";
import { SubsystemsPage } from "./pages/SubsystemsPage";
import { TasksPage } from "./pages/TasksPage";
import type { AuthState, FacetsData, GitStatus } from "./types";

type Section = "home" | "tracker";
type TabId = "overview" | "items" | "npcs" | "events" | "subsystems" | "reviews" | "tasks" | "api";

const VALID_TABS = new Set<TabId>([
  "overview",
  "items",
  "npcs",
  "events",
  "subsystems",
  "reviews",
  "tasks",
  "api",
]);

function readRouteFromLocation(): { section: Section; tab: TabId } {
  const path = window.location.pathname.replace(/\/+$/, "") || "/";
  const qs = new URLSearchParams(window.location.search);
  const rawTab = (qs.get("tab") || "overview") as TabId;
  const tab: TabId = VALID_TABS.has(rawTab) ? rawTab : "overview";
  const section: Section = path.startsWith("/tracker") ? "tracker" : "home";
  return { section, tab };
}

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
  const initial = readRouteFromLocation();
  const [section, setSection] = useState<Section>(initial.section);
  const [tab, setTab] = useState<TabId>(initial.tab);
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

  const navigate = useCallback((nextSection: Section, nextTab?: TabId) => {
    const resolvedTab = nextTab || "overview";
    setSection(nextSection);
    if (nextTab) setTab(resolvedTab);
    const nextUrl =
      nextSection === "home"
        ? "/"
        : resolvedTab === "overview"
          ? "/tracker"
          : `/tracker?tab=${resolvedTab}`;
    if (window.location.pathname + window.location.search !== nextUrl) {
      window.history.pushState({}, "", nextUrl);
    }
    window.scrollTo({ top: 0, behavior: "smooth" });
  }, []);

  useEffect(() => {
    const onPop = () => {
      const r = readRouteFromLocation();
      setSection(r.section);
      setTab(r.tab);
    };
    window.addEventListener("popstate", onPop);
    return () => window.removeEventListener("popstate", onPop);
  }, []);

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
      <header className={`topbar ${section === "home" ? "topbar-home" : ""}`}>
        <div
          className="brand"
          style={{ cursor: "pointer" }}
          onClick={() => navigate("home")}
        >
          <img
            src="/api/assets/brand-logo"
            alt="Terraria3D"
            className="brand-logo-img"
            onError={(e) => {
              (e.currentTarget as HTMLImageElement).style.display = "none";
            }}
          />
          <div>
            <h1>Terraria3D</h1>
            {section === "tracker" && (
              <p className="subtitle">
                {locale === "zh" ? "1.4.8.5 进度追踪与多 Agent 协同台" : "1.4.8.5 Progress & Multi-Agent Tracker"}
              </p>
            )}
          </div>
        </div>

        {/* Dual-Entry Primary Navigation */}
        <nav className="primary-nav" aria-label="Primary">
          <button
            className={`primary-nav-btn ${section === "home" ? "active" : ""}`}
            onClick={() => navigate("home")}
          >
            {locale === "zh" ? "官网首页" : "Home"}
          </button>
          <button
            className={`primary-nav-btn ${section === "tracker" ? "active" : ""}`}
            onClick={() => navigate("tracker", tab)}
          >
            {locale === "zh" ? "实时进度追踪台" : "Progress Tracker"}
          </button>
          <a
            className="primary-nav-btn"
            href={GITHUB_URL}
            target="_blank"
            rel="noreferrer"
          >
            GitHub ↗
          </a>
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

          {section === "tracker" && gitStatus?.commit && (
            <span className="muted" title={`${gitStatus.branch} @ ${gitStatus.commit}`}>
              <code>{gitStatus.branch}@{gitStatus.commit}</code>
            </span>
          )}

          {section === "tracker" && isAdmin && (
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

      {/* Tracker Sub-Navigation */}
      {section === "tracker" && (
        <div className="subnav-bar">
          <nav className="tabs">
            {tabs.map(([id, label]) => (
              <button
                key={id}
                className={`tab ${tab === id ? "active" : ""}`}
                onClick={() => navigate("tracker", id)}
              >
                {label}
              </button>
            ))}
          </nav>
        </div>
      )}

      {section === "tracker" && auth.auth_required && !auth.authenticated && (
        <div className="readonly-banner">
          <span>{t.auth.readonlyBanner}</span>
          <button className="btn btn-sm btn-primary" onClick={() => setShowAuth(true)}>
            {t.actions.signIn}
          </button>
        </div>
      )}

      {section === "home" ? (
        <HomePage
          onOpenTracker={(targetTab) => {
            const next = (targetTab && VALID_TABS.has(targetTab as TabId) ? targetTab : "overview") as TabId;
            navigate("tracker", next);
          }}
          onOpenAuth={() => setShowAuth(true)}
        />
      ) : (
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
      )}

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
