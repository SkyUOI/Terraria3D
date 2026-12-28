extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-POTION-UTILITY-BUFFS-BATCH:
# - ObsidianSkin (lava immune), Gills (water breathing), Flipper (ignore water), Heartreach (+lifeGrabRange).
# - Battle (+spawn rate/max), Calm (-spawn rate/max), Archery (+10% arrow damage/+20% speed).
# - Fishing (+15 fishing power), Crate (25% crate roll), Sonar (localized bite popup), Recall (teleport home).
# - Buff icons Buff_1/4/13/16/105/106/109/121/122/123 and tooltips.

const POTIONS := [
	{"id": "ObsidianSkinPotion", "buff": "ObsidianSkin", "duration": 360.0, "icon": "Buff_1.png"},
	{"id": "GillsPotion", "buff": "Gills", "duration": 240.0, "icon": "Buff_4.png"},
	{"id": "BattlePotion", "buff": "Battle", "duration": 420.0, "icon": "Buff_13.png"},
	{"id": "ArcheryPotion", "buff": "Archery", "duration": 480.0, "icon": "Buff_16.png"},
	{"id": "HeartreachPotion", "buff": "Heartreach", "duration": 480.0, "icon": "Buff_105.png"},
	{"id": "CalmingPotion", "buff": "Calm", "duration": 720.0, "icon": "Buff_106.png"},
	{"id": "FlipperPotion", "buff": "Flipper", "duration": 480.0, "icon": "Buff_109.png"},
	{"id": "FishingPotion", "buff": "Fishing", "duration": 480.0, "icon": "Buff_121.png"},
	{"id": "SonarPotion", "buff": "Sonar", "duration": 480.0, "icon": "Buff_122.png"},
	{"id": "CratePotion", "buff": "Crate", "duration": 240.0, "icon": "Buff_123.png"},
]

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
			if npc.has_method("set_velocity"):
				npc.velocity = Vector3.ZERO
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.DayCycleNode.SetMoonPhaseForTest(2)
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

func _use_potion(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame

func _assert_active_icon(ui: Control, icon_name: String, buff_key: String, desc_key: String) -> void:
	assert_int(int(ui.VisibleBuffSlotCount)).is_equal(1)
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon).is_not_null()
	if icon != null:
		var icon_tex := icon.find_child("Icon", true, false) as TextureRect
		assert_object(icon_tex).is_not_null()
		if icon_tex != null and icon_tex.texture != null:
			assert_str(str(icon_tex.texture.resource_path)).ends_with(icon_name)
		_push_motion(icon.get_global_rect().get_center())
		await get_tree().process_frame
		await get_tree().process_frame
		var buff_tip := ui.find_child("BuffTooltip", true, false) as Control
		assert_bool(buff_tip.is_visible_in_tree()).is_true()
		var buff_tip_text := str((ui.find_child("BuffTooltipText", true, false) as Label).text)
		assert_bool(buff_tip_text.contains(_tr(buff_key))).override_failure_message(
			"Buff tooltip missing name %s: %s" % [buff_key, buff_tip_text]).is_true()
		assert_bool(buff_tip_text.contains(_tr(desc_key))).override_failure_message(
			"Buff tooltip missing description %s: %s" % [desc_key, buff_tip_text]).is_true()

