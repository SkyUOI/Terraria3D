/* Terraria3D Progress Tracker Frontend */

const LABELS = {
  in_game_status: {
    not_added: ["未接入", "b-gray"],
    registered_stub: ["仅注册占位", "b-yellow"],
    obtainable: ["已接入可用", "b-blue"],
    complete: ["完整接入", "b-green"],
  },
  code_status: {
    none: ["无代码", "b-gray"],
    generic_reuse: ["通用复用", "b-cyan"],
    simplified: ["简化实现", "b-blue"],
    vanilla_faithful: ["原版保真", "b-green"],
  },
  model_status: {
    none: ["无模型", "b-gray"],
    billboard_2d: ["2D 占位", "b-yellow"],
    experimental_glb: ["实验 GLB", "b-purple"],
    voxel_mapped: ["体素映射", "b-cyan"],
    integrated_3d: ["已接 3D 模型", "b-blue"],
    polished: ["已精修", "b-green"],
  },
  human_review_status: {
    unreviewed: ["未审查", "b-gray"],
    needs_revision: ["需返修", "b-red"],
    approved: ["审查通过", "b-green"],
  },
  human_playtest_status: {
    untested: ["未游玩", "b-gray"],
    has_issues: ["有体验问题", "b-red"],
    verified: ["游玩通过", "b-green"],
  },
  subsystem_status: {
    not_started: ["未开始", "b-gray"],
    prototyping: ["原型阶段", "b-yellow"],
    functional: ["可用", "b-blue"],
    vanilla_parity: ["接近原版", "b-purple"],
    verified: ["已验收", "b-green"],
  },
  npc_role: {
    boss: ["Boss", "b-red"],
    boss_part: ["Boss 部件", "b-purple"],
    town_npc: ["城镇 NPC", "b-green"],
    town_pet: ["城镇宠物", "b-cyan"],
    critter: ["小动物", "b-yellow"],
    enemy: ["敌怪", "b-blue"],
  },
  npc_visual_status: {
    none: ["无视觉", "b-gray"],
    billboard_2d: ["2D 贴图", "b-yellow"],
    hd2d_sprite: ["HD-2D 精灵", "b-cyan"],
    model_3d: ["3D 模型", "b-blue"],
    polished: ["已精修", "b-green"],
  },
  event_category: {
    invasion: ["入侵事件", "b-red"],
    lunar_moon: ["月亮/日食", "b-purple"],
    special: ["特殊事件", "b-yellow"],
    weather: ["天气/环境", "b-cyan"],
  },
};

const BAR_COLORS = {
  not_added: "#3a4559", registered_stub: "#d29922", obtainable: "#4c9aff", complete: "#2ea043",
  none: "#3a4559", generic_reuse: "#2ec4b6", simplified: "#4c9aff", vanilla_faithful: "#2ea043",
  billboard_2d: "#d29922", experimental_glb: "#9b72f2", voxel_mapped: "#2ec4b6", integrated_3d: "#4c9aff", polished: "#2ea043",
  hd2d_sprite: "#2ec4b6", model_3d: "#4c9aff",
  unreviewed: "#3a4559", needs_revision: "#e5534b", approved: "#2ea043",
  untested: "#3a4559", has_issues: "#e5534b", verified: "#2ea043",
};

const state = {
  activeTab: "overview",
  facets: null,
  itemsPage: 0,
  itemsLimit: 50,
  itemsTotal: 0,
  currentItem: null,
  npcsPage: 0,
  npcsLimit: 50,
  npcsTotal: 0,
  currentNpc: null,
  events: [],
  subsystems: [],
  tasks: [],
};

function esc(str) {
  return String(str ?? "")
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;");
}

function badge(group, value) {
  const [label, cls] = (LABELS[group] && LABELS[group][value]) || [value, "b-gray"];
  return `<span class="badge ${cls}">${esc(label)}</span>`;
}

function toast(msg, isError = false) {
  const el = document.getElementById("toast");
  el.textContent = msg;
  el.style.borderColor = isError ? "var(--danger)" : "var(--primary)";
  el.classList.remove("hidden");
  clearTimeout(toast._t);
  toast._t = setTimeout(() => el.classList.add("hidden"), 3200);
}

async function api(path, options = {}) {
  const opts = {
    headers: { "Content-Type": "application/json", "X-Actor": "human", ...(options.headers || {}) },
    ...options,
  };
  const res = await fetch(path, opts);
  const data = await res.json().catch(() => ({}));
  if (!res.ok) {
    throw new Error(data.error || `HTTP ${res.status}`);
  }
  return data;
}

// ------------------------------------------------------------------
// Tabs
// ------------------------------------------------------------------
function switchTab(tab) {
  state.activeTab = tab;
  document.querySelectorAll(".tab").forEach((b) => b.classList.toggle("active", b.dataset.tab === tab));
  document.querySelectorAll(".tab-panel").forEach((p) => p.classList.toggle("active", p.id === `tab-${tab}`));
  if (tab === "overview") loadOverview();
  if (tab === "items") loadItems();
  if (tab === "npcs") loadNpcs();
  if (tab === "events") loadEvents();
  if (tab === "subsystems") loadSubsystems();
  if (tab === "tasks") loadTasks();
  if (tab === "api") loadApiAndActivity();
}

