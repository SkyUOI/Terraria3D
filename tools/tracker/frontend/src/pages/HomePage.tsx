import { useEffect, useState } from "react";
import { apiRequest } from "../api";
import { CRAFT_EXHIBITS, Hero3DShowcase } from "../components/Hero3DShowcase";
import { useI18n } from "../i18n";
import type { OverviewData } from "../types";

export const GITHUB_URL = "https://github.com/SkyUOI/Terraria3D";

interface Props {
  onOpenTracker: (tab?: string) => void;
  onOpenAuth: () => void;
}

const SHOWCASE_SCENES = [
  {
    key: "forest",
    image: "/showcase/forest.webp",
    tagZh: "自由视角 3D 世界",
    tagEn: "Free-Camera 3D World",
    titleZh: "阳光、树影与熟悉的城镇起点",
    titleEn: "Sunlit forests, crisp shadows, familiar faces",
    descZh:
      "基于 Godot 4.8 Forward+ 与 16×16×16 Voxel Tools 区块构建，在立体世界中忠实延续泰拉瑞亚的像素密度、轮廓线与昼夜光照。",
    descEn:
      "Built on Godot 4.8 Forward+ and 16×16×16 Voxel Tools chunks, preserving Terraria's unmistakable pixel density, outlines, and natural lighting.",
  },
  {
    key: "dutchman",
    image: "/showcase/dutchman.webp",
    tagZh: "海盗入侵 · 荷兰飞盗船",
    tagEn: "Pirate Invasion · Flying Dutchman",
    titleZh: "原版 1.4.8.5 入侵事件与多部件 Boss",
    titleEn: "Vanilla 1.4.8.5 invasions & multi-part bosses",
    descZh:
      "4 门独立血量荷兰大炮、波次进度 HUD、海盗船长幽灵与完整 1/4000 级掉落表，全部直接对照原版源码复现。",
    descEn:
      "Four destructible cannons, authentic invasion progress HUD, Pirate's Curse spawns, and exact drop tables replicated from vanilla source.",
  },
  {
    key: "pillars",
    image: "/showcase/pillars.webp",
    tagZh: "终局事件 · 天界四柱",
    tagEn: "Endgame · Celestial Pillars",
    titleZh: "从史莱姆王到月亮领主的完整终局线",
    titleEn: "Complete progression from King Slime to Moon Lord",
    descZh:
      "38 个原版 Boss 与多阶段机制已接入游戏，涵盖护盾击破、专属星界敌怪、专家与大师模式难度缩放。",
    descEn:
      "38 vanilla bosses implemented with multi-phase encounters, pillar shields, celestial enemies, and Expert / Master scaling.",
  },
  {
    key: "inventory",
    image: "/showcase/inventory.webp",
    tagZh: "像素校准 UI",
    tagEn: "Pixel-Calibrated UI",
    titleZh: "一上手就会的原版交互与 12 国语言",
    titleEn: "Instant muscle memory & 12 baked locales",
    descZh:
      "快捷栏、Esc 背包、钱币弹药栏、装备时装、合成列表与小地图在多种分辨率下逐像素校准，零学习成本。",
    descEn:
      "Hotbar, expanded inventory, coins & ammo, armor loadouts, crafting, and minimap calibrated across viewports in all 12 vanilla languages.",
  },
  {
    key: "aether",
    image: "/showcase/aether.webp",
    tagZh: "世界生成 · 以太洞穴",
    tagEn: "World Gen · The Aether",
    titleZh: "地表到地狱的 3D 群系与地下奇观",
    titleEn: "Full vertical biomes from sky islands to Aether",
    descZh:
      "从空岛、森林、海洋到地下以太微光洞穴与困难模式 V 形蔓延带，让每一次挖掘探索都有惊喜。",
    descEn:
      "From floating islands and oceans to underground Aether caverns and hardmode biome strips — built for 3D exploration.",
  },
];

