extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const PLAYER_DEATH := Color8(225, 25, 25)


func _spawn_world(disable_player_physics: bool = true) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var state: Dictionary = await Helper.spawn_clean_world(self, disable_player_physics)
	var world: Node = state["world"]
	var player: CharacterBody3D = state["player"]
	var ui: Control = world.get_node("MainGameUI")
	get_tree().current_scene = world
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	player.HealthMax = 100
	player.Health = 100
	player.ResetDamageInvincibilityForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]


func _cleanup_flags(world: Node, player: CharacterBody3D) -> void:
	player.VampireExposureOverrideModeForTest = -1
	player.ChaosStateGenderRollOverrideForTest = -1
	world.SetSpecialSeedFlagsForTest(false, false, false)
	world.SetSkyblockWorldForTest(false)
	world.SetDontStarveWorldForTest(false)
	await Helper.dispose_world(self, world)


func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))


func _fmt(key: String, args: Array) -> String:
	return _tr(key).format(args)


func _last_text(ui: Node) -> String:
	var count := int(ui.StatusFeedCount)
	return str(ui.StatusFeedText(count - 1)) if count > 0 else ""


func _last_color(ui: Node) -> Color:
	var count := int(ui.StatusFeedCount)
	return ui.ChatVisibleLineColor(count - 1) if count > 0 else Color.TRANSPARENT


func test_constant_hunger_electrified_spored_and_vampire_deaths() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var player_name := str(player.PlayerName)
	player.DeathTextRollOverrideForTest = 1

	# Constant hunger: Peckish -> Hungry -> Starving (ByOther 18).
	world.SetDontStarveWorldForTest(true)
	player.ClearAllBuffsForTest()
	player.AdvanceVanillaDeathTriggersForTest(1)
	assert_bool(player.HasBuff("NeutralHunger")).override_failure_message(
		"Constant world must start with Peckish/NeutralHunger").is_true()
	player.RemoveBuff("NeutralHunger")
	player.ApplyBuff("NeutralHunger", 0.01)
	player.AdvanceVanillaDeathTriggersForTest(1)
	assert_bool(player.HasBuff("Hunger")).override_failure_message(
		"Peckish must transition to Hungry after timer expiry").is_true()
	player.RemoveBuff("Hunger")
	player.ApplyBuff("Hunger", 0.01)
	player.AdvanceVanillaDeathTriggersForTest(1)
	assert_bool(player.HasBuff("Starving")).override_failure_message(
		"Hungry must transition to permanent Starving after timer expiry").is_true()
	player.Health = 1
	player.ResetDamageInvincibilityForTest()
	ui.ClearChatMonitor()
	player.AdvanceVanillaDeathTriggersForTest(125)
	assert_int(int(player.LastDeathCauseForTest)).override_failure_message(
		"Starving damage must record ByOther(18)").is_equal(18)
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathText.Starved_1")
	assert_str(_last_text(ui)).is_equal(_fmt("Main.DeathText.Starved_1", [player_name]))
	assert_bool(_last_color(ui).is_equal_approx(PLAYER_DEATH)).is_true()
	world.SetDontStarveWorldForTest(false)
	player.ClearAllBuffsForTest()

	# Electrified: 4 HP/s standing, 20 HP/s moving; lethal drains use ByOther(10).
	player.Health = 100
	player.ApplyBuff("Electrified", 5.0)
	ui.ClearChatMonitor()
	Input.action_press("move_right")
	player.AdvanceVanillaDeathTriggersForTest(60)
	Input.action_release("move_right")
	assert_int(int(player.ElectrifiedMovementDamageEvents)).override_failure_message(
		"Moving under Electrified must apply the extra movement drain").is_greater(0)
	player.ClearAllBuffsForTest()
	player.Health = 5
	player.ApplyBuff("Electrified", 5.0)
	ui.ClearChatMonitor()
	player.AdvanceVanillaDeathTriggersForTest(180)
	assert_int(int(player.LastDeathCauseForTest)).is_equal(10)
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathText.Electrocuted_1")
	assert_str(_last_text(ui)).is_equal(_fmt("Main.DeathText.Electrocuted_1", [player_name]))
	player.ClearAllBuffsForTest()

	# Spored: 15 HP/s drain, lethal uses ByOther(23) DeathText.Spored.
	player.Health = 5
	player.ApplyBuff("ChlorophyteSpore", 5.0)
	ui.ClearChatMonitor()
	player.AdvanceVanillaDeathTriggersForTest(90)
	assert_int(int(player.LastDeathCauseForTest)).is_equal(23)
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathText.Spored")
	assert_str(_last_text(ui)).is_equal(_fmt("Main.DeathText.Spored", [player_name]))
	player.ClearAllBuffsForTest()

	# Vampire Seed sunlight exposure: 120 scorch ticks then burn, ByOther(22).
	world.SetVampireWorldForTest(true)
	player.VampireExposureOverrideModeForTest = 1
	player.Health = 5
	ui.ClearChatMonitor()
	player.AdvanceVanillaDeathTriggersForTest(160)
	assert_bool(player.VampireBurningInSunlight).is_true()
	assert_int(int(player.LastDeathCauseForTest)).is_equal(22)
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathText.VampireBurningInDaylight_1")
	assert_str(_last_text(ui)).is_equal(_fmt("Main.DeathText.VampireBurningInDaylight_1", [player_name]))

	await _cleanup_flags(world, player)


