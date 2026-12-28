extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-FOOD-WELLFED-FULL-AND-FOOD-CATALOG-BATCH:
# - Real new food items CookedFish (Well Fed), IceCream (Plenty Satisfied) and BBQRibs
#   (Exquisitely Stuffed) replace each other through the WellFed buff group and expose
#   vanilla Player.cs buffType 26/206/207 full stats: defense, move speed, all damage,
#   melee/ranged/magic crit, melee speed, minion knockback and pickSpeed reduction.
# - Buff bar renders Buff_26 / Buff_206 / Buff_207 with name/description tooltip; QuickBuff
#   skips Well Fed foods while the same-group buff is active.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.velocity = Vector3.ZERO
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	get_tree().root.push_input(motion, true)

func _assert_tier(player: CharacterBody3D, ui: Control, baseline: Dictionary, tier: String,
		icon_name: String, buff_name_key: String, buff_desc_key: String,
		def_bonus: int, speed_bonus: float, damage_bonus: float, crit_bonus: int,
		melee_speed_bonus: float, minion_kb_bonus: float, pick_reduction: float, duration: float) -> void:
	assert_bool(player.HasBuff(tier)).override_failure_message(
		"Expected active buff " + tier).is_true()
	var remaining := float(player.GetBuffRemainingTime(tier))
	assert_bool(remaining > duration - 5.0 and remaining <= duration).override_failure_message(
		"%s duration expected ~%.1fs got %.2f" % [tier, duration, remaining]).is_true()
	assert_int(int(player.EffectiveDefense)).override_failure_message(
		tier + " defense").is_equal(int(baseline["def"]) + def_bonus)
	assert_bool(absf((float(player.EffectiveSpeed) - float(baseline["speed"])) -
		float(baseline["move"]) * speed_bonus) < 0.01).override_failure_message(
		tier + " move speed").is_true()
	for stat_name in ["melee_dmg", "ranged_dmg", "magic_dmg", "summon_dmg"]:
		var prop: String = {
			"melee_dmg": "MeleeDamageMultiplier",
			"ranged_dmg": "RangedDamageMultiplier",
			"magic_dmg": "MagicDamageMultiplier",
			"summon_dmg": "SummonDamageMultiplier",
		}[stat_name]
		assert_bool(absf(float(player.get(prop)) - (float(baseline[stat_name]) + damage_bonus)) < 0.0001).override_failure_message(
			"%s %s expected +%f got %f" % [tier, stat_name, damage_bonus, float(player.get(prop))]).is_true()
	for crit_name in ["melee_crit", "ranged_crit", "magic_crit"]:
		var prop: String = {
			"melee_crit": "MeleeCritChance",
			"ranged_crit": "RangedCritChance",
			"magic_crit": "MagicCritChance",
		}[crit_name]
		assert_int(int(player.get(prop))).override_failure_message(
			"%s %s expected +%d" % [tier, crit_name, crit_bonus]).is_equal(int(baseline[crit_name]) + crit_bonus)
	assert_bool(absf(float(player.MeleeSpeedMultiplier) - (float(baseline["melee_speed"]) + melee_speed_bonus)) < 0.0001).override_failure_message(
		tier + " melee speed").is_true()
	assert_bool(absf(float(player.MinionKnockbackBonus) - (float(baseline["minion_kb"]) + minion_kb_bonus)) < 0.0001).override_failure_message(
		tier + " minion knockback").is_true()
	assert_bool(absf(float(player.PickSpeedMultiplier) - (1.0 - pick_reduction)) < 0.0001).override_failure_message(
		tier + " pick speed").is_true()

	# Buff bar renders the vanilla Buff_26/206/207 icon and localized name/description.
	assert_int(int(ui.VisibleBuffSlotCount)).is_equal(1)
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon).override_failure_message("Missing buff icon slot for " + tier).is_not_null()
	if icon != null:
		var icon_tex := icon.find_child("Icon", true, false) as TextureRect
		assert_object(icon_tex).is_not_null()
		if icon_tex != null and icon_tex.texture != null:
			assert_str(str(icon_tex.texture.resource_path)).ends_with(icon_name)
		_push_motion(icon.get_global_rect().get_center())
		await get_tree().process_frame
		await get_tree().process_frame
		var buff_tip := ui.find_child("BuffTooltip", true, false) as Control
		assert_bool(buff_tip.is_visible_in_tree()).override_failure_message(
			tier + " buff tooltip should be visible").is_true()
		var tip_text := str((ui.find_child("BuffTooltipText", true, false) as Label).text)
		assert_bool(tip_text.contains(_tr(buff_name_key)) and tip_text.contains(_tr(buff_desc_key))).override_failure_message(
			tier + " tooltip mismatch: " + tip_text).is_true()

