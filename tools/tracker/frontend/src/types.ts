export type Role = "public" | "contributor" | "reviewer" | "admin";

export interface AuthState {
  authenticated: boolean;
  owner_name: string;
  role: Role;
  auth_required: boolean;
  public_mode: boolean;
  token_id?: number;
}

export interface ApiTokenInfo {
  id: number;
  owner_name: string;
  role: "contributor" | "reviewer" | "admin";
  token_prefix: string;
  revoked: boolean;
  created_at: string;
  last_used_at: string;
  token?: string;
}

export interface ItemRecord {
  id: number;
  internal_name: string;
  zh_name: string;
  en_name: string;
  category: string;
  csv_status: string;
  csv_impl: string;
  experimental_model: string;
  experimental_tris: number | null;
  representative_id: number | null;
  scanned_registered: boolean;
  scanned_register_source: string;
  scanned_has_icon: boolean;
  scanned_has_drop_mesh: boolean;
  scanned_code_files: string[];
  scanned_test_files: string[];
  last_scanned_at: string;
  in_game_status: string;
  code_status: string;
  model_status: string;
  human_review_status: string;
  human_playtest_status: string;
  deviations: string;
  review_notes: string;
  playtest_notes: string;
  subsystem_key: string;
  updated_at: string;
  related_tasks?: TaskRecord[];
  created_revision_task_id?: string;
}

export interface NpcRecord {
  id: number;
  internal_name: string;
  zh_name: string;
  en_name: string;
  role: string;
  event_key: string;
  scanned_in_game: boolean;
  scanned_has_sprite: boolean;
  scanned_has_3d_model: boolean;
  scanned_code_files: string[];
  scanned_test_files: string[];
  last_scanned_at: string;
  in_game_status: string;
  ai_status: string;
  visual_status: string;
  human_review_status: string;
  human_playtest_status: string;
  deviations: string;
  review_notes: string;
  playtest_notes: string;
  updated_at: string;
  related_tasks?: TaskRecord[];
  created_revision_task_id?: string;
}

export interface EventRecord {
  key: string;
  name: string;
  name_en: string;
  category: string;
  status: string;
  completion_pct: number;
  has_trigger: boolean;
  has_enemies: boolean;
  has_boss: boolean;
  has_drops: boolean;
  has_hud: boolean;
  has_save_sync: boolean;
  has_multiplayer: boolean;
  human_reviewed: boolean;
  human_playtested: boolean;
  scanned_code_files: string[];
  scanned_test_files: string[];
  vanilla_refs: string[];
  gaps: string;
  gaps_en: string;
  notes: string;
  updated_at: string;
}

export interface SubsystemRecord {
  key: string;
  name: string;
  name_en: string;
  area: string;
  status: string;
  completion_pct: number;
  human_reviewed: boolean;
  human_playtested: boolean;
  owner_files: string[];
  vanilla_refs: string[];
  gaps: string;
  gaps_en: string;
  notes: string;
  updated_at: string;
}

export interface TaskRecord {
  id: string;
  title: string;
  description: string;
  task_type: string;
  priority: number;
  status: string;
  subsystem_key: string;
  event_key: string;
  item_ids: number[];
  npc_ids: number[];
  vanilla_refs: string[];
  owned_files: string[];
  acceptance_gate: string;
  claimed_by: string;
  branch: string;
  claimed_at: string;
  lease_expires_at: string;
  evidence: Record<string, unknown>;
  created_at: string;
  updated_at: string;
}

export interface OverviewData {
  items: {
    total: number;
    scanned_registered: number;
    scanned_has_icon: number;
    scanned_has_drop_mesh: number;
    last_scanned_at: string;
    in_game_status: Record<string, number>;
    code_status: Record<string, number>;
    model_status: Record<string, number>;
    human_review_status: Record<string, number>;
    human_playtest_status: Record<string, number>;
  };
  npcs: {
    total: number;
    boss_total: number;
    boss_in_game: number;
    town_total: number;
    town_in_game: number;
    by_role: Record<string, number>;
    in_game_status: Record<string, number>;
    ai_status: Record<string, number>;
    visual_status: Record<string, number>;
    human_review_status: Record<string, number>;
    human_playtest_status: Record<string, number>;
  };
  events: {
    total: number;
    avg_completion_pct: number;
    human_reviewed: number;
    human_playtested: number;
    by_status: Record<string, number>;
  };
  subsystems: {
    total: number;
    avg_completion_pct: number;
    human_reviewed: number;
    human_playtested: number;
    by_status: Record<string, number>;
  };
  tasks: {
    by_status: Record<string, number>;
    active_agents: Array<{
      claimed_by: string;
      task_id: string;
      title: string;
      branch: string;
      owned_files: string[];
      lease_expires_at: string;
    }>;
  };
}

export interface FacetsData {
  categories: Array<{ name: string; count: number }>;
  enums: Record<string, string[]>;
}

export interface ActivityRecord {
  id: number;
  actor: string;
  action: string;
  target_type: string;
  target_id: string;
  details: Record<string, unknown>;
  created_at: string;
}

export interface ApiEndpointDoc {
  method: string;
  path: string;
  desc: string;
}