export function HomePage({ onOpenTracker, onOpenAuth }: Props) {
  const { locale } = useI18n();
  const isZh = locale === "zh";
  const [overview, setOverview] = useState<OverviewData | null>(null);
  const [exhibitIdx, setExhibitIdx] = useState(0);
  const [sceneIdx, setSceneIdx] = useState(0);

  useEffect(() => {
    apiRequest<OverviewData>("/api/overview")
      .then(setOverview)
      .catch(() => {});
  }, []);

  const itemsTotal = overview?.items.total ?? 6195;
  const itemsAdded = overview
    ? overview.items.total - (overview.items.in_game_status.not_added || 0)
    : 0;
  const models3d = overview
    ? (overview.items.model_status.integrated_3d || 0) +
      (overview.items.model_status.voxel_mapped || 0) +
      (overview.items.model_status.polished || 0)
    : 0;
  const bossInGame = overview?.npcs.boss_in_game ?? 0;
  const bossTotal = overview?.npcs.boss_total ?? 41;
  const eventsAvg = overview?.events.avg_completion_pct ?? 0;
  const subAvg = overview?.subsystems.avg_completion_pct ?? 0;
  const pendingReviews = overview?.reviews?.pending ?? 0;

  const activeScene = SHOWCASE_SCENES[sceneIdx];

  return (
    <div className="site-root">
      {/* ================================================================
          1. CINEMATIC FULL-BLEED HERO
         ================================================================ */}
      <section className="cinematic-hero">
        <div
          className="hero-bg-image"
          style={{ backgroundImage: "url('/showcase/forest.webp')" }}
          aria-hidden="true"
        />
        <div className="hero-scrim" aria-hidden="true" />

        <div className="hero-inner">
          <div className="hero-copy">
            <div className="hero-kicker">
              <span>TERRARIA 1.4.8.5</span>
              <span className="kicker-sep">/</span>
              <span>GODOT 4.8 · .NET 10 · JOLT PHYSICS</span>
            </div>

            <h1 className="hero-headline">
              {isZh ? (
                <>
                  你熟悉的泰拉瑞亚，
                  <br />
                  此刻以 <span className="headline-accent">3D 立体重生</span>。
                </>
              ) : (
                <>
                  The Terraria you love,
                  <br />
                  rebuilt in <span className="headline-accent">true 3D</span>.
                </>
              )}
            </h1>

            <p className="hero-sub">
              {isZh
                ? "开源、源码级还原原版 1.4.8.5 的自由视角 3D 体素重制工程。忠实延续原版数值、Boss 战、像素 UI 与 12 国语言，并向社区开放实时开发进度与 3D 模型在线评审。"
                : "An open-source free-camera 3D recreation faithful to vanilla Terraria 1.4.8.5 — gameplay, bosses, pixel-calibrated UI, and 12 locales, with live progress telemetry and community 3D model reviews."}
            </p>

            <div className="hero-actions">
              <button className="btn-pro-white" onClick={() => onOpenTracker("overview")}>
                <span>{isZh ? "进入实时进度追踪台" : "Explore Live Tracker"}</span>
                <span aria-hidden="true">→</span>
              </button>
              <a
                className="btn-pro-glass"
                href={GITHUB_URL}
                target="_blank"
                rel="noreferrer"
              >
                <span>GitHub · SkyUOI/Terraria3D</span>
                <span aria-hidden="true">↗</span>
              </a>
            </div>
          </div>

          {/* Hairline Live Telemetry Strip */}
          <div className="hero-telemetry">
            <button className="telemetry-cell" onClick={() => onOpenTracker("items")}>
              <span className="telemetry-num">
                {itemsAdded.toLocaleString()}
                <span className="telemetry-denom">/{itemsTotal.toLocaleString()}</span>
              </span>
              <span className="telemetry-label">
                {isZh ? "原版物品已接入" : "Vanilla Items In-Game"}
              </span>
            </button>
            <button className="telemetry-cell" onClick={() => onOpenTracker("items")}>
              <span className="telemetry-num">{models3d.toLocaleString()}</span>
              <span className="telemetry-label">
                {isZh ? "3D / 体素模型" : "3D & Voxel Models"}
              </span>
            </button>
            <button className="telemetry-cell" onClick={() => onOpenTracker("npcs")}>
              <span className="telemetry-num">
                {bossInGame}
                <span className="telemetry-denom">/{bossTotal}</span>
              </span>
              <span className="telemetry-label">
                {isZh ? "Boss 战已实装" : "Bosses Implemented"}
              </span>
            </button>
            <button className="telemetry-cell" onClick={() => onOpenTracker("subsystems")}>
              <span className="telemetry-num">{subAvg}%</span>
              <span className="telemetry-label">
                {isZh ? "核心子系统完成度" : "Core Subsystems"}
              </span>
            </button>
          </div>
        </div>
      </section>

      {/* ================================================================
          2. IN-ENGINE CINEMA SHOWCASE (REAL 1536x900 VULKAN CAPTURES)
         ================================================================ */}
      <section className="pro-section">
        <div className="pro-container">
          <div className="section-header-split">
            <div>
              <div className="eyebrow-muted">{isZh ? "IN-ENGINE CAPTURE" : "IN-ENGINE CAPTURE"}</div>
              <h2 className="section-title">
                {isZh ? "每一帧，都是真实运行的 3D 泰拉瑞亚。" : "Every frame, captured live in-engine."}
              </h2>
            </div>
            <p className="section-lead">
              {isZh
                ? "所有画面均直接截自 Godot 4.8 Vulkan 实时渲染——没有概念图，没有预渲染，所见即所得。"
                : "Captured directly from Godot 4.8 Vulkan runtime — no concept renders, no mockups, just real gameplay."}
            </p>
          </div>

          <div className="cinema-frame">
            <img
              key={activeScene.key}
              src={activeScene.image}
              alt={isZh ? activeScene.titleZh : activeScene.titleEn}
              className="cinema-img"
            />
            <div className="cinema-caption-bar">
              <div>
                <span className="cinema-tag">{isZh ? activeScene.tagZh : activeScene.tagEn}</span>
                <h3>{isZh ? activeScene.titleZh : activeScene.titleEn}</h3>
                <p>{isZh ? activeScene.descZh : activeScene.descEn}</p>
              </div>
              <button className="btn-pro-glass btn-sm-pad" onClick={() => onOpenTracker("events")}>
                {isZh ? "查看事件与实装清单 →" : "Inspect Event Parity →"}
              </button>
            </div>
          </div>

          <div className="cinema-tabs" role="tablist">
            {SHOWCASE_SCENES.map((sc, i) => (
              <button
                key={sc.key}
                role="tab"
                aria-selected={i === sceneIdx}
                className={`cinema-tab ${i === sceneIdx ? "active" : ""}`}
                onClick={() => setSceneIdx(i)}
              >
                <span className="cinema-tab-num">0{i + 1}</span>
                <span className="cinema-tab-name">{isZh ? sc.tagZh : sc.tagEn}</span>
              </button>
            ))}
          </div>
        </div>
      </section>

      {/* ================================================================
          3. 3D CRAFTSMANSHIP GALLERY (INTERACTIVE THREE.JS EXHIBIT)
         ================================================================ */}
      <section className="pro-section section-tinted">
        <div className="pro-container">
          <div className="craft-layout">
            <div className="craft-left">
              <div className="eyebrow-muted">
                {isZh ? "3D VOXEL & BLENDER CRAFT" : "3D VOXEL & BLENDER CRAFT"}
              </div>
              <h2 className="section-title">
                {isZh ? (
                  <>
                    拒绝方块化。
                    <br />
                    保留泰拉瑞亚的灵魂轮廓。
                  </>
                ) : (
                  <>
                    Crafted silhouettes.
                    <br />
                    Never generic blocks.
                  </>
                )}
              </h2>
              <p className="section-lead" style={{ marginBottom: 28 }}>
                {isZh
                  ? "每一件家具、晶塔与掉落物都以原版像素配色和比例为蓝本立体化。点击下方任意展品，在右侧直接 360° 拖拽端详。"
                  : "Every pylon, chest, crafting station, and voxel drop is sculpted directly from vanilla pixel silhouettes. Select an exhibit below and orbit it live."}
              </p>

              <div className="exhibit-list">
                {CRAFT_EXHIBITS.map((ex, i) => (
                  <button
                    key={ex.id}
                    className={`exhibit-row ${i === exhibitIdx ? "active" : ""}`}
                    style={{ ["--row-accent" as string]: ex.accent }}
                    onClick={() => setExhibitIdx(i)}
                  >
                    <img
                      src={`/api/assets/item-icon/${ex.id}`}
                      alt=""
                      className="exhibit-row-icon"
                    />
                    <div className="exhibit-row-copy">
                      <strong>{isZh ? ex.zh : ex.en}</strong>
                      <span>{isZh ? ex.subZh : ex.subEn}</span>
                    </div>
                  </button>
                ))}
              </div>

              <div style={{ marginTop: 24 }}>
                <button className="btn-pro-glass" onClick={() => onOpenTracker("items")}>
                  {isZh ? `在追踪台中预览全部 ${models3d} 件 3D 模型 →` : `Browse all ${models3d} 3D models in Tracker →`}
                </button>
              </div>
            </div>

            <div className="craft-right">
              <Hero3DShowcase activeIdx={exhibitIdx} />
            </div>
          </div>
        </div>
      </section>

      {/* ================================================================
          4. LIVE PARITY BENTO (REAL-TIME SYNCED WITH MAIN)
         ================================================================ */}
      <section className="pro-section">
        <div className="pro-container">
          <div className="section-header-split">
            <div>
              <div className="eyebrow-muted">
                {isZh ? "OPEN TELEMETRY" : "OPEN TELEMETRY"}
                {overview?.git?.commit ? ` · ${overview.git.branch}@${overview.git.commit}` : ""}
              </div>
              <h2 className="section-title">
                {isZh ? "完全透明的开发进度，与仓库实时同步。" : "Radical transparency, synced live with main."}
              </h2>
            </div>
            <button className="btn-pro-glass" onClick={() => onOpenTracker("overview")}>
              {isZh ? "打开完整进度总控台 →" : "Open Full Dashboard →"}
            </button>
          </div>

          <div className="bento-grid">
            <div className="bento-card bento-wide" onClick={() => onOpenTracker("items")}>
              <div className="bento-top">
                <span className="bento-kicker">{isZh ? "全量物品与模型台账" : "Item & 3D Asset Ledger"}</span>
                <span className="bento-arrow">→</span>
              </div>
              <div className="bento-big-num">
                {itemsAdded.toLocaleString()}
                <span> / {itemsTotal.toLocaleString()}</span>
              </div>
              <div className="hairline-progress">
                <div
                  className="hairline-progress-fill"
                  style={{
                    width: `${Math.max(4, Math.min(100, (itemsAdded / itemsTotal) * 100))}%`,
                    background: "#52d17c",
                  }}
                />
              </div>
              <p className="bento-desc">
                {isZh
                  ? `按接入、代码逻辑、3D 模型、人工审查、人工游玩五维独立追踪每一件原版 1.4.8.5 物品，其中 ${models3d} 件已具备 3D/体素模型。`
                  : `Every vanilla 1.4.8.5 item tracked across 5 orthogonal tracks — ${models3d} already backed by 3D/voxel models.`}
              </p>
            </div>

            <div className="bento-card" onClick={() => onOpenTracker("npcs")}>
              <div className="bento-top">
                <span className="bento-kicker">{isZh ? "Boss 与 696 NPC" : "Bosses & 696 NPCs"}</span>
                <span className="bento-arrow">→</span>
              </div>
              <div className="bento-big-num">
                {bossInGame}
                <span> / {bossTotal}</span>
              </div>
              <div className="hairline-progress">
                <div
                  className="hairline-progress-fill"
                  style={{
                    width: `${bossTotal ? (bossInGame / bossTotal) * 100 : 0}%`,
                    background: "#f45d75",
                  }}
                />
              </div>
              <p className="bento-desc">
                {isZh
                  ? "追踪全部 41 个 Boss、18 个多部件、47 个城镇 NPC/宠物与 590 个敌怪和小动物。"
                  : "Tracking 41 bosses, 18 multi-parts, 47 town NPCs/pets, and 590 enemies & critters."}
              </p>
            </div>

            <div className="bento-card" onClick={() => onOpenTracker("events")}>
              <div className="bento-top">
                <span className="bento-kicker">{isZh ? "20 项事件与入侵" : "20 Events & Invasions"}</span>
                <span className="bento-arrow">→</span>
              </div>
              <div className="bento-big-num">{eventsAvg}%</div>
              <div className="hairline-progress">
                <div
                  className="hairline-progress-fill"
                  style={{ width: `${eventsAvg}%`, background: "#d896ff" }}
                />
              </div>
              <p className="bento-desc">
                {isZh
                  ? "海盗入侵、火星暴乱、旧日军团、南瓜月、霜月、火把神与四柱逐项核验。"
                  : "Pirate Invasion, Martian Madness, Old One's Army, Moons, Torch God, and Lunar Pillars."}
              </p>
            </div>

            <div className="bento-card bento-wide" onClick={() => onOpenTracker("reviews")}>
              <div className="bento-top">
                <span className="bento-kicker">{isZh ? "社区 3D 评审与多 Agent 返修闭环" : "Community Reviews → Agent Revisions"}</span>
                <span className="bento-arrow">→</span>
              </div>
              <div className="bento-big-num">
                {pendingReviews}
                <span> {isZh ? "条待审反馈" : "pending reviews"}</span>
              </div>
              <p className="bento-desc">
                {isZh
                  ? "任何注册玩家均可在线旋转 3D 模型并提交视觉或玩法 Review；开发者审阅采纳后一键生成高优先级 REV 返修单，由多 Agent 携带文件锁自动认领修复。"
                  : "Any registered member can orbit 3D models and submit reviews; triaged feedback turns directly into file-locked revision tasks for parallel agents."}
              </p>
            </div>
          </div>
        </div>
      </section>

      {/* ================================================================
          5. MINIMAL EDITORIAL CTA & FOOTER
         ================================================================ */}
      <section className="pro-section section-cta">
        <div className="pro-container">
          <div className="final-cta-box">
            <div>
              <div className="eyebrow-muted">{isZh ? "OPEN SOURCE · COMMUNITY DRIVEN" : "OPEN SOURCE · COMMUNITY DRIVEN"}</div>
              <h2>
                {isZh ? "准备好探索或共建 Terraria3D 了吗？" : "Ready to explore or build Terraria3D?"}
              </h2>
              <p>
                {isZh
                  ? "注册社区账号参与 3D 模型评审，或前往 GitHub 克隆仓库并接入多 Agent 开发流程。"
                  : "Create a community account to review 3D models online, or clone the repository on GitHub to start contributing."}
              </p>
            </div>
            <div className="final-cta-actions">
              <button className="btn-pro-white" onClick={onOpenAuth}>
                {isZh ? "注册 / 登录参与评审" : "Sign In to Review"}
              </button>
              <a
                className="btn-pro-glass"
                href={GITHUB_URL}
                target="_blank"
                rel="noreferrer"
              >
                GitHub ↗
              </a>
            </div>
          </div>

          <footer className="pro-footer">
            <div className="pro-footer-brand">
              <img
                src="/api/assets/brand-logo"
                alt=""
                className="footer-logo"
                onError={(e) => {
                  (e.currentTarget as HTMLImageElement).style.display = "none";
                }}
              />
              <span>
                <strong>Terraria3D</strong> ·{" "}
                {isZh
                  ? "开源 3D 化研究与重制项目，与 Re-Logic 无官方关联。"
                  : "Open-source 3D recreation. Not affiliated with Re-Logic."}
              </span>
            </div>
            <div className="pro-footer-links">
              <a href={GITHUB_URL} target="_blank" rel="noreferrer">
                GitHub
              </a>
              <a
                href="/tracker"
                onClick={(e) => {
                  e.preventDefault();
                  onOpenTracker("overview");
                }}
              >
                {isZh ? "进度追踪台" : "Tracker"}
              </a>
              <a
                href="/tracker?tab=items"
                onClick={(e) => {
                  e.preventDefault();
                  onOpenTracker("items");
                }}
              >
                {isZh ? "3D 模型库" : "3D Models"}
              </a>
              <a
                href="/tracker?tab=reviews"
                onClick={(e) => {
                  e.preventDefault();
                  onOpenTracker("reviews");
                }}
              >
                {isZh ? "社区 Review" : "Reviews"}
              </a>
            </div>
          </footer>
        </div>
      </section>
    </div>
  );
}
