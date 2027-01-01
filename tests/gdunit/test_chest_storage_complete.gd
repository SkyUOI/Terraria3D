extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const STORAGE_CHESTS := {
	"Chest": "Chest",
	"GoldChest": "GoldChest",
	"ShadowChest": "ShadowChest",
	"SkywareChest": "SkywareChest",
	"LihzahrdChest": "LihzahrdChest",
	"JungleChest": "JungleChest",
	"CorruptionChest": "CorruptionChest",
	"CrimsonChest": "CrimsonChest",
	"GoldenChest": "Golden",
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

func shift_click(ui, slot: String) -> void:
	var event := InputEventMouseButton.new()
	event.pressed = true
	event.button_index = MOUSE_BUTTON_LEFT
	event.shift_pressed = true
	ui.find_child(slot, true, false).gui_input.emit(event)

func _prepare_chest_spot(world: Node, anchor: Vector3i) -> void:
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in 2:
		for z in 2:
			for y in range(0, 3):
				tool.set_voxel(anchor + Vector3i(x, y, z), 0)
			tool.set_voxel(anchor + Vector3i(x, -1, z), stone)

func _place_chest(world: Node, player: CharacterBody3D, anchor: Vector3i, item_id: String):
	_prepare_chest_spot(world, anchor)
	player.ClearMainInventory()
	player.GiveItem(item_id, 2)
	assert_bool(player.SelectItemById(item_id)).override_failure_message("Select " + item_id).is_true()
	assert_bool(player.PlaceSelectedBlockAt(anchor)).override_failure_message("Place " + item_id).is_true()
	assert_bool(player.PlaceSelectedBlockAt(anchor)).is_false()
	assert_int(player.CountInventoryItem(item_id)).is_equal(1)
	return get_tree().get_nodes_in_group("storage_chests").back()

func test_all_storage_chests_place_open_store_persist_and_hidden_fakes() -> void:
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var player = holder[1]
	var ui = world.MainGameUi
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var anchor := base + Vector3i(4, 4, 0)

	# 1. Every previously missing storage chest now places, opens, stores and exposes frames.
	for item_id in STORAGE_CHESTS.keys():
		var expected_key: String = STORAGE_CHESTS[item_id]
		var box = await _place_chest(world, player, anchor, str(item_id))
		assert_object(box).override_failure_message("No storage chest node for " + str(item_id)).is_not_null()
		assert_str(str(box.ChestKey)).override_failure_message(str(item_id) + " key").is_equal(expected_key)
		assert_str(str(box.NetworkKey)).override_failure_message(str(item_id) + " network key").is_equal(
			"%s:%d,%d,%d" % [expected_key, anchor.x, anchor.y, anchor.z])
		var model_mesh = load("res://src/furniture/placed/%s.res" % item_id)
		var visual = box.get_child(0)
		assert_object(visual.mesh).is_same(model_mesh)
		assert_bool(model_mesh.has_meta("chest_ajar")).is_true()
		assert_bool(model_mesh.has_meta("chest_open")).is_true()
		var name_key := "Items.ItemName." + ("GoldenChest" if item_id == "GoldenChest" else str(item_id))
		var expected_name := str(TranslationServer.translate(name_key))
		assert_str(str(box.DisplayName)).override_failure_message(str(item_id) + " display name").is_equal(expected_name)
		box.set_physics_process(false)
		player.ClearMainInventory()
		player.GiveItem("Torch", 5)
		ui.OpenChest(box)
		assert_bool(box.IsOpen).override_failure_message(str(item_id) + " should open").is_true()
		assert_bool(player.MineVoxelAt(anchor, false)).is_false()
		shift_click(ui, "InvSlot_0")
		assert_int(box.CountItem("Torch")).override_failure_message(str(item_id) + " deposit").is_equal(5)
		assert_int(player.CountInventoryItem("Torch")).is_equal(0)
		shift_click(ui, "ChestSlot_0")
		assert_int(box.CountItem("Torch")).is_equal(0)
		assert_int(player.CountInventoryItem("Torch")).override_failure_message(str(item_id) + " withdraw").is_equal(5)
		ui.SetPlayerInventoryOpen(false)
		box.queue_free()
		await get_tree().process_frame

	# 2. SkywareChest + GoldenChest contents and Golden alias survive world save/reload.
	var sky_anchor := base + Vector3i(12, 4, 4)
	var gold_anchor := base + Vector3i(16, 4, 4)
	var sky_box = await _place_chest(world, player, sky_anchor, "SkywareChest")
	var gold_box = await _place_chest(world, player, gold_anchor, "GoldenChest")
	sky_box.AddItem("LesserHealingPotion", 3, 0)
	gold_box.AddItem("IronBar", 2, 0)
	assert_str(str(gold_box.ChestKey)).is_equal("Golden")
	world.SaveAllState()
	var state_text := FileAccess.get_file_as_string(ProjectSettings.globalize_path("user://Worlds/Test/world_state.json"))
	assert_bool(state_text.contains("\"ChestKey\":\"SkywareChest\"")).is_true()
	assert_bool(state_text.contains("\"ChestKey\":\"Golden\"")).is_true()
	await Helper.dispose_world(self, world)

	var reloaded: Array = await _spawn_world(false)
	var world2 = reloaded[0]
	var player2 = reloaded[1]
	await get_tree().process_frame
	await get_tree().process_frame
	var found_sky = null
	var found_gold = null
	for node in get_tree().get_nodes_in_group("storage_chests"):
		if is_instance_valid(node) and node.VoxelPos == sky_anchor:
			found_sky = node
		if is_instance_valid(node) and node.VoxelPos == gold_anchor:
			found_gold = node
	assert_object(found_sky).override_failure_message("Reloaded SkywareChest missing").is_not_null()
	assert_object(found_gold).override_failure_message("Reloaded GoldenChest missing").is_not_null()
	if found_sky != null:
		assert_str(str(found_sky.ChestKey)).is_equal("SkywareChest")
		assert_int(found_sky.CountItem("LesserHealingPotion")).is_equal(3)
		world2.MainGameUi.OpenChest(found_sky)
		assert_bool(found_sky.IsOpen).is_true()
		world2.MainGameUi.SetPlayerInventoryOpen(false)
	if found_gold != null:
		assert_str(str(found_gold.ChestKey)).is_equal("Golden")
		assert_str(str(found_gold.ModelKey)).is_equal("chest_golden")
		assert_int(found_gold.CountItem("IronBar")).is_equal(2)
		assert_object(found_gold.get_node_or_null("ChestModel")).is_not_null()

	# 3. Hidden duplicate trap IDs stay internal-only (no registry/acquisition) while audit icons remain.
	for item_id in ["Fake_newchest1", "Fake_newchest2"]:
		player2.ClearMainInventory()
		player2.GiveItem(str(item_id), 1)
		assert_int(player2.CountInventoryItem(str(item_id))).override_failure_message(
			str(item_id) + " must stay unregistered").is_equal(0)
	for id_num in [3705, 3706]:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % id_num)).is_true()
	await Helper.dispose_world(self, world2)

