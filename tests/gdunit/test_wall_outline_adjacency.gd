extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _spawn_world(clear_state: bool = true) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if clear_state and FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	world.SetWorldDifficulty("Classic")
	var cycle = world.DayCycleNode
	cycle.TimeFrozen = true
	cycle.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func test_cross_face_edges_blend_outline_and_removal() -> void:
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var walls = world.Walls
	walls.set_process(false)
	walls.SetWallAnimationTickForTest(0)

	# 1. Perpendicular faces on the same solid voxel share a vertical edge and stitch.
	var a := Vector3i(900, 200, 900)
	assert_bool(walls.PlaceWallWithVariant(a, Vector3i.BACK, "DirtWall", 1)).is_true()
	assert_bool(walls.PlaceWallWithVariant(a, Vector3i.RIGHT, "DirtWall", 2)).is_true()
	assert_int(int(walls.GetWallStoredVariantForTest(a, Vector3i.BACK))).is_equal(1)
	assert_int(int(walls.GetWallStoredVariantForTest(a, Vector3i.RIGHT))).is_equal(2)
	assert_int(int(walls.GetWallMaskForTest(a, Vector3i.BACK)) & 4).override_failure_message(
		"+Z DirtWall should connect to its +X face on the shared right edge").is_equal(4)
	assert_int(int(walls.GetWallMaskForTest(a, Vector3i.RIGHT)) & 2).override_failure_message(
		"+X DirtWall should connect to its +Z face on the shared left edge").is_equal(2)
	assert_int(int(walls.GetWallOutlineMaskForTest(a, Vector3i.BACK))).is_equal(0)
	assert_int(int(walls.GetWallOutlineMaskForTest(a, Vector3i.RIGHT))).is_equal(0)
	assert_bool(walls.HasWallOutlineVisibleForTest(a, Vector3i.BACK)).is_false()

	# +Y top face shares the +Z top edge as its down edge (up tangent -Z).
	var corner := Vector3i(905, 200, 900)
	assert_bool(walls.PlaceWallWithVariant(corner, Vector3i.BACK, "DirtWall", 0)).is_true()
	assert_bool(walls.PlaceWallWithVariant(corner, Vector3i.UP, "DirtWall", 1)).is_true()
	assert_int(int(walls.GetWallMaskForTest(corner, Vector3i.BACK)) & 1).override_failure_message(
		"+Z face top edge should connect to +Y face").is_equal(1)
	assert_int(int(walls.GetWallMaskForTest(corner, Vector3i.UP)) & 8).override_failure_message(
		"+Y face +Z-side edge should be its down bit").is_equal(8)

	# 2. Different blend groups draw WallOutline on each shared edge (2px equivalent strips).
	var diff := a + Vector3i(1, 0, 0)
	assert_bool(walls.PlaceWallWithVariant(diff, Vector3i.BACK, "StoneWall", 0)).is_true()
	assert_int(int(walls.GetWallMaskForTest(a, Vector3i.BACK)) & 4).is_equal(4)
	assert_int(int(walls.GetWallOutlineMaskForTest(a, Vector3i.BACK))).override_failure_message(
		"DirtWall +Z right edge against StoneWall should be outlined").is_equal(4)
	assert_int(int(walls.GetWallMaskForTest(diff, Vector3i.BACK)) & 2).is_equal(2)
	assert_int(int(walls.GetWallOutlineMaskForTest(diff, Vector3i.BACK))).is_equal(2)
	# The perpendicular DirtWall face shares this edge too, so its left edge is outlined.
	assert_int(int(walls.GetWallOutlineMaskForTest(a, Vector3i.RIGHT)) & 2).is_equal(2)
	assert_bool(walls.HasWallOutlineVisibleForTest(a, Vector3i.BACK)).is_true()
	assert_bool(walls.HasWallOutlineVisibleForTest(diff, Vector3i.BACK)).is_true()

	# Adding a same-type neighbor on the up edge keeps only the differing right edge outlined.
	var same := a + Vector3i(0, 1, 0)
	assert_bool(walls.PlaceWallWithVariant(same, Vector3i.BACK, "DirtWall", 2)).is_true()
	assert_int(int(walls.GetWallOutlineMaskForTest(a, Vector3i.BACK))).override_failure_message(
		"Same blend neighbor should not add outline").is_equal(4)
	assert_int(int(walls.GetWallMaskForTest(a, Vector3i.BACK))).is_equal(4 | 1)

	# 3. Different wall ids in the same vanilla blend group do not draw an outline.
	var e := Vector3i(920, 200, 900)
	assert_bool(walls.PlaceWallWithVariant(e, Vector3i.BACK, "BlueBrickWallUnsafe", 0)).is_true()
	assert_bool(walls.PlaceWallWithVariant(e + Vector3i(1, 0, 0), Vector3i.BACK, "BlueSlabWallUnsafe", 1)).is_true()
	assert_int(int(walls.GetWallMaskForTest(e, Vector3i.BACK)) & 4).is_equal(4)
	assert_int(int(walls.GetWallMaskForTest(e + Vector3i(1, 0, 0), Vector3i.BACK)) & 2).is_equal(2)
	assert_int(int(walls.GetWallOutlineMaskForTest(e, Vector3i.BACK))).is_equal(0)
	assert_int(int(walls.GetWallOutlineMaskForTest(e + Vector3i(1, 0, 0), Vector3i.BACK))).is_equal(0)
	assert_bool(walls.HasWallOutlineVisibleForTest(e, Vector3i.BACK)).is_false()

	# 4. Removing the different-blend neighbor clears masks and outline mesh refs.
	assert_bool(walls.RemoveWall(diff, Vector3i.BACK)).is_true()
	assert_int(int(walls.GetWallMaskForTest(a, Vector3i.BACK))).is_equal(5)
	assert_int(int(walls.GetWallOutlineMaskForTest(a, Vector3i.BACK))).is_equal(0)
	assert_int(int(walls.GetWallOutlineMaskForTest(a, Vector3i.RIGHT))).is_equal(0)
	assert_bool(walls.HasWallOutlineVisibleForTest(a, Vector3i.BACK)).is_false()
	# Removing the +Y face clears the top edge bit on +Z.
	assert_bool(walls.RemoveWall(corner, Vector3i.UP)).is_true()
	assert_int(int(walls.GetWallMaskForTest(corner, Vector3i.BACK))).is_equal(0)
	await Helper.dispose_world(self, world)

