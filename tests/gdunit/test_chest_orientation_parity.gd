extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _upper_center(mesh: ArrayMesh, min_y: float = 9.0) -> Vector3:
	var verts: PackedVector3Array = mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
	var sum := Vector3.ZERO
	var count := 0
	for v in verts:
		if v.y >= min_y:
			sum += v
			count += 1
	return sum / max(1, count)

func _prepare_spot(world: Node, anchor: Vector3i, width: int = 2, depth: int = 2) -> void:
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in range(width):
		for z in range(depth):
			for y in range(0, 3):
				tool.set_voxel(anchor + Vector3i(x, y, z), 0)
			tool.set_voxel(anchor + Vector3i(x, -1, z), stone)

func _orient_player_yaw(player: CharacterBody3D, yaw_deg: float) -> void:
	player.rotation_degrees = Vector3(0.0, yaw_deg, 0.0)
	var cam := player.get_node_or_null("FollowPlayer") as Camera3D
	if cam != null:
		cam.rotation_degrees = Vector3(-12.0, 0.0, 0.0)

func test_all_chest_models_open_from_front_and_keep_clean_sides() -> void:
	var dir := DirAccess.open("res://src/furniture/placed")
	assert_object(dir).is_not_null()
	var storage_count := 0
	var trapped_count := 0
	dir.list_dir_begin()
	var file := dir.get_next()
	while file != "":
		if file.ends_with(".res"):
			var mesh = load("res://src/furniture/placed/" + file)
			if mesh is ArrayMesh and (mesh.has_meta("chest_open") or mesh.has_meta("trapped_open")):
				var is_storage: bool = mesh.has_meta("chest_open")
				if is_storage:
					storage_count += 1
				else:
					trapped_count += 1
				var ajar: ArrayMesh = mesh.get_meta("chest_ajar" if is_storage else "trapped_ajar")
				var opened: ArrayMesh = mesh.get_meta("chest_open" if is_storage else "trapped_open")
				assert_object(ajar).override_failure_message(file + " missing ajar").is_not_null()
				assert_object(opened).override_failure_message(file + " missing open").is_not_null()
				if not is_storage:
					assert_bool(mesh.has_meta("trapped_chest")).override_failure_message(file + " missing trapped_chest meta").is_true()
				var base_name := file.get_basename()
				# Standard rear-hinged chests (all except side-hinged StoneChest and tilted cylindrical Barrel/TrashCan)
				# must open straight backward along local -Z with minimal X drift.
				if base_name not in ["Barrel", "TrashCan", "StoneChest", "Fake_StoneChest", "EasterChest", "Fake_EasterChest"]:
					var c0 := _upper_center(mesh)
					var c2 := _upper_center(opened)
					var delta := c2 - c0
					assert_float(delta.z).override_failure_message(file + " should open along -Z, got " + str(delta)).is_less(-1.0)
					assert_float(abs(delta.x)).override_failure_message(file + " should not drift sideways, got " + str(delta)).is_less(1.0)
		file = dir.get_next()
	dir.list_dir_end()
	assert_int(storage_count).is_equal(79)
	assert_int(trapped_count).is_equal(76)

