extends SceneTree

# Rendered Vulkan showcase for TASK-0016 (moss + moss brick + crafted moss + Chlorophyte Ore).
# 01: 3-row diorama: all 11 moss tiles, all 11 moss-brick counterparts, 6 crafted moss
#     blocks + Chlorophyte Ore (TileID 211), alongside Stone/GrayBrick/Mud/JungleGrass.
# Run via bash scripts/capture-game.sh moss_chlorophyte_1280x720 tests/moss_chlorophyte_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")

const MOSS_BLOCKS := [
	"GreenMoss", "BrownMoss", "RedMoss", "BlueMoss", "PurpleMoss", "LavaMoss",
	"KryptonMoss", "XenonMoss", "ArgonMoss", "VioletMoss", "RainbowMoss",
]
const MOSS_BRICKS := [
	"GreenMossBrick", "BrownMossBrick", "RedMossBrick", "BlueMossBrick", "PurpleMossBrick",
	"LavaMossBrick", "KryptonMossBrick", "XenonMossBrick", "ArgonMossBrick",
	"VioletMossBrick", "RainbowMossBrick",
]
const TOP_ROW := [
	"LavaMossBlock", "ArgonMossBlock", "KryptonMossBlock", "XenonMossBlock",
	"VioletMossBlock", "RainbowMossBlock", "ChlorophyteOre", "Stone", "GrayBrick",
	"Mud", "JungleGrass",
]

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