// ------------------------------------------------------------------
// Overview
// ------------------------------------------------------------------
async function loadOverview() {
  const data = await api("/api/overview");
  const it = data.items;
  const np = data.npcs || { total: 0, boss_total: 0, boss_in_game: 0, town_total: 0, town_in_game: 0, in_game_status: {} };
  const ev = data.events || { total: 0, avg_completion_pct: 0, human_reviewed: 0, human_playtested: 0 };
  const sub = data.subsystems;
  const t = data.tasks;

  const addedCount = it.total - (it.in_game_status.not_added || 0);
  const model3dCount = (it.model_status.integrated_3d || 0) + (it.model_status.voxel_mapped || 0) + (it.model_status.polished || 0);
  const npcAddedCount = np.total - (np.in_game_status.not_added || 0);

  const pct = (n, d) => (d ? `${((n / d) * 100).toFixed(1)}%` : "0%");

  document.getElementById("overview-kpis").innerHTML = `
    <div class="kpi-card">
      <div class="kpi-label">已接入物品</div>
      <div class="kpi-value">${addedCount} <span class="muted">/ ${it.total}</span></div>
      <div class="kpi-sub">${pct(addedCount, it.total)} · 3D/体素模型 ${model3dCount}</div>
    </div>
    <div class="kpi-card">
      <div class="kpi-label">Boss 进度</div>
      <div class="kpi-value">${np.boss_in_game} <span class="muted">/ ${np.boss_total}</span></div>
      <div class="kpi-sub">占比 ${pct(np.boss_in_game, np.boss_total)} · 城镇 NPC ${np.town_in_game}/${np.town_total}</div>
    </div>
    <div class="kpi-card">
      <div class="kpi-label">全量 NPC / 敌怪</div>
      <div class="kpi-value">${npcAddedCount} <span class="muted">/ ${np.total}</span></div>
      <div class="kpi-sub">审查 ${(np.human_review_status && np.human_review_status.approved) || 0} · 游玩 ${(np.human_playtest_status && np.human_playtest_status.verified) || 0}</div>
    </div>
    <div class="kpi-card">
      <div class="kpi-label">游戏事件 / 入侵</div>
      <div class="kpi-value">${ev.avg_completion_pct}%</div>
      <div class="kpi-sub">${ev.total} 个事件 · 审查 ${ev.human_reviewed} / 游玩 ${ev.human_playtested}</div>
    </div>
    <div class="kpi-card">
      <div class="kpi-label">子系统平均完成度</div>
      <div class="kpi-value">${sub.avg_completion_pct}%</div>
      <div class="kpi-sub">${sub.total} 个子系统 · 审查 ${sub.human_reviewed} / 游玩 ${sub.human_playtested}</div>
    </div>
    <div class="kpi-card">
      <div class="kpi-label">多 Agent 任务队列</div>
      <div class="kpi-value">${t.active_agents.length} 活跃</div>
      <div class="kpi-sub">待领 ${t.by_status.todo || 0} · 待审 ${t.by_status.in_review || 0} · 完成 ${t.by_status.done || 0}</div>
    </div>
  `;

  document.getElementById("last-scan-label").textContent = it.last_scanned_at
    ? `上次扫描: ${it.last_scanned_at}`
    : "尚未扫描仓库";

  const tracks = [
    ["接入状态", "in_game_status", it.in_game_status],
    ["代码实现", "code_status", it.code_status],
    ["模型情况", "model_status", it.model_status],
    ["人工审查", "human_review_status", it.human_review_status],
    ["人工游玩", "human_playtest_status", it.human_playtest_status],
  ];

  document.getElementById("overview-bars").innerHTML = tracks
    .map(([title, key, counts]) => {
      const order = Object.keys(LABELS[key]);
      const segs = order
        .map((k) => {
          const v = counts[k] || 0;
          const w = it.total ? (v / it.total) * 100 : 0;
          return w > 0 ? `<div class="stacked-seg" style="width:${w}%;background:${BAR_COLORS[k]}" title="${LABELS[key][k][0]}: ${v}"></div>` : "";
        })
        .join("");
      const legend = order
        .map((k) => `<span class="legenpc-d-item"><span class="legenpc-d-dot" style="background:${BAR_COLORS[k]}"></span>${LABELS[key][k][0]} ${counts[k] || 0}</span>`)
        .join("");
      return `
        <div>
          <div class="bar-row-head"><strong>${title}</strong><span class="muted">${it.total} 项</span></div>
          <div class="stacked-bar">${segs}</div>
          <div class="bar-legend">${legend}</div>
        </div>
      `;
    })
    .join("");

  const agentBox = document.getElementById("active-agents-list");
  if (!t.active_agents.length) {
    agentBox.innerHTML = `<div class="muted">当前没有 Agent 处于 IN_PROGRESS 状态。可在「任务看板」中申领任务或通过 API 认领。</div>`;
  } else {
    agentBox.innerHTML = t.active_agents
      .map(
        (a) => `
        <div class="agent-card">
          <div class="agent-head">
            <strong>${esc(a.claimed_by)} · <code>${esc(a.task_id)}</code></strong>
            <span class="muted">租约至 ${esc(a.lease_expires_at || "-")}</span>
          </div>
          <div>${esc(a.title)} ${a.branch ? `<span class="muted">(${esc(a.branch)})</span>` : ""}</div>
          <div class="lock-pills">
            ${(a.owned_files || []).map((f) => `<span class="lock-pill">${esc(f)}</span>`).join("") || '<span class="muted">无文件锁</span>'}
          </div>
        </div>
      `
      )
      .join("");
  }
}

// ------------------------------------------------------------------
// Items
// ------------------------------------------------------------------
async function loadFacets() {
  const f = await api("/api/items/facets");
  state.facets = f;

  const catSel = document.getElementById("f-category");
  catSel.innerHTML = `<option value="">全部类别 (${f.categories.length})</option>` +
    f.categories.map((c) => `<option value="${esc(c.name)}">${esc(c.name)} (${c.count})</option>`).join("");

  const fillSelect = (id, group, includeAll, prefix) => {
    const el = document.getElementById(id);
    const opts = f.enums[group].map((v) => `<option value="${v}">${LABELS[group][v][0]}</option>`).join("");
    el.innerHTML = includeAll ? `<option value="">${prefix}: 全部</option>${opts}` : opts;
  };

  fillSelect("f-in-game", "in_game_status", true, "接入");
  fillSelect("f-code", "code_status", true, "代码");
  fillSelect("f-model", "model_status", true, "模型");
  fillSelect("f-review", "human_review_status", true, "审查");
  fillSelect("f-playtest", "human_playtest_status", true, "游玩");

  fillSelect("d-in-game", "in_game_status", false);
  fillSelect("d-code", "code_status", false);
  fillSelect("d-model", "model_status", false);
  fillSelect("d-review", "human_review_status", false);
  fillSelect("d-playtest", "human_playtest_status", false);

  fillSelect("fn-in-game", "in_game_status", true, "接入");
  fillSelect("fn-ai", "code_status", true, "AI");
  fillSelect("fn-visual", "npc_visual_status", true, "表现");
  fillSelect("fn-review", "human_review_status", true, "审查");
  fillSelect("fn-playtest", "human_playtest_status", true, "游玩");

  fillSelect("npc-d-role", "npc_role", false);
  fillSelect("npc-d-in-game", "in_game_status", false);
  fillSelect("npc-d-ai", "code_status", false);
  fillSelect("npc-d-visual", "npc_visual_status", false);
  fillSelect("npc-d-review", "human_review_status", false);
  fillSelect("npc-d-playtest", "human_playtest_status", false);
}

