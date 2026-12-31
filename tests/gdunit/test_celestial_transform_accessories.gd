extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 celestial/time-of-day accessories and transformations:
# - Sun Stone 899: skyStoneEffects only while Main.dayTime.
# - Moon Stone 900: skyStoneEffects while !Main.dayTime || Main.eclipse.
# - Celestial Stone 1865 / Celestial Shell 3110: skyStoneEffects always (one boolean,
#   multiple sources do not stack): +4 defense, +2 lifeRegen, +0.1 melee/ranged/magic/
#   summon damage, +2 melee/ranged/magic crit, +0.1 melee speed, pickSpeed -0.15,
#   minionKB +0.5.
# - Moon Charm 485 / Moon Shell 861 / Celestial Shell 3110: wolfAcc; at night and not
#   merfolk -> Werewolf buff 28 (+1 lifeRegen, +2 melee crit, +0.051 melee damage/speed,
#   +3 defense, +0.05 move speed, jumpHeight +2 / jumpSpeed +0.2).
# - Neptune's Shell 497 / Moon Shell 861 / Celestial Shell 3110: accMerman; in wet
#   non-lava non-slime-mount liquid -> Merfolk buff 34, underwater breathing, free water
#   movement (scale 1), continuous upward swim while holding jump.
# - Hidden transformation accessory hides only the visual (hideWolf/hideMerman).

func _spawn_world(disable_physics: bool = true) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.Mana = 500
	player.ManaMax = 500
	player.Breath = 200.0
	player.Godmode = false
	if disable_physics:
		player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	for i in range(5):
		player.SetAccessoryHiddenForTest(i, false)
	player.RefreshCelestialAccessoryStateForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, world.FluidSystem, world.get_node("MainGameUI")]

func _equip_list(player: CharacterBody3D, item_ids: Array) -> void:
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	for i in range(5):
		player.SetAccessoryHiddenForTest(i, false)
	player.ClearAllBuffsForTest()
	for item_id in item_ids:
		player.GiveItem(str(item_id), 1)
		assert_bool(player.EquipAccessory(str(item_id))).override_failure_message(
			"Failed to equip " + str(item_id)).is_true()
	player.RefreshCelestialAccessoryStateForTest()

func _stats(player: CharacterBody3D) -> Dictionary:
	return {
		"defense": float(player.EffectiveDefense),
		"life_regen": float(player.LifeRegenBonus),
		"melee_dmg": float(player.MeleeDamageMultiplier) - 1.0,
		"melee_crit": float(player.MeleeCritChance),
		"melee_speed": float(player.MeleeSpeedMultiplier) - 1.0,
		"ranged_dmg": float(player.RangedDamageMultiplier) - 1.0,
		"ranged_crit": float(player.RangedCritChance),
		"magic_dmg": float(player.MagicDamageMultiplier) - 1.0,
		"magic_crit": float(player.MagicCritChance),
		"summon_dmg": float(player.SummonDamageMultiplier) - 1.0,
		"pick_speed": 1.0 - float(player.PickSpeedMultiplier),
		"minion_kb": float(player.MinionKnockbackBonus),
		"speed": float(player.EffectiveSpeed),
	}

func _diff(after: Dictionary, before: Dictionary) -> Dictionary:
	var out := {}
	for key in after:
		out[key] = float(after[key]) - float(before[key])
	return out

func _close(actual: float, expected: float, context: String, eps: float = 0.0006) -> void:
	assert_bool(absf(actual - expected) <= eps).override_failure_message(
		"%s: expected %.4f, got %.4f" % [context, expected, actual]).is_true()

func _assert_sky_deltas(d: Dictionary, context: String) -> void:
	_close(float(d["defense"]), 4.0, context + " defense")
	_close(float(d["life_regen"]), 2.0, context + " life_regen")
	_close(float(d["melee_dmg"]), 0.10, context + " melee_dmg")
	_close(float(d["melee_crit"]), 2.0, context + " melee_crit")
	_close(float(d["melee_speed"]), 0.10, context + " melee_speed")
	_close(float(d["ranged_dmg"]), 0.10, context + " ranged_dmg")
	_close(float(d["ranged_crit"]), 2.0, context + " ranged_crit")
	_close(float(d["magic_dmg"]), 0.10, context + " magic_dmg")
	_close(float(d["magic_crit"]), 2.0, context + " magic_crit")
	_close(float(d["summon_dmg"]), 0.10, context + " summon_dmg")
	_close(float(d["pick_speed"]), 0.15, context + " pick_speed")
	_close(float(d["minion_kb"]), 0.5, context + " minion_kb")

