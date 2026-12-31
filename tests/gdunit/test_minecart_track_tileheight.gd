extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-MINECART-TILEHEIGHT-PHYSICS:
# 36-frame minecart track physics surface follows vanilla TileHeight profile
# (matching delivered frame mesh) instead of the flat 0.145 baseline.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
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
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _clear_box(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func test_track_surface_and_cart_follow_frame_tileheight() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 14, 4)
	_clear_box(tool, base, 10, -3, 8, 6)

	# Frame 6 (X axis): left conn 1 (0.14) ramping to right conn 0 (0.515).
	var ramp := base
	var frame6: int = int(spec.TrackFrameModelForTest("MinecartTrack", false, 6))
	tool.set_voxel(ramp, frame6)
	assert_float(spec.TrackSurfaceAtForTest(ramp, float(ramp.x), float(ramp.z) + 0.5)).override_failure_message(
		"Frame6 s=0 start should be 0.14").is_equal_approx(float(ramp.y) + 0.14, 0.001)
	assert_float(spec.TrackSurfaceAtForTest(ramp, float(ramp.x) + 0.5, float(ramp.z) + 0.5)).override_failure_message(
		"Frame6 s=0.5 should follow TileHeight 0.2025").is_equal_approx(float(ramp.y) + 0.2025, 0.001)
	assert_float(spec.TrackSurfaceAtForTest(ramp, float(ramp.x) + 1.0, float(ramp.z) + 0.5)).override_failure_message(
		"Frame6 s=1 right slope boundary should be 0.515").is_equal_approx(float(ramp.y) + 0.515, 0.001)

	# Frame 4 (Z axis): left conn 2 (-0.485) rising to right conn 1 (0.14).
	var ramp_z := base + Vector3i(3, 0, 0)
	var frame4_z: int = int(spec.TrackFrameModelForTest("MinecartTrack", true, 4))
	tool.set_voxel(ramp_z, frame4_z)
	assert_float(spec.TrackSurfaceAtForTest(ramp_z, float(ramp_z.x) + 0.5, float(ramp_z.z))).override_failure_message(
		"Z frame4 s=0 should be -0.485").is_equal_approx(float(ramp_z.y) - 0.485, 0.001)
	assert_float(spec.TrackSurfaceAtForTest(ramp_z, float(ramp_z.x) + 0.5, float(ramp_z.z) + 0.5)).override_failure_message(
		"Z frame4 s=0.5 should be -0.0475").is_equal_approx(float(ramp_z.y) - 0.0475, 0.001)
	assert_float(spec.TrackSurfaceAtForTest(ramp_z, float(ramp_z.x) + 0.5, float(ramp_z.z) + 1.0)).override_failure_message(
		"Z frame4 s=1 should be 0.14").is_equal_approx(float(ramp_z.y) + 0.14, 0.001)

	# Mount Minecart and snap onto frame6 at s=0.5: cart center height follows the
	# sloped rail surface + feet offset instead of the legacy flat 0.145 baseline.
	player.ClearMainInventory()
	player.GiveItem("Minecart", 1)
	assert_bool(player.SelectItemById("Minecart")).is_true()
	player.UseSelectedItem()
	await get_tree().physics_frame
	assert_bool(bool(spec.IsMounted)).is_true()
	var feet_off: float = float(player.FeetOffsetY) / 0.5
	var expected_surface: float = float(ramp.y) + 0.2025
	var expected_y: float = expected_surface + feet_off
	player.global_position = world.Terrain.to_global(
		Vector3(float(ramp.x) + 0.5, expected_y, float(ramp.z) + 0.5))
	player.velocity = Vector3.ZERO
	await get_tree().physics_frame
	assert_bool(bool(spec.IsOnMinecartTrack)).override_failure_message(
		"Cart should snap onto sloped frame6 track").is_true()
	var local: Vector3 = world.Terrain.to_local(player.global_position)
	assert_float(local.y).override_failure_message(
		"Cart height should match TileHeight rail surface (flat baseline would be %.4f, got %.4f)" % [
			float(ramp.y) + 0.145 + feet_off, local.y]).is_equal_approx(expected_y, 0.03)

	await Helper.dispose_world(self, world)
