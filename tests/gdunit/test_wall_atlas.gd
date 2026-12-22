extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const UV_WIDTH := 32.0 / 468.0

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

func _assert_uv_matches_frame(world: Node, cell: Vector3i, normal: Vector3i, texture_height: float) -> void:
	var frame: Vector3i = world.Walls.GetWallFrameForTest(cell, normal)
	var anim: int = int(world.Walls.GetWallAnimationFrameForTest(cell, normal))
	var uv: Rect2 = world.Walls.GetWallUvRectForTest(cell, normal)
	assert_float(uv.size.x).override_failure_message(
		"%s uv width should be one 32px frame" % str(cell)).is_equal_approx(UV_WIDTH, 0.0002)
	assert_float(uv.size.y).override_failure_message(
		"%s uv height should be one 32px frame" % str(cell)).is_equal_approx(32.0 / texture_height, 0.0002)
	assert_float(uv.position.x).override_failure_message(
		"%s uv.x should point at frame column %d" % [str(cell), frame.x]).is_equal_approx(frame.x * 36.0 / 468.0, 0.0002)
	var y_pixels := frame.y * 36.0 + anim * 180.0
	assert_float(uv.position.y).override_failure_message(
		"%s uv.y should point at row %d anim %d" % [str(cell), frame.y, anim]).is_equal_approx(
			y_pixels / texture_height, 0.0002)
	var center_uv: Rect2 = world.Walls.GetWallCenterUvRectForTest(cell, normal)
	assert_float(center_uv.size.x).override_failure_message(
		"%s center uv width should be the 16px tile face" % str(cell)).is_equal_approx(16.0 / 468.0, 0.0002)
	assert_float(center_uv.size.y).override_failure_message(
		"%s center uv height should be the 16px tile face" % str(cell)).is_equal_approx(16.0 / texture_height, 0.0002)
	assert_float(center_uv.position.x).override_failure_message(
		"%s center uv.x should be frame column + 8px" % str(cell)).is_equal_approx((frame.x * 36.0 + 8.0) / 468.0, 0.0002)
	assert_float(center_uv.position.y).override_failure_message(
		"%s center uv.y should be row + 8px" % str(cell)).is_equal_approx(
			(y_pixels + 8.0) / texture_height, 0.0002)

