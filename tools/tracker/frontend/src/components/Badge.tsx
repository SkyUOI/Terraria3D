import { useI18n } from "../i18n";
import type { Dict } from "../i18n/zh";

const COLOR_CLASS: Record<string, string> = {
  not_added: "b-gray",
  registered_stub: "b-yellow",
  obtainable: "b-blue",
  complete: "b-green",
  none: "b-gray",
  generic_reuse: "b-cyan",
  simplified: "b-blue",
  vanilla_faithful: "b-green",
  billboard_2d: "b-yellow",
  experimental_glb: "b-purple",
  voxel_mapped: "b-cyan",
  integrated_3d: "b-blue",
  polished: "b-green",
  hd2d_sprite: "b-cyan",
  model_3d: "b-blue",
  unreviewed: "b-gray",
  needs_revision: "b-red",
  approved: "b-green",
  untested: "b-gray",
  has_issues: "b-red",
  verified: "b-green",
  not_started: "b-gray",
  prototyping: "b-yellow",
  functional: "b-blue",
  vanilla_parity: "b-purple",
  boss: "b-red",
  boss_part: "b-purple",
  town_npc: "b-green",
  town_pet: "b-cyan",
  critter: "b-yellow",
  enemy: "b-blue",
  invasion: "b-red",
  lunar_moon: "b-purple",
  special: "b-yellow",
  weather: "b-cyan",
  low: "b-green",
  medium: "b-blue",
  high: "b-yellow",
  expert: "b-red",
};

export function Badge({ group, value }: { group: keyof Dict["enums"]; value: string }) {
  const { enumLabel } = useI18n();
  const cls = COLOR_CLASS[value] || "b-gray";
  return <span className={`badge ${cls}`}>{enumLabel(group, value)}</span>;
}