func test_player_placement_facing_structure_defaults_and_persistence() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	assert_bool(await Helper.wait_for_player_floor(self, player)).is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	player.set_physics_process(false)
	await get_tree().process_frame
	await get_tree().process_frame

	# 1. Verify world-generated OceanEast / OceanWest WaterChests face toward the shore.
	var found_ocean_east = null
	var found_ocean_west = null
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if not is_instance_valid(node):
			continue
		if str(node.ChestKey) == "OceanEast":
			found_ocean_east = node
		elif str(node.ChestKey) == "OceanWest":
			found_ocean_west = node
	assert_object(found_ocean_east).override_failure_message("OceanEast WaterChest missing").is_not_null()
	assert_object(found_ocean_west).override_failure_message("OceanWest WaterChest missing").is_not_null()
	if found_ocean_east != null:
		assert_int(int(found_ocean_east.Facing)).is_equal(3)
		var east_front: Vector3 = found_ocean_east.Visual.global_basis.z.normalized()
		assert_float(east_front.dot(Vector3.LEFT)).is_greater(0.99)
	if found_ocean_west != null:
		assert_int(int(found_ocean_west.Facing)).is_equal(1)
		var west_front: Vector3 = found_ocean_west.Visual.global_basis.z.normalized()
		assert_float(west_front.dot(Vector3.RIGHT)).is_greater(0.99)

	# 2. Verify player-placed WaterChest and Fake_WaterChest face back toward the player
	#    for all four cardinal look directions: North (-Z), East (+X), South (+Z), West (-X).
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(0, 8, 0)
	var cases := [
		[0.0, 0, Vector3.BACK],     # looking -Z -> chest front +Z
		[-90.0, 3, Vector3.LEFT],   # looking +X -> chest front -X
		[180.0, 2, Vector3.FORWARD],# looking +Z -> chest front -Z
		[90.0, 1, Vector3.RIGHT],   # looking -X -> chest front +X
	]
	var saved_anchors := []
	for i in range(cases.size()):
		var c: Array = cases[i]
		var anchor := base + Vector3i(i * 4, 0, 0)
		_prepare_spot(world, anchor)
		_orient_player_yaw(player, float(c[0]))
		await get_tree().process_frame
		player.ClearMainInventory()
		player.GiveItem("WaterChest", 1)
		assert_bool(player.SelectItemById("WaterChest")).is_true()
		assert_bool(player.PlaceSelectedBlockAt(anchor)).is_true()
		var chest = get_tree().get_nodes_in_group("storage_chests").back()
		assert_int(int(chest.Facing)).override_failure_message("WaterChest yaw=" + str(c[0])).is_equal(int(c[1]))
		var expected_front: Vector3 = c[2]
		assert_float(chest.Visual.global_basis.z.normalized().dot(expected_front)).is_greater(0.99)
		# Open chest and verify lid moves away from the player (-front direction), never sideways.
		var m0: ArrayMesh = chest.Visual.mesh
		var m2: ArrayMesh = m0.get_meta("chest_open")
		var local_delta := _upper_center(m2) - _upper_center(m0)
		var world_delta: Vector3 = chest.Visual.global_basis * local_delta
		assert_float(world_delta.normalized().dot(-expected_front)).override_failure_message(
			"WaterChest lid must open away from player for yaw=" + str(c[0])).is_greater(0.9)
		saved_anchors.append([anchor, int(c[1])])

	# Fake_WaterChest follows the exact same facing convention.
	var fake_anchor := base + Vector3i(0, 0, 4)
	_prepare_spot(world, fake_anchor)
	_orient_player_yaw(player, -90.0) # looking East (+X)
	await get_tree().process_frame
	player.ClearMainInventory()
	player.GiveItem("Fake_WaterChest", 1)
	assert_bool(player.SelectItemById("Fake_WaterChest")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(fake_anchor)).is_true()
	var fake_chest = get_tree().get_nodes_in_group("trapped_chests").back()
	assert_int(int(fake_chest.Facing)).is_equal(3)
	assert_float(fake_chest.Visual.global_basis.z.normalized().dot(Vector3.LEFT)).is_greater(0.99)

	# Dressers (3x2x1 non-square) must stay Facing == 0 regardless of player yaw.
	var dresser_anchor := base + Vector3i(6, 0, 4)
	_prepare_spot(world, dresser_anchor + Vector3i(-1, 0, 0), 3, 1)
	_orient_player_yaw(player, -90.0)
	await get_tree().process_frame
	player.ClearMainInventory()
	player.GiveItem("Dresser", 1)
	assert_bool(player.SelectItemById("Dresser")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(dresser_anchor)).is_true()
	var dresser = get_tree().get_nodes_in_group("storage_chests").back()
	assert_int(int(dresser.Facing)).is_equal(0)

	# 3. Save & reload preserves Facing for all placed chests.
	world.SaveAllState()
	await Helper.dispose_world(self, world)

	# Also test legacy save migration: strip Facing from OceanEast and OceanWest entries
	# using regex so System.Text.Json integer fields are not turned into floats by JSON.stringify.
	var json_text := FileAccess.get_file_as_string(state_path)
	var rx := RegEx.new()
	rx.compile("\"ChestKey\":\"(OceanEast|OceanWest)\",([^}]*?)\"Facing\":\\d+,")
	json_text = rx.sub(json_text, "\"ChestKey\":\"$1\",$2", true)
	assert_bool(json_text.contains("\"ChestKey\":\"OceanEast\"") and json_text.contains("\"ChestKey\":\"OceanWest\"")).is_true()
	var out := FileAccess.open(state_path, FileAccess.WRITE)
	out.store_string(json_text)
	out.close()

	var world2: Node = Helper.spawn_world(self)
	get_tree().current_scene = world2
	var player2: CharacterBody3D = world2.get_node("Player")
	assert_bool(await Helper.wait_for_player_floor(self, player2)).is_true()
	await get_tree().process_frame
	await get_tree().process_frame

	for pair in saved_anchors:
		var a: Vector3i = pair[0]
		var exp_f: int = pair[1]
		var matched = null
		for node in get_tree().get_nodes_in_group("placed_chest"):
			if is_instance_valid(node) and node.VoxelPos == a:
				matched = node
				break
		assert_object(matched).override_failure_message("Reloaded chest missing at " + str(a)).is_not_null()
		if matched != null:
			assert_int(int(matched.Facing)).is_equal(exp_f)

	for node in get_tree().get_nodes_in_group("placed_chest"):
		if not is_instance_valid(node):
			continue
		if str(node.ChestKey) == "OceanEast":
			assert_int(int(node.Facing)).override_failure_message("Legacy OceanEast must migrate to Facing=3").is_equal(3)
		elif str(node.ChestKey) == "OceanWest":
			assert_int(int(node.Facing)).override_failure_message("Legacy OceanWest must migrate to Facing=1").is_equal(1)

	await Helper.dispose_world(self, world2)