func _assert_zero_deltas(d: Dictionary, context: String) -> void:
	for key in d:
		if str(key) == "speed":
			continue
		_close(float(d[key]), 0.0, context + " " + str(key))

func _assert_werewolf_deltas(d: Dictionary, base_speed: float, context: String) -> void:
	_close(float(d["defense"]), 3.0, context + " defense")
	_close(float(d["life_regen"]), 1.0, context + " life_regen")
	_close(float(d["melee_dmg"]), 0.051, context + " melee_dmg")
	_close(float(d["melee_crit"]), 2.0, context + " melee_crit")
	_close(float(d["melee_speed"]), 0.051, context + " melee_speed")
	_close(float(d["ranged_dmg"]), 0.0, context + " ranged_dmg")
	_close(float(d["magic_dmg"]), 0.0, context + " magic_dmg")
	_close(float(d["summon_dmg"]), 0.0, context + " summon_dmg")
	_close(float(d["pick_speed"]), 0.0, context + " pick_speed")
	_close(float(d["minion_kb"]), 0.0, context + " minion_kb")
	_close(float(d["speed"]) / base_speed, 0.05, context + " speed bonus")

func test_sky_stone_time_of_day_stats_and_non_stacking() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var base := _stats(player)

	# Day: Sun Stone active, Moon Stone inactive.
	world.DayCycleNode.SetMinutes(600.0)
	_equip_list(player, ["SunStone"])
	assert_bool(player.HasSkyStoneEffects).is_true()
	_assert_sky_deltas(_diff(_stats(player), base), "SunStone day")
	_equip_list(player, ["MoonStone"])
	assert_bool(player.HasSkyStoneEffects).override_failure_message(
		"Moon Stone must be inactive during the day").is_false()
	_assert_zero_deltas(_diff(_stats(player), base), "MoonStone day")

	# Night: Moon Stone active, Sun Stone inactive.
	world.DayCycleNode.SetMinutes(1200.0)
	_equip_list(player, ["SunStone"])
	assert_bool(player.HasSkyStoneEffects).override_failure_message(
		"Sun Stone must be inactive at night").is_false()
	_assert_zero_deltas(_diff(_stats(player), base), "SunStone night")
	_equip_list(player, ["MoonStone"])
	assert_bool(player.HasSkyStoneEffects).is_true()
	_assert_sky_deltas(_diff(_stats(player), base), "MoonStone night")

	# Solar Eclipse during day: Moon Stone active (Main.eclipse) and Sun Stone still dayTime.
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.HardmodeOverrideForTest = 1
	assert_bool(world.WorldEvents.StartEclipse()).override_failure_message(
		"Eclipse should start during the day").is_true()
	_equip_list(player, ["MoonStone"])
	assert_bool(player.HasSkyStoneEffects).override_failure_message(
		"Moon Stone must be active during a Solar Eclipse").is_true()
	_assert_sky_deltas(_diff(_stats(player), base), "MoonStone eclipse")
	_equip_list(player, ["SunStone"])
	assert_bool(player.HasSkyStoneEffects).override_failure_message(
		"Sun Stone must remain active during daytime eclipse").is_true()
	_assert_sky_deltas(_diff(_stats(player), base), "SunStone eclipse")
	world.WorldEvents.StopEclipse()

	# Celestial Stone always active day and night.
	world.DayCycleNode.SetMinutes(600.0)
	_equip_list(player, ["CelestialStone"])
	assert_bool(player.HasSkyStoneEffects).is_true()
	_assert_sky_deltas(_diff(_stats(player), base), "CelestialStone day")
	world.DayCycleNode.SetMinutes(1200.0)
	player.RefreshCelestialAccessoryStateForTest()
	assert_bool(player.HasSkyStoneEffects).is_true()
	_assert_sky_deltas(_diff(_stats(player), base), "CelestialStone night")

	# Celestial Shell day: sky stone stats only.
	world.DayCycleNode.SetMinutes(600.0)
	_equip_list(player, ["CelestialShell"])
	assert_bool(player.HasSkyStoneEffects).is_true()
	_assert_sky_deltas(_diff(_stats(player), base), "CelestialShell day")

	# Multiple skyStoneEffects sources are boolean and do not stack.
	_equip_list(player, ["CelestialStone", "SunStone", "MoonStone", "CelestialShell"])
	assert_bool(player.HasSkyStoneEffects).is_true()
	_assert_sky_deltas(_diff(_stats(player), base), "non-stacking day sky stones")

	# Celestial Shell night combines one sky suite with one werewolf transform.
	world.DayCycleNode.SetMinutes(1200.0)
	player.RefreshCelestialAccessoryStateForTest()
	assert_bool(player.WerewolfActive).is_true()
	var night_delta := _diff(_stats(player), base)
	_close(float(night_delta["defense"]), 7.0, "CelestialShell night defense (4 sky + 3 wolf)")
	_close(float(night_delta["life_regen"]), 3.0, "CelestialShell night life_regen")
	_close(float(night_delta["melee_dmg"]), 0.151, "CelestialShell night melee_dmg")
	_close(float(night_delta["melee_crit"]), 4.0, "CelestialShell night melee_crit")
	_close(float(night_delta["melee_speed"]), 0.151, "CelestialShell night melee_speed")
	_close(float(night_delta["ranged_dmg"]), 0.10, "CelestialShell night ranged_dmg")
	_close(float(night_delta["ranged_crit"]), 2.0, "CelestialShell night ranged_crit")
	_close(float(night_delta["magic_dmg"]), 0.10, "CelestialShell night magic_dmg")
	_close(float(night_delta["magic_crit"]), 2.0, "CelestialShell night magic_crit")
	_close(float(night_delta["summon_dmg"]), 0.10, "CelestialShell night summon_dmg")
	_close(float(night_delta["pick_speed"]), 0.15, "CelestialShell night pick_speed")
	_close(float(night_delta["minion_kb"]), 0.5, "CelestialShell night minion_kb")

	await Helper.dispose_world(self, world)

