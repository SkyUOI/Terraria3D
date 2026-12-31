extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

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

func _clear_and_floor(world: Node, anchor: Vector3i) -> void:
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in 2:
		for z in 2:
			for y in range(0, 3):
				tool.set_voxel(anchor + Vector3i(x, y, z), 0)
			tool.set_voxel(anchor + Vector3i(x, -1, z), stone)

func _place(player: CharacterBody3D, item_id: String, anchor: Vector3i) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 2)
	assert_bool(player.SelectItemById(item_id)).is_true()
	return player.PlaceSelectedBlockAt(anchor)

func _normalize_json(value):
	match typeof(value):
		TYPE_FLOAT:
			return int(value) if value == floor(value) else value
		TYPE_ARRAY:
			var out: Array = []
			for entry in value:
				out.append(_normalize_json(entry))
			return out
		TYPE_DICTIONARY:
			var out: Dictionary = {}
			for key in value:
				out[key] = _normalize_json(value[key])
			return out
		_:
			return value

func _aim_player_at(player: CharacterBody3D, target_world: Vector3) -> void:
	var origin: Vector3 = player.global_position + Vector3(0.0, 0.45, 0.0)
	var dir: Vector3 = target_world - origin
	if dir.length_squared() < 0.001:
		dir = Vector3.FORWARD
	player.SetSmartCursorAimForTest(origin, dir.normalized())