async function loadItems() {
  if (!state.facets) await loadFacets();
  const params = new URLSearchParams({
    limit: String(state.itemsLimit),
    offset: String(state.itemsPage * state.itemsLimit),
  });
  const map = [
    ["q", "f-q"],
    ["category", "f-category"],
    ["in_game_status", "f-in-game"],
    ["code_status", "f-code"],
    ["model_status", "f-model"],
    ["human_review_status", "f-review"],
    ["human_playtest_status", "f-playtest"],
  ];
  for (const [k, id] of map) {
    const v = document.getElementById(id).value.trim();
    if (v) params.set(k, v);
  }
  if (document.getElementById("f-registered").checked) params.set("registered_only", "1");
  if (document.getElementById("f-mesh").checked) params.set("has_mesh_only", "1");

  const data = await api(`/api/items?${params.toString()}`);
  state.itemsTotal = data.total;
  const totalPages = Math.max(1, Math.ceil(data.total / state.itemsLimit));

  document.getElementById("items-count-label").textContent = `共匹配 ${data.total} 件物品`;
  document.getElementById("page-indicator").textContent = `${state.itemsPage + 1} / ${totalPages}`;
  document.getElementById("btn-prev-page").disabled = state.itemsPage <= 0;
  document.getElementById("btn-next-page").disabled = state.itemsPage + 1 >= totalPages;

  const tbody = document.getElementById("items-tbody");
  if (!data.items.length) {
    tbody.innerHTML = `<tr><td colspan="10" class="muted" style="text-align:center;padding:24px;">无匹配物品</td></tr>`;
    return;
  }

  tbody.innerHTML = data.items
    .map(
      (it) => `
      <tr data-item-id="${it.id}">
        <td><img class="item-icon" src="/api/assets/item-icon/${it.id}" loading="lazy" onerror="this.style.opacity=0.15" alt="" /></td>
        <td><code>#${it.id}</code></td>
        <td>
          <strong>${esc(it.zh_name || it.internal_name)}</strong>
          <div class="muted">${esc(it.internal_name)}</div>
        </td>
        <td>${esc(it.category)}</td>
        <td>${badge("in_game_status", it.in_game_status)}</td>
        <td>${badge("code_status", it.code_status)}</td>
        <td>${badge("model_status", it.model_status)}</td>
        <td>${badge("human_review_status", it.human_review_status)}</td>
        <td>${badge("human_playtest_status", it.human_playtest_status)}</td>
        <td class="muted">${it.scanned_code_files.length} 代码 / ${it.scanned_test_files.length} 测试</td>
      </tr>
    `
    )
    .join("");

  tbody.querySelectorAll("tr[data-item-id]").forEach((tr) => {
    tr.addEventListener("click", () => openItemDrawer(Number(tr.dataset.itemId)));
  });
}

async function openItemDrawer(itemId) {
  const it = await api(`/api/items/${itemId}`);
  state.currentItem = it;
  document.getElementById("d-icon").src = `/api/assets/item-icon/${it.id}`;
  document.getElementById("d-title").textContent = `#${it.id} ${it.zh_name || it.internal_name}`;
  document.getElementById("d-subtitle").textContent = `${it.internal_name} · ${it.category}`;

  document.getElementById("d-facts").innerHTML = `
    <div class="fact-row"><strong>自动扫描事实：</strong>
      ${it.scanned_registered ? `已注册 (<code>${esc(it.scanned_register_source)}</code>)` : "未在代码中注册"} ·
      ${it.scanned_has_icon ? "有图标" : "无图标"} ·
      ${it.scanned_has_drop_mesh ? "有 3D 掉落网格" : "无掉落网格"}
    </div>
    <div class="fact-row"><strong>CSV 台账：</strong>${esc(it.csv_status || "-")} ${it.csv_impl ? `· <code>${esc(it.csv_impl)}</code>` : ""} ${it.experimental_model ? `· 实验: <code>${esc(it.experimental_model)}</code> (${it.experimental_tris || "?"} tris)` : ""}</div>
    <div class="fact-row"><strong>代码引用 (${it.scanned_code_files.length})：</strong>${it.scanned_code_files.map((f) => `<code>${esc(f)}</code>`).join(" ") || "无"}</div>
    <div class="fact-row"><strong>测试引用 (${it.scanned_test_files.length})：</strong>${it.scanned_test_files.map((f) => `<code>${esc(f)}</code>`).join(" ") || "无"}</div>
  `;

  document.getElementById("d-in-game").value = it.in_game_status;
  document.getElementById("d-code").value = it.code_status;
  document.getElementById("d-model").value = it.model_status;
  document.getElementById("d-review").value = it.human_review_status;
  document.getElementById("d-playtest").value = it.human_playtest_status;
  document.getElementById("d-subsystem").value = it.subsystem_key || "";
  document.getElementById("d-deviations").value = it.deviations || "";
  document.getElementById("d-review-notes").value = it.review_notes || "";
  document.getElementById("d-playtest-notes").value = it.playtest_notes || "";

  const relBox = document.getElementById("d-related-tasks");
  if (it.related_tasks && it.related_tasks.length) {
    relBox.innerHTML = `<div class="muted" style="margin-bottom:6px;">关联任务 (${it.related_tasks.length})</div>` +
      it.related_tasks.map((t) => `<div class="activity-row"><code>${esc(t.id)}</code> [${esc(t.status)}] ${esc(t.title)}</div>`).join("");
  } else {
    relBox.innerHTML = `<div class="muted">暂无关联任务</div>`;
  }

  document.getElementById("drawer-backdrop").classList.remove("hidden");
  document.getElementById("item-drawer").classList.remove("hidden");
}

function closeDrawer() {
  document.getElementById("drawer-backdrop").classList.add("hidden");
  document.getElementById("item-drawer").classList.add("hidden");
  document.getElementById("npc-drawer").classList.add("hidden");
}

async function saveCurrentItem(extra = {}) {
  if (!state.currentItem) return;
  const payload = {
    in_game_status: document.getElementById("d-in-game").value,
    code_status: document.getElementById("d-code").value,
    model_status: document.getElementById("d-model").value,
    human_review_status: document.getElementById("d-review").value,
    human_playtest_status: document.getElementById("d-playtest").value,
    subsystem_key: document.getElementById("d-subsystem").value.trim(),
    deviations: document.getElementById("d-deviations").value,
    review_notes: document.getElementById("d-review-notes").value,
    playtest_notes: document.getElementById("d-playtest-notes").value,
    ...extra,
  };
  const updated = await api(`/api/items/${state.currentItem.id}`, {
    method: "PATCH",
    body: JSON.stringify(payload),
  });
  state.currentItem = updated;
  if (updated.created_revision_task_id) {
    toast(`已打回并自动创建返修任务 ${updated.created_revision_task_id}`);
  } else {
    toast(`已保存 #${updated.id} 状态`);
  }
  await openItemDrawer(updated.id);
  loadItems();
}