func test_wolf_and_merman_transform_buffs_stats_and_visuals() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[3]
	var base := _stats(player)
	var base_speed := float(base["speed"])

	# Moon Charm at night: werewolf buff + stats + transform visual.
	world.DayCycleNode.SetMinutes(1200.0)
	_equip_list(player, ["MoonCharm"])
	assert_bool(player.HasWolfAccessory).is_true()
	assert_bool(player.HasMermanAccessory).is_false()
	assert_bool(player.WerewolfActive).is_true()
	assert_bool(player.HasBuff("Werewolf")).is_true()
	assert_bool(player.WerewolfTransformActive).is_true()
	assert_bool(player.WerewolfVisualActive).is_true()
	_assert_werewolf_deltas(_diff(_stats(player), base), base_speed, "MoonCharm night")

	# HUD shows the Werewolf buff icon/name with hidden timer (buffNoTimeDisplay[28]).
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ui.VisibleBuffSlotCount)).is_greater_equal(1)
	var icon0 := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon0).is_not_null()
	if icon0 != null:
		var icon_tex := icon0.find_child("Icon", true, false) as TextureRect
		assert_object(icon_tex).is_not_null()
		if icon_tex != null and icon_tex.texture != null:
			assert_str(str(icon_tex.texture.resource_path)).ends_with("Buff_28.png")
		var time_label := icon0.find_child("Time", true, false) as Label
		if time_label != null:
			assert_str(str(time_label.text)).override_failure_message(
				"Werewolf buff timer must be hidden (buffNoTimeDisplay)").is_empty()

	# Day removes werewolf.
	world.DayCycleNode.SetMinutes(600.0)
	player.RefreshCelestialAccessoryStateForTest()
	assert_bool(player.WerewolfActive).is_false()
	assert_bool(player.HasBuff("Werewolf")).is_false()
	assert_bool(player.WerewolfTransformActive).is_false()
	assert_bool(player.WerewolfVisualActive).is_false()
	_assert_zero_deltas(_diff(_stats(player), base), "MoonCharm day")

	# Moon Shell: night dry -> werewolf; wet water -> merfolk (werewolf suppressed).
	world.DayCycleNode.SetMinutes(1200.0)
	_equip_list(player, ["MoonShell"])
	assert_bool(player.HasWolfAccessory).is_true()
	assert_bool(player.HasMermanAccessory).is_true()
	assert_bool(player.WerewolfActive).is_true()
	player.SetBodyFluidForTest(1)
	assert_bool(player.MermanActive).is_true()
	assert_bool(player.HasBuff("Merfolk")).is_true()
	assert_bool(player.WerewolfActive).is_false()
	assert_bool(player.HasBuff("Werewolf")).is_false()
	assert_bool(player.MermanTransformActive).is_true()
	assert_bool(player.MermanVisualActive).is_true()
	_assert_zero_deltas(_diff(_stats(player), base), "MoonShell merfolk water")
	# Lava does not trigger merfolk (vanilla flag10 !lavaWet).
	player.SetBodyFluidForTest(2)
	assert_bool(player.MermanActive).is_false()
	assert_bool(player.WerewolfActive).is_true()
	# Back in water then out: Merfolk buff expires naturally after 2 ticks.
	player.SetBodyFluidForTest(1)
	assert_bool(player.MermanActive).is_true()
	player.SetBodyFluidForTest(0)
	player.ProcessBuffsForTest(0.1)
	player.RefreshCelestialAccessoryStateForTest()
	assert_bool(player.HasBuff("Merfolk")).is_false()
	assert_bool(player.WerewolfActive).is_true()

	# Moon Charm alone has no accMerman: wet night stays werewolf.
	_equip_list(player, ["MoonCharm"])
	player.SetBodyFluidForTest(1)
	assert_bool(player.MermanActive).is_false()
	assert_bool(player.WerewolfActive).is_true()
	player.SetBodyFluidForTest(0)

	# Hidden accessory only hides visual; stats/transform remain active.
	player.SetAccessoryHiddenForTest(0, true)
	assert_bool(player.WerewolfTransformActive).is_true()
	assert_bool(player.WerewolfVisualActive).is_false()
	assert_bool(player.WerewolfActive).is_true()
	player.SetAccessoryHiddenForTest(0, false)
	assert_bool(player.WerewolfVisualActive).is_true()

	_equip_list(player, ["MoonShell"])
	player.SetBodyFluidForTest(1)
	assert_bool(player.MermanVisualActive).is_true()
	player.SetAccessoryHiddenForTest(0, true)
	assert_bool(player.MermanTransformActive).is_true()
	assert_bool(player.MermanVisualActive).is_false()
	assert_bool(player.MermanActive).is_true()
	player.SetAccessoryHiddenForTest(0, false)
	assert_bool(player.MermanVisualActive).is_true()
	player.SetBodyFluidForTest(0)

	await Helper.dispose_world(self, world)