func test_fake_chest_placement_trigger_animation_wiring_smart_interact_and_remove() -> void:
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var player = holder[1]
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.SetSoundVolumeForTest(1.0)
	sm.SetAmbientVolumeForTest(1.0)
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 4, 0)
	var storage_before := get_tree().get_nodes_in_group("storage_chests").size()
	var trapped_before := get_tree().get_nodes_in_group("trapped_chests").size()
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	_clear_and_floor(world, base)

	# 1. Trapped chest requires a full 2x2 support floor, then places as a 2x2 chest node.
	player.ClearMainInventory()
	player.GiveItem("Fake_Chest", 2)
	assert_bool(player.SelectItemById("Fake_Chest")).is_true()
	tool.set_voxel(base + Vector3i(1, -1, 1), 0)
	assert_bool(player.PlaceSelectedBlockAt(base)).override_failure_message(
		"Fake chest should reject missing floor support").is_false()
	assert_int(player.CountInventoryItem("Fake_Chest")).is_equal(2)
	tool.set_voxel(base + Vector3i(1, -1, 1), stone)
	assert_bool(player.PlaceSelectedBlockAt(base)).is_true()
	assert_bool(player.PlaceSelectedBlockAt(base)).is_false()
	assert_int(player.CountInventoryItem("Fake_Chest")).is_equal(1)
	assert_int(get_tree().get_nodes_in_group("storage_chests").size()).is_equal(storage_before)
	assert_int(get_tree().get_nodes_in_group("trapped_chests").size()).is_equal(trapped_before + 1)
	var chest = get_tree().get_nodes_in_group("trapped_chests").back()
	assert_bool(bool(chest.IsTrappedChest)).is_true()
	assert_str(str(chest.ChestKey)).is_equal("Fake_Chest")
	assert_str(str(chest.DisplayName)).is_equal(str(TranslationServer.translate("Items.ItemName.Fake_Chest")))
	assert_bool(chest.VoxelPos == base).is_true()
	var mesh = load("res://src/furniture/placed/Fake_Chest.res")
	var visual = chest.Visual
	assert_object(visual).is_not_null()
	assert_object(visual.mesh).is_same(mesh)
	assert_bool(visual.mesh.has_meta("trapped_ajar")).is_true()
	assert_bool(visual.mesh.has_meta("trapped_open")).is_true()
	# Overlapping another chest at the adjacent cell must fail.
	_clear_and_floor(world, base + Vector3i(1, 0, 0))
	player.ClearMainInventory()
	player.GiveItem("Fake_SkywareChest", 1)
	player.SelectItemById("Fake_SkywareChest")
	assert_bool(player.PlaceSelectedBlockAt(base + Vector3i(1, 0, 0))).is_false()
	assert_int(player.CountInventoryItem("Fake_SkywareChest")).is_equal(1)

	# 2. Red + blue wires inside its 2x2 footprint go to two lamps; an unrelated green circuit stays off.
	var wiring = world.Wiring
	var red_lamp: Vector3i = base + Vector3i(4, 0, 0)
	var blue_lamp: Vector3i = base + Vector3i(0, 0, 4)
	var green_lamp: Vector3i = base + Vector3i(5, 0, 5)
	assert_bool(wiring.AddDeviceColored(red_lamp, "Lamp", 0)).is_true()
	assert_bool(wiring.AddDeviceColored(blue_lamp, "Lamp", 1)).is_true()
	assert_bool(wiring.AddDeviceColored(green_lamp, "Lamp", 2)).is_true()
	for i in range(0, 4):
		wiring.PlaceWireColor(base + Vector3i(i, 0, 0), 0)
	for i in range(1, 4):
		wiring.PlaceWireColor(base + Vector3i(0, 0, i), 1)
	wiring.PlaceWireColor(green_lamp + Vector3i.LEFT, 2)
	wiring.PlaceWireColor(green_lamp + Vector3i.LEFT * 2, 2)
	assert_bool(wiring.GetDeviceStateAt(red_lamp)).is_false()
	assert_bool(wiring.GetDeviceStateAt(blue_lamp)).is_false()
	assert_bool(wiring.GetDeviceStateAt(green_lamp)).is_false()

	# 3. Smart Interact selects the fake chest as a chest and activates the trapped trigger.
	chest.set_process(false)
	var chest_center: Vector3 = chest.global_position + Vector3.UP * 0.5
	player.global_position = chest_center + Vector3(0.0, -0.1, 2.4)
	_aim_player_at(player, chest_center)
	player.SetSmartCursorWanted(true, false)
	assert_bool(player.RefreshSmartInteractForTest(false)).override_failure_message(
		"Smart Interact should target the fake chest").is_true()
	assert_str(str(player.SmartInteractKindName)).is_equal("Chest")
	assert_str(str(player.SmartInteractTargetId)).is_equal("Fake_Chest")
	assert_bool(player.TryActivateSmartInteract()).is_true()
	assert_int(int(chest.TrappedTriggerCount)).is_equal(1)
	# Vanilla Wiring.HitSwitch fake chest tiles 441/468 play SoundID.Mech
	# (legacy type 28 style 0 -> Mech_0, volume 1, 0.10 pitch jitter, single-instance)
	# at the chest cell.
	assert_str(str(sm.LastSpatialSound)).is_equal("Mech_0")
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)
	assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(chest.global_position))).is_true()
	assert_int(int(chest.TrappedAnimationFrame)).is_equal(1)
	assert_object(visual.mesh).is_same(mesh.get_meta("trapped_ajar"))
	assert_bool(wiring.GetDeviceStateAt(red_lamp)).override_failure_message(
		"Opening fake chest must pulse wires on its red footprint").is_true()
	assert_bool(wiring.GetDeviceStateAt(blue_lamp)).override_failure_message(
		"Opening fake chest must pulse wires on its blue footprint").is_true()
	assert_bool(wiring.GetDeviceStateAt(green_lamp)).override_failure_message(
		"Unrelated green circuit must not fire").is_false()
	assert_int(int(wiring.GetDevicePulseCount(red_lamp))).is_equal(1)
	assert_int(int(wiring.GetDevicePulseCount(blue_lamp))).is_equal(1)
	assert_int(int(wiring.GetDevicePulseCount(green_lamp))).is_equal(0)

	# 4. Vanilla animation: ajar (6 ticks) -> open (18) -> ajar (6) -> closed.
	chest.AdvanceTrappedChestForTest(6)
	assert_int(int(chest.TrappedAnimationFrame)).is_equal(2)
	assert_object(visual.mesh).is_same(mesh.get_meta("trapped_open"))
	chest.AdvanceTrappedChestForTest(12)
	assert_int(int(chest.TrappedAnimationFrame)).is_equal(2)
	chest.AdvanceTrappedChestForTest(6)
	assert_int(int(chest.TrappedAnimationFrame)).is_equal(1)
	assert_object(visual.mesh).is_same(mesh.get_meta("trapped_ajar"))
	chest.AdvanceTrappedChestForTest(6)
	assert_int(int(chest.TrappedAnimationFrame)).is_equal(0)
	assert_object(visual.mesh).is_same(mesh)

	# 5. Repeated activation toggles lamps back and increments the trigger count.
	assert_bool(chest.TriggerTrappedChest(world)).is_true()
	assert_int(int(chest.TrappedTriggerCount)).is_equal(2)
	assert_bool(wiring.GetDeviceStateAt(red_lamp)).is_false()
	assert_bool(wiring.GetDeviceStateAt(blue_lamp)).is_false()
	assert_bool(wiring.GetDeviceStateAt(green_lamp)).is_false()
	chest.AdvanceTrappedChestForTest(30)
	assert_int(int(chest.TrappedAnimationFrame)).is_equal(0)

	# 6. Pickaxe breaks the fake chest on accumulated 100 damage and drops Fake_Chest.
	for _i in range(2):
		assert_bool(player.HitVoxelWithTool(base, "CopperPickaxe")).is_false()
		assert_bool(chest.is_queued_for_deletion()).is_false()
	assert_bool(player.HitVoxelWithTool(base, "CopperPickaxe")).is_true()
	assert_bool(chest.is_queued_for_deletion()).is_true()
	assert_str(str(get_tree().get_nodes_in_group("dropped_item").back().ItemId)).is_equal("Fake_Chest")
	await Helper.dispose_world(self, world)

