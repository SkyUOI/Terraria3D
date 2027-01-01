extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for CHEST-LOCKED-KEYS (vanilla Terraria 1.4.6.2):
# - Dungeon biome chests (tile 21 styles 23-27, tile 467 style 13) require JungleKey /
#   CorruptionKey / CrimsonKey / HallowedKey / FrozenKey / DungeonDesertKey, require
#   NPC.downedPlantBoss, consume one key and persist unlocked (Chest.Unlock/Player.cs).
# - Underworld Shadow Chests require ShadowKey 329, which is reusable (not consumed).
# - Dungeon Gold / Pink / Green chests require GoldenKey 327, consumed.
# - Player-placed biome/gold/shadow chest items stay unlocked.

const BIOME_KEY_MAP := {
	"JungleChest": "JungleKey",
	"CorruptionChest": "CorruptionKey",
	"CrimsonChest": "CrimsonKey",
	"HallowedChest": "HallowedKey",
	"FrozenChest": "FrozenKey",
	"DungeonDesertChest": "DungeonDesertKey",
}

func _spawn_world(clear_state: bool = true) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if clear_state and FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle").is_true()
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
	return [world, player]

func _find_chests() -> Dictionary:
	var map := {}
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node):
			map[str(node.ChestKey)] = node
	return map

func _prepare_chest_spot(world: Node, anchor: Vector3i) -> void:
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in 2:
		for z in 2:
			for y in range(0, 3):
				tool.set_voxel(anchor + Vector3i(x, y, z), 0)
			tool.set_voxel(anchor + Vector3i(x, -1, z), stone)

func _open_and_close(ui, player, chest, item_key: String = "", expect_open: bool = true) -> void:
	player.ClearMainInventory()
	if not item_key.is_empty():
		player.GiveItem(item_key, 1)
	var opened: bool = ui.OpenChest(chest)
	assert_bool(opened).override_failure_message(
		"OpenChest %s expected %s" % [str(chest.ChestKey), str(expect_open)]).is_equal(expect_open)
	if expect_open:
		assert_bool(chest.IsOpen).override_failure_message(str(chest.ChestKey) + " should animate open").is_true()
		assert_bool(ui.PlayerInventoryOpen).override_failure_message(
			str(chest.ChestKey) + " should show chest UI").is_true()
		ui.SetPlayerInventoryOpen(false)
		assert_bool(chest.IsOpen).is_false()
	else:
		assert_bool(chest.IsOpen).override_failure_message(
			str(chest.ChestKey) + " must stay closed when locked").is_false()
		assert_bool(ui.PlayerInventoryOpen).is_false()