// ------------------------------------------------------------------
// NPCs & Bosses
// ------------------------------------------------------------------
async function loadNpcs() {
  if (!state.facets) await loadFacets();
  const params = new URLSearchParams({
    limit: String(state.npcsLimit),
    offset: String(state.npcsPage * state.npcsLimit),
  });
  const map = [
    ["q", "fn-q"],
    ["role", "fn-role"],
    ["in_game_status", "fn-in-game"],
    ["ai_status", "fn-ai"],
    ["visual_status", "fn-visual"],
    ["human_review_status", "fn-review"],
    ["human_playtest_status", "fn-playtest"],
  ];
  for (const [k, id] of map) {
    const v = document.getElementById(id).value.trim();
    if (v) params.set(k, v);
  }
  if (document.getElementById("fn-in-game-only").checked) params.set("in_game_only", "1");

  const data = await api(`/api/npcs?${params.toString()}`);
  state.npcsTotal = data.total;
  const totalPages = Math.max(1, Math.ceil(data.total / state.npcsLimit));

  document.getElementById("npcs-count-label").textContent = `共匹配 ${data.total} 个 NPC / Boss`;
  document.getElementById("npc-page-indicator").textContent = `${state.npcsPage + 1} / ${totalPages}`;
  document.getElementById("btn-npc-prev").disabled = state.npcsPage <= 0;
  document.getElementById("btn-npc-next").disabled = state.npcsPage + 1 >= totalPages;

  const tbody = document.getElementById("npcs-tbody");
  if (!data.npcs.length) {
    tbody.innerHTML = `<tr><td colspan="11" class="muted" style="text-align:center;padding:24px;">无匹配 NPC</td></tr>`;
    return;
  }

  tbody.innerHTML = data.npcs
    .map(
      (n) => `
      <tr data-npc-id="${n.id}">
        <td><img class="item-icon" src="/api/assets/npc-sprite/${n.id}" loading="lazy" onerror="this.style.opacity=0.15" alt="" /></td>
        <td><code>#${n.id}</code></td>
        <td>
          <strong>${esc(n.zh_name || n.internal_name)}</strong>
          <div class="muted">${esc(n.internal_name)}</div>
        </td>
        <td>${badge("npc_role", n.role)}</td>
        <td class="muted">${n.event_key ? `<code>${esc(n.event_key)}</code>` : "-"}</td>
        <td>${badge("in_game_status", n.in_game_status)}</td>
        <td>${badge("code_status", n.ai_status)}</td>
        <td>${badge("npc_visual_status", n.visual_status)}</td>
        <td>${badge("human_review_status", n.human_review_status)}</td>
        <td>${badge("human_playtest_status", n.human_playtest_status)}</td>
        <td class="muted">${n.scanned_code_files.length} 代码 / ${n.scanned_test_files.length} 测试</td>
      </tr>
    `
    )
    .join("");

  tbody.querySelectorAll("tr[data-npc-id]").forEach((tr) => {
    tr.addEventListener("click", () => openNpcDrawer(Number(tr.dataset.npcId)));
  });
}

async function openNpcDrawer(npcId) {
  const n = await api(`/api/npcs/${npcId}`);
  state.currentNpc = n;
  document.getElementById("npc-d-icon").src = `/api/assets/npc-sprite/${n.id}`;
  document.getElementById("npc-d-title").textContent = `#${n.id} ${n.zh_name || n.internal_name}`;
  document.getElementById("npc-d-subtitle").textContent = `${n.internal_name} · ${n.role}`;

  document.getElementById("npc-d-facts").innerHTML = `
    <div class="fact-row"><strong>自动扫描事实：</strong>
      ${n.scanned_in_game ? "已检测代码引用" : "未在代码中检测"} ·
      ${n.scanned_has_sprite ? "已导入 NPC 贴图" : "无贴图"} ·
      ${n.scanned_has_3d_model ? "有专属 3D 模型/场景" : "无专属 3D 场景"}
    </div>
    <div class="fact-row"><strong>代码引用 (${n.scanned_code_files.length})：</strong>${n.scanned_code_files.map((f) => `<code>${esc(f)}</code>`).join(" ") || "无"}</div>
    <div class="fact-row"><strong>测试引用 (${n.scanned_test_files.length})：</strong>${n.scanned_test_files.map((f) => `<code>${esc(f)}</code>`).join(" ") || "无"}</div>
  `;

  document.getElementById("npc-d-role").value = n.role;
  document.getElementById("npc-d-event").value = n.event_key || "";
  document.getElementById("npc-d-in-game").value = n.in_game_status;
  document.getElementById("npc-d-ai").value = n.ai_status;
  document.getElementById("npc-d-visual").value = n.visual_status;
  document.getElementById("npc-d-review").value = n.human_review_status;
  document.getElementById("npc-d-playtest").value = n.human_playtest_status;
  document.getElementById("npc-d-deviations").value = n.deviations || "";
  document.getElementById("npc-d-review-notes").value = n.review_notes || "";
  document.getElementById("npc-d-playtest-notes").value = n.playtest_notes || "";

  const relBox = document.getElementById("npc-d-related-tasks");
  if (n.related_tasks && n.related_tasks.length) {
    relBox.innerHTML = `<div class="muted" style="margin-bottom:6px;">关联任务 (${n.related_tasks.length})</div>` +
      n.related_tasks.map((t) => `<div class="activity-row"><code>${esc(t.id)}</code> [${esc(t.status)}] ${esc(t.title)}</div>`).join("");
  } else {
    relBox.innerHTML = `<div class="muted">暂无关联任务</div>`;
  }

  document.getElementById("drawer-backdrop").classList.remove("hidden");
  document.getElementById("npc-drawer").classList.remove("hidden");
}

async function saveCurrentNpc(extra = {}) {
  if (!state.currentNpc) return;
  const payload = {
    role: document.getElementById("npc-d-role").value,
    event_key: document.getElementById("npc-d-event").value.trim(),
    in_game_status: document.getElementById("npc-d-in-game").value,
    ai_status: document.getElementById("npc-d-ai").value,
    visual_status: document.getElementById("npc-d-visual").value,
    human_review_status: document.getElementById("npc-d-review").value,
    human_playtest_status: document.getElementById("npc-d-playtest").value,
    deviations: document.getElementById("npc-d-deviations").value,
    review_notes: document.getElementById("npc-d-review-notes").value,
    playtest_notes: document.getElementById("npc-d-playtest-notes").value,
    ...extra,
  };
  const updated = await api(`/api/npcs/${state.currentNpc.id}`, {
    method: "PATCH",
    body: JSON.stringify(payload),
  });
  state.currentNpc = updated;
  if (updated.created_revision_task_id) {
    toast(`已打回并自动创建返修任务 ${updated.created_revision_task_id}`);
  } else {
    toast(`已保存 NPC #${updated.id} 状态`);
  }
  await openNpcDrawer(updated.id);
  loadNpcs();
}