func test_neptunes_shell_merman_breath_swim_and_buff_expiry() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fluids = holder[2]
	var ui: Control = holder[3]
	world.DayCycleNode.SetMinutes(600.0)
	_equip_list(player, ["NeptunesShell"])
	assert_bool(player.HasMermanAccessory).is_true()
	assert_bool(player.HasWolfAccessory).is_false()
	assert_bool(player.MermanActive).is_false()

	# Pool around the settled player; body fluid sampled by Move.
	var rest_pos: Vector3 = player.global_position
	var pool_center := Vector3(rest_pos.x, rest_pos.y + 3.0, rest_pos.z)
	fluids.AddFluidBox("MermanPool", 1, pool_center, Vector3(8.0, 10.0, 8.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(int(player.BodyFluidType)).override_failure_message(
		"Player body should sample Water in MermanPool").is_equal(1)
	assert_bool(player.MermanActive).is_true()
	assert_bool(player.HasBuff("Merfolk")).is_true()
	assert_bool(player.MermanTransformActive).is_true()
	assert_bool(player.MermanVisualActive).is_true()

	# Vanilla CheckDrowning: accMerman clears drowning -> no breath loss / damage.
	player.Breath = 100.0
	var health_before := float(player.Health)
	for _i in range(60):
		await get_tree().physics_frame
	assert_bool(float(player.Breath) >= 100.0).override_failure_message(
		"Merfolk must not lose breath underwater (breath=%.1f)" % float(player.Breath)).is_true()
	_close(float(player.Health), health_before, "Merfolk underwater health")

	# Continuous upward swim while holding jump (vanilla merman jump branch).
	player.global_position = pool_center
	player.velocity = Vector3.ZERO
	await get_tree().physics_frame
	await get_tree().physics_frame
	var swim_start_y := float(player.global_position.y)
	Input.action_press("jump")
	await get_tree().physics_frame
	await get_tree().physics_frame
	var swim_vy := float(player.velocity.y)
	assert_bool(swim_vy > 8.0).override_failure_message(
		"Merman holding jump should swim upward continuously (vy=%.2f)" % swim_vy).is_true()
	for _i in range(14):
		await get_tree().physics_frame
	var held_vy := float(player.velocity.y)
	var swim_rise := float(player.global_position.y) - swim_start_y
	Input.action_release("jump")
	assert_bool(held_vy > 7.0).override_failure_message(
		"Merman holding jump must keep upward velocity (vy=%.2f)" % held_vy).is_true()
	assert_bool(swim_rise > 1.0).override_failure_message(
		"Merman should rise while holding jump (rise=%.2f)" % swim_rise).is_true()

	# Free water movement: merman skips WetCollision 0.5 scale (DryCollision scale 1).
	player.global_position = pool_center
	player.velocity = Vector3.ZERO
	await get_tree().physics_frame
	Input.action_press("move_right")
	for _i in range(30):
		await get_tree().physics_frame
	var horiz_speed := Vector2(player.velocity.x, player.velocity.z).length()
	Input.action_release("move_right")
	assert_bool(horiz_speed > 4.0).override_failure_message(
		"Merfolk water movement should use full speed scale (horiz=%.2f)" % horiz_speed).is_true()

	# Merfolk buff icon/name on HUD while transformed.
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ui.VisibleBuffSlotCount)).is_greater_equal(1)
	var merfolk_found := false
	for i in range(4):
		var slot := ui.find_child("BuffIcon_%d" % i, true, false) as Control
		if slot == null or not slot.visible:
			continue
		var tex := slot.find_child("Icon", true, false) as TextureRect
		if tex != null and tex.texture != null and str(tex.texture.resource_path).ends_with("Buff_34.png"):
			merfolk_found = true
	assert_bool(merfolk_found).override_failure_message(
		"Merfolk buff should display Buff_34.png on HUD").is_true()

	# Leaving water clears merman and the 2-tick Merfolk buff expires.
	player.global_position = Vector3(rest_pos.x, rest_pos.y + 20.0, rest_pos.z)
	player.velocity = Vector3.ZERO
	for _i in range(4):
		await get_tree().physics_frame
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.MermanActive).is_false()
	assert_int(int(player.BodyFluidType)).is_equal(0)
	assert_bool(player.HasBuff("Merfolk")).is_false()
	assert_bool(player.MermanVisualActive).is_false()
	# Out of water and daytime: no werewolf either.
	assert_bool(player.WerewolfActive).is_false()

	# Buff localization keys from vanilla translation packs.
	for key in ["Game.BuffName.Werewolf", "Game.BuffName.Merfolk",
			"Game.BuffDescription.Werewolf", "Game.BuffDescription.Merfolk"]:
		var translated := str(TranslationServer.translate(key))
		assert_bool(translated != key and not translated.is_empty()).override_failure_message(
			"Missing translation for " + key).is_true()

	await Helper.dispose_world(self, world)

