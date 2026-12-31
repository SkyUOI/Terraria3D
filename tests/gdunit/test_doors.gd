extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func test_panel_doors():
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self, player)
	var anchor := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3, 9, 0)
	var tool = world.Terrain.get_voxel_tool()
	# Clear the doorway (2 columns) plus the -X swing columns used by the open leaf.
	for x in range(-2, 4):
		for z in range(-1, 4):
			for y in range(-1, 4):
				tool.set_voxel(anchor + Vector3i(x, y, z), 0)
	var stone = world.GetBlockModel("Stone")
	player.ClearMainInventory()
	player.GiveItem("EbonwoodDoor", 1)
	player.SelectItemById("EbonwoodDoor")
	assert_bool(player.PlaceSelectedBlockAt(anchor)).is_false()
	tool.set_voxel(anchor + Vector3i.DOWN, stone)
	assert_bool(player.PlaceSelectedBlockAt(anchor)).is_false()
	assert_int(player.CountInventoryItem("EbonwoodDoor")).is_equal(1)
	tool.set_voxel(anchor + 3 * Vector3i.UP, stone)
	var count := 0
	for file in ResourceLoader.list_directory("res://src/furniture/placed/"):
		if not file.ends_with("Door.res"): continue
		var id = file.get_basename()
		player.ClearMainInventory()
		player.GiveItem(id, 2)
		assert_bool(player.SelectItemById(id)).override_failure_message(id).is_true()
		assert_bool(player.PlaceSelectedBlockAt(anchor)).override_failure_message(id).is_true()
		assert_bool(player.PlaceSelectedBlockAt(anchor)).is_false()
		assert_int(player.CountInventoryItem(id)).is_equal(1)
		var door = get_tree().get_nodes_in_group("placed_doors").back()
		var pivot = door.get_child(0)
		var mesh = pivot.get_child(0)
		var collider = pivot.get_child(1)
		assert_bool(pivot is StaticBody3D).is_true()
		assert_str(mesh.mesh.resource_name).is_equal(id)
		assert_float(collider.shape.size.y).is_equal(1.5)
		assert_bool(collider.global_position.is_equal_approx(mesh.to_global(mesh.mesh.get_aabb().get_center()))).is_true()
		var closed: Vector3 = mesh.global_position
		var thickness: float = mesh.mesh.get_aabb().size.z * mesh.scale.z
		player.GiveItem("StoneBlock", 1)
		player.SelectItemById("StoneBlock")
		assert_bool(player.PlaceSelectedBlockAt(anchor + Vector3i(1, 2, 0))).is_false()
		door.ToggleDoor()
		assert_bool(door.IsOpen).is_true()
		assert_bool(mesh.global_position.is_equal_approx(
			door.global_position + Vector3(-0.25 - thickness * 0.5, 0.0, 0.75))).override_failure_message(
			id + " open leaf should park just outside the -X jamb").is_true()
		assert_bool(collider.global_position.is_equal_approx(mesh.to_global(mesh.mesh.get_aabb().get_center()))).is_true()
		# The open leaf must clear the 2x3 doorway opening completely.
		assert_float(door.DoorBounds.end.x).is_equal_approx(door.global_position.x - 0.25, 0.001)
		assert_bool(player.PlaceSelectedBlockAt(anchor + Vector3i(-1, 1, 1))).is_false()
		door.ToggleDoor()
		assert_bool(mesh.global_position.is_equal_approx(closed)).is_true()
		# Vanilla panel door tile 10 needs 100 pickaxe damage: CopperPickaxe 35 x 3 hits.
		var hit_cell := anchor + Vector3i(1, count % 3, 0)
		for _i in range(2):
			assert_bool(player.HitVoxelWithTool(hit_cell, "CopperPickaxe")).override_failure_message(
				id).is_true()
			assert_int(int(world.MiningSystem.GetFurnitureDamage(door.VoxelPos, id))).is_equal(35 * (_i + 1))
			assert_bool(door.is_queued_for_deletion()).is_false()
		assert_bool(player.HitVoxelWithTool(hit_cell, "CopperPickaxe")).override_failure_message(
			"third CopperPickaxe hit should break " + id).is_true()
		assert_str(get_tree().get_nodes_in_group("dropped_item").back().ItemId).is_equal(id)
		assert_bool(door.is_queued_for_deletion()).is_true()
		count += 1
	assert_int(count).is_equal(67)
	player.ClearMainInventory()
	player.GiveItem("GlassDoor", 1)
	player.SelectItemById("GlassDoor")
	assert_bool(player.PlaceSelectedBlockAt(anchor)).is_true()
	var last = get_tree().get_nodes_in_group("placed_doors").back()
	assert_bool(player.MineVoxelAt(anchor + Vector3i.DOWN, false)).is_true()
	assert_bool(last.is_queued_for_deletion()).is_true()
	await Helper.dispose_world(self, world)