func test_locked_chest_keys_plantera_gate_shadow_reuse_and_player_placements() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui = world.MainGameUi
	var progress = world.get_node("WorldProgress")
	var chests := _find_chests()

	# 1. Every generated biome chest starts locked with its vanilla key and weapon intact.
	var expected_biomes := {}
	for key in BIOME_KEY_MAP.keys():
		if key == "CorruptionChest" and str(progress.PlanEvil) != "Corruption":
			continue
		if key == "CrimsonChest" and str(progress.PlanEvil) != "Crimson":
			continue
		expected_biomes[key] = BIOME_KEY_MAP[key]
	for key in expected_biomes.keys():
		assert_bool(chests.has(key)).override_failure_message("Missing dungeon biome chest " + str(key)).is_true()
		if not chests.has(key):
			continue
		var chest = chests[key]
		assert_bool(chest.IsLocked).override_failure_message(str(key) + " must start locked").is_true()
		assert_str(str(chest.LockedKeyItemId)).override_failure_message(
			str(key) + " locked key").is_equal(str(expected_biomes[key]))
		assert_bool(chest.is_in_group("storage_chests")).is_true()

	# 2. Plantera gate + key denial + key consumption for dungeon biome chests.
	var jungle = chests.get("JungleChest")
	if jungle != null:
		player.ClearMainInventory()
		ui.OpenChest(jungle)
		assert_bool(jungle.IsOpen).is_false()
		assert_bool(ui.PlayerInventoryOpen).is_false()
		player.GiveItem("JungleKey", 1)
		assert_bool(ui.OpenChest(jungle)).override_failure_message(
			"Biome chest must stay locked before Plantera").is_false()
		assert_bool(jungle.IsLocked).is_true()
		assert_int(player.CountInventoryItem("JungleKey")).is_equal(1)
		world.MarkBossDefeatedForTest("Plantera")
		assert_bool(ui.OpenChest(jungle)).override_failure_message(
			"JungleChest should open with JungleKey after Plantera").is_true()
		assert_bool(jungle.IsLocked).is_false()
		assert_bool(jungle.IsOpen).is_true()
		assert_int(jungle.UnlockCount).is_equal(1)
		assert_int(player.CountInventoryItem("JungleKey")).override_failure_message(
			"JungleKey must be consumed on unlock").is_equal(0)
		ui.SetPlayerInventoryOpen(false)

	for key in expected_biomes.keys():
		if key == "JungleChest":
			continue
		var chest = chests.get(key)
		if chest == null:
			continue
		var key_item: String = str(expected_biomes[key])
		player.ClearMainInventory()
		ui.OpenChest(chest)
		assert_bool(chest.IsLocked).override_failure_message(str(key) + " denied without key").is_true()
		player.GiveItem(key_item, 1)
		assert_bool(ui.OpenChest(chest)).override_failure_message(
			"%s should open with %s" % [str(key), key_item]).is_true()
		assert_bool(chest.IsLocked).is_false()
		assert_int(player.CountInventoryItem(key_item)).override_failure_message(
			key_item + " must be consumed").is_equal(0)
		assert_int(chest.UnlockCount).is_equal(1)
		ui.SetPlayerInventoryOpen(false)

	# 3. Underworld Shadow Chests require ShadowKey 329, which is reusable across chests.
	var shadow = chests.get("ShadowHell")
	assert_object(shadow).override_failure_message("Missing Underworld ShadowHell chest").is_not_null()
	if shadow != null:
		assert_bool(shadow.IsLocked).is_true()
		assert_str(str(shadow.LockedKeyItemId)).is_equal("ShadowKey")
		player.ClearMainInventory()
		ui.OpenChest(shadow)
		assert_bool(shadow.IsOpen).is_false()
		player.GiveItem("ShadowKey", 1)
		assert_bool(ui.OpenChest(shadow)).override_failure_message(
			"ShadowHell should open with ShadowKey").is_true()
		assert_bool(shadow.IsLocked).is_false()
		assert_int(player.CountInventoryItem("ShadowKey")).override_failure_message(
			"ShadowKey must not be consumed (vanilla flag16 num78 != 329)").is_equal(1)
		ui.SetPlayerInventoryOpen(false)
		# Reuse the same ShadowKey on another generated Underworld Shadow Chest.
		var second_shadow = null
		for key in chests.keys():
			if str(key).begins_with("HellChest"):
				second_shadow = chests[key]
				break
		if second_shadow != null:
			assert_bool(second_shadow.IsLocked).is_true()
			assert_str(str(second_shadow.LockedKeyItemId)).is_equal("ShadowKey")
			assert_bool(ui.OpenChest(second_shadow)).override_failure_message(
				"Second Shadow Chest should reuse ShadowKey without consuming it").is_true()
			assert_int(player.CountInventoryItem("ShadowKey")).is_equal(1)
			ui.SetPlayerInventoryOpen(false)

	# 4. Dungeon Gold / Pink / Green chests require and consume GoldenKey 327.
	for key in ["Dungeon", "DungeonPink", "DungeonGreen"]:
		assert_bool(chests.has(key)).override_failure_message("Missing dungeon chest " + str(key)).is_true()
		if not chests.has(key):
			continue
		var chest = chests[key]
		assert_bool(chest.IsLocked).override_failure_message(str(key) + " must be locked").is_true()
		assert_str(str(chest.LockedKeyItemId)).is_equal("GoldenKey")
		player.ClearMainInventory()
		ui.OpenChest(chest)
		assert_bool(chest.IsOpen).is_false()
		player.GiveItem("GoldenKey", 1)
		assert_bool(ui.OpenChest(chest)).override_failure_message(
			str(key) + " should open with GoldenKey").is_true()
		assert_bool(chest.IsLocked).is_false()
		assert_int(player.CountInventoryItem("GoldenKey")).override_failure_message(
			"GoldenKey must be consumed on unlock").is_equal(0)
		ui.SetPlayerInventoryOpen(false)

	# 5. Corruption/Crimson chasm chest (Shadow/Crimson) is a regular unlocked chest.
	var chasm_key := "Crimson" if bool(progress.PlanHasCrimson) and not bool(progress.PlanHasCorruption) else "Shadow"
	if chests.has(chasm_key):
		assert_bool(chests[chasm_key].IsLocked).override_failure_message(
			"Chasm treasure chest must not be locked").is_false()

	# 6. Player-placed biome chest item is an ordinary unlocked storage chest.
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var anchor := base + Vector3i(4, 4, 0)
	_prepare_chest_spot(world, anchor)
	player.ClearMainInventory()
	player.GiveItem("JungleChest", 1)
	assert_bool(player.SelectItemById("JungleChest")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(anchor)).override_failure_message(
		"Placing player JungleChest failed").is_true()
	var placed = get_tree().get_nodes_in_group("storage_chests").back()
	assert_bool(placed.IsLocked).override_failure_message(
		"Player-placed JungleChest item must stay unlocked").is_false()
	assert_str(str(placed.LockedKeyItemId)).is_empty()
	assert_bool(ui.OpenChest(placed)).is_true()
	assert_bool(placed.IsOpen).is_true()
	ui.SetPlayerInventoryOpen(false)

	await Helper.dispose_world(self, world)