// ------------------------------------------------------------------
// Game Events
// ------------------------------------------------------------------
async function loadEvents() {
  const cat = document.getElementById("fe-category").value;
  const qs = cat ? `?category=${encodeURIComponent(cat)}` : "";
  const data = await api(`/api/events${qs}`);
  state.events = data.events;

  const chk = (v, lbl) => `<span class="badge ${v ? "b-green" : "b-gray"}">${v ? "✓" : "·"} ${lbl}</span>`;
  const grid = document.getElementById("events-grid");
  grid.innerHTML = data.events
    .map(
      (e) => `
      <div class="sub-card">
        <div class="sub-head">
          <div>
            <h3>${esc(e.name)}</h3>
            <div class="muted"><code>${esc(e.key)}</code> · ${badge("event_category", e.category)}</div>
          </div>
          ${badge("subsystem_status", e.status)}
        </div>
        <div>
          <div class="bar-row-head"><span class="muted">完成度</span><strong>${e.completion_pct}%</strong></div>
          <div class="progress-track"><div class="progress-fill" style="width:${e.completion_pct}%"></div></div>
        </div>
        <div class="lock-pills">
          ${chk(e.has_trigger, "触发")}
          ${chk(e.has_enemies, "敌怪")}
          ${chk(e.has_boss, "Boss")}
          ${chk(e.has_drops, "掉落")}
          ${chk(e.has_hud, "HUD")}
          ${chk(e.has_save_sync, "存档")}
          ${chk(e.has_multiplayer, "联机")}
        </div>
        <div class="sub-checks">
          <span>人工审查: ${e.human_reviewed ? "✅ 已通过" : "⬜ 未审"}</span>
          <span>人工游玩: ${e.human_playtested ? "✅ 已通过" : "⬜ 未玩"}</span>
        </div>
        <div class="muted"><strong>扫描：</strong>${e.scanned_code_files.length} 代码文件 / ${e.scanned_test_files.length} 测试文件</div>
        <div class="muted"><strong>主要缺口：</strong>${esc(e.gaps || "无")}</div>
        <div class="sub-footer">
          <span class="muted">${esc(e.updated_at || "")}</span>
          <button class="btn btn-sm btn-ghost" data-edit-event="${esc(e.key)}">编辑</button>
        </div>
      </div>
    `
    )
    .join("");

  grid.querySelectorAll("[data-edit-event]").forEach((btn) => {
    btn.addEventListener("click", () => {
      const ev = state.events.find((x) => x.key === btn.dataset.editEvent);
      if (ev) openEventModal(ev);
    });
  });
}

function openEventModal(ev = null) {
  const isNew = !ev;
  const cb = (id, lbl, val) =>
    `<label class="checkbox-label"><input id="${id}" type="checkbox" ${val ? "checked" : ""} /> ${lbl}</label>`;
  openModal(
    isNew ? "新增游戏事件" : `编辑事件: ${ev.name}`,
    `
      <div class="form-grid">
        <label>Key<input id="me-key" type="text" value="${esc(ev ? ev.key : "")}" ${isNew ? "" : "disabled"} placeholder="如 slime_rain" /></label>
        <label>名称<input id="me-name" type="text" value="${esc(ev ? ev.name : "")}" /></label>
        <label>类别
          <select id="me-cat">
            ${Object.entries(LABELS.event_category)
              .map(([k, [lbl]]) => `<option value="${k}" ${ev && ev.category === k ? "selected" : ""}>${lbl}</option>`)
              .join("")}
          </select>
        </label>
        <label>状态
          <select id="me-status">
            ${Object.entries(LABELS.subsystem_status)
              .map(([k, [lbl]]) => `<option value="${k}" ${ev && ev.status === k ? "selected" : ""}>${lbl}</option>`)
              .join("")}
          </select>
        </label>
        <label>完成度 (0-100)<input id="me-pct" type="number" min="0" max="100" value="${ev ? ev.completion_pct : 0}" /></label>
      </div>
      <div class="lock-pills" style="margin-bottom:12px;gap:10px;">
        ${cb("me-trigger", "触发条件", ev && ev.has_trigger)}
        ${cb("me-enemies", "敌怪池", ev && ev.has_enemies)}
        ${cb("me-boss", "Boss", ev && ev.has_boss)}
        ${cb("me-drops", "掉落表", ev && ev.has_drops)}
        ${cb("me-hud", "进度 HUD", ev && ev.has_hud)}
        ${cb("me-save", "存档持久化", ev && ev.has_save_sync)}
        ${cb("me-mp", "多人联机", ev && ev.has_multiplayer)}
        ${cb("me-rev", "人工审查通过", ev && ev.human_reviewed)}
        ${cb("me-play", "人工游玩通过", ev && ev.human_playtested)}
      </div>
      <label class="full-label">主要缺口<textarea id="me-gaps" rows="3">${esc(ev ? ev.gaps : "")}</textarea></label>
      <div class="drawer-actions"><button id="btn-submit-event" class="btn btn-primary">保存事件</button></div>
    `
  );
  document.getElementById("btn-submit-event").addEventListener("click", async () => {
    try {
      const key = document.getElementById("me-key").value.trim();
      const payload = {
        key,
        name: document.getElementById("me-name").value.trim(),
        category: document.getElementById("me-cat").value,
        status: document.getElementById("me-status").value,
        completion_pct: Number(document.getElementById("me-pct").value),
        has_trigger: document.getElementById("me-trigger").checked,
        has_enemies: document.getElementById("me-enemies").checked,
        has_boss: document.getElementById("me-boss").checked,
        has_drops: document.getElementById("me-drops").checked,
        has_hud: document.getElementById("me-hud").checked,
        has_save_sync: document.getElementById("me-save").checked,
        has_multiplayer: document.getElementById("me-mp").checked,
        human_reviewed: document.getElementById("me-rev").checked,
        human_playtested: document.getElementById("me-play").checked,
        gaps: document.getElementById("me-gaps").value,
      };
      if (isNew) {
        await api("/api/events", { method: "POST", body: JSON.stringify(payload) });
      } else {
        await api(`/api/events/${encodeURIComponent(key)}`, { method: "PATCH", body: JSON.stringify(payload) });
      }
      closeModal();
      toast("事件已更新");
      loadEvents();
    } catch (e) {
      toast(e.message, true);
    }
  });
}

// ------------------------------------------------------------------
// Subsystems
// ------------------------------------------------------------------
async function loadSubsystems() {
  const data = await api("/api/subsystems");
  state.subsystems = data.subsystems;
  const grid = document.getElementById("subsystems-grid");
  grid.innerHTML = data.subsystems
    .map(
      (s) => `
      <div class="sub-card">
        <div class="sub-head">
          <div>
            <h3>${esc(s.name)}</h3>
            <div class="muted"><code>${esc(s.key)}</code> · ${esc(s.area)}</div>
          </div>
          ${badge("subsystem_status", s.status)}
        </div>
        <div>
          <div class="bar-row-head"><span class="muted">完成度</span><strong>${s.completion_pct}%</strong></div>
          <div class="progress-track"><div class="progress-fill" style="width:${s.completion_pct}%"></div></div>
        </div>
        <div class="sub-checks">
          <span>人工审查: ${s.human_reviewed ? "✅ 已通过" : "⬜ 未审"}</span>
          <span>人工游玩: ${s.human_playtested ? "✅ 已通过" : "⬜ 未玩"}</span>
        </div>
        <div class="muted"><strong>主要缺口：</strong>${esc(s.gaps || "无")}</div>
        <div class="lock-pills">${(s.owner_files || []).map((f) => `<span class="lock-pill">${esc(f)}</span>`).join("")}</div>
        <div class="sub-footer">
          <span class="muted">${esc(s.updated_at || "")}</span>
          <button class="btn btn-sm btn-ghost" data-edit-sub="${esc(s.key)}">编辑</button>
        </div>
      </div>
    `
    )
    .join("");

  grid.querySelectorAll("[data-edit-sub]").forEach((btn) => {
    btn.addEventListener("click", () => {
      const sub = state.subsystems.find((x) => x.key === btn.dataset.editSub);
      if (sub) openSubsystemModal(sub);
    });
  });
}

