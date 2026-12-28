extends SceneTree

# Rendered Vulkan showcase for NATURAL-WALL-STREAMING-CAVE-UNDERWORLD:
# 1. Cavern Stone faces stream deterministic vanilla CaveWall/moss variant sheets.
# 2. Underworld Ash/Hellstone/Obsidian/Stone faces stream ObsidianBackUnsafe (Wall_79).

const CAVE_WALLS := [
	"CaveWallUnsafe", "Cave2WallUnsafe", "Cave3WallUnsafe", "Cave4WallUnsafe",
	"Cave5WallUnsafe", "Cave6WallUnsafe", "Cave7WallUnsafe", "CaveOldWallUnsafe",
	"CaveOld2WallUnsafe", "Cave8WallUnsafe",
]
const DIRS := [
	Vector3i.LEFT, Vector3i.RIGHT, Vector3i.UP, Vector3i.DOWN, Vector3i.BACK, Vector3i.FORWARD,
]

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var terrain: VoxelTerrain
var free_cam: Camera3D
var lamp: OmniLight3D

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

func _write_world_file() -> void:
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
		"RemixWorld": false,
		"NotTheBeesWorld": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _cell_world(cell: Vector3i) -> Vector3:
	return terrain.to_global(Vector3(cell.x + 0.5, cell.y + 0.5, cell.z + 0.5))

func _chunk_floor(value: int) -> int:
	return int(floor(float(value) / 16.0))

func _count_walls_in_box(min_cell: Vector3i, max_cell: Vector3i) -> Dictionary:
	var counts := {}
	for z in range(min_cell.z, max_cell.z + 1):
		for y in range(min_cell.y, max_cell.y + 1):
			for x in range(min_cell.x, max_cell.x + 1):
				var solid := Vector3i(x, y, z)
				for normal in DIRS:
					if not bool(world.Walls.HasWall(solid, normal)):
						continue
					var wall_id := str(world.Walls.GetWallId(solid, normal))
					counts[wall_id] = int(counts.get(wall_id, 0)) + 1
	return counts

func _setup_camera(pos: Vector3, target: Vector3, fov: float = 78.0) -> void:
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.near = 0.05
		root.add_child(free_cam)
	free_cam.fov = fov
	free_cam.current = true
	free_cam.global_position = pos
	free_cam.look_at(target, Vector3.UP)
	if lamp == null:
		lamp = OmniLight3D.new()
		lamp.omni_range = 18.0
		lamp.light_color = Color(1.0, 0.94, 0.84)
		root.add_child(lamp)
	lamp.light_energy = 6.0
	lamp.global_position = pos + Vector3(0.0, 0.8, -1.0)

