extends SceneTree

# Rendered Vulkan showcase for FAKE-CHEST-TRAPS:
# 01: three Fake_* trapped chests (wood / skyware / gold) closed with unlit wired lamps.
# 02: after opening trigger: vanilla ajar/open frame, wire pulses light red/blue/green lamps.
# 03: after the 30-tick animation returns to closed, lamps remain toggled.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var chests: Array = []
var lamps: Array = []

const ITEMS := ["Fake_Chest", "Fake_SkywareChest", "Fake_GoldChest"]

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
	var tool: VoxelTool = terrain.get_voxel_tool()
	var base := Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(0, 32, -8)
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in range(-4, 17):
		for y in range(-4, 10):
			for z in range(-4, 8):
				tool.set_voxel(base + Vector3i(x, y, z), 0)
	for x in range(-3, 16):
		for z in range(-3, 7):
			tool.set_voxel(base + Vector3i(x, -1, z), stone)
	# A rendered slab keeps the showcase grounded even above the streamed voxel band.
	var slab_near: Vector3 = terrain.to_global(Vector3(base.x - 3, base.y, base.z - 3))
	var slab_far: Vector3 = terrain.to_global(Vector3(base.x + 15, base.y - 1, base.z + 7))
	var slab_mesh := BoxMesh.new()
	slab_mesh.size = Vector3(absf(slab_far.x - slab_near.x), absf(slab_far.y - slab_near.y), absf(slab_far.z - slab_near.z))
	var slab_material := StandardMaterial3D.new()
	slab_material.albedo_color = Color(0.34, 0.36, 0.40)
	slab_material.roughness = 0.95
	var slab := MeshInstance3D.new()
	slab.name = "FakeChestShowcaseSlab"
	slab.mesh = slab_mesh
	slab.material_override = slab_material
	slab.position = (slab_near + slab_far) * 0.5
	world.add_child(slab)

	var wiring = world.Wiring
	var anchors: Array = []
	var placed := 0
	for i in range(ITEMS.size()):
		var item_id: String = ITEMS[i]
		var anchor := base + Vector3i(i * 5, 0, 0)
		anchors.append(anchor)
		player.ClearMainInventory()
		player.GiveItem(item_id, 1)
		player.SelectItemById(item_id)
		if player.PlaceSelectedBlockAt(anchor):
			placed += 1
		else:
			push_error("Could not place " + item_id)
	await create_timer(0.25).timeout
	chests.clear()
	for node in get_nodes_in_group("trapped_chests"):
		if is_instance_valid(node):
			node.set_process(false)
			chests.append(node)
	chests.sort_custom(func(a, b): return a.VoxelPos.x < b.VoxelPos.x)

	for i in range(anchors.size()):
		var anchor: Vector3i = anchors[i]
		var color: int = i
		var lamp: Vector3i = anchor + Vector3i(0, 0, 3)
		lamps.append(lamp)
		wiring.AddDeviceColored(lamp, "Lamp", color)
		wiring.PlaceWireColor(anchor + Vector3i(0, 0, 1), color)
		wiring.PlaceWireColor(anchor + Vector3i(0, 0, 2), color)
	print("FakeChestTrapShowcase placed=%d/3 chests=%d lamps=%s" % [
		placed, chests.size(),
		str(lamps.map(func(cell): return wiring.GetDeviceStateAt(cell))),
	])

	var center: Vector3 = terrain.to_global(Vector3(base.x + 6.0, base.y + 0.55, base.z + 2.0))
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = center + Vector3(0.0, 3.6, 11.0)
	camera.look_at(center, Vector3.UP)
	camera.fov = 44.0
	camera.make_current()
	await create_timer(0.8).timeout
	await shot("01_fake_chests_closed_lamps_off")

	for chest in chests:
		chest.TriggerTrappedChest(world)
		chest.AdvanceTrappedChestForTest(6)
	print("FakeChestTrapShowcase open frames=%s lamps=%s" % [
		str(chests.map(func(c): return int(c.TrappedAnimationFrame))),
		str(lamps.map(func(cell): return wiring.GetDeviceStateAt(cell))),
	])
	await shot("02_fake_chests_open_lamps_on")

	for chest in chests:
		chest.AdvanceTrappedChestForTest(24)
	await shot("03_fake_chests_closed_again")

	camera.global_position = center + Vector3(-3.0, 2.1, 5.4)
	camera.look_at(center + Vector3(-1.0, 0.1, 0.0), Vector3.UP)
	camera.fov = 40.0
	for chest in chests:
		chest.TriggerTrappedChest(world)
		chest.AdvanceTrappedChestForTest(6)
	await shot("04_fake_chests_open_closeup")
	quit(0)