func test_well_fed_full_stats_and_three_food_tiers() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.ClearMainInventory()
	player.GiveItem("CookedFish", 1)
	player.GiveItem("IceCream", 1)
	player.GiveItem("BBQRibs", 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	var baseline := {
		"def": float(player.EffectiveDefense),
		"speed": float(player.EffectiveSpeed),
		"move": float(player.Speed),
		"melee_dmg": float(player.MeleeDamageMultiplier),
		"ranged_dmg": float(player.RangedDamageMultiplier),
		"magic_dmg": float(player.MagicDamageMultiplier),
		"summon_dmg": float(player.SummonDamageMultiplier),
		"melee_crit": float(player.MeleeCritChance),
		"ranged_crit": float(player.RangedCritChance),
		"magic_crit": float(player.MagicCritChance),
		"melee_speed": float(player.MeleeSpeedMultiplier),
		"minion_kb": float(player.MinionKnockbackBonus),
	}

	# 1) CookedFish: vanilla buff 26 Well Fed, 28800 ticks = 480s.
	assert_int(int(player.CountInventoryItem("CookedFish"))).is_equal(1)
	player.SelectHotbarSlot(0)
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("CookedFish"))).is_equal(0)
	await _assert_tier(player, ui, baseline, "WellFed1", "Buff_26.png",
		"Game.BuffName.WellFed", "Game.BuffDescription.WellFed",
		2, 0.20, 0.05, 2, 0.05, 0.5, 0.05, 480.0)

	# 2) IceCream: vanilla buff 206 Plenty Satisfied, 50400 ticks = 840s, replaces WellFed1.
	player.SelectHotbarSlot(1)
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("IceCream"))).is_equal(0)
	assert_bool(player.HasBuff("WellFed1")).is_false()
	await _assert_tier(player, ui, baseline, "WellFed2", "Buff_206.png",
		"Game.BuffName.WellFed2", "Game.BuffDescription.WellFed2",
		3, 0.30, 0.075, 3, 0.075, 0.75, 0.10, 840.0)

	# 3) BBQRibs: vanilla buff 207 Exquisitely Stuffed, 86400 ticks = 1440s, replaces WellFed2.
	player.SelectHotbarSlot(2)
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("BBQRibs"))).is_equal(0)
	assert_bool(player.HasBuff("WellFed2")).is_false()
	await _assert_tier(player, ui, baseline, "WellFed3", "Buff_207.png",
		"Game.BuffName.WellFed3", "Game.BuffDescription.WellFed3",
		4, 0.40, 0.10, 4, 0.10, 1.0, 0.15, 1440.0)

	# QuickBuff skips same-group food while WellFed3 active.
	player.GiveItem("CookedFish", 1)
	assert_bool(player.QuickBuff()).override_failure_message(
		"QuickBuff must skip Well Fed foods while WellFed3 is active").is_false()
	assert_int(int(player.CountInventoryItem("CookedFish"))).is_equal(1)
	assert_bool(player.HasBuff("WellFed3")).is_true()

	player.RemoveBuff("WellFed3")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("WellFed3")).is_false()
	assert_int(int(player.EffectiveDefense)).is_equal(int(baseline["def"]))
	assert_bool(absf(float(player.MeleeDamageMultiplier) - float(baseline["melee_dmg"])) < 0.0001).is_true()
	assert_bool(absf(float(player.PickSpeedMultiplier) - 1.0) < 0.0001).is_true()
	ui.SetPlayerInventoryOpen(false)
	player.ClearMainInventory()
	await Helper.dispose_world(self, world)

func _wait_use_cooldown(player: CharacterBody3D) -> void:
	for _i in range(120):
		await get_tree().process_frame
		if float(player.UseCooldownRemaining) <= 0.001:
			return