func run() -> void:
	var world: Node = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	var ui: Control = world.get_node("MainGameUI")
	ui.visible = false
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	player.visible = false
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.MossSystem.SimulationEnabled = false
	# Keep only nearby chunks in the streaming queue so voxel edits remesh promptly.
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 32
	for _i in range(30):
		await physics_frame

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var wall_z := base.z - 2
	var origin := Vector3i(base.x - 5, base.y + 2, wall_z)
	var tool = world.Terrain.get_voxel_tool()
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(origin.x - 3, origin.y - 2, wall_z - 1), Vector3(17, 9, 18))):
			break
		await physics_frame
	# Clear a corridor from the camera to the diorama so terrain never occludes it.
	for x in range(origin.x - 3, origin.x + 14):
		for y in range(origin.y - 2, origin.y + 7):
			for z in range(wall_z - 1, wall_z + 15):
				tool.set_voxel(Vector3i(x, y, z), 0)
	for i in range(11):
		tool.set_voxel(origin + Vector3i(i, 0, 0), int(world.GetBlockModel(str(MOSS_BLOCKS[i]))))
		tool.set_voxel(origin + Vector3i(i, 1, 0), int(world.GetBlockModel(str(MOSS_BRICKS[i]))))
		tool.set_voxel(origin + Vector3i(i, 2, 0), int(world.GetBlockModel(str(TOP_ROW[i]))))
	# Stone floor/backdrop grounds the floating diorama and keeps textures readable.
	for x in range(origin.x - 2, origin.x + 13):
		tool.set_voxel(Vector3i(x, origin.y - 1, wall_z), int(world.GetBlockModel("Stone")))
	for x in range(origin.x - 2, origin.x + 13):
		for y in range(origin.y - 1, origin.y + 5):
			tool.set_voxel(Vector3i(x, y, wall_z - 2), int(world.GetBlockModel("Dirt")))

	var cam := Camera3D.new()
	cam.fov = 40.0
	cam.near = 0.05
	root.add_child(cam)
	var grid_center: Vector3 = world.Terrain.to_global(
		Vector3(origin.x + 5.5, origin.y + 1.5, wall_z + 0.5))
	cam.global_position = grid_center + Vector3(0.0, 0.15, 6.8)
	cam.look_at(grid_center, Vector3.UP)
	cam.make_current()
	var fill := OmniLight3D.new()
	fill.light_color = Color(0.98, 0.98, 1.0)
	fill.light_energy = 2.2
	fill.omni_range = 12.0
	fill.shadow_enabled = false
	root.add_child(fill)
	fill.global_position = grid_center + Vector3(0.0, 1.0, 4.0)
	var fill_left := OmniLight3D.new()
	fill_left.light_color = Color(0.95, 0.97, 1.0)
	fill_left.light_energy = 1.1
	fill_left.omni_range = 10.0
	fill_left.shadow_enabled = false
	root.add_child(fill_left)
	fill_left.global_position = grid_center + Vector3(-5.0, -0.5, 3.0)
	tool = null

	for _i in range(180):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(30):
		await physics_frame
	await shot("01_moss_moss_bricks_chlorophyte_diorama")

	# TASK-0018: LongMoss (TileID 184) gallery: 11 colors upright on moss/moss-brick supports,
	# 11 colors hanging from ceiling supports, and a 6-face RainbowMoss orientation cluster.
	var ms = world.MossSystem
	var gallery_tool = world.Terrain.get_voxel_tool()
	for x in range(origin.x - 3, origin.x + 15):
		for y in range(origin.y - 2, origin.y + 7):
			for z in range(wall_z - 1, wall_z + 4):
				gallery_tool.set_voxel(Vector3i(x, y, z), 0)
	for x in range(origin.x - 3, origin.x + 15):
		for y in range(origin.y - 1, origin.y + 7):
			gallery_tool.set_voxel(Vector3i(x, y, wall_z - 2), int(world.GetBlockModel("Dirt")))
	var row_y := origin.y
	for i in range(11):
		var x := origin.x + i
		var upright_support := str(MOSS_BRICKS[i] if i % 2 == 1 else MOSS_BLOCKS[i])
		gallery_tool.set_voxel(Vector3i(x, row_y, wall_z), int(world.GetBlockModel(upright_support)))
		gallery_tool.set_voxel(Vector3i(x, row_y + 1, wall_z),
			int(ms.LongMossModelForTest(i, 0, i % 3)))
		var ceiling_support := str(MOSS_BLOCKS[i] if i % 2 == 1 else MOSS_BRICKS[i])
		gallery_tool.set_voxel(Vector3i(x, row_y + 5, wall_z), int(world.GetBlockModel(ceiling_support)))
		gallery_tool.set_voxel(Vector3i(x, row_y + 4, wall_z),
			int(ms.LongMossModelForTest(i, 1, (i + 1) % 3)))
	var cluster := Vector3i(origin.x + 12, row_y + 2, wall_z)
	gallery_tool.set_voxel(cluster, int(world.GetBlockModel("RainbowMoss")))
	var cluster_cells := [
		[Vector3i.UP, 0, 0], [Vector3i.DOWN, 1, 1], [Vector3i.RIGHT, 2, 2],
		[Vector3i.LEFT, 3, 0], [Vector3i.BACK, 4, 1], [Vector3i.FORWARD, 5, 2],
	]
	for entry in cluster_cells:
		var cell: Vector3i = cluster + entry[0]
		var face_style := 5 + int(entry[1])
		gallery_tool.set_voxel(cell, int(ms.LongMossModelForTest(face_style, int(entry[1]), int(entry[2]))))
	gallery_tool = null

	var gallery_center: Vector3 = world.Terrain.to_global(
		Vector3(origin.x + 5.0, row_y + 2.5, wall_z + 0.5))
	cam.fov = 45.0
	cam.global_position = gallery_center + Vector3(0.0, 0.15, 10.5)
	cam.look_at(gallery_center, Vector3.UP)
	fill.global_position = gallery_center + Vector3(0.0, 1.0, 4.5)
	fill.omni_range = 18.0
	fill_left.global_position = gallery_center + Vector3(-5.0, -0.5, 3.5)
	fill_left.omni_range = 14.0
	for _i in range(180):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(30):
		await physics_frame
	await shot("02_long_moss_11_styles_front")
	# Angled close-up of the 6-face RainbowMoss cluster and side attachments.
	var cluster_center: Vector3 = world.Terrain.to_global(Vector3(cluster) + Vector3(0.5, 0.5, 0.5))
	cam.fov = 38.0
	cam.global_position = cluster_center + Vector3(3.4, 1.8, 4.8)
	cam.look_at(cluster_center, Vector3.UP)
	for _i in range(20):
		await physics_frame
	await shot("03_long_moss_six_face_cluster_angle")

	# TASK-0020: natural moss worldgen cave shell diorama generated from a seeded moss blob.
	var gen = world.Terrain.generator
	var blob := {}
	var best_d := 1.0e18
	for gz in range(-4, 5):
		for gx in range(-5, 6):
			var info: Dictionary = gen.NaturalMossBlobForTest(gx, gz, false)
			if not bool(info.get("found", false)):
				continue
			var d := float(info["x"]) * float(info["x"]) + float(info["z"]) * float(info["z"])
			if d < best_d:
				best_d = d
				blob = info
	if not blob.is_empty():
		var b_size := Vector3i(14, 16, 14)
		var b_origin := Vector3i(int(blob["x"]) - 7, int(blob["y"]) - 8, int(blob["z"]) - 7)
		var b_buf := VoxelBuffer.new()
		b_buf.create(b_size.x, b_size.y, b_size.z)
		gen.generate_block(b_buf, b_origin, 0)
		var stage := Vector3i(origin.x - 2, origin.y - 1, wall_z - 8)
		var st = world.Terrain.get_voxel_tool()
		for _i in range(240):
			if st.is_area_editable(AABB(Vector3(stage.x - 4, stage.y - 4, stage.z),
					Vector3(b_size.x + 8, b_size.y + 8, b_size.z + 24))):
				break
			await physics_frame
		for x in range(stage.x - 4, stage.x + b_size.x + 4):
			for y in range(stage.y - 4, stage.y + b_size.y + 4):
				for z in range(stage.z, stage.z + b_size.z + 24):
					st.set_voxel(Vector3i(x, y, z), 0)
		for x in range(stage.x - 2, stage.x + b_size.x + 2):
			for y in range(stage.y - 2, stage.y + b_size.y + 2):
				st.set_voxel(Vector3i(x, y, stage.z - 1), int(world.GetBlockModel("Dirt")))
		var copied_moss := 0
		var copied_long := 0
		for z in b_size.z:
			for x in b_size.x:
				for y in b_size.y:
					var m: int = b_buf.get_voxel(x, y, z, 0)
					if m == 0:
						continue
					var bid := str(ms.BlockIdForModelForTest(m))
					var is_moss := bid in MOSS_BLOCKS or bid in MOSS_BRICKS
					var is_long := bool(ms.IsLongMossModelForTest(m))
					var exposed := false
					for dir in [Vector3i.UP, Vector3i.DOWN, Vector3i.LEFT, Vector3i.RIGHT, Vector3i.FORWARD, Vector3i.BACK]:
						var nx: int = x + dir.x
						var ny: int = y + dir.y
						var nz: int = z + dir.z
						if nx < 0 or ny < 0 or nz < 0 or nx >= b_size.x or ny >= b_size.y or nz >= b_size.z:
							continue
						if int(b_buf.get_voxel(nx, ny, nz, 0)) == 0:
							exposed = true
							break
					if not (is_moss or is_long or exposed):
						continue
					st.set_voxel(stage + Vector3i(x, y, z), m)
					if is_moss:
						copied_moss += 1
					if is_long:
						copied_long += 1
		st = null
		var cave_center: Vector3 = world.Terrain.to_global(
			Vector3(stage.x + 7.0, stage.y + 8.0, stage.z + 7.0))
		cam.fov = 48.0
		cam.global_position = cave_center + Vector3(0.0, 0.2, 9.5)
		cam.look_at(cave_center, Vector3.UP)
		fill.global_position = cave_center + Vector3(0.0, 1.0, 4.0)
		fill.omni_range = 14.0
		fill.light_energy = 2.6
		fill_left.global_position = cave_center + Vector3(-4.0, -0.5, 3.0)
		fill_left.omni_range = 12.0
		for _i in range(180):
			await physics_frame
		world.Lighting.RebuildNow()
		for _i in range(30):
			await physics_frame
		await shot("04_natural_moss_worldgen_cave")
		print("natural moss cave copied moss=%d longmoss=%d style=%d" % [copied_moss, copied_long, int(blob["style"])])
	print("moss_chlorophyte_showcase passed")
	quit(0)
