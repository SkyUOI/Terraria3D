extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func test_ai007_shimmer_state25_landing_charge_and_variant_toggle() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.set_physics_process(false)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	var guide = null
	for node in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(node) and str(node.TypeId) == "Guide":
			guide = node
			break
	assert_object(guide).override_failure_message("Missing Guide").is_not_null()
	if guide == null:
		await Helper.dispose_world(self, world)
		return
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

	# Flat stone arena above surface.
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var arena_world: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	player.global_position = arena_world
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var local_anchor: Vector3 = terrain.to_local(arena_world)
	var cx := floori(local_anchor.x)
	var cz := floori(local_anchor.z)
	var fy := floori(local_anchor.y)
	var stone: int = world.GetBlockModel("Stone")
	_fill_box(tool, Vector3i(cx - 12, fy - 1, cz - 7), Vector3i(cx + 12, fy, cz + 7), stone)
	_fill_box(tool, Vector3i(cx - 12, fy + 1, cz - 7), Vector3i(cx + 12, fy + 7, cz + 7), 0)
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var top_center: Vector3 = terrain.to_global(Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	var base_x := top_center.x
	var base_z := top_center.z
	var floor_y := top_center.y
	var stand_y := floor_y + 0.96
	# Player near the arena so chunks stay streamed but >150px away socially.
	player.global_position = Vector3(base_x + 4.0, floor_y + 2.0, base_z + 4.0)

	guide.set_physics_process(false)
	guide.global_position = Vector3(base_x, stand_y, base_z)
	guide.velocity = Vector3.ZERO
	guide.HasMovedIn = true
	guide.HomePosition = guide.global_position
	guide.SetAi007HomeForTest(guide.global_position)
	guide.ResetAi007ForTest(1)
	guide.SetAi007StateForTest(0.0, 500.0, 0.0, 0.0, 1, 0.0, 0.0)
	assert_bool(bool(guide.IsAi007Active)).is_true()
	assert_bool(bool(guide.ShimmerVariant)).is_false()

	# Small shimmer box around the Guide on the stone arena.
	var fluids = world.FluidSystem
	fluids.AddFluidBox("Ai007ShimmerSmokeBox", 4,
		guide.global_position + Vector3.UP * 0.4, Vector3(1.8, 2.6, 1.8))
	assert_bool(guide.IsInShimmer()).override_failure_message(
		"Guide should be submerged in the shimmer test box").is_true()

	var transform_count_before := int(guide.ShimmerTransformCount)
	var became_state25 := false
	var toggled := false
	var steps := 0
	for i in range(280):
		guide.AdvanceAi007ForTest(1)
		steps += 1
		if int(guide.Ai007Ai0) == 25:
			became_state25 = true
		if int(guide.ShimmerTransformCount) > transform_count_before:
			toggled = true
			break
	assert_bool(became_state25).override_failure_message(
		"Guide should enter vanilla shimmer state ai0=25 after 0.9 transparency").is_true()
	assert_bool(toggled).override_failure_message(
		"Guide should finish shimmer state 25 and toggle variant; steps=%d ai0=%d trans=%.3f" % [steps, int(guide.Ai007Ai0), float(guide.Ai007ShimmerTransparency)]).is_true()
	assert_int(int(guide.ShimmerTransformCount)).is_equal(1)
	assert_bool(bool(guide.ShimmerVariant)).override_failure_message(
		"Guide should toggle to shimmered variant").is_true()
	assert_int(int(guide.Ai007ShimmerTransforms)).is_equal(1)
	assert_int(int(guide.Ai007ShimmerTeleports)).override_failure_message(
		"State 25 should scan a landing spot outside shimmer").is_greater_equal(1)
	assert_int(int(guide.Ai007Ai0)).is_not_equal(25)
	assert_float(float(guide.Ai007ShimmerTransparency)).is_equal_approx(0.0, 0.001)
	assert_bool(bool(guide.DamageImmune)).is_false()
	var glow = guide.find_child("ShimmerGlow", false, false)
	assert_bool(glow != null and glow.visible).override_failure_message(
		"Shimmered Guide glow visual missing").is_true()
	# It should have landed outside the shimmer box (IsInShimmer false).
	assert_bool(guide.IsInShimmer()).override_failure_message(
		"Guide should exit the shimmer pool after state 25").is_false()

	# Manual toggle still works and is the vanilla townNpcVariationIndex behavior.
	assert_bool(bool(guide.TransformWithShimmer())).is_true()
	assert_bool(bool(guide.ShimmerVariant)).is_false()
	assert_int(int(guide.ShimmerTransformCount)).is_equal(2)

	await Helper.dispose_world(self, world)