func test_wall_random_variant_persists_and_old_save_defaults() -> void:
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var walls = world.Walls
	var origin := Vector3i(1200, 200, 900)
	assert_bool(walls.PlaceWallWithVariant(origin, Vector3i.BACK, "DirtWall", 2)).is_true()
	assert_bool(walls.PlaceWallWithVariant(origin + Vector3i(1, 0, 0), Vector3i.BACK, "DirtWall", 0)).is_true()
	var frame_before: Vector3i = walls.GetWallFrameForTest(origin, Vector3i.BACK)
	assert_int(int(frame_before.z)).is_equal(2)
	assert_int(int(walls.GetWallStoredVariantForTest(origin, Vector3i.BACK))).is_equal(2)
	assert_int(int(walls.GetWallMaskForTest(origin, Vector3i.BACK))).is_equal(4)
	world.SaveAllState()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	var state_text := FileAccess.get_file_as_string(state_path)
	assert_bool(state_text.contains("\"Variant\":2")).is_true()
	await Helper.dispose_world(self, world)

	var reloaded: Array = await _spawn_world(false)
	var world2 = reloaded[0]
	await get_tree().process_frame
	await get_tree().process_frame
	var walls2 = world2.Walls
	assert_int(int(walls2.GetWallStoredVariantForTest(origin, Vector3i.BACK))).override_failure_message(
		"Stored variant 2 should survive reload").is_equal(2)
	assert_int(int(walls2.GetWallStoredVariantForTest(origin + Vector3i(1, 0, 0), Vector3i.BACK))).is_equal(0)
	assert_bool(walls2.GetWallFrameForTest(origin, Vector3i.BACK) == frame_before).is_true()
	assert_int(int(walls2.GetWallMaskForTest(origin, Vector3i.BACK))).is_equal(4)
	await Helper.dispose_world(self, world2)

	# Older saves omit Variant: default -1 should assign a valid random 0..2 variant.
	var state = JSON.parse_string(state_text)
	var walls_json: Array = state.get("Walls", [])
	assert_bool(walls_json.size() >= 2).is_true()
	for entry in walls_json:
		if entry.has("Variant"):
			entry.erase("Variant")
	var normalized = _normalize_json(state)
	var file := FileAccess.open(state_path, FileAccess.WRITE)
	file.store_string(JSON.stringify(normalized))
	file.close()
	var legacy: Array = await _spawn_world(false)
	var world3 = legacy[0]
	await get_tree().process_frame
	await get_tree().process_frame
	for cell in [origin, origin + Vector3i(1, 0, 0)]:
		var v := int(world3.Walls.GetWallStoredVariantForTest(cell, Vector3i.BACK))
		assert_bool(v >= 0 and v <= 2).override_failure_message(
			"Legacy save should assign a 0..2 variant, got %d" % v).is_true()
	await Helper.dispose_world(self, world3)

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
