extends SceneTree

# Rendered Vulkan showcase for WORLDGEN-REMIX-INVERTED-LAYERS-UNDERWORLD-SPAWN-AND-MUSHROOM-BAND:
# 01: Underworld starting mound spawn (Ash/AshGrass, AshTrees, torches, Tax Collector).
# 02: Relocated Don't Dig Up surface cavern band (Grass/Dirt, trees, pond/forest).
# 03: Compressed Remix mushroom layer (Mud/MushroomGrass, giant Glowing Mushroom biome).
# 04: Relocated ocean basin at the compressed surface layer depth.

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var terrain: Node
var progress: Node
var free_cam: Camera3D
var fill_lights: Array = []

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _write_remix_world_file() -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": true,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _clear_fill_lights() -> void:
	for l in fill_lights:
		if is_instance_valid(l):
			l.queue_free()
	fill_lights.clear()

func _add_fill_light(local_pos: Vector3, color: Color, energy: float, light_range: float) -> void:
	var light := OmniLight3D.new()
	light.light_color = color
	light.light_energy = energy
	light.omni_range = light_range
	light.shadow_enabled = false
	root.add_child(light)
	light.global_position = terrain.to_global(local_pos)
	fill_lights.append(light)

func _look_at_site(local_cam: Vector3, local_target: Vector3, wait_frames: int = 180) -> void:
	player.global_position = terrain.to_global(local_target + Vector3(0, 1.5, 0))
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.fov = 70.0
		free_cam.near = 0.05
		root.add_child(free_cam)
	free_cam.current = true
	free_cam.global_position = terrain.to_global(local_cam)
	free_cam.look_at(terrain.to_global(local_target), Vector3.UP)
	for _i in range(wait_frames):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(25):
		await physics_frame

