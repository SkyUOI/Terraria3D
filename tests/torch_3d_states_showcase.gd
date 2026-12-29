extends SceneTree

# Rendered Vulkan showcase for 3D Torches & All Vanilla States:
# 01_all_24_torches_lit_and_unlit: 3/4 view of all 24 sculpted 3D torches (lit + unlit pairs).
# 02_mount_modes_wire_and_water: 3D stone diorama with upright floor torches, outward-tilted
#     side-wall torches, wire-extinguished unlit torches, and underwater Cursed/Ichor/Coral torches.
# 03_cave_colored_torch_lighting: dark nighttime showcase of colored 3D torches illuminating blocks.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var cam: Camera3D

func _initialize() -> void:
	call_deferred("run")

func shot(name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(8):
		await process_frame
	await create_timer(0.45).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func _make_torch(cell: Vector3i, style: int, mount_normal: Vector3i = Vector3i.UP, lit: bool = true) -> Node3D:
	var torch = load("res://src/PlacedTorch.cs").new()
	torch.TorchStyle = style
	torch.MountNormal = mount_normal
	torch.position = world.Terrain.to_global(Vector3(cell) + Vector3(0.5, 0.0, 0.5))
	torch.add_to_group("placed_torch")
	world.add_child(torch)
	if not lit:
		torch.SetLit(false)
	return torch

func _clear_torches() -> void:
	for node in get_nodes_in_group("placed_torch"):
		if is_instance_valid(node):
			node.queue_free()
	await process_frame

func run() -> void:
	var scene = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene)
	current_scene = scene
	world = scene
	player = scene.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.visible = false
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.set_physics_process(false)
	player.set_process(false)
	player.PlayerModel.visible = false
	scene.get_node("MainGameUI").visible = false
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(1290.0)
	scene.WorldEvents.AutoWeatherEnabled = false
	scene.WorldEvents.set_process(false)
	scene.WorldEvents.SetRain(false)
	await create_timer(0.8).timeout

	cam = Camera3D.new()
	cam.fov = 50.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

	var base := Vector3i((world.Terrain.to_local(player.global_position)).floor()) + Vector3i(0, 0, -8)
	var tool: VoxelTool = world.Terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	var wood: int = int(world.GetBlockModel("Wood"))
	var stage_aabb := AABB(Vector3(base - Vector3i(10, 3, 6)), Vector3(21, 18, 13))
	for _wait in range(80):
		if tool.is_area_editable(stage_aabb):
			break
		await physics_frame

	# Build ONE shared stone + wood showcase stage ONCE so VoxelTerrain only remeshes once!
	for dx in range(-9, 10):
		for dz in range(-5, 5):
			for dy in range(0, 14):
				tool.set_voxel(base + Vector3i(dx, dy, dz), 0)
			tool.set_voxel(base + Vector3i(dx, -1, dz), stone)
			tool.set_voxel(base + Vector3i(dx, -2, dz), stone)
	# Stone backdrop wall at dz = -3 and wood framing pillars at dx = -6 and +6
	for dx in range(-6, 7):
		for dy in range(0, 4):
			tool.set_voxel(base + Vector3i(dx, dy, -3), stone)
	for dy in range(0, 4):
		tool.set_voxel(base + Vector3i(-6, dy, -2), wood)
		tool.set_voxel(base + Vector3i(-6, dy, -1), wood)
		tool.set_voxel(base + Vector3i(6, dy, -2), wood)
		tool.set_voxel(base + Vector3i(6, dy, -1), wood)
	# Contained stone curb for the right-side water basin at dx in 1..4, dz = 2 (y = 0)
	for dx in range(1, 5):
		tool.set_voxel(base + Vector3i(dx, 0, 1), stone)
		tool.set_voxel(base + Vector3i(dx, 0, 3), stone)
	tool.set_voxel(base + Vector3i(0, 0, 2), stone)
	tool.set_voxel(base + Vector3i(5, 0, 2), stone)
	tool = null

	# Give VoxelTerrain's 32x32x32 mesh chunks enough time to remesh the stage cleanly.
	await create_timer(1.5).timeout
	for _f in range(160):
		await physics_frame

	var stage_center: Vector3 = world.Terrain.to_global(Vector3(base) + Vector3(0.0, 0.4, 0.0))

	# ── Shot 1: All 24 torches in 3D (2 rows lit + front row unlit samples on stone terrace) ──
	await _clear_torches()
	for s in range(24):
		var col := (s % 12) - 6
		var row := -2 if s < 12 else -1
		_make_torch(base + Vector3i(col, 0, row), s, Vector3i.UP, true)
	var unlit_samples := [0, 1, 7, 8, 12, 14, 17, 23]
	for idx in range(unlit_samples.size()):
		_make_torch(base + Vector3i(idx - 4, 0, 0), int(unlit_samples[idx]), Vector3i.UP, false)

	world.Lighting.RebuildNow()
	cam.global_position = stage_center + Vector3(1.5, 1.9, 3.6)
	cam.look_at(stage_center + Vector3(-0.15, 0.25, -0.5), Vector3.UP)
	await shot("01_all_24_torches_lit_and_unlit")

	# ── Shot 2: Mounting modes (floor, left/right/back walls), wire-off, underwater water torches ──
	await _clear_torches()
	# Wall-mounted torches leaning outward from the real stone back wall and wood side pillars
	_make_torch(base + Vector3i(-4, 1, -2), 0, Vector3i(0, 0, 1), true)   # Back wall lit Torch
	_make_torch(base + Vector3i(-2, 1, -2), 7, Vector3i(0, 0, 1), true)   # Back wall Demon Torch
	_make_torch(base + Vector3i(0, 1, -2), 14, Vector3i(0, 0, 1), true)   # Back wall Rainbow Torch
	_make_torch(base + Vector3i(2, 1, -2), 12, Vector3i(0, 0, 1), false)  # Back wall unlit Ultrabright
	_make_torch(base + Vector3i(4, 1, -2), 23, Vector3i(0, 0, 1), true)   # Back wall Shimmer Torch
	_make_torch(base + Vector3i(-5, 1, -1), 9, Vector3i(1, 0, 0), true)   # Left wood pillar Ice Torch (+X)
	_make_torch(base + Vector3i(5, 1, -1), 16, Vector3i(-1, 0, 0), true)  # Right wood pillar Desert Torch (-X)

	# Floor torches + wire-toggled unlit torch
	_make_torch(base + Vector3i(-4, 0, 2), 0, Vector3i.UP, true)
	var wire_off := _make_torch(base + Vector3i(-2, 0, 2), 0, Vector3i.UP, true)
	var switch_cell := base + Vector3i(-1, 0, 2)
	world.Wiring.AddDevice(switch_cell, "Switch")
	world.Wiring.PlaceWireColor(switch_cell, 0)
	world.Wiring.PlaceWireColor(base + Vector3i(-2, 0, 2), 0)
	world.Wiring.TriggerAt(switch_cell)
	print("Showcase wire_off IsLit=", wire_off.IsLit)

	# Contained stone water basin on the right holding Cursed(8), Ichor(11), Coral(17) burning underwater!
	for dx in range(1, 5):
		world.FluidSystem.SetSimulationCell(base + Vector3i(dx, 0, 2), 1, 8)
	_make_torch(base + Vector3i(1, 0, 2), 8, Vector3i.UP, true)
	_make_torch(base + Vector3i(2, 0, 2), 11, Vector3i.UP, true)
	_make_torch(base + Vector3i(3, 0, 2), 17, Vector3i.UP, true)

	world.Lighting.RebuildNow()
	cam.global_position = stage_center + Vector3(0.15, 2.05, 4.35)
	cam.look_at(stage_center + Vector3(0.0, 0.45, -0.3), Vector3.UP)
	await shot("02_mount_modes_wire_and_water")

	# ── Shot 3: Close-up proportions vs real stone & wood blocks (iconic bespoke styles) ──
	await _clear_torches()
	world.Wiring.RemoveDeviceAt(switch_cell)
	world.Wiring.CutWiresAt(switch_cell)
	world.Wiring.CutWiresAt(base + Vector3i(-2, 0, 2))
	world.FluidSystem.ClearSimulation()

	var hero_floor := [0, 7, 13, 21, 22, 17, 14, 23]
	for idx in range(hero_floor.size()):
		_make_torch(base + Vector3i(idx - 4, 0, -1), int(hero_floor[idx]), Vector3i.UP, true)
	# Wall-mounted hero torches directly above on the stone wall (each block = 0.5m)
	_make_torch(base + Vector3i(-3, 1, -2), 0, Vector3i(0, 0, 1), true)
	_make_torch(base + Vector3i(-1, 1, -2), 7, Vector3i(0, 0, 1), true)
	_make_torch(base + Vector3i(1, 1, -2), 18, Vector3i(0, 0, 1), true)
	_make_torch(base + Vector3i(3, 1, -2), 19, Vector3i(0, 0, 1), false)

	world.Lighting.RebuildNow()
	cam.global_position = stage_center + Vector3(0.0, 0.85, 1.85)
	cam.look_at(stage_center + Vector3(-0.1, 0.45, -0.85), Vector3.UP)
	await shot("03_closeup_proportions_vs_blocks")

	# ── Shot 4 & 5: First-person views holding sculpted 3D DemonTorch and classic Torch ──
	var player_cam: Camera3D = player.get_node("FollowPlayer")
	player.global_position = stage_center + Vector3(0.0, 0.72, 1.55)
	player.rotation = Vector3.ZERO
	player.SetThirdPersonView(false)
	player_cam.look_at(stage_center + Vector3(-0.1, 0.50, -0.9), Vector3.UP)
	player.ClearMainInventory()
	player.GiveItem("DemonTorch", 5)
	player.SelectItemById("DemonTorch")
	player.set_process(true)
	cam.current = false
	player_cam.current = true
	for _f in range(12):
		await process_frame
	world.Lighting.RebuildNow()
	await shot("04_first_person_held_demon_torch")

	player.ClearMainInventory()
	player.GiveItem("Torch", 5)
	player.SelectItemById("Torch")
	for _f in range(12):
		await process_frame
	world.Lighting.RebuildNow()
	await shot("05_first_person_held_classic_torch")

	print("Torch 3D states showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