func test_rod_of_discord_chaos_state_teleport_deaths() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var player_name := str(player.PlayerName)
	player.DeathTextRollOverrideForTest = 1

	player.GiveItem("RodofDiscord", 1)
	assert_bool(player.SelectItemById("RodofDiscord")).is_true()
	var destination: Vector3 = player.global_position + Vector3.UP * 2.0 + Vector3.RIGHT * 2.0
	player.SetTeleportationTargetForTest(destination)
	player.ResetUseCooldownForTest()
	player.Health = 100
	player.UseSelectedItem()
	assert_int(int(player.RodOfDiscordUses)).is_equal(1)
	assert_bool(player.HasBuff("ChaosState")).override_failure_message(
		"First Rod of Discord use must apply Chaos State").is_true()
	assert_int(int(player.Health)).is_equal(100)

	# Second use while Chaos State is active: lose maxLife / 7 (100 / 7 = 14) and die.
	player.Health = 1
	player.ResetDamageInvincibilityForTest()
	player.ResetUseCooldownForTest()
	player.ChaosStateGenderRollOverrideForTest = 0
	ui.ClearChatMonitor()
	player.UseSelectedItem()
	assert_int(int(player.ChaosStateDamageUses)).is_equal(1)
	assert_int(int(player.LastDeathCauseForTest)).is_equal(13)
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathText.Teleport_1")
	assert_str(_last_text(ui)).is_equal(_fmt("Main.DeathText.Teleport_1", [player_name]))
	assert_int(int(ui.StatusFeedCount)).is_equal(1)

	# Gendered variants: Teleport_2_Male (14) / Teleport_2_Female (15).
	player.GiveItem("RodofDiscord", 1)
	assert_bool(player.SelectItemById("RodofDiscord")).is_true()
	player.Health = 1
	player.ResetDamageInvincibilityForTest()
	player.ResetUseCooldownForTest()
	player.ApplyBuff("ChaosState", 6.0)
	player.ChaosStateGenderRollOverrideForTest = 1
	ui.ClearChatMonitor()
	player.UseSelectedItem()
	assert_int(int(player.LastDeathCauseForTest)).is_equal(14)
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathText.Teleport_2_Male")

	player.ToggleGenderForTest()
	player.GiveItem("RodofDiscord", 1)
	assert_bool(player.SelectItemById("RodofDiscord")).is_true()
	player.Health = 1
	player.ResetDamageInvincibilityForTest()
	player.ResetUseCooldownForTest()
	player.ApplyBuff("ChaosState", 6.0)
	ui.ClearChatMonitor()
	player.UseSelectedItem()
	assert_int(int(player.LastDeathCauseForTest)).is_equal(15)
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathText.Teleport_2_Female")
	assert_str(_last_text(ui)).is_equal(_fmt("Main.DeathText.Teleport_2_Female", [player_name]))

	await _cleanup_flags(world, player)


