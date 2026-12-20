extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-POTION-SIGHT-BATCH:
# - Spelunker (buff 9, 300s), Hunter (17, 480s), Dangersense (111, 600s), Biome Sight (343, 300s).
# - Items 296/304/2329/5211 -> Consumable + buff icons/tooltips/QuickBuff-compatible metadata.
# - SightHighlighter: ores/chests (Spelunker), enemies (Hunter), DartTrap devices/hazard blocks
#   (Dangersense), Corrupt/Crimson/Hallow blocks (BiomeSight); markers clear when buff ends.

const POTIONS := [
	{"item": "SpelunkerPotion", "buff": "Spelunker", "icon": "Buff_9.png", "name": "Game.BuffName.Spelunker", "desc": "Game.BuffDescription.Spelunker", "duration": 300.0},
	{"item": "HunterPotion", "buff": "Hunter", "icon": "Buff_17.png", "name": "Game.BuffName.Hunter", "desc": "Game.BuffDescription.Hunter", "duration": 480.0},
	{"item": "TrapsightPotion", "buff": "Dangersense", "icon": "Buff_111.png", "name": "Game.BuffName.Dangersense", "desc": "Game.BuffDescription.Dangersense", "duration": 600.0},
	{"item": "BiomeSightPotion", "buff": "BiomeSight", "icon": "Buff_343.png", "name": "Game.BuffName.BiomeSight", "desc": "Game.BuffDescription.BiomeSight", "duration": 300.0},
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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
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

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	get_tree().root.push_input(motion, true)

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _use_potion(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame

func _active_flag(player: CharacterBody3D, buff: String) -> bool:
	match buff:
		"Spelunker": return bool(player.SpelunkerActive)
		"Hunter": return bool(player.HunterActive)
		"Dangersense": return bool(player.DangersenseActive)
		"BiomeSight": return bool(player.BiomeSightActive)
	return false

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
		assert_bool(buff_tip_text.contains(_tr(desc_key))).is_true()

func _base_cell(world: Node, player: CharacterBody3D) -> Vector3i:
	return Vector3i(world.Terrain.to_local(player.global_position).floor())

func _air_cell(world: Node, base: Vector3i, offset: Vector3i) -> Vector3i:
	for dy in range(0, 10):
		var c := base + offset + Vector3i(0, dy, 0)
		if world.GetVoxelModel(c) == 0:
			return c
	return base + offset

func _place_block(world: Node, player: CharacterBody3D, base: Vector3i, offset: Vector3i, item_id: String) -> bool:
	var cell := _air_cell(world, base, offset)
	player.GiveItem(item_id, 1)
	player.SelectItemById(item_id)
	return player.PlaceSelectedBlockAt(cell)

func test_sight_potion_buffs_items_icons_and_tooltips() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.ClearMainInventory()

	for entry in POTIONS:
		await _use_potion(player, entry["item"])
		assert_int(int(player.CountInventoryItem(entry["item"]))).is_equal(0)
		assert_bool(player.HasBuff(entry["buff"])).is_true()
		assert_bool(_active_flag(player, entry["buff"])).is_true()
		var remaining := float(player.GetBuffRemainingTime(entry["buff"]))
		assert_bool(remaining > float(entry["duration"]) - 2.0 and remaining <= float(entry["duration"])).is_true()
		await _assert_active_icon(ui, entry["icon"], entry["name"], entry["desc"])
		player.RemoveBuff(entry["buff"])
		await get_tree().process_frame
		await get_tree().process_frame
		assert_bool(_active_flag(player, entry["buff"])).is_false()
		assert_bool(player.HasBuff(entry["buff"])).is_false()

	player.ClearMainInventory()
	await Helper.dispose_world(self, world)

func test_sight_highlights_spelunker_biome_dangersense_and_hunter() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearMainInventory()
	var base := _base_cell(world, player)

	# --- Spelunker: CopperOre placement creates an ore glow marker; removing buff clears it. ---
	var ore_ok := _place_block(world, player, base, Vector3i(2, 4, 0), "CopperOre")
	assert_bool(ore_ok).override_failure_message("failed to place CopperOre test block").is_true()
	player.ApplyBuff("Spelunker", 300.0)
	player.RefreshSightHighlightsForTest()
	await get_tree().process_frame
	assert_bool(int(player.SightOreHighlightCount) >= 1).override_failure_message(
		"Spelunker should highlight nearby CopperOre").is_true()
	assert_bool(get_tree().get_nodes_in_group("sight_highlight_ore").size() >= 1).is_true()
	player.RemoveBuff("Spelunker")
	player.RefreshSightHighlightsForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.SightOreHighlightCount)).is_equal(0)
	assert_int(get_tree().get_nodes_in_group("sight_highlight_ore").size()).is_equal(0)

	# --- Biome Sight: Ebonstone / Crimstone / Pearlstone get infected markers. ---
	assert_bool(_place_block(world, player, base, Vector3i(-2, 4, 0), "EbonstoneBlock")).is_true()
	assert_bool(_place_block(world, player, base, Vector3i(0, 4, 2), "CrimstoneBlock")).is_true()
	assert_bool(_place_block(world, player, base, Vector3i(0, 4, -2), "PearlstoneBlock")).is_true()
	player.ApplyBuff("BiomeSight", 300.0)
	player.RefreshSightHighlightsForTest()
	await get_tree().process_frame
	assert_bool(int(player.SightInfectedHighlightCount) >= 3).override_failure_message(
		"Biome Sight should highlight Corrupt/Crimson/Hallow blocks").is_true()
	assert_bool(get_tree().get_nodes_in_group("sight_highlight_infected").size() >= 3).is_true()
	player.RemoveBuff("BiomeSight")
	player.RefreshSightHighlightsForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.SightInfectedHighlightCount)).is_equal(0)
	assert_int(get_tree().get_nodes_in_group("sight_highlight_infected").size()).is_equal(0)

	# --- Dangersense: wired DartTrap device gets a hazard marker. ---
	var trap_cell := _air_cell(world, base, Vector3i(3, 4, 1))
	assert_bool(world.Wiring.AddDevice(trap_cell, "DartTrap")).is_true()
	player.ApplyBuff("Dangersense", 600.0)
	player.RefreshSightHighlightsForTest()
	await get_tree().process_frame
	assert_bool(int(player.SightHazardHighlightCount) >= 1).override_failure_message(
		"Dangersense should highlight nearby DartTrap").is_true()
	assert_bool(get_tree().get_nodes_in_group("sight_highlight_hazard").size() >= 1).is_true()
	player.RemoveBuff("Dangersense")
	player.RefreshSightHighlightsForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.SightHazardHighlightCount)).is_equal(0)
	assert_int(get_tree().get_nodes_in_group("sight_highlight_hazard").size()).is_equal(0)

	# --- Hunter: spawned enemy gets a glow marker child; removing buff clears it. ---
	world.SpawnManager.MaxSpawns = 50
	world.SpawnManager.SpawnMinion("GreenSlime", player.global_position + Vector3(2.0, 0.2, 0.0))
	await get_tree().process_frame
	var enemy: Node = null
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == "GreenSlime":
			enemy = node
			break
	assert_object(enemy).is_not_null()
	if enemy != null:
		if enemy.has_node("Ai"):
			enemy.get_node("Ai").set_physics_process(false)
		enemy.set_physics_process(false)
		player.ApplyBuff("Hunter", 480.0)
		player.RefreshSightHighlightsForTest()
		await get_tree().process_frame
		assert_bool(int(player.SightEnemyHighlightCount) >= 1).override_failure_message(
			"Hunter should highlight nearby hostile entity").is_true()
		assert_bool(get_tree().get_nodes_in_group("sight_highlight_enemy").size() >= 1).is_true()
		assert_bool(enemy.has_node("SightHunterHighlight")).is_true()
		player.RemoveBuff("Hunter")
		player.RefreshSightHighlightsForTest()
		await get_tree().process_frame
		await get_tree().process_frame
		assert_int(int(player.SightEnemyHighlightCount)).is_equal(0)
		assert_int(get_tree().get_nodes_in_group("sight_highlight_enemy").size()).is_equal(0)
		assert_bool(enemy.has_node("SightHunterHighlight")).is_false()
		enemy.queue_free()
		await get_tree().process_frame
		await get_tree().process_frame

	player.ClearMainInventory()
	await Helper.dispose_world(self, world)