func _gen(origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	terrain.generator.generate_block(buf, origin, 0)
	return buf

func _counts(origin: Vector3i, size: Vector3i) -> Dictionary:
	var buf := _gen(origin, size)
	var counts := {}
	var sz: Vector3i = buf.get_size()
	for z in sz.z:
		for x in sz.x:
			for y in sz.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				var id := "Air" if m == 0 else str(progress.GetBlockIdForModel(m))
				counts[id] = int(counts.get(id, 0)) + 1
	return counts

func run() -> void:
	_write_remix_world_file()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	terrain = world.get_node("Terrarin")
	progress = world.get_node("WorldProgress")
	for _i in range(1200):
		await physics_frame
		if player.is_on_floor():
			break
	var player_settled := player.is_on_floor()
	player.set_physics_process(false)
	player.visible = false
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	var tax_count := 0
	var guide_count := 0
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			if str(npc.TypeId) == "TaxCollector":
				tax_count += 1
				npc.visible = false
			else:
				npc.visible = false
			if str(npc.TypeId) == "Guide":
				guide_count += 1
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	ui.visible = true
	await create_timer(1.0).timeout
	await process_frame

	var playable := int(progress.GetPlayableSurfaceHeightAt(0, 0))
	var spawn_floor := int(world.RemixSpawnFloorY)
	var npc_ok := tax_count >= 1 and guide_count == 0
	var remix_ok := bool(world.RemixTerrainActiveForTest) and playable == -170 \
		and spawn_floor == -406 and player_settled

	var upper := _counts(Vector3i(-8, 20, -8), Vector3i(16, 24, 16))
	var surf := _counts(Vector3i(-24, playable - 10, -24), Vector3i(49, 45, 49))
	var mush := _counts(Vector3i(-8, -340, -8), Vector3i(16, 50, 16))
	var mound := _counts(Vector3i(-12, spawn_floor - 8, -12), Vector3i(25, 30, 25))
	var cave := _counts(Vector3i(18, int(world.MushroomCenterY) - 8, 59), Vector3i(28, 16, 26))
	var dungeon_top := int(world.DungeonTopY)
	var dungeon := _counts(Vector3i(102, dungeon_top - 72, -42), Vector3i(33, 83, 33))
	var temple_top := int(world.TempleTopY)
	var temple := _counts(Vector3i(-105, temple_top - 34, -85), Vector3i(31, 40, 31))
	var ocean := _counts(Vector3i(-200, -208, -8), Vector3i(16, 40, 16))
	var dungeon_bricks := int(dungeon.get("BlueDungeonBrick", 0)) \
		+ int(dungeon.get("PinkDungeonBrick", 0)) + int(dungeon.get("GreenDungeonBrick", 0))
	var temple_bricks := int(temple.get("LihzahrdBrick", 0))
	var ocean_water := int(world.FluidSystem.GetFluidTypeAt(
		terrain.to_global(Vector3(-190.5, -190.0, 0.5))))
	var old_ocean_water := int(world.FluidSystem.GetFluidTypeAt(
		terrain.to_global(Vector3(190.5, 32.5, 0.5))))
	var layers_ok := int(upper.get("Ebonstone", 0)) > 2500 \
		and int(upper.get("Stone", 0)) == 0 and int(upper.get("Grass", 0)) == 0 \
		and int(surf.get("Grass", 0)) > 500 and int(surf.get("Trunk", 0)) > 30 \
		and int(surf.get("Leaves", 0)) > 500
	var mushroom_ok := int(mush.get("Mud", 0)) > 5000 \
		and int(mush.get("MushroomGrass", 0)) > 150 and int(mush.get("Stone", 0)) == 0 \
		and int(cave.get("GlowingMushroomBlock", 0)) > 50 \
		and int(cave.get("MushroomGrass", 0)) > 350
	var mound_ok := int(mound.get("AshBlock", 0)) > 1500 \
		and int(mound.get("AshGrass", 0)) > 150 and int(mound.get("AshTrunk", 0)) > 8
	var ocean_ok := int(ocean.get("EbonsandBlock", 0)) > 200 \
		and int(ocean.get("CorruptSandstone", 0)) > 800 \
		and int(ocean.get("Sand", 0)) == 0 and int(ocean.get("Sandstone", 0)) == 0 \
		and ocean_water == 1 and old_ocean_water == 0
	var structures_ok := dungeon_bricks > 1500 and temple_bricks > 5000

	# 01: Underworld starting mound.
	_clear_fill_lights()
	_add_fill_light(Vector3(0, spawn_floor + 10.0, 0), Color(1.0, 0.62, 0.34), 5.0, 32.0)
	await _look_at_site(
		Vector3(0.0, spawn_floor + 25.0, 19.0),
		Vector3(0.0, spawn_floor + 2.5, 0.0), 180)
	free_cam.fov = 58.0
	await shot("01_remix_underworld_spawn_mound")

	# 02: Relocated surface band (grassy forest / headroom).
	_clear_fill_lights()
	_add_fill_light(Vector3(2, playable + 8.0, 4), Color(1.0, 0.95, 0.82), 3.6, 34.0)
	_add_fill_light(Vector3(14, playable + 4.0, 12), Color(0.80, 0.95, 1.0), 2.0, 18.0)
	await _look_at_site(
		Vector3(-13.0, playable + 7.5, 19.0),
		Vector3(4.0, playable + 3.2, 4.0), 220)
	free_cam.fov = 70.0
	await shot("02_remix_relocated_surface_forest")

	# 03: Compressed Remix mushroom layer / Glowing Mushroom biome.
	_clear_fill_lights()
	var mucy := int(world.MushroomCenterY)
	_add_fill_light(Vector3(32, mucy + 1.0, 72), Color(0.52, 0.78, 1.0), 4.0, 24.0)
	await _look_at_site(
		Vector3(24.0, mucy + 1.2, 61.5),
		Vector3(32.0, mucy - 3.2, 72.0), 220)
	free_cam.fov = 74.0
	await shot("03_remix_mushroom_layer_biome")

	# 04: Relocated ocean basin at the compressed surface band.
	_clear_fill_lights()
	_add_fill_light(Vector3(-187, -174.0, 0), Color(0.65, 0.82, 1.0), 4.5, 42.0)
	await _look_at_site(
		Vector3(-150.0, -148.0, 18.0),
		Vector3(-191.0, -186.0, 0.0), 230)
	free_cam.fov = 64.0
	await shot("04_remix_relocated_ocean")

	var ok := remix_ok and npc_ok and layers_ok and mushroom_ok and mound_ok \
		and ocean_ok and structures_ok
	print("Remix worldgen showcase complete: ok=%s remix=%s npc=%s layers=%s mushroom=%s mound=%s ocean=%s structures=%s playable=%d spawn_floor=%d upper_ebonstone=%d upper_stone=%d surface_grass=%d surface_trunk=%d surface_leaves=%d mud=%d mush_grass=%d mound_ash=%d mound_grass=%d dungeon_bricks=%d temple_bricks=%d ocean_ebonsand=%d ocean_corruptsandstone=%d ocean_water=%d old_ocean=%d" % [
		str(ok), str(remix_ok), str(npc_ok), str(layers_ok), str(mushroom_ok),
		str(mound_ok), str(ocean_ok), str(structures_ok), playable, spawn_floor,
		int(upper.get("Ebonstone", 0)), int(upper.get("Stone", 0)), int(surf.get("Grass", 0)),
		int(surf.get("Trunk", 0)), int(surf.get("Leaves", 0)),
		int(mush.get("Mud", 0)), int(mush.get("MushroomGrass", 0)),
		int(mound.get("AshBlock", 0)), int(mound.get("AshGrass", 0)),
		dungeon_bricks, temple_bricks, int(ocean.get("EbonsandBlock", 0)),
		int(ocean.get("CorruptSandstone", 0)), ocean_water, old_ocean_water])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