function openSubsystemModal(sub = null) {
  const isNew = !sub;
  openModal(
    isNew ? "新增子系统" : `编辑子系统: ${sub.name}`,
    `
      <div class="form-grid">
        <label>Key (英文标识)
          <input id="ms-key" type="text" value="${esc(sub ? sub.key : "")}" ${isNew ? "" : "disabled"} placeholder="如 wiring_mechanics" />
        </label>
        <label>名称
          <input id="ms-name" type="text" value="${esc(sub ? sub.name : "")}" placeholder="电路与机关系统" />
        </label>
        <label>大类
          <input id="ms-area" type="text" value="${esc(sub ? sub.area : "Gameplay")}" />
        </label>
        <label>状态
          <select id="ms-status">
            ${Object.entries(LABELS.subsystem_status)
              .map(([k, [lbl]]) => `<option value="${k}" ${sub && sub.status === k ? "selected" : ""}>${lbl}</option>`)
              .join("")}
          </select>
        </label>
        <label>完成度 (0-100)
          <input id="ms-pct" type="number" min="0" max="100" value="${sub ? sub.completion_pct : 0}" />
        </label>
        <div style="display:flex;align-items:center;gap:12px;padding-top:16px;">
          <label class="checkbox-label"><input id="ms-reviewed" type="checkbox" ${sub && sub.human_reviewed ? "checked" : ""} /> 人工审查通过</label>
          <label class="checkbox-label"><input id="ms-playtested" type="checkbox" ${sub && sub.human_playtested ? "checked" : ""} /> 人工游玩通过</label>
        </div>
      </div>
      <label class="full-label">核心文件（逗号分隔）
        <input id="ms-files" type="text" value="${esc(sub ? (sub.owner_files || []).join(", ") : "")}" />
      </label>
      <label class="full-label">当前主要缺口
        <textarea id="ms-gaps" rows="3">${esc(sub ? sub.gaps : "")}</textarea>
      </label>
      <div class="drawer-actions">
        <button id="btn-submit-sub" class="btn btn-primary">保存子系统</button>
      </div>
    `
  );
  document.getElementById("btn-submit-sub").addEventListener("click", async () => {
    try {
      const key = document.getElementById("ms-key").value.trim();
      const payload = {
        key,
        name: document.getElementById("ms-name").value.trim(),
        area: document.getElementById("ms-area").value.trim(),
        status: document.getElementById("ms-status").value,
        completion_pct: Number(document.getElementById("ms-pct").value),
        human_reviewed: document.getElementById("ms-reviewed").checked,
        human_playtested: document.getElementById("ms-playtested").checked,
        owner_files: document.getElementById("ms-files").value.split(",").map((x) => x.trim()).filter(Boolean),
        gaps: document.getElementById("ms-gaps").value,
      };
      if (isNew) {
        await api("/api/subsystems", { method: "POST", body: JSON.stringify(payload) });
      } else {
        await api(`/api/subsystems/${encodeURIComponent(key)}`, { method: "PATCH", body: JSON.stringify(payload) });
      }
      closeModal();
      toast("子系统已更新");
      loadSubsystems();
    } catch (e) {
      toast(e.message, true);
    }
  });
}

// ------------------------------------------------------------------
// Tasks Kanban
// ------------------------------------------------------------------
async function loadTasks() {
  const typeFilter = document.getElementById("f-task-type").value;
  const qs = typeFilter ? `?task_type=${encodeURIComponent(typeFilter)}` : "";
  const data = await api(`/api/tasks${qs}`);
  state.tasks = data.tasks;

  const cols = [
    ["todo", "待申领 (TODO)"],
    ["in_progress", "进行中 (IN_PROGRESS)"],
    ["in_review", "待人工验收 (IN_REVIEW)"],
    ["done", "已完成 (DONE)"],
  ];

  const board = document.getElementById("tasks-kanban");
  board.innerHTML = cols
    .map(([status, label]) => {
      const items = data.tasks.filter((t) => t.status === status);
      return `
        <div class="kanban-col">
          <div class="kanban-col-head"><span>${label}</span><span class="badge b-gray">${items.length}</span></div>
          ${items.map(renderTaskCard).join("") || '<div class="muted">暂无任务</div>'}
        </div>
      `;
    })
    .join("");

  board.querySelectorAll("[data-claim]").forEach((b) => b.addEventListener("click", () => openClaimModal(b.dataset.claim)));
  board.querySelectorAll("[data-release]").forEach((b) => b.addEventListener("click", () => releaseTask(b.dataset.release)));
  board.querySelectorAll("[data-complete]").forEach((b) => b.addEventListener("click", () => completeTask(b.dataset.complete, b.dataset.target)));
}

function renderTaskCard(t) {
  const actions = [];
  if (t.status === "todo" || t.status === "blocked") {
    actions.push(`<button class="btn btn-sm btn-primary" data-claim="${esc(t.id)}">申领</button>`);
  }
  if (t.status === "in_progress") {
    actions.push(`<button class="btn btn-sm btn-success" data-complete="${esc(t.id)}" data-target="in_review">提交验收</button>`);
    actions.push(`<button class="btn btn-sm btn-ghost" data-release="${esc(t.id)}">释放</button>`);
  }
  if (t.status === "in_review") {
    actions.push(`<button class="btn btn-sm btn-success" data-complete="${esc(t.id)}" data-target="done">验收通过</button>`);
    actions.push(`<button class="btn btn-sm btn-danger" data-release="${esc(t.id)}">打回 TODO</button>`);
  }

  return `
    <div class="task-card">
      <div class="task-top">
        <code>${esc(t.id)}</code>
        <span class="badge b-purple">P${t.priority} · ${esc(t.task_type)}</span>
      </div>
      <div class="task-title">${esc(t.title)}</div>
      ${t.description ? `<div class="task-desc">${esc(t.description.slice(0, 140))}${t.description.length > 140 ? "..." : ""}</div>` : ""}
      ${t.claimed_by ? `<div class="muted">Owner: <strong>${esc(t.claimed_by)}</strong> ${t.branch ? `(${esc(t.branch)})` : ""}</div>` : ""}
      ${t.event_key ? `<div class="muted">事件: <code>${esc(t.event_key)}</code></div>` : ""}
      ${t.item_ids.length ? `<div class="muted">物品: ${t.item_ids.map((id) => `#${id}`).join(", ")}</div>` : ""}
      ${t.npc_ids && t.npc_ids.length ? `<div class="muted">NPC/Boss: ${t.npc_ids.map((id) => `#${id}`).join(", ")}</div>` : ""}
      <div class="lock-pills">${(t.owned_files || []).map((f) => `<span class="lock-pill">${esc(f)}</span>`).join("")}</div>
      <div class="task-actions">${actions.join("")}</div>
    </div>
  `;
}