func _spawn_door_test_env() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player = world.Player
	await Helper.wait_for_player_floor(self, player)
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	var anchor := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3, 12, 0)
	var tool = world.Terrain.get_voxel_tool()
	for x in range(-2, 5):
		for z in range(-3, 4):
			for y in range(-2, 6):
				tool.set_voxel(anchor + Vector3i(x, y, z), 0)
	var stone = world.GetBlockModel("Stone")
	for x in [0, 1]:
		tool.set_voxel(anchor + Vector3i(x, -1, 0), stone)
		tool.set_voxel(anchor + Vector3i(x, 3, 0), stone)
	await get_tree().process_frame
	return [world, player, anchor, tool, stone]

func _place_test_door(world, player, anchor: Vector3i, id: String):
	player.ClearMainInventory()
	player.GiveItem(id, 1)
	player.SelectItemById(id)
	assert_bool(player.PlaceSelectedBlockAt(anchor)).override_failure_message("Place door failed " + id).is_true()
	return get_tree().get_nodes_in_group("placed_doors").back()

func test_door_bidirectional_clearance_anticlip_and_auto() -> void:
	var env: Array = await _spawn_door_test_env()
	var world = env[0]
	var player = env[1]
	var anchor: Vector3i = env[2]
	var tool = env[3]
	var stone: int = env[4]
	var door = _place_test_door(world, player, anchor, "EbonwoodDoor")
	var front: Vector3 = door.global_position + Vector3(0.25, 0.75, -0.8)
	var back: Vector3 = door.global_position + Vector3(0.25, 0.75, 0.8)
	var hinge = door.get_child(0)
	var mesh = hinge.get_child(0)
	var thickness: float = mesh.mesh.get_aabb().size.z * mesh.scale.z

	# Approaching from -Z opens toward +Z; approaching from +Z opens toward -Z.
	assert_bool(door.UseDoorFrom(world, front)).is_true()
	assert_bool(door.IsOpen).is_true()
	assert_int(int(door.OpenDirection)).is_equal(1)
	assert_bool(mesh.global_position.is_equal_approx(
		door.global_position + Vector3(-0.25 - thickness * 0.5, 0.0, 0.75))).is_true()
	assert_float(door.DoorBounds.end.x).is_equal_approx(door.global_position.x - 0.25, 0.001)
	assert_float(door.DoorBounds.position.z).is_equal_approx(door.global_position.z + 0.25, 0.001)
	assert_bool(door.UseDoorFrom(world, front)).is_true()
	assert_bool(door.IsOpen).is_false()
	assert_bool(mesh.global_position.is_equal_approx(door.global_position + Vector3.RIGHT * 0.25)).is_true()
	assert_bool(door.UseDoorFrom(world, back)).is_true()
	assert_int(int(door.OpenDirection)).is_equal(-1)
	assert_bool(mesh.global_position.is_equal_approx(
		door.global_position + Vector3(-0.25 - thickness * 0.5, 0.0, -0.75))).is_true()
	assert_float(door.DoorBounds.end.x).is_equal_approx(door.global_position.x - 0.25, 0.001)
	assert_float(door.DoorBounds.end.z).is_equal_approx(door.global_position.z - 0.25, 0.001)
	assert_bool(door.UseDoorFrom(world, back)).is_true()
	assert_bool(door.IsOpen).is_false()

	# Blocked preferred side falls back to the other side; both blocked refuses to open.
	# Open leaves park in column -X, so the swing space is one cell left of the frame.
	tool.set_voxel(anchor + Vector3i(-1, 1, -1), stone)
	assert_bool(door.UseDoorFrom(world, back)).is_true()
	assert_int(int(door.OpenDirection)).is_equal(1)
	assert_bool(door.UseDoorFrom(world, front)).is_true()
	assert_bool(door.IsOpen).is_false()
	tool.set_voxel(anchor + Vector3i(-1, 1, 1), stone)
	assert_bool(door.UseDoorFrom(world, front)).is_false()
	assert_bool(door.IsOpen).is_false()
	tool.set_voxel(anchor + Vector3i(-1, 1, -1), 0)
	tool.set_voxel(anchor + Vector3i(-1, 1, 1), 0)

	# Player/NPC in the doorway or swing prevents closing (anti-clip).
	var guide = null
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			guide = npc
			break
	assert_object(guide).is_not_null()
	var guide_home: Vector3 = guide.global_position
	guide.set_physics_process(false)
	guide.global_position = door.global_position + Vector3(0.25, 0.75, 0.0)
	assert_bool(door.UseDoorFrom(world, front)).is_true()
	assert_bool(door.UseDoorFrom(world, front)).override_failure_message(
		"Door must not close on an NPC in the doorway").is_false()
	assert_bool(door.IsOpen).is_true()
	guide.global_position = guide_home
	player.global_position = door.global_position + Vector3(0.25, 0.75, 0.0)
	assert_bool(door.UseDoorFrom(world, front)).override_failure_message(
		"Door must not close on the player in the doorway").is_false()
	assert_bool(door.IsOpen).is_true()
	player.global_position = door.global_position + Vector3(5.0, 0.75, 5.0)
	assert_bool(door.UseDoorFrom(world, front)).is_true()
	assert_bool(door.IsOpen).is_false()

	# Walking into a closed door auto-opens it; leaving clears it and auto-closes.
	player.global_position = door.global_position + Vector3(0.25, 0.75, -0.72)
	for _i in range(4):
		await get_tree().physics_frame
	assert_bool(door.IsOpen).override_failure_message(
		"Player touching a closed door should auto-open it").is_true()
	assert_bool(door.AutoOpened).is_true()
	assert_int(int(door.OpenDirection)).is_equal(1)
	for _i in range(3):
		await get_tree().physics_frame
	assert_bool(door.IsOpen).is_true()
	player.global_position = door.global_position + Vector3(5.0, 0.75, 5.0)
	for _i in range(4):
		await get_tree().physics_frame
	assert_bool(door.IsOpen).override_failure_message(
		"Auto-opened door should close after the player leaves").is_false()
	assert_bool(door.AutoOpened).is_false()

	# NPC approaches the same door: auto-opens, then closes after NPC leaves.
	guide.global_position = door.global_position + Vector3(0.25, 0.75, 0.72)
	for _i in range(4):
		await get_tree().physics_frame
	assert_bool(door.IsOpen).override_failure_message(
		"Door should auto-open for an NPC").is_true()
	assert_int(int(door.OpenDirection)).is_equal(-1)
	guide.global_position = guide_home
	for _i in range(4):
		await get_tree().physics_frame
	assert_bool(door.IsOpen).override_failure_message(
		"NPC auto-opened door should close after the NPC leaves").is_false()

	await Helper.dispose_world(self, world)