func run() -> void:
	_write_world_file()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = load("res://src/main.tscn").instantiate()
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 24
	viewer.view_distance_vertical_ratio = 0.7
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	terrain = world.Terrain
	for _i in range(1200):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.visible = false
	world.SetWorldDifficulty("Classic")
	var ui = world.get_node_or_null("MainGameUI")
	if ui != null:
		ui.visible = false
	await create_timer(0.5).timeout
	await process_frame

	# 1. Cavern cave/moss variant shot in chunk (0,-7,0) using a 2-chunk-away loaded chunk.
	var cavern_chunk := Vector3i(0, -7, 0)
	var cavern_cell := Vector3i(-1, -1, -1)
	var cavern_expected := ""
	for cy in range(-9, -5):
		for cx in range(0, 3):
			var cell := Vector3i(cx * 16 + 7, cy * 16 + 8, 7)
			var id := str(world.NaturalJungleWallIdForCellForTest("Stone", 150, cell.x, cell.y, cell.z))
			if CAVE_WALLS.has(id):
				cavern_chunk = Vector3i(_chunk_floor(cell.x), _chunk_floor(cell.y), _chunk_floor(cell.z))
				cavern_cell = cell
				cavern_expected = id
				break
		if not cavern_expected.is_empty():
			break
	# Park player three chunks above the target cavern chunk so VoxelViewer loads it
	# without auto-queueing it.
	player.global_position = _cell_world(Vector3i(7, cavern_cell.y + 48, 7))
	for _i in range(40):
		await physics_frame
	var ox := cavern_chunk.x * 16
	var oz := cavern_chunk.z * 16
	var tool = world.Terrain.get_voxel_tool()
	tool.value = 0
	tool.do_box(Vector3i(ox + 1, cavern_cell.y - 2, oz + 1), Vector3i(ox + 14, cavern_cell.y + 2, oz + 14))
	tool.value = int(world.GetBlockModel("Stone"))
	for dz in [4, 7, 10]:
		var c := Vector3i(ox + 7, cavern_cell.y, oz + dz)
		tool.do_box(c, c)
	await process_frame
	await process_frame
	var cavern_placed := int(world.SeedNaturalJungleWallChunkForTest(
		cavern_chunk.x, cavern_chunk.y, cavern_chunk.z))
	var cavern_counts := _count_walls_in_box(
		Vector3i(ox + 1, cavern_cell.y - 2, oz + 1),
		Vector3i(ox + 14, cavern_cell.y + 2, oz + 14))
	var cavern_variants := 0
	for wall_id in CAVE_WALLS:
		cavern_variants += int(cavern_counts.get(wall_id, 0))
	_setup_camera(
		_cell_world(Vector3i(ox + 7, cavern_cell.y + 1, oz + 14)),
		_cell_world(Vector3i(ox + 7, cavern_cell.y, oz + 7)))
	for _i in range(60):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(20):
		await physics_frame
	await shot("01_natural_walls_cavern_cave_variants")

	# 2. Underworld ObsidianBack shot in chunk (0,-26,0), player parked at chunk -23.
	var uw_chunk_y := -26
	var patch_y := uw_chunk_y * 16 + 8
	player.global_position = _cell_world(Vector3i(7, patch_y + 48, 7))
	for _i in range(40):
		await physics_frame
	var cells := {
		"AshBlock": Vector3i(2, patch_y, 4),
		"AshGrass": Vector3i(5, patch_y, 4),
		"HellstoneOre": Vector3i(8, patch_y, 4),
		"Obsidian": Vector3i(11, patch_y, 4),
		"Stone": Vector3i(2, patch_y, 9),
	}
	tool = world.Terrain.get_voxel_tool()
	tool.value = 0
	tool.do_box(Vector3i(1, patch_y - 2, 1), Vector3i(14, patch_y + 2, 14))
	for block_id in cells:
		tool.value = int(world.GetBlockModel(str(block_id)))
		tool.do_box(cells[block_id], cells[block_id])
	await process_frame
	await process_frame
	var uw_placed := int(world.SeedNaturalJungleWallChunkForTest(0, uw_chunk_y, 0))
	var uw_counts := _count_walls_in_box(
		Vector3i(1, patch_y - 2, 1), Vector3i(14, patch_y +2, 14))
	_setup_camera(
		_cell_world(Vector3i(7, patch_y + 1, 14)),
		_cell_world(Vector3i(7, patch_y, 7)))
	for _i in range(60):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(20):
		await physics_frame
	await shot("02_natural_walls_underworld_obsidian_back")

	var ok: bool = not cavern_expected.is_empty() \
		and cavern_placed >= 6 and cavern_variants >= 6 \
		and uw_placed >= 30 and int(uw_counts.get("ObsidianBackWallUnsafe", 0)) >= 30
	print("Cave/Underworld natural walls showcase complete: ok=%s cavern=%s planted=%d variants=%d underworld_placed=%d uw_counts=%s size=%s" % [
		str(ok), cavern_expected, cavern_placed, cavern_variants,
		uw_placed, str(uw_counts), str(root.size)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