func test_world_structure_chests_are_storage_and_open_with_right_click() -> void:
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var player = holder[1]
	var ui = world.MainGameUi
	var chests := {}
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node):
			chests[str(node.ChestKey)] = node
	var expected := {
		"Surface1": "Chest",
		"Dungeon": "GoldChest",
		"Skyware": "SkywareChest",
		"JungleTemple": "LihzahrdChest",
		"Shadow": "ShadowChest",
		"MushroomCave": "MushroomChest",
		"JungleIvyChest1": "IvyChest",
		"UndergroundDesert": "DesertChest",
		"UndergroundDesertDeep": "DesertChest",
	}
	for removed_key in ["Beehive", "MarbleCave", "GraniteCave"]:
		assert_bool(chests.has(removed_key)).override_failure_message(
			"Non-vanilla structure chest key must be removed: " + removed_key).is_false()
	for key in expected.keys():
		assert_bool(chests.has(key)).override_failure_message("Missing structure chest " + key).is_true()
		if not chests.has(key):
			continue
		var node = chests[key]
		assert_bool(node.is_in_group("storage_chests")).override_failure_message(
			key + " must join storage_chests so right-click can target it").is_true()
		assert_bool(bool(node.get("Animated"))).override_failure_message(
			key + " must use animated storage chest frames").is_true()
		assert_str(str(node.DisplayName)).override_failure_message(key + " display name").is_equal(
			str(TranslationServer.translate("Items.ItemName." + str(expected[key]))))
	var target = chests.get("Surface1")
	if target != null:
		var center: Vector3 = target.Bounds.get_center()
		player.global_position = target.global_position + Vector3(0, 1.0, 2.0)
		var camera := Camera3D.new()
		world.add_child(camera)
		camera.global_position = target.global_position + Vector3(2.0, 2.0, 3.0)
		camera.look_at(center)
		camera.make_current()
		await get_tree().process_frame
		await get_tree().process_frame
		var point: Vector2 = camera.unproject_position(center)
		assert_bool(player.TryToggleFixture(point)).override_failure_message(
			"Right-click on Surface1 structure chest must open it").is_true()
		assert_bool(target.IsOpen).is_true()
		assert_bool(ui.PlayerInventoryOpen).is_true()
		ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