func test_door_wiring_and_saved_direction() -> void:
	var env: Array = await _spawn_door_test_env()
	var world = env[0]
	var player = env[1]
	var anchor: Vector3i = env[2]
	var tool = env[3]
	var stone: int = env[4]
	var door = _place_test_door(world, player, anchor, "EbonwoodDoor")
	var wiring = world.Wiring
	var sw := anchor + Vector3i(3, 0, 0)
	assert_bool(wiring.AddDeviceColored(sw, "Switch", 0)).is_true()
	wiring.PlaceWireColor(anchor, 0)
	wiring.PlaceWireColor(anchor + Vector3i.RIGHT, 0)
	wiring.PlaceWireColor(anchor + Vector3i.RIGHT * 2, 0)

	assert_bool(wiring.TriggerAtColor(sw, 0) > 0).is_true()
	assert_bool(door.IsOpen).override_failure_message("Wired pulse should open door").is_true()
	assert_bool(door.AutoOpened).is_false()
	assert_bool(wiring.TriggerAtColor(sw, 0) > 0).is_true()
	assert_bool(door.IsOpen).override_failure_message("Second wired pulse should close door").is_false()

	tool.set_voxel(anchor + Vector3i(-1, 1, 1), stone)
	wiring.TriggerAtColor(sw, 0)
	assert_bool(door.IsOpen).is_true()
	assert_int(int(door.OpenDirection)).override_failure_message(
		"Blocked +Z swing should fall back to -Z").is_equal(-1)
	tool.set_voxel(anchor + Vector3i(-1, 1, 1), 0)
	wiring.TriggerAtColor(sw, 0)
	assert_bool(door.IsOpen).is_false()

	# Open toward -Z through interaction and verify DoorDir persists.
	var back: Vector3 = door.global_position + Vector3(0.25, 0.75, 0.8)
	assert_bool(door.UseDoorFrom(world, back)).is_true()
	assert_int(int(door.OpenDirection)).is_equal(-1)
	player.global_position = door.global_position + Vector3(5.0, 0.75, 5.0)
	world.SaveAllState()
	await get_tree().process_frame
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	assert_bool(FileAccess.file_exists(state_path)).is_true()
	if FileAccess.file_exists(state_path):
		var parsed = JSON.parse_string(FileAccess.get_file_as_string(state_path))
		assert_object(parsed).is_not_null()
		if parsed is Dictionary:
			var found := false
			for entry in parsed.get("Furniture", []):
				if str(entry.get("FurnitureId", "")) == "EbonwoodDoor":
					found = true
					assert_bool(bool(entry.get("IsOpen", false))).is_true()
					assert_int(int(entry.get("DoorDir", 0))).is_equal(-1)
			assert_bool(found).is_true()
	await Helper.dispose_world(self, world)