function openNewTaskModal() {
  openModal(
    "新建多 Agent 任务",
    `
      <div class="form-grid">
        <label>任务 ID（留空自动生成）<input id="mt-id" type="text" placeholder="如 COM-23 或留空" /></label>
        <label>优先级 (1最高 - 100最低)<input id="mt-prio" type="number" min="1" max="100" value="30" /></label>
        <label>类型
          <select id="mt-type">
            <option value="item_batch">物品批次 (item_batch)</option>
            <option value="npc_boss">NPC / Boss (npc_boss)</option>
            <option value="event">游戏事件 (event)</option>
            <option value="subsystem">子系统 (subsystem)</option>
            <option value="model_art">模型美术 (model_art)</option>
            <option value="bugfix">Bug 修复 (bugfix)</option>
            <option value="revision">人工返修 (revision)</option>
          </select>
        </label>
        <label>归属子系统<input id="mt-sub" type="text" placeholder="如 bosses_enemies" /></label>
      </div>
      <label class="full-label">标题<input id="mt-title" type="text" placeholder="如：独眼巨鹿 AI 与多人同步保真" /></label>
      <label class="full-label">描述与验收细节<textarea id="mt-desc" rows="3"></textarea></label>
      <div class="form-grid">
        <label>关联物品 ID（逗号分隔）<input id="mt-items" type="text" placeholder="如 905, 1315" /></label>
        <label>关联 NPC/Boss ID（逗号分隔）<input id="mt-npcs" type="text" placeholder="如 668, 491" /></label>
      </div>
      <label class="full-label">关联游戏事件 Key<input id="mt-event" type="text" placeholder="如 pirate_invasion" /></label>
      <label class="full-label">锁定文件/目录 owned_files（逗号分隔，用于并发冲突检测）<input id="mt-files" type="text" placeholder="src/items/models/, scripts/voxel_batch/" /></label>
      <label class="full-label">验收门禁<input id="mt-gate" type="text" value="build + gdUnit4 + 3-res Vulkan" /></label>
      <div class="drawer-actions"><button id="btn-submit-task" class="btn btn-primary">创建任务</button></div>
    `
  );
  document.getElementById("btn-submit-task").addEventListener("click", async () => {
    try {
      const payload = {
        id: document.getElementById("mt-id").value.trim() || undefined,
        title: document.getElementById("mt-title").value.trim(),
        description: document.getElementById("mt-desc").value,
        task_type: document.getElementById("mt-type").value,
        priority: Number(document.getElementById("mt-prio").value),
        subsystem_key: document.getElementById("mt-sub").value.trim(),
        event_key: document.getElementById("mt-event").value.trim(),
        item_ids: document.getElementById("mt-items").value.split(",").map((x) => x.trim()).filter(Boolean).map(Number),
        npc_ids: document.getElementById("mt-npcs").value.split(",").map((x) => x.trim()).filter(Boolean).map(Number),
        owned_files: document.getElementById("mt-files").value.split(",").map((x) => x.trim()).filter(Boolean),
        acceptance_gate: document.getElementById("mt-gate").value.trim(),
      };
      const created = await api("/api/tasks", { method: "POST", body: JSON.stringify(payload) });
      closeModal();
      toast(`已创建任务 ${created.id}`);
      loadTasks();
    } catch (e) {
      toast(e.message, true);
    }
  });
}

function openClaimModal(taskId) {
  const t = state.tasks.find((x) => x.id === taskId);
  openModal(
    `申领任务 ${taskId}`,
    `
      <label class="full-label">Agent / 贡献者名称<input id="mc-agent" type="text" value="Codex-1" /></label>
      <label class="full-label">Git 分支 / Worktree<input id="mc-branch" type="text" placeholder="feat/${esc(taskId.toLowerCase())}" /></label>
      <label class="full-label">声明文件锁 owned_files（逗号分隔）<input id="mc-files" type="text" value="${esc(t ? t.owned_files.join(", ") : "")}" /></label>
      <label class="full-label">租约时长（分钟）<input id="mc-lease" type="number" value="120" min="5" max="1440" /></label>
      <div class="drawer-actions"><button id="btn-submit-claim" class="btn btn-primary">确认申领</button></div>
    `
  );
  document.getElementById("btn-submit-claim").addEventListener("click", async () => {
    try {
      await api(`/api/tasks/${encodeURIComponent(taskId)}/claim`, {
        method: "POST",
        body: JSON.stringify({
          agent_name: document.getElementById("mc-agent").value.trim(),
          branch: document.getElementById("mc-branch").value.trim(),
          owned_files: document.getElementById("mc-files").value.split(",").map((x) => x.trim()).filter(Boolean),
          lease_minutes: Number(document.getElementById("mc-lease").value),
        }),
      });
      closeModal();
      toast(`已申领 ${taskId}`);
      loadTasks();
    } catch (e) {
      toast(e.message, true);
    }
  });
}

async function releaseTask(taskId) {
  try {
    await api(`/api/tasks/${encodeURIComponent(taskId)}/release`, {
      method: "POST",
      body: JSON.stringify({ agent_name: "human", new_status: "todo", reason: "手动释放" }),
    });
    toast(`已将 ${taskId} 释放回 TODO`);
    loadTasks();
  } catch (e) {
    toast(e.message, true);
  }
}

async function completeTask(taskId, targetStatus) {
  try {
    await api(`/api/tasks/${encodeURIComponent(taskId)}/complete`, {
      method: "POST",
      body: JSON.stringify({ agent_name: "human", target_status: targetStatus }),
    });
    toast(`任务 ${taskId} 已更新为 ${targetStatus}`);
    loadTasks();
  } catch (e) {
    toast(e.message, true);
  }
}

// ------------------------------------------------------------------
// API Docs & Activity
// ------------------------------------------------------------------
async function loadApiAndActivity() {
  document.getElementById("api-base-url").textContent = window.location.origin;
  const [docs, act] = await Promise.all([api("/api/docs"), api("/api/activity?limit=60")]);
  document.getElementById("api-docs-list").innerHTML = docs.endpoints
    .map(
      (e) => `
      <div class="api-row">
        <span class="badge ${e.method === "GET" ? "b-blue" : e.method === "POST" ? "b-green" : "b-yellow"}">${e.method}</span>
        <code>${esc(e.path)}</code>
        <span class="muted">${esc(e.desc)}</span>
      </div>
    `
    )
    .join("");

  document.getElementById("activity-list").innerHTML = act.activity.length
    ? act.activity
        .map(
          (a) => `
          <div class="activity-row">
            <strong>${esc(a.actor)}</strong> · <code>${esc(a.action)}</code> · ${esc(a.target_type)}:${esc(a.target_id)}
            <div class="muted">${esc(a.created_at)} · ${esc(JSON.stringify(a.details))}</div>
          </div>
        `
        )
        .join("")
    : `<div class="muted">暂无操作记录</div>`;
}

