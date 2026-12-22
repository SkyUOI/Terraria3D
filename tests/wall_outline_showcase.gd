extends SceneTree

# Rendered Vulkan showcase for WALL-OUTLINE-ADJACENCY:
# 01: checker of DirtWall/StoneWall/GrayBrickWall/ShimmerWall with WallOutline seams,
#     plus a same-blend-group BlueBrickWallUnsafe/BlueSlabWallUnsafe panel (no seam).
# 02: 3/4 corner of perpendicular +Z / +X wall faces sharing a geometric edge, with
#     DirtWall vs StoneWall outline drawn on the shared corner.
# 03: close-up of the cross-shaped differing blend boundaries.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D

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
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	var ui = world.get_node("MainGameUI")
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
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	var cycle = world.DayCycleNode
	cycle.TimeFrozen = true
	cycle.SetMinutes(560.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = false
	await create_timer(0.6).timeout

	var terrain: VoxelTerrain = world.Terrain
	var base := Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(0, 28, -8)
	var walls = world.Walls
	walls.set_process(false)
	walls.SetWallAnimationTickForTest(0)

	var placed := 0
	var outline_edges := 0
	# Checkerboard of four different blend groups: center vertical + horizontal outlines.
	for dy in range(4):
		for dx in range(8):
			var left := dx < 4
			var top := dy >= 2
			var id := "DirtWall" if (left and top) else ("StoneWall" if (not left and top) else ("GrayBrickWall" if left else "ShimmerWall"))
			var variant := (dx + dy) % 3
			if walls.PlaceWallWithVariant(base + Vector3i(-8 + dx, dy, 0), Vector3i.BACK, id, variant):
				placed += 1
	# Same blend group (17) different wall ids: connects frames with no WallOutline seam.
	for dy in range(4):
		for dx in range(4):
			var id := "BlueBrickWallUnsafe" if dx < 2 else "BlueSlabWallUnsafe"
			if walls.PlaceWallWithVariant(base + Vector3i(1 + dx, dy, 0), Vector3i.BACK, id, (dx + dy) % 3):
				placed += 1
	# Perpendicular corner: +Z faces DirtWall, +X faces StoneWall meeting at one vertical edge.
	for dy in range(3):
		if walls.PlaceWallWithVariant(base + Vector3i(7, dy, 0), Vector3i.BACK, "DirtWall", dy % 3):
			placed += 1
		if walls.PlaceWallWithVariant(base + Vector3i(7, dy, 1), Vector3i.BACK, "DirtWall", dy % 3):
			placed += 1
		if walls.PlaceWallWithVariant(base + Vector3i(7, dy, 0), Vector3i.RIGHT, "StoneWall", dy % 3):
			placed += 1
		if walls.PlaceWallWithVariant(base + Vector3i(7, dy, 1), Vector3i.RIGHT, "StoneWall", dy % 3):
			placed += 1
	for dx in range(8):
		for dy in range(4):
			if int(walls.GetWallOutlineMaskForTest(base + Vector3i(-8 + dx, dy, 0), Vector3i.BACK)) != 0:
				outline_edges += 1
	for dy in range(3):
		for dz in range(2):
			if int(walls.GetWallOutlineMaskForTest(base + Vector3i(7, dy, dz), Vector3i.RIGHT)) != 0:
				outline_edges += 1

	# Rendered slab under the display (keeps the showcase grounded).
	var slab_near: Vector3 = terrain.to_global(Vector3(base.x - 9, base.y, base.z - 1))
	var slab_far: Vector3 = terrain.to_global(Vector3(base.x + 9, base.y - 1, base.z + 3))
	var slab_mesh := BoxMesh.new()
	slab_mesh.size = Vector3(absf(slab_far.x - slab_near.x), absf(slab_far.y - slab_near.y), absf(slab_far.z - slab_near.z))
	var slab_material := StandardMaterial3D.new()
	slab_material.albedo_color = Color(0.30, 0.32, 0.37)
	slab_material.roughness = 0.95
	var slab := MeshInstance3D.new()
	slab.name = "WallOutlineShowcaseSlab"
	slab.mesh = slab_mesh
	slab.material_override = slab_material
	slab.position = (slab_near + slab_far) * 0.5
	world.add_child(slab)
	print("WallOutlineShowcase placed=%d cells_with_outline=%d" % [placed, outline_edges])

	var center: Vector3 = terrain.to_global(Vector3(base.x + 0.5, base.y + 1.8, base.z + 0.5))
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = center + Vector3(0.0, 0.8, 9.8)
	camera.look_at(center, Vector3.UP)
	camera.fov = 50.0
	camera.make_current()
	await create_timer(0.8).timeout
	await shot("01_wall_outline_checker_and_blend_panel")

	var corner_center: Vector3 = terrain.to_global(Vector3(base.x + 8.0, base.y + 1.3, base.z + 1.0))
	camera.global_position = corner_center + Vector3(3.2, 1.6, 3.6)
	camera.look_at(corner_center, Vector3.UP)
	camera.fov = 42.0
	await shot("02_wall_outline_corner_closeup")

	var cross_center: Vector3 = terrain.to_global(Vector3(base.x - 4.0, base.y + 2.0, base.z + 0.5))
	camera.global_position = cross_center + Vector3(0.0, 0.4, 4.4)
	camera.look_at(cross_center, Vector3.UP)
	camera.fov = 44.0
	await shot("03_wall_outline_cross_closeup")
	quit(0)