func test_fake_chest_persists_and_migrates_old_furniture_save() -> void:
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var player = holder[1]
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 4, 0)
	var anchor_a := base
	var anchor_b := base + Vector3i(4, 0, 0)
	_clear_and_floor(world, anchor_a)
	_clear_and_floor(world, anchor_b)
	assert_bool(_place(player, "Fake_Chest", anchor_a)).is_true()
	assert_bool(_place(player, "Fake_SkywareChest", anchor_b)).is_true()
	world.SaveAllState()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	var state_text := FileAccess.get_file_as_string(state_path)
	assert_bool(state_text.contains("\"ChestKey\":\"Fake_Chest\"")).is_true()
	assert_bool(state_text.contains("\"ChestKey\":\"Fake_SkywareChest\"")).is_true()
	await Helper.dispose_world(self, world)

	# Move Fake_SkywareChest into the legacy Furniture array to exercise old-save migration.
	var state = JSON.parse_string(state_text)
	var moved: Dictionary = {}
	var remaining: Array = []
	for entry in state.get("Chests", []):
		if str(entry.get("ChestKey", "")) == "Fake_SkywareChest" and moved.is_empty():
			moved = {
				"FurnitureId": "Fake_SkywareChest",
				"X": entry["X"], "Y": entry["Y"], "Z": entry["Z"],
				"Vx": entry["Vx"], "Vy": entry["Vy"], "Vz": entry["Vz"],
				"IsOpen": false, "DoorDir": 0, "LightOff": false, "MusicPlaying": false,
			}
		else:
			remaining.append(entry)
	assert_bool(moved.is_empty()).is_false()
	state["Chests"] = remaining
	var furniture: Array = state.get("Furniture", [])
	furniture.append(moved)
	state["Furniture"] = furniture
	var file := FileAccess.open(state_path, FileAccess.WRITE)
	file.store_string(JSON.stringify(_normalize_json(state)))
	file.close()

	var reloaded: Array = await _spawn_world(false)
	var world2 = reloaded[0]
	await get_tree().process_frame
	await get_tree().process_frame
	var found: Dictionary = {}
	for node in get_tree().get_nodes_in_group("trapped_chests"):
		if is_instance_valid(node):
			found[str(node.ChestKey)] = node
	assert_bool(found.has("Fake_Chest")).override_failure_message(
		"Saved fake chest missing after reload").is_true()
	assert_bool(found.has("Fake_SkywareChest")).override_failure_message(
		"Legacy furniture fake chest was not migrated").is_true()
	for item_id in ["Fake_Chest", "Fake_SkywareChest"]:
		if not found.has(item_id):
			continue
		var node = found[item_id]
		assert_bool(bool(node.IsTrappedChest)).is_true()
		assert_bool(node.is_in_group("placed_furniture")).is_false()
		assert_str(str(node.DisplayName)).is_equal(str(TranslationServer.translate("Items.ItemName." + item_id)))
		assert_object(node.Visual).is_not_null()
		assert_bool(node.TriggerTrappedChest(world2)).override_failure_message(
			"Reloaded fake chest should trigger").is_true()
		assert_bool(node.IsTrappedChest).is_true()
		assert_int(int(node.TrappedTriggerCount)).is_equal(1)
	await Helper.dispose_world(self, world2)


func test_fake_chest_support_is_minable_and_drops_when_floor_removed() -> void:
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var player = holder[1]
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 4, 0)
	_clear_and_floor(world, base)
	assert_bool(_place(player, "Fake_Chest", base)).is_true()
	var chests := get_tree().get_nodes_in_group("trapped_chests")
	assert_int(chests.size()).is_equal(1)
	var chest = chests.back()
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	var floor_cell := base + Vector3i.RIGHT + Vector3i.DOWN
	var drops_before := get_tree().get_nodes_in_group("dropped_item").size()
	assert_bool(player.HitVoxelWithTool(floor_cell, "Picksaw")).override_failure_message(
		"vanilla tiles 441/468 must not block CanKillTile on their supporting floor").is_true()
	assert_str(str(world.GetVoxelBlockId(floor_cell))).is_equal("Air")
	assert_bool(is_instance_valid(chest) and chest.is_queued_for_deletion()).override_failure_message(
		"losing a supporting floor cell should break the fake chest").is_true()
	var found_fake := false
	for drop in get_tree().get_nodes_in_group("dropped_item").slice(drops_before):
		if is_instance_valid(drop) and str(drop.ItemId) == "Fake_Chest":
			found_fake = true
	assert_bool(found_fake).override_failure_message(
		"support-broken fake chest should drop Fake_Chest").is_true()
	await Helper.dispose_world(self, world)