func test_wall_atlas_frames_neighbors_normals_large_animation_and_persist() -> void:
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var walls = world.Walls
	walls.set_process(false)
	walls.SetWallAnimationTickForTest(0)

	# 1. 3x3 connected DirtWall panel on +Z: vanilla mask/frame resolution and single-frame UVs.
	var origin := Vector3i(900, 200, 900)
	for dy in range(3):
		for dx in range(3):
			assert_bool(walls.PlaceWall(origin + Vector3i(dx, dy, 0), Vector3i.BACK, "DirtWall")).is_true()
	var expected_masks := {
		Vector2i(0, 0): 5, Vector2i(1, 0): 7, Vector2i(2, 0): 3,
		Vector2i(0, 1): 13, Vector2i(1, 1): 15, Vector2i(2, 1): 11,
		Vector2i(0, 2): 12, Vector2i(1, 2): 14, Vector2i(2, 2): 10,
	}
	for dy in range(3):
		for dx in range(3):
			var cell := origin + Vector3i(dx, dy, 0)
			assert_int(int(walls.GetWallMaskForTest(cell, Vector3i.BACK))).override_failure_message(
				"DirtWall mask mismatch at %s" % str(cell)).is_equal(int(expected_masks[Vector2i(dx, dy)]))
			var frame: Vector3i = walls.GetWallFrameForTest(cell, Vector3i.BACK)
			assert_bool(frame.x >= 0 and frame.x < 13 and frame.y >= 0 and frame.y < 5 and frame.z >= 0 and frame.z <= 2).override_failure_message(
				"DirtWall frame out of 13x5 sheet range: %s" % str(frame)).is_true()
			_assert_uv_matches_frame(world, cell, Vector3i.BACK, 180.0)
	# Center cell mask 15 uses interior lookup 15..19 (center lookup at i=901,j=201 -> lookup 15).
	var center := origin + Vector3i(1, 1, 0)
	var center_frame: Vector3i = walls.GetWallFrameForTest(center, Vector3i.BACK)
	assert_bool(center_frame.x >= 1 and center_frame.x <= 3 and center_frame.y == 1).override_failure_message(
		"All-neighbor center frame should come from lookup 15 interior cells, got %s" % str(center_frame)).is_true()
	var corner_frame: Vector3i = walls.GetWallFrameForTest(origin, Vector3i.BACK)
	assert_bool(corner_frame != center_frame).is_true()

	# 2. Adding/removing neighbors refreshes the existing wall frame; different wall types connect.
	var solo := origin + Vector3i(10, 0, 0)
	assert_bool(walls.PlaceWall(solo, Vector3i.BACK, "DirtWall")).is_true()
	var solo_frame: Vector3i = walls.GetWallFrameForTest(solo, Vector3i.BACK)
	assert_int(int(walls.GetWallMaskForTest(solo, Vector3i.BACK))).is_equal(0)
	assert_bool(walls.PlaceWall(solo + Vector3i(1, 0, 0), Vector3i.BACK, "StoneWall")).is_true()
	assert_int(int(walls.GetWallMaskForTest(solo, Vector3i.BACK))).is_equal(4)
	assert_int(int(walls.GetWallMaskForTest(solo + Vector3i(1, 0, 0), Vector3i.BACK))).is_equal(2)
	assert_bool(walls.GetWallFrameForTest(solo, Vector3i.BACK) != solo_frame).is_true()
	assert_bool(walls.RemoveWall(solo + Vector3i(1, 0, 0), Vector3i.BACK)).is_true()
	assert_int(int(walls.GetWallMaskForTest(solo, Vector3i.BACK))).is_equal(0)
	assert_bool(walls.GetWallFrameForTest(solo, Vector3i.BACK) == solo_frame).is_true()
	assert_bool(walls.RemoveWall(solo, Vector3i.BACK)).is_true()

	# 3. Every face orientation stitches neighbors along its local up/right tangents.
	var faces: Array = [
		[Vector3i.BACK, Vector3i(1, 0, 0), 180.0],
		[Vector3i.FORWARD, Vector3i(-1, 0, 0), 180.0],
		[Vector3i.RIGHT, Vector3i(0, 0, -1), 180.0],
		[Vector3i.LEFT, Vector3i(0, 0, 1), 180.0],
		[Vector3i.UP, Vector3i(1, 0, 0), 180.0],
		[Vector3i.DOWN, Vector3i(1, 0, 0), 180.0],
	]
	var face_base := Vector3i(1400, 200, 900)
	for i in range(faces.size()):
		var normal: Vector3i = faces[i][0]
		var right_offset: Vector3i = faces[i][1]
		var cell := face_base + Vector3i(i * 8, 0, 0)
		var neighbor := cell + right_offset
		assert_bool(walls.PlaceWall(cell, normal, "WoodWall")).is_true()
		var initial_frame: Vector3i = walls.GetWallFrameForTest(cell, normal)
		assert_int(int(walls.GetWallMaskForTest(cell, normal))).is_equal(0)
		_assert_uv_matches_frame(world, cell, normal, float(faces[i][2]))
		assert_bool(walls.PlaceWall(neighbor, normal, "WoodWall")).is_true()
		assert_int(int(walls.GetWallMaskForTest(cell, normal))).override_failure_message(
			"normal %s should see its right neighbor" % str(normal)).is_equal(4)
		assert_int(int(walls.GetWallMaskForTest(neighbor, normal))).override_failure_message(
			"normal %s neighbor should see its left wall" % str(normal)).is_equal(2)
		assert_bool(walls.GetWallFrameForTest(cell, normal) != initial_frame).is_true()
		assert_bool(walls.RemoveWall(neighbor, normal)).is_true()
		assert_int(int(walls.GetWallMaskForTest(cell, normal))).is_equal(0)
		assert_bool(walls.GetWallFrameForTest(cell, normal) == initial_frame).is_true()
		assert_bool(walls.RemoveWall(cell, normal)).is_true()

	# 4. Large-frame wall (CopperPlatingWall = Wall_146, 7-row sheet): phlebas variant 3 -> (6,6).
	var large_cell := Vector3i(1000, 200, 900)
	assert_bool(walls.PlaceWall(large_cell, Vector3i.BACK, "CopperPlatingWall")).is_true()
	var large_frame: Vector3i = walls.GetWallFrameForTest(large_cell, Vector3i.BACK)
	assert_bool(large_frame == Vector3i(6, 6, 3)).override_failure_message(
		"CopperPlatingWall isolated frame expected (6,6,3), got %s" % str(large_frame)).is_true()
	_assert_uv_matches_frame(world, large_cell, Vector3i.BACK, 360.0)

	# 5. Animated sheets: StarryGlass per-cell offset, ArcaneRune sequence and Cog 2-frame loop.
	var star_a := Vector3i(1100, 200, 900)
	var star_b := Vector3i(1101, 200, 900)
	assert_bool(walls.PlaceWall(star_a, Vector3i.BACK, "GoldStarryGlassWall")).is_true()
	assert_bool(walls.PlaceWall(star_b, Vector3i.BACK, "GoldStarryGlassWall")).is_true()
	assert_int(int(walls.GetWallAnimationFrameForTest(star_a, Vector3i.BACK))).is_equal(3)
	assert_int(int(walls.GetWallAnimationFrameForTest(star_b, Vector3i.BACK))).is_equal(4)
	_assert_uv_matches_frame(world, star_a, Vector3i.BACK, 1440.0)
	_assert_uv_matches_frame(world, star_b, Vector3i.BACK, 1440.0)
	var star_a_uv: Rect2 = walls.GetWallUvRectForTest(star_a, Vector3i.BACK)

	var rune_cell := Vector3i(1200, 200, 900)
	assert_bool(walls.PlaceWall(rune_cell, Vector3i.BACK, "ArcaneRuneWall")).is_true()
	var rune_frame: Vector3i = walls.GetWallFrameForTest(rune_cell, Vector3i.BACK)
	assert_int(int(rune_frame.y)).is_equal(3)
	assert_int(int(walls.GetWallAnimationFrameForTest(rune_cell, Vector3i.BACK))).is_equal(0)
	_assert_uv_matches_frame(world, rune_cell, Vector3i.BACK, 1620.0)

	var cog_cell := Vector3i(1210, 200, 900)
	assert_bool(walls.PlaceWall(cog_cell, Vector3i.BACK, "CogWall")).is_true()
	assert_int(int(walls.GetWallAnimationFrameForTest(cog_cell, Vector3i.BACK))).is_equal(0)
	_assert_uv_matches_frame(world, cog_cell, Vector3i.BACK, 360.0)

	walls.AdvanceWallAnimationForTest(40)
	assert_int(int(walls.GetWallAnimationFrameForTest(star_a, Vector3i.BACK))).is_equal(5)
	assert_int(int(walls.GetWallAnimationFrameForTest(star_b, Vector3i.BACK))).is_equal(6)
	var star_a_uv_after: Rect2 = walls.GetWallUvRectForTest(star_a, Vector3i.BACK)
	assert_float(star_a_uv_after.position.y - star_a_uv.position.y).override_failure_message(
		"StarryGlass should advance two 180px frames after 40 ticks").is_equal_approx(360.0 / 1440.0, 0.0002)
	_assert_uv_matches_frame(world, star_a, Vector3i.BACK, 1440.0)
	assert_int(int(walls.GetWallAnimationFrameForTest(rune_cell, Vector3i.BACK))).is_equal(8)
	_assert_uv_matches_frame(world, rune_cell, Vector3i.BACK, 1620.0)
	assert_int(int(walls.GetWallAnimationFrameForTest(cog_cell, Vector3i.BACK))).is_equal(0)

	walls.AdvanceWallAnimationForTest(5)
	assert_int(int(walls.GetWallAnimationFrameForTest(cog_cell, Vector3i.BACK))).is_equal(1)
	_assert_uv_matches_frame(world, cog_cell, Vector3i.BACK, 360.0)

	# 6. Adjacent 2x2 framed walls persist and restore with identical frame/UV selection.
	var p := Vector3i(1300, 200, 900)
	var saved_used: Dictionary = {}
	var saved_uv: Dictionary = {}
	for dy in range(2):
		for dx in range(2):
			var cell := p + Vector3i(dx, dy, 0)
			assert_bool(walls.PlaceWall(cell, Vector3i.BACK, "StoneWall")).is_true()
	for dy in range(2):
		for dx in range(2):
			var cell := p + Vector3i(dx, dy, 0)
			saved_used[cell] = walls.GetWallFrameForTest(cell, Vector3i.BACK)
			saved_uv[cell] = walls.GetWallUvRectForTest(cell, Vector3i.BACK)
			_assert_uv_matches_frame(world, cell, Vector3i.BACK, 180.0)
	world.SaveAllState()
	var state_text := FileAccess.get_file_as_string(ProjectSettings.globalize_path("user://Worlds/Test/world_state.json"))
	assert_bool(state_text.contains("StoneWall")).is_true()
	await Helper.dispose_world(self, world)

	var reloaded: Array = await _spawn_world(false)
	var world2 = reloaded[0]
	await get_tree().process_frame
	await get_tree().process_frame
	for dy in range(2):
		for dx in range(2):
			var cell := p + Vector3i(dx, dy, 0)
			assert_bool(world2.Walls.HasWall(cell, Vector3i.BACK)).override_failure_message(
				"Reloaded framed wall missing at %s" % str(cell)).is_true()
			assert_bool(world2.Walls.GetWallFrameForTest(cell, Vector3i.BACK) == saved_used[cell]).override_failure_message(
				"Reloaded frame mismatch at %s: expected %s got %s" % [str(cell), str(saved_used[cell]), str(world2.Walls.GetWallFrameForTest(cell, Vector3i.BACK))]).is_true()
			assert_bool(world2.Walls.GetWallUvRectForTest(cell, Vector3i.BACK).is_equal_approx(saved_uv[cell])).is_true()
	await Helper.dispose_world(self, world2)
