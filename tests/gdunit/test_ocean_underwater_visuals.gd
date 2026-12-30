class_name TestOceanUnderwaterVisuals
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


func _spawn_bounded_world() -> Array:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var wf := FileAccess.open(wld_path, FileAccess.WRITE)
	wf.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2111255746,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
	}))
	wf.close()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	player.set_physics_process(false)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(540.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	return [world, player, world.FluidSystem]


func test_sky_backdrop_opaque_pass_and_water_shaders_compile() -> void:
	var sky_shader := load("res://src/world/terraria_sky_dome.gdshader") as Shader
	var water_shader := load("res://src/world/terraria_water.gdshader") as Shader
	var underwater_shader := load("res://src/world/underwater_volume.gdshader") as Shader
	assert_object(sky_shader).is_not_null()
	assert_object(water_shader).is_not_null()
	assert_object(underwater_shader).is_not_null()
	# Sky dome must remain in the opaque pass (no depth_draw_never) so it never sorts over transparent water.
	assert_bool(sky_shader.code.contains("depth_draw_never")).override_failure_message(
		"terraria_sky_dome.gdshader must not use depth_draw_never or it overwrites transparent water").is_false()
	assert_bool(water_shader.code.contains("FRONT_FACING")).override_failure_message(
		"terraria_water.gdshader should distinguish top surface vs underwater Snell's window & discard box back-walls").is_true()
	assert_bool(underwater_shader.code.contains("hint_depth_texture")).override_failure_message(
		"underwater_volume.gdshader should reconstruct 3D depth for volumetric underwater fog").is_true()


func test_bounded_ocean_horizon_and_volumetric_underwater_transitions() -> void:
	var holder: Array = await _spawn_bounded_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fluids = holder[2]
	var terrain = world.Terrain

	# Bounded Medium world builds both playable ocean volumes and purely visual horizon skirts + seabed shelves.
	assert_bool(bool(fluids.HasFluidVolume("WestOcean"))).is_true()
	assert_bool(bool(fluids.HasFluidVolume("EastOcean"))).is_true()
	assert_int(int(fluids.OceanHorizonMeshCount)).override_failure_message(
		"Bounded world should attach visual horizon skirts & seabed shelves to both oceans").is_greater_equal(8)

	# Visual horizon skirt outside BoundHalfX must not expand gameplay physics bounds.
	var outside_east: Vector3 = terrain.to_global(Vector3(240.0, 32.0, 0.0))
	assert_int(int(fluids.GetFluidTypeAt(outside_east))).override_failure_message(
		"Visual horizon skirt must not alter gameplay fluid bounds beyond BoundHalfX").is_equal(0)

	# Use a dedicated test camera so submersion tracking works identically for Player & showcase cameras.
	var cam := Camera3D.new()
	cam.near = 0.05
	world.add_child(cam)
	cam.current = true

	# 1. Dry beach above EastOcean: underwater overlay stays off.
	cam.global_position = terrain.to_global(Vector3(160.0, 50.0, 0.0))
	fluids.UpdateUnderwaterOverlayNow()
	assert_bool(bool(fluids.IsCameraSubmerged)).is_false()
	assert_bool(bool(fluids.UnderwaterOverlayActive)).is_false()
	assert_int(int(fluids.ActiveSubmergedFluidType)).is_equal(0)

	# 2. Submerged inside EastOcean: volumetric water overlay activates without toggling Environment fog.
	cam.global_position = terrain.to_global(Vector3(184.0, 34.0, 0.0))
	fluids.UpdateUnderwaterOverlayNow()
	assert_bool(bool(fluids.IsCameraSubmerged)).is_true()
	assert_bool(bool(fluids.UnderwaterOverlayActive)).is_true()
	assert_int(int(fluids.ActiveSubmergedFluidType)).is_equal(1)
	world.DayCycleNode.AdvancePostProcessForTest(0.5)
	assert_bool(bool(world.DayCycleNode.PostProcessFogActive)).override_failure_message(
		"Underwater immersion must not hijack WorldEnvironment event fog state").is_false()

	# 3. Half-submerged waterline band just above surface (local Y=44.5 => +0.20m above surface still activates meniscus).
	cam.global_position = terrain.to_global(Vector3(184.0, 44.8, 0.0))
	fluids.UpdateUnderwaterOverlayNow()
	assert_bool(bool(fluids.UnderwaterOverlayActive)).override_failure_message(
		"Waterline transition band should keep meniscus overlay active near surface").is_true()

	# 4. All 4 fluid types activate their corresponding volumetric immersion mode.
	var lava_pos := Vector3(260.0, 120.0, 260.0)
	var honey_pos := Vector3(280.0, 120.0, 260.0)
	var shimmer_pos := Vector3(300.0, 120.0, 260.0)
	fluids.AddFluidBox("TestVolLava", 2, lava_pos, Vector3(4.0, 4.0, 4.0))
	fluids.AddFluidBox("TestVolHoney", 3, honey_pos, Vector3(4.0, 4.0, 4.0))
	fluids.AddFluidBox("TestVolShimmer", 4, shimmer_pos, Vector3(4.0, 4.0, 4.0))
	for entry in [[lava_pos, 2], [honey_pos, 3], [shimmer_pos, 4]]:
		cam.global_position = entry[0]
		fluids.UpdateUnderwaterOverlayNow()
		assert_bool(bool(fluids.IsCameraSubmerged)).is_true()
		assert_bool(bool(fluids.UnderwaterOverlayActive)).is_true()
		assert_int(int(fluids.ActiveSubmergedFluidType)).is_equal(int(entry[1]))

	# 5. Emerging back into dry sky cleanly disables the underwater overlay.
	cam.global_position = terrain.to_global(Vector3(0.0, 80.0, 0.0))
	fluids.UpdateUnderwaterOverlayNow()
	assert_bool(bool(fluids.IsCameraSubmerged)).is_false()
	assert_bool(bool(fluids.UnderwaterOverlayActive)).is_false()
	assert_int(int(fluids.ActiveSubmergedFluidType)).is_equal(0)

	cam.queue_free()
	await Helper.dispose_world(self, world)