func test_well_fed_melee_pick_timing_and_expert_regen() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearMainInventory()
	player.RemoveBuff("WellFed1")
	player.RemoveBuff("WellFed2")
	player.RemoveBuff("WellFed3")
	await get_tree().process_frame
	await get_tree().process_frame

	# Melee swing/use cooldown consumes MeleeSpeedMultiplier (WoodenSword, vanilla melee).
	player.GiveItem("WoodenSword", 1)
	player.SelectHotbarSlot(0)
	await _wait_use_cooldown(player)
	player.UseSelectedItem()
	var base_swing := float(player.LastSwingDuration)
	var base_melee_cd := float(player.UseCooldownRemaining)
	assert_bool(base_melee_cd > 0.2).override_failure_message(
		"WoodenSword base cooldown unexpectedly low: %f" % base_melee_cd).is_true()
	await _wait_use_cooldown(player)
	player.ApplyBuff("WellFed3", 60.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("WellFed3")).is_true()
	assert_bool(absf(float(player.MeleeSpeedMultiplier) - 1.10) < 0.0001).is_true()
	player.UseSelectedItem()
	var boosted_swing := float(player.LastSwingDuration)
	var boosted_melee_cd := float(player.UseCooldownRemaining)
	assert_bool(absf(boosted_swing - base_swing / 1.10) < 0.003).override_failure_message(
		"Well Fed3 melee swing duration expected %f got %f" % [base_swing / 1.10, boosted_swing]).is_true()
	assert_bool(absf(boosted_melee_cd - base_melee_cd / 1.10) < 0.005).override_failure_message(
		"Well Fed3 melee cooldown expected %f got %f" % [base_melee_cd / 1.10, boosted_melee_cd]).is_true()
	await _wait_use_cooldown(player)
	player.RemoveBuff("WellFed3")
	await get_tree().process_frame
	await get_tree().process_frame

	# Tool cooldown consumes PickSpeedMultiplier (CopperPickaxe -15% at Well Fed3).
	player.ClearMainInventory()
	player.GiveItem("CopperPickaxe", 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	assert_bool(absf(float(player.PickSpeedMultiplier) - 1.0) < 0.0001).is_true()
	player.UseSelectedItem()
	var base_pick_cd := float(player.UseCooldownRemaining)
	assert_bool(base_pick_cd > 0.2).override_failure_message(
		"CopperPickaxe base cooldown unexpectedly low: %f" % base_pick_cd).is_true()
	await _wait_use_cooldown(player)
	player.ApplyBuff("WellFed3", 60.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(absf(float(player.PickSpeedMultiplier) - 0.85) < 0.0001).is_true()
	player.UseSelectedItem()
	var boosted_pick_cd := float(player.UseCooldownRemaining)
	# Vanilla itemTime = (int)(useTime * pickSpeed): int(15 * 0.85) = 12 ticks, not 12.75.
	var expected_pick_cd := float(int(15.0 * 0.85)) / 60.0
	assert_bool(absf(boosted_pick_cd - expected_pick_cd) < 0.002).override_failure_message(
		"Well Fed3 pickaxe cooldown expected %f got %f" % [expected_pick_cd, boosted_pick_cd]).is_true()
	await _wait_use_cooldown(player)
	player.RemoveBuff("WellFed3")
	await get_tree().process_frame
	await get_tree().process_frame

	# Expert natural regen penalty is lifted by any Well Fed tier (vanilla !wellFed check).
	world.SetWorldDifficulty("Classic")
	assert_bool(absf(float(player.NaturalHealthRegenInterval) - 4.5) < 0.001).is_true()
	world.SetWorldDifficulty("Expert")
	assert_bool(absf(float(player.NaturalHealthRegenInterval) - 9.0) < 0.001).override_failure_message(
		"Expert without Well Fed should double natural regen interval, got %f" % float(player.NaturalHealthRegenInterval)).is_true()
	player.ApplyBuff("WellFed1", 60.0)
	assert_bool(absf(float(player.NaturalHealthRegenInterval) - 4.5) < 0.001).override_failure_message(
		"Expert with Well Fed should restore normal regen interval").is_true()
	world.SetWorldDifficulty("Master")
	player.RemoveBuff("WellFed1")
	assert_bool(absf(float(player.NaturalHealthRegenInterval) - 9.0) < 0.001).is_true()
	player.ApplyBuff("WellFed2", 60.0)
	assert_bool(absf(float(player.NaturalHealthRegenInterval) - 4.5) < 0.001).is_true()
	world.SetWorldDifficulty("Classic")
	player.RemoveBuff("WellFed2")
	await get_tree().process_frame
	player.ClearMainInventory()
	await Helper.dispose_world(self, world)
