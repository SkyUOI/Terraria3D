extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-POTION-STEALTH-LUCK-UTILITY-BATCH:
# - Featherfall (slow fall caps + no fall damage), Invisibility (hidden model + spawn reduction + hit cancels).
# - Shine / Night Owl (buff light), Luck potions (+0.1/+0.2/+0.3 via PlayerLuck), Torch God's Flavor (biome torch conversion).
# - Strange Brew (70-120 heal, 40-70s Potion Sickness, 60/120/240t invulnerability roll, QuickHeal).
# - Buff icons Buff_8/10/11/12/257/376 and tooltips.

const POTIONS := [
	{"id": "FeatherfallPotion", "buff": "Featherfall", "duration": 600.0, "icon": "Buff_8.png", "loc": "Featherfall"},
	{"id": "InvisibilityPotion", "buff": "Invisibility", "duration": 180.0, "icon": "Buff_10.png", "loc": "Invisibility"},
	{"id": "ShinePotion", "buff": "Shine", "duration": 600.0, "icon": "Buff_11.png", "loc": "Shine"},
	{"id": "NightOwlPotion", "buff": "NightOwl", "duration": 600.0, "icon": "Buff_12.png", "loc": "NightOwl"},
	{"id": "TorchGodPotion", "buff": "TorchGodPotion", "duration": 480.0, "icon": "Buff_376.png", "loc": "TorchGodPotion"},
	{"id": "LuckPotionLesser", "buff": "LesserLucky", "duration": 300.0, "icon": "Buff_257.png", "loc": "Lucky"},
	{"id": "LuckPotion", "buff": "Lucky", "duration": 600.0, "icon": "Buff_257.png", "loc": "Lucky"},
	{"id": "LuckPotionGreater", "buff": "GreaterLucky", "duration": 900.0, "icon": "Buff_257.png", "loc": "Lucky"},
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

func test_stealth_light_luck_torch_blessing_and_strange_brew() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.ClearMainInventory()
	# Invisibility hides the third-person PlayerModel; first-person view already hides it since the movement fix.
	player.SetThirdPersonView(true)
	await get_tree().process_frame
	assert_bool(bool(player.ThirdPersonView)).is_true()
	assert_bool(bool(player.PlayerModelVisible)).is_true()

	for entry in POTIONS:
		var item_id: String = str(entry["id"])
		var buff_id: String = str(entry["buff"])
		var duration: float = float(entry["duration"])
		var loc_key: String = str(entry["loc"])
		await _use_potion(player, item_id)
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			item_id + " was not consumed").is_equal(0)
		assert_bool(bool(player.HasBuff(buff_id))).override_failure_message(
			item_id + " did not apply " + buff_id).is_true()
		var remaining := float(player.GetBuffRemainingTime(buff_id))
		assert_bool(remaining > duration - 2.0 and remaining <= duration).override_failure_message(
			"%s remaining %.2f" % [buff_id, remaining]).is_true()
		await _assert_active_icon(ui, str(entry["icon"]), "Game.BuffName." + loc_key, "Game.BuffDescription." + loc_key)
		match buff_id:
			"Featherfall":
				assert_bool(bool(player.HasFeatherfallBuff)).is_true()
				assert_bool(absf(float(player.FeatherfallVelocityCap(false)) + 6.25625) < 0.001).is_true()
				assert_bool(absf(float(player.FeatherfallVelocityCap(true)) + 1.876875) < 0.001).is_true()
			"Invisibility":
				assert_bool(bool(player.IsInvisible)).is_true()
				assert_bool(bool(player.PlayerModelVisible)).is_false()
				assert_int(int(world.SpawnManager.EffectiveMaxSpawns)).is_equal(8)
				assert_bool(absf(float(world.SpawnManager.EffectiveSpawnIntervalMultiplier) - 1.2) < 0.0001).is_true()
			"Shine":
				assert_bool(bool(player.ShineActive)).is_true()
				assert_bool(bool(player.BuffLightActive)).is_true()
				assert_bool(absf(float(player.BuffLightRange) - 9.0) < 0.001).is_true()
			"NightOwl":
				assert_bool(bool(player.NightOwlActive)).is_true()
				assert_bool(bool(player.BuffLightActive)).is_true()
				assert_bool(absf(float(player.BuffLightRange) - 18.0) < 0.001).is_true()
			"LesserLucky":
				var _l1: float = float(player.Luck)
				assert_bool(absf(float(player.LuckPotionBonus) - 0.1) < 0.001).is_true()
			"Lucky":
				var _l2: float = float(player.Luck)
				assert_bool(absf(float(player.LuckPotionBonus) - 0.2) < 0.001).is_true()
			"GreaterLucky":
				var _l3: float = float(player.Luck)
				assert_bool(absf(float(player.LuckPotionBonus) - 0.3) < 0.001).is_true()
		player.RemoveBuff(buff_id)
		await get_tree().process_frame
		await get_tree().process_frame
		assert_bool(player.HasBuff(buff_id)).is_false()
		match buff_id:
			"Invisibility":
				assert_bool(bool(player.PlayerModelVisible)).is_true()
				assert_int(int(world.SpawnManager.EffectiveMaxSpawns)).is_equal(10)
				assert_bool(absf(float(world.SpawnManager.EffectiveSpawnIntervalMultiplier) - 1.0) < 0.0001).is_true()
			"Shine", "NightOwl":
				assert_bool(bool(player.BuffLightActive)).is_false()
			"LesserLucky", "Lucky", "GreaterLucky":
				var _lr: float = float(player.Luck)
				assert_bool(absf(float(player.LuckPotionBonus)) < 0.001).is_true()

	# Invisibility is canceled by taking damage (vanilla Player.Hurt DelBuff(10)).
	await _use_potion(player, "InvisibilityPotion")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(player.IsInvisible)).is_true()
	assert_bool(bool(player.PlayerModelVisible)).is_false()
	player.Health = 100000
	player.TakeDamage(10, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("Invisibility")).is_false()
	assert_bool(bool(player.PlayerModelVisible)).is_true()

	# Strange Brew: deterministic override checks heal, delay, invulnerability, blocked reuse and QuickHeal path.
	player.HealthMax = 100000
	player.Health = 1000
	player.ClearMainInventory()
	player.StrangeBrewHealOverrideForTest = 100
	player.StrangeBrewDelayTicksOverrideForTest = 3000
	player.StrangeBrewImmuneRollOverrideForTest = 0.1
	player.GiveItem("StrangeBrew", 2)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.Health)).is_equal(1100)
	assert_bool(player.HasBuff("PotionSickness")).is_true()
	var sickness := float(player.GetBuffRemainingTime("PotionSickness"))
	assert_bool(sickness > 49.0 and sickness <= 50.0).override_failure_message(
		"Strange Brew Potion Sickness expected ~50s, got %.2f" % sickness).is_true()
	assert_int(int(player.CountInventoryItem("StrangeBrew"))).is_equal(1)
	assert_bool(float(player.InvincibilityTimeRemaining) > 3.8).override_failure_message(
		"Strange Brew 240-tick invulnerability roll expected >3.8s").is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(player.Health)).is_equal(1100)
	assert_int(int(player.CountInventoryItem("StrangeBrew"))).is_equal(1)

	player.RemoveBuff("PotionSickness")
	player.Health = 1000
	player.StrangeBrewHealOverrideForTest = 70
	player.StrangeBrewDelayTicksOverrideForTest = 2400
	player.StrangeBrewImmuneRollOverrideForTest = 0.9
	await get_tree().process_frame
	assert_bool(player.QuickHeal()).is_true()
	await get_tree().process_frame
	assert_int(int(player.Health)).is_equal(1070)
	assert_int(int(player.CountInventoryItem("StrangeBrew"))).is_equal(0)
	sickness = float(player.GetBuffRemainingTime("PotionSickness"))
	assert_bool(sickness > 39.0 and sickness <= 40.0).override_failure_message(
		"Strange Brew QuickHeal delay expected ~40s, got %.2f" % sickness).is_true()
	player.StrangeBrewHealOverrideForTest = -1
	player.StrangeBrewDelayTicksOverrideForTest = -1
	player.StrangeBrewImmuneRollOverrideForTest = -1.0

	# Torch God's Flavor converts a nearby mismatched biome torch to the player's biome style.
	player.ClearMainInventory()
	player.Health = 100000
	var local_floor: Vector3i = Vector3i(world.Terrain.to_local(player.global_position).floor())
	var air_cell := Vector3i(9999, 9999, 9999)
	for dx in range(1, 4):
		for dy in range(0, 5):
			for dz in range(-1, 3):
				var candidate := local_floor + Vector3i(dx, dy, dz)
				if int(world.GetVoxelModel(candidate)) == 0:
					air_cell = candidate
					break
			if air_cell.x != 9999:
				break
		if air_cell.x != 9999:
			break
	assert_bool(air_cell.x < 9999).override_failure_message("No air cell for torch blessing test").is_true()
	player.GiveItem("Torch", 1)
	assert_bool(player.SelectItemById("Torch")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(air_cell)).is_true()
	var expected_style := int(world.TorchGod.ResolveBiomeStyleAtForTest(player.global_position))
	var wrong_style := 0 if expected_style != 0 else 9
	var torch_pos: Vector3 = world.Terrain.to_global(Vector3(air_cell.x, air_cell.y, air_cell.z) + Vector3(0.5, 0.0, 0.5))
	var torch = null
	for node in get_tree().get_nodes_in_group("placed_torch"):
		if is_instance_valid(node) and node is Node3D and node.global_position.distance_to(torch_pos) < 0.75:
			torch = node
			break
	assert_object(torch).is_not_null()
	if torch != null:
		torch.SetTorchStyle(wrong_style)
		assert_int(int(torch.TorchStyle)).is_equal(wrong_style)
		await _use_potion(player, "TorchGodPotion")
		await get_tree().create_timer(0.8).timeout
		await get_tree().process_frame
		assert_int(int(torch.TorchStyle)).override_failure_message(
			"Torch blessing did not convert torch style to biome style %d" % expected_style).is_equal(expected_style)
		assert_int(int(player.TorchesConvertedByBlessing)).is_greater_equal(1)
		player.RemoveBuff("TorchGodPotion")
		await get_tree().process_frame

	player.ClearMainInventory()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