func test_locked_and_unlocked_chest_state_persists_across_save_reload() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui = world.MainGameUi
	var chests := _find_chests()
	var jungle = chests.get("JungleChest")
	var dungeon_pink = chests.get("DungeonPink")
	var shadow = chests.get("ShadowHell")
	assert_object(jungle).is_not_null()
	assert_object(dungeon_pink).is_not_null()
	assert_object(shadow).is_not_null()
	if jungle == null or dungeon_pink == null or shadow == null:
		await Helper.dispose_world(self, world)
		return

	world.MarkBossDefeatedForTest("Plantera")
	player.ClearMainInventory()
	player.GiveItem("JungleKey", 1)
	assert_bool(ui.OpenChest(jungle)).is_true()
	assert_bool(jungle.IsLocked).is_false()
	ui.SetPlayerInventoryOpen(false)
	world.SaveAllState()

	var state_text := FileAccess.get_file_as_string(
		ProjectSettings.globalize_path("user://Worlds/Test/world_state.json"))
	assert_bool(state_text.contains("\"ChestKey\":\"DungeonPink\"")).is_true()
	assert_bool(state_text.contains("\"LockedKey\":\"GoldenKey\"")).override_failure_message(
		"Saved DungeonPink should keep LockedKey=GoldenKey").is_true()
	assert_bool(state_text.contains("\"LockedKey\":\"ShadowKey\"")).override_failure_message(
		"Saved ShadowHell should keep LockedKey=ShadowKey").is_true()
	await Helper.dispose_world(self, world)

	var reloaded: Array = await _spawn_world(false)
	var world2: Node = reloaded[0]
	var player2: CharacterBody3D = reloaded[1]
	await get_tree().process_frame
	await get_tree().process_frame
	var chests2 := {}
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node):
			chests2[str(node.ChestKey)] = node
	var jungle2 = chests2.get("JungleChest")
	var dungeon_pink2 = chests2.get("DungeonPink")
	var shadow2 = chests2.get("ShadowHell")
	assert_object(jungle2).override_failure_message("Reloaded JungleChest missing").is_not_null()
	assert_object(dungeon_pink2).override_failure_message("Reloaded DungeonPink missing").is_not_null()
	assert_object(shadow2).override_failure_message("Reloaded ShadowHell missing").is_not_null()
	if jungle2 != null:
		assert_bool(jungle2.IsLocked).override_failure_message(
			"Unlocked biome chest must stay unlocked after reload").is_false()
		assert_int(jungle2.CountItem("PiranhaGun")).is_equal(1)
		player2.ClearMainInventory()
		assert_bool(world2.MainGameUi.OpenChest(jungle2)).is_true()
		world2.MainGameUi.SetPlayerInventoryOpen(false)
	if dungeon_pink2 != null:
		assert_bool(dungeon_pink2.IsLocked).override_failure_message(
			"Locked DungeonPink must stay locked after reload").is_true()
		assert_str(str(dungeon_pink2.LockedKeyItemId)).is_equal("GoldenKey")
	if shadow2 != null:
		assert_bool(shadow2.IsLocked).override_failure_message(
			"Locked ShadowHell must stay locked after reload").is_true()
		assert_str(str(shadow2.LockedKeyItemId)).is_equal("ShadowKey")
	await Helper.dispose_world(self, world2)