func test_werewolf_jump_bonus_and_buff_icons() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	assert_bool(ResourceLoader.exists("res://resources/images/Buff_28.png")).is_true()
	assert_bool(ResourceLoader.exists("res://resources/images/Buff_34.png")).is_true()

	# Night Moon Charm: jumpSpeed 5.01 + 0.2 = 5.21 px/tick.
	world.DayCycleNode.SetMinutes(1200.0)
	_equip_list(player, ["MoonCharm"])
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.velocity = Vector3.ZERO
	Input.action_press("jump")
	await get_tree().physics_frame
	await get_tree().physics_frame
	var night_vy := float(player.velocity.y)
	Input.action_release("jump")
	# 5.21 * 1.875 - 0.4 * 112.5 / 60 = 9.01875 m/s.
	_close(night_vy, 9.01875, "werewolf jump speed", 0.25)
	assert_bool(night_vy > 8.9).override_failure_message(
		"Werewolf jump should exceed base 5.01 px/tick jump (vy=%.2f)" % night_vy).is_true()

	# Wait to land, then day removes werewolf and jump speed returns to base 5.01.
	for _i in range(300):
		await get_tree().physics_frame
		if player.is_on_floor() and absf(float(player.velocity.y)) < 0.2:
			break
	world.DayCycleNode.SetMinutes(600.0)
	player.RefreshCelestialAccessoryStateForTest()
	await get_tree().physics_frame
	player.velocity = Vector3.ZERO
	Input.action_press("jump")
	await get_tree().physics_frame
	await get_tree().physics_frame
	var day_vy := float(player.velocity.y)
	Input.action_release("jump")
	# 5.01 * 1.875 - 0.75 = 8.64375 m/s.
	_close(day_vy, 8.64375, "base jump speed", 0.25)
	assert_bool(day_vy < 8.9).override_failure_message(
		"Without werewolf base jump should be 5.01 px/tick (vy=%.2f)" % day_vy).is_true()

	await Helper.dispose_world(self, world)