func test_utility_buff_potions_and_systems() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var spawn_pos: Vector3 = player.global_position
	player.ClearMainInventory()

	for entry in POTIONS:
		var item_id: String = str(entry["id"])
		var buff_id: String = str(entry["buff"])
		var duration: float = float(entry["duration"])
		await _use_potion(player, item_id)
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			item_id + " was not consumed").is_equal(0)
		assert_bool(bool(player.HasBuff(buff_id))).override_failure_message(
			item_id + " did not apply " + buff_id).is_true()
		var remaining := float(player.GetBuffRemainingTime(buff_id))
		assert_bool(remaining > duration - 2.0 and remaining <= duration).override_failure_message(
			"%s remaining %.2f" % [buff_id, remaining]).is_true()
		await _assert_active_icon(ui, str(entry["icon"]), "Game.BuffName." + buff_id, "Game.BuffDescription." + buff_id)
		match buff_id:
			"ObsidianSkin":
				assert_bool(bool(player.IsLavaImmune)).is_true()
			"Battle":
				assert_int(int(world.SpawnManager.EffectiveMaxSpawns)).is_equal(20)
				assert_bool(absf(float(world.SpawnManager.EffectiveSpawnIntervalMultiplier) - 0.5) < 0.0001).is_true()
			"Archery":
				assert_bool(absf(float(player.ArrowSpeedMultiplier) - 1.2) < 0.0001).is_true()
				assert_bool(absf(float(player.ArrowDamageMultiplier) - 1.1) < 0.0001).is_true()
				assert_int(int(player.ComputeArrowDamage(100, false))).is_equal(110)
			"Heartreach":
				assert_bool(absf(float(player.HeartPickupRangeBonus) - 250.0 * 0.03125) < 0.001).is_true()
			"Calm":
				assert_int(int(world.SpawnManager.EffectiveMaxSpawns)).is_equal(6)
				assert_bool(absf(float(world.SpawnManager.EffectiveSpawnIntervalMultiplier) - 1.65) < 0.0001).is_true()
			"Flipper":
				assert_bool(absf(float(player.WaterMovementSpeedMultiplier) - 1.0) < 0.0001).is_true()
				assert_bool(absf(float(player.HoneyMovementSpeedMultiplier) - 1.0) < 0.0001).is_true()
				assert_bool(absf(float(player.WaterJumpSpeedMultiplier) - 1.0) < 0.0001).is_true()
				assert_bool(absf(float(player.HoneyJumpSpeedMultiplier) - 1.0) < 0.0001).is_true()
		player.RemoveBuff(buff_id)
		await get_tree().process_frame
		await get_tree().process_frame
		assert_bool(player.HasBuff(buff_id)).is_false()
		match buff_id:
			"ObsidianSkin":
				assert_bool(bool(player.IsLavaImmune)).is_false()
			"Battle", "Calm":
				assert_int(int(world.SpawnManager.EffectiveMaxSpawns)).is_equal(10)
				assert_bool(absf(float(world.SpawnManager.EffectiveSpawnIntervalMultiplier) - 1.0) < 0.0001).is_true()
			"Archery":
				assert_bool(absf(float(player.ArrowSpeedMultiplier) - 1.0) < 0.0001).is_true()
				assert_int(int(player.ComputeArrowDamage(100, false))).is_equal(int(player.ComputeRangedDamage(100, false)))
			"Heartreach":
				assert_bool(absf(float(player.HeartPickupRangeBonus)) < 0.0001).is_true()
			"Flipper":
				assert_bool(absf(float(player.WaterMovementSpeedMultiplier) - 0.68) < 0.0001).is_true()
				assert_bool(absf(float(player.HoneyMovementSpeedMultiplier) - 0.45) < 0.0001).is_true()
				assert_bool(absf(float(player.WaterJumpSpeedMultiplier) - 0.72) < 0.0001).is_true()
				assert_bool(absf(float(player.HoneyJumpSpeedMultiplier) - 0.52) < 0.0001).is_true()

	# Recall Potion consumes one item and teleports home without Potion Sickness.
	player.ClearMainInventory()
	player.global_position = spawn_pos + Vector3(40.0, 15.0, 40.0)
	await get_tree().process_frame
	var far_pos: Vector3 = player.global_position
	player.GiveItem("RecallPotion", 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("RecallPotion"))).is_equal(0)
	assert_bool(player.HasBuff("PotionSickness")).is_false()
	assert_bool(far_pos.distance_to(spawn_pos) > 25.0).is_true()
	assert_bool(player.global_position.distance_to(spawn_pos) < 12.0).override_failure_message(
		"Recall Potion did not teleport home: %s vs %s" % [str(player.global_position), str(spawn_pos)]).is_true()

	# Fishing buff (+15 fishing power) and Crate buff (10% -> 25% crate roll).
	var fishing = world.Fishing
	fishing.WaterTilesCountOverrideForTest = 300
	var base_bobber: Vector3 = player.global_position + Vector3(0.0, 0.2, -3.0)
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("MasterBait", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	fishing.SetRollQueueForTest([1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.SetFloatRollQueueForTest([])
	fishing.ArmCastForTest(base_bobber)
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(fishing.LastFishingLevel)).is_equal(80)

	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("MasterBait", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	player.ApplyBuff("Fishing", 480.0)
	player.ApplyBuff("Crate", 240.0)
	fishing.SetRollQueueForTest([1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.SetFloatRollQueueForTest([])
	fishing.ArmCastForTest(base_bobber)
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(fishing.LastFishingLevel)).is_equal(92)
	assert_bool(bool(fishing.CratePotionActive)).is_true()
	player.RemoveBuff("Fishing")
	player.RemoveBuff("Crate")
	await get_tree().process_frame
	await get_tree().process_frame

	# Sonar shows the localized hooked catch above the bobber and reels in the same item.
	player.ClearMainInventory()
	player.ApplyBuff("Sonar", 480.0)
	fishing.SetFloatRollQueueForTest([0.1])
	fishing.SetRollQueueForTest([1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.ArmCastForTest(base_bobber)
	fishing.ForceBiteForTest(player)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(fishing.SonarTextVisible)).is_true()
	assert_str(str(fishing.SonarText)).is_equal(_tr("Items.ItemName.GoldenCrate"))
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(player.CountInventoryItem("GoldenCrate"))).is_equal(1)
	assert_bool(bool(fishing.SonarTextVisible)).is_false()
	player.RemoveBuff("Sonar")
	await get_tree().process_frame
	await get_tree().process_frame

	# Fluid systems: Gills stops underwater breath drain; Obsidian Skin blocks lava burn.
	player.ClearMainInventory()
	var water_origin := Vector3(200.0, 100.0, 200.0)
	world.FluidSystem.AddFluidBox("TestWater", 1, water_origin, Vector3(4.0, 4.0, 4.0))
	player.global_position = water_origin + Vector3(0.0, 0.5, 0.0)
	player.Breath = 100.0
	world.FluidSystem.ProcessPlayerFluid(player, 1.0)
	assert_bool(float(player.Breath) < 100.0).override_failure_message(
		"Submerged player should lose breath without Gills").is_true()
	player.Breath = 100.0
	player.ApplyBuff("Gills", 240.0)
	world.FluidSystem.ProcessPlayerFluid(player, 1.0)
	assert_bool(float(player.Breath) > 150.0).override_failure_message(
		"Gills should prevent breath drain and restore oxygen").is_true()
	player.RemoveBuff("Gills")
	player.Breath = 200.0

	var lava_origin := water_origin + Vector3(20.0, 0.0, 0.0)
	world.FluidSystem.AddFluidBox("TestLava", 2, lava_origin, Vector3(4.0, 4.0, 4.0))
	player.global_position = lava_origin
	player.Health = 100000
	player.ApplyBuff("ObsidianSkin", 360.0)
	world.FluidSystem.ProcessPlayerFluid(player, 1.0)
	assert_int(int(player.Health)).override_failure_message(
		"Obsidian Skin should block lava burn").is_equal(100000)
	player.RemoveBuff("ObsidianSkin")
	world.FluidSystem.ProcessPlayerFluid(player, 1.0)
	assert_int(int(player.Health)).is_less(100000)
	player.Breath = 200.0

	player.global_position = spawn_pos
	fishing.WaterTilesCountOverrideForTest = -1
	fishing.SetRollQueueForTest([])
	fishing.SetFloatRollQueueForTest([])
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