func test_world_boundary_space_and_underground_deaths() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var player_name := str(player.PlayerName)
	player.DeathTextRollOverrideForTest = 1

	# Remix top boundary: Space (ByOther 19).
	world.SetSpecialSeedFlagsForTest(false, false, true)
	player.Enable = true
	player.Health = 1
	player.global_position = world.WorldTopBoundaryWorldPosForTest()
	player.velocity = Vector3.ZERO
	player.ResetDamageInvincibilityForTest()
	ui.ClearChatMonitor()
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(int(player.LastDeathCauseForTest)).override_failure_message(
		"Remix top boundary must kill with ByOther(19)").is_equal(19)
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathText.Space_1")
	assert_str(_last_text(ui)).is_equal(_fmt("Main.DeathText.Space_1", [player_name, str(world.WorldName)]))

	# Skyblock bottom boundary: Underground (ByOther 21).
	# Call production ClampToWorldBounds directly so the Underworld lava fluid does not
	# pre-empt the boundary kill before the physics-move clamp step.
	player.set_physics_process(false)
	world.SetSpecialSeedFlagsForTest(false, false, false)
	world.SetSkyblockWorldForTest(true)
	player.Health = 1
	player.global_position = world.WorldBottomBoundaryWorldPosForTest()
	player.velocity = Vector3.ZERO
	player.ResetDamageInvincibilityForTest()
	ui.ClearChatMonitor()
	player.ClampToWorldBoundsForTest()
	assert_int(int(player.LastDeathCauseForTest)).override_failure_message(
		"Skyblock bottom boundary must kill with ByOther(21)").is_equal(21)
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathText.Underground_1")
	assert_str(_last_text(ui)).is_equal(_fmt("Main.DeathText.Underground_1", [player_name, str(world.WorldName)]))

	await _cleanup_flags(world, player)


func test_wall_of_flesh_tongue_and_paladin_shield_deaths() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var player_name := str(player.PlayerName)
	player.DeathTextRollOverrideForTest = 1

	var underworld: Vector3 = world.WorldUnderworldWorldPosForTest()
	player.global_position = underworld + Vector3(20.0, 0.0, 0.0)
	var wof = world.SpawnManager.SpawnBossAt("WallOfFlesh", underworld)
	assert_object(wof).is_not_null()
	assert_bool(wof != null).is_true()
	if wof == null:
		await _cleanup_flags(world, player)
		return
	await get_tree().process_frame
	wof.set_physics_process(false)
	var dir: Vector3 = wof.WallOfFleshDirection
	assert_bool(dir.length() > 0.9).is_true()
	# Behind the wall while in the Underworld = gross/tongued.
	player.global_position = wof.global_position - dir * 6.0
	wof._physics_process(1.0 / 60.0)
	assert_bool(player.HasBuff("Horrified")).override_failure_message(
		"Wall of Flesh arena must apply Horrified").is_true()
	assert_bool(player.HasBuff("TheTongue")).override_failure_message(
		"Crossing behind the Wall of Flesh must apply The Tongue").is_true()
	assert_int(int(wof.WallOfFleshTongueApplications)).is_greater_equal(1)

	# Pulled too far from the mouth (> 3000 px) = TriedToEscape (ByOther 11).
	player.global_position = wof.global_position + Vector3(200.0, 0.0, 0.0)
	player.Health = 1
	player.ResetDamageInvincibilityForTest()
	player.ForceTongueForTest(0.5)
	ui.ClearChatMonitor()
	player.AdvanceVanillaDeathTriggersForTest(1)
	assert_int(int(player.LastDeathCauseForTest)).is_equal(11)
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathText.TriedToEscape")
	assert_str(_last_text(ui)).is_equal(_fmt("Main.DeathText.TriedToEscape", [player_name]))

	# Wall mouth pushed into the outer 38-block world margin = WasLicked (ByOther 12).
	var edge: Vector3i = world.WorldBoundaryCellForTest()
	var edge_world: Vector3 = world.Terrain.to_global(Vector3(edge.x + 18.0, 0.0, 0.5))
	edge_world.y = underworld.y
	wof.global_position = edge_world
	player.global_position = edge_world + dir * 20.0
	player.Health = 1
	player.ResetDamageInvincibilityForTest()
	player.ForceTongueForTest(0.5)
	ui.ClearChatMonitor()
	player.AdvanceVanillaDeathTriggersForTest(1)
	assert_int(int(player.LastDeathCauseForTest)).is_equal(12)
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathText.WasLicked_1")
	assert_str(_last_text(ui)).is_equal(_fmt("Main.DeathText.WasLicked_1", [player_name]))

	# Paladin's Shield redirected damage = TeamTank (ByOther 20).
	player.Health = 1
	player.ResetDamageInvincibilityForTest()
	ui.ClearChatMonitor()
	player.ApplyPaladinShieldTransferredDamage(999)
	assert_int(int(player.LastDeathCauseForTest)).is_equal(20)
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathText.TeamTank")
	assert_str(_last_text(ui)).is_equal(_fmt("Main.DeathText.TeamTank", [player_name]))

	await _cleanup_flags(world, player)