// ------------------------------------------------------------------
// Modal helpers & Events
// ------------------------------------------------------------------
function openModal(title, html) {
  document.getElementById("modal-title").textContent = title;
  document.getElementById("modal-body").innerHTML = html;
  document.getElementById("modal-backdrop").classList.remove("hidden");
  document.getElementById("modal").classList.remove("hidden");
}

function closeModal() {
  document.getElementById("modal-backdrop").classList.add("hidden");
  document.getElementById("modal").classList.add("hidden");
}

function bindEvents() {
  document.querySelectorAll(".tab").forEach((b) => {
    b.addEventListener("click", () => switchTab(b.dataset.tab));
  });

  document.getElementById("btn-sync").addEventListener("click", async () => {
    try {
      toast("正在扫描仓库事实...");
      const res = await api("/api/sync", { method: "POST", body: "{}" });
      toast(`同步完成：${res.total} 物品 · ${(res.npcs && res.npcs.total) || 0} NPC/Boss · ${res.events_scanned || 0} 事件`);
      state.facets = null;
      switchTab(state.activeTab);
    } catch (e) {
      toast(e.message, true);
    }
  });

  document.getElementById("btn-seed-tasks").addEventListener("click", async () => {
    try {
      const res = await api("/api/sync/seed-tasks", { method: "POST", body: "{}" });
      toast(`已从 TASKS.md 导入 ${res.imported} 条待办（跳过已存在 ${res.skipped} 条）`);
      if (state.activeTab === "tasks") loadTasks();
    } catch (e) {
      toast(e.message, true);
    }
  });

  document.getElementById("btn-reap").addEventListener("click", async () => {
    const res = await api("/api/tasks/reap-expired", { method: "POST", body: "{}" });
    toast(`已回收 ${res.reaped_count} 个超时任务`);
    loadOverview();
  });

  // Item filters
  let searchTimer = null;
  document.getElementById("f-q").addEventListener("input", () => {
    clearTimeout(searchTimer);
    searchTimer = setTimeout(() => { state.itemsPage = 0; loadItems(); }, 220);
  });
  ["f-category", "f-in-game", "f-code", "f-model", "f-review", "f-playtest", "f-registered", "f-mesh"].forEach((id) => {
    document.getElementById(id).addEventListener("change", () => { state.itemsPage = 0; loadItems(); });
  });
  document.getElementById("btn-reset-filters").addEventListener("click", () => {
    ["f-q", "f-category", "f-in-game", "f-code", "f-model", "f-review", "f-playtest"].forEach((id) => {
      document.getElementById(id).value = "";
    });
    document.getElementById("f-registered").checked = false;
    document.getElementById("f-mesh").checked = false;
    state.itemsPage = 0;
    loadItems();
  });

  document.getElementById("btn-prev-page").addEventListener("click", () => {
    if (state.itemsPage > 0) { state.itemsPage -= 1; loadItems(); }
  });
  document.getElementById("btn-next-page").addEventListener("click", () => {
    state.itemsPage += 1; loadItems();
  });

  // Drawer
  document.getElementById("btn-close-drawer").addEventListener("click", closeDrawer);
  document.getElementById("drawer-backdrop").addEventListener("click", closeDrawer);
  document.getElementById("btn-save-item").addEventListener("click", () => saveCurrentItem().catch((e) => toast(e.message, true)));
  document.getElementById("btn-approve-item").addEventListener("click", () =>
    saveCurrentItem({ human_review_status: "approved" }).catch((e) => toast(e.message, true))
  );
  document.getElementById("btn-verify-playtest").addEventListener("click", () =>
    saveCurrentItem({ human_playtest_status: "verified" }).catch((e) => toast(e.message, true))
  );
  document.getElementById("btn-reject-revision").addEventListener("click", () =>
    saveCurrentItem({ human_review_status: "needs_revision", create_revision_task: true }).catch((e) => toast(e.message, true))
  );

  // NPC filters & drawer
  let npcSearchTimer = null;
  document.getElementById("fn-q").addEventListener("input", () => {
    clearTimeout(npcSearchTimer);
    npcSearchTimer = setTimeout(() => { state.npcsPage = 0; loadNpcs(); }, 220);
  });
  ["fn-role", "fn-in-game", "fn-ai", "fn-visual", "fn-review", "fn-playtest", "fn-in-game-only"].forEach((id) => {
    document.getElementById(id).addEventListener("change", () => { state.npcsPage = 0; loadNpcs(); });
  });
  document.getElementById("btn-reset-npc-filters").addEventListener("click", () => {
    ["fn-q", "fn-role", "fn-in-game", "fn-ai", "fn-visual", "fn-review", "fn-playtest"].forEach((id) => {
      document.getElementById(id).value = "";
    });
    document.getElementById("fn-in-game-only").checked = false;
    state.npcsPage = 0;
    loadNpcs();
  });
  document.getElementById("btn-npc-prev").addEventListener("click", () => {
    if (state.npcsPage > 0) { state.npcsPage -= 1; loadNpcs(); }
  });
  document.getElementById("btn-npc-next").addEventListener("click", () => {
    state.npcsPage += 1; loadNpcs();
  });
  document.getElementById("btn-close-npc-drawer").addEventListener("click", closeDrawer);
  document.getElementById("btn-save-npc").addEventListener("click", () => saveCurrentNpc().catch((e) => toast(e.message, true)));
  document.getElementById("btn-approve-npc").addEventListener("click", () =>
    saveCurrentNpc({ human_review_status: "approved" }).catch((e) => toast(e.message, true))
  );
  document.getElementById("btn-verify-npc-playtest").addEventListener("click", () =>
    saveCurrentNpc({ human_playtest_status: "verified" }).catch((e) => toast(e.message, true))
  );
  document.getElementById("btn-reject-npc-revision").addEventListener("click", () =>
    saveCurrentNpc({ human_review_status: "needs_revision", create_revision_task: true }).catch((e) => toast(e.message, true))
  );

  // Events
  document.getElementById("fe-category").addEventListener("change", loadEvents);
  document.getElementById("btn-new-event").addEventListener("click", () => openEventModal(null));

  // Subsystems & Tasks & Modal
  document.getElementById("btn-new-subsystem").addEventListener("click", () => openSubsystemModal(null));
  document.getElementById("btn-new-task").addEventListener("click", openNewTaskModal);
  document.getElementById("f-task-type").addEventListener("change", loadTasks);
  document.getElementById("btn-refresh-activity").addEventListener("click", loadApiAndActivity);
  document.getElementById("btn-close-modal").addEventListener("click", closeModal);
  document.getElementById("modal-backdrop").addEventListener("click", closeModal);
}

bindEvents();
loadOverview().catch((e) => toast(e.message, true));
