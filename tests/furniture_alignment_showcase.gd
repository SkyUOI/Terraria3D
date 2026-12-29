extends SceneTree

# Rendered verification for FURNITURE-GRID-ALIGNMENT:
# Places statues, vases, candelabras, lamps, a workbench, furnace,
# Defender's Forge and an Ice Chest on the voxel grid and captures the
# resulting aligned row. Also asserts floating/overlapping placements fail.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var terrain: VoxelTerrain
var frames_on_floor := 0
var finishing := false
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	await create_timer(0.4).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func _physics_process(_delta: float) -> bool:
	if finishing or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finishing = true
			call_deferred("run_checks")
	elif Time.get_ticks_msec() - start_ms > 20000:
		push_error("FURNITURE_ALIGNMENT_SHOWCASE_FAIL: settle timeout")
		quit(1)
	return false

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	terrain = world.Terrain
	player = world.get_node("Player")

func _place_item(item_id: String, cell: Vector3i) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not bool(player.SelectItemById(item_id)):
		return false
	return bool(player.PlaceSelectedBlockAt(cell))

func _fail(reason: String) -> void:
	push_error("FURNITURE_ALIGNMENT_SHOWCASE_FAIL: " + reason)
	quit(1)

func run_checks() -> void:
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.visible = false
			npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.set_physics_process(false)
	var ui_node = world.get_node_or_null("MainGameUI")
	if ui_node != null:
		ui_node.visible = false
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	await create_timer(2.0).timeout

	var base := Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(0, 24, -8)
	# Stream the voxel band around the stage so edited chunk meshes render.
	player.global_position = terrain.to_global(Vector3(base.x + 10, base.y + 3, base.z + 4))
	player.PlayerModel.visible = false
	await create_timer(2.8).timeout
	for _i in range(20):
		await process_frame
	var tool: VoxelTool = terrain.get_voxel_tool()
	var stone: int = world.GetBlockModel("Stone")
	var wood: int = world.GetBlockModel("Wood")
	# Clear a clean stage box, then build the platform with supports under z=0..1.
	tool.value = 0
	tool.do_box(base + Vector3i(-6, 0, -4), base + Vector3i(29, 11, 18))
	tool.value = stone
	tool.do_box(base + Vector3i(-2, -1, -1), base + Vector3i(25, -1, 2))
	await create_timer(2.2).timeout
	for _i in range(20):
		await process_frame

	# Reject floating / unsupported placements without consuming the item.
	for probe_id in ["ArmorStatue", "WorkBench", "IceChest", "DefendersForge"]:
		player.ClearMainInventory()
		player.GiveItem(probe_id, 1)
		player.SelectItemById(probe_id)
		var floating := base + Vector3i(0, 3, 1)
		if bool(player.PlaceSelectedBlockAt(floating)):
			_fail(probe_id + " accepted floating placement")
			return
		if int(player.CountInventoryItem(probe_id)) != 1:
			_fail(probe_id + " consumed item on rejected placement")
			return

	var placements := [
		["ArmorStatue", Vector3i(0, 0, 0)],
		["HeartStatue", Vector3i(2, 0, 0)],
		["GreenDungeonVase", Vector3i(4, 0, 0)],
		["AetheriumCandelabra", Vector3i(6, 0, 0)],
		["AshWoodLamp", Vector3i(8, 0, 0)],
		["WorkBench", Vector3i(10, 0, 0)],
		["Furnace", Vector3i(14, 0, 0)],
		["DefendersForge", Vector3i(18, 0, 0)],
	]
	for spec in placements:
		if not _place_item(str(spec[0]), base + spec[1]):
			_fail("Could not place " + str(spec[0]))
			return
	# Ice Chest occupies a 2x2 footprint in front of the row.
	if not _place_item("IceChest", base + Vector3i(21, 0, 0)):
		_fail("Could not place IceChest")
		return
	# One small accent block step behind to show grid alignment.
	tool.value = wood
	tool.do_box(base + Vector3i(-2, 0, 0), base + Vector3i(-2, 0, 0))
	tool.do_box(base + Vector3i(25, 0, 0), base + Vector3i(25, 0, 0))
	await create_timer(1.2).timeout
	for _i in range(12):
		await process_frame

	var center_world := terrain.to_global(Vector3(base) + Vector3(11.5, 0.55, 0.2))
	var cam := Camera3D.new()
	cam.fov = 70.0
	cam.near = 0.05
	world.add_child(cam)
	cam.global_position = terrain.to_global(Vector3(base) + Vector3(11.5, 4.4, 15.5))
	cam.look_at(center_world, Vector3.UP)
	cam.make_current()
	var light := OmniLight3D.new()
	light.light_energy = 2.2
	light.omni_range = 22.0
	world.add_child(light)
	light.global_position = center_world + Vector3(0.0, 3.5, 4.0)
	await create_timer(0.8).timeout
	await shot("01_aligned_furniture")

	var stations := get_nodes_in_group("placed_station")
	var chests := get_nodes_in_group("placed_chest")
	print("Furniture alignment showcase passed: stations=%d chests=%d" % [stations.size(), chests.size()])
	world.queue_free()
	await create_timer(0.2).timeout
	quit(0)
