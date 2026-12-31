extends SceneTree

# Rendered acceptance showcase for the wild 2x2 LifeCrystalBlock 3D prop.
# Places three natural 2x2 LifeCrystalBlock clusters (anchor + 3 part cells) on the
# existing flat spawn terrace and captures day/night views (night verifies self-glow).

var output := OS.get_environment("SCREENSHOT_DIR")

const GROUND_IDS := [
	"Grass", "Dirt", "Stone", "Sand", "Sandstone", "Snow", "SnowBlock", "Ice",
	"Mud", "MudBlock", "ClayBlock", "JungleGrass", "MushroomGrass", "CorruptGrass",
	"CrimsonGrass", "HallowedGrass", "AshGrass", "SiltBlock", "SlushBlock",
	"HardenedSand", "CorruptHardenedSand", "CrimsonHardenedSand", "HallowHardenedSand",
	"PebbleBlock",
]

func _initialize():
	run.call_deferred()

func shot(name):
	for _i in range(4):
		await process_frame
	await create_timer(0.45).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func _column_top(world: Node, tool, cell: Vector3i) -> int:
	for y in range(cell.y, cell.y - 24, -1):
		var probe := Vector3i(cell.x, y, cell.z)
		if int(tool.get_voxel(probe)) == 0:
			continue
		if str(world.GetVoxelBlockId(probe)) in GROUND_IDS:
			return y
	return -1

func run():
	if output.is_empty():
		quit(1)
		return
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.Player
	player.Health = 100000
	player.HealthMax = 100000
	var on_floor := 0
	for _i in range(1800):
		await physics_frame
		if player.is_on_floor():
			on_floor += 1
			if on_floor >= 15:
				break
		else:
			on_floor = 0
	world.SpawnManager.SpawnTimer.stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.set_physics_process(false)
	player.visible = false
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var spawn: Vector3i = Vector3i(terrain.to_local(player.global_position).floor())
	var ground_y := _column_top(world, tool, Vector3i(spawn.x, spawn.y + 6, spawn.z))
	if ground_y < 0:
		push_error("No surface ground under spawn for wild crystal showcase")
		quit(1)
		return
	print("showcase spawn=", spawn, " ground_y=", ground_y)

	var crystal = int(world.GetBlockModel("LifeCrystalBlock"))
	var crystal_part = int(world.GetBlockModel("LifeCrystalBlockPart"))
	for offset in [-5, 0, 5]:
		var anchor := Vector3i(spawn.x + offset, ground_y + 1, spawn.z)
		tool.set_voxel(anchor, crystal)
		tool.set_voxel(anchor + Vector3i.RIGHT, crystal_part)
		tool.set_voxel(anchor + Vector3i.UP, crystal_part)
		tool.set_voxel(anchor + Vector3i.RIGHT + Vector3i.UP, crystal_part)
		for cell in [
			anchor, anchor + Vector3i.RIGHT,
			anchor + Vector3i.UP, anchor + Vector3i.RIGHT + Vector3i.UP,
		]:
			assert(str(world.GetVoxelBlockId(cell)) == "LifeCrystalBlock")
	tool = null

	player.global_position = terrain.to_global(Vector3(spawn.x + 1.0, ground_y + 2.2, spawn.z + 2.0))
	var viewport_size: Vector2 = root.get_visible_rect().size
	var aspect: float = viewport_size.x / max(1.0, viewport_size.y)
	var camera_distance: float = 8.6 * max(1.0, (16.0 / 9.0) / aspect)
	var cam := Camera3D.new()
	cam.fov = 54.0
	cam.near = 0.05
	root.add_child(cam)
	cam.global_position = terrain.to_global(Vector3(spawn.x + 1.0, ground_y + 4.4, spawn.z + camera_distance))
	cam.look_at(terrain.to_global(Vector3(spawn.x + 1.0, ground_y + 2.0, spawn.z + 0.5)), Vector3.UP)
	cam.current = true

	world.PropLod.RefreshAreaNow(
		Vector3i(spawn.x - 8, ground_y - 1, spawn.z - 2),
		Vector3i(spawn.x + 10, ground_y + 6, spawn.z + 2))
	await create_timer(2.5).timeout
	for _i in range(20):
		await process_frame
	var crystal_nodes := 0
	for child in world.PropLod.get_children():
		if str(child.name).begins_with("PropWildLifeCrystal_"):
			crystal_nodes += 1
	print("Wild crystal prop chunks rendered: ", crystal_nodes)
	await shot("wild_life_crystal_day")

	world.DayCycleNode.SetMinutes(0.0)
	await create_timer(0.8).timeout
	for _i in range(12):
		await process_frame
	await shot("wild_life_crystal_night")

	world.queue_free()
	await create_timer(0.4).timeout
	quit(0 if crystal_nodes > 0 else 1)
