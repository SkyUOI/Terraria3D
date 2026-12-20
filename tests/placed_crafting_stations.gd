extends SceneTree

func _initialize():
	run.call_deferred()

func shot(name):
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(OS.get_environment("SCREENSHOT_DIR").path_join(name + ".png"))

func run():
	if OS.get_environment("SCREENSHOT_DIR").is_empty():
		quit(1)
		return
	var scene = load("res://src/main.tscn")
	var world = scene.instantiate()
	root.add_child(world)
	current_scene = world
	var player = world.Player
	for i in 900:
		await physics_frame
		if player.is_on_floor():
			break
	player.set_physics_process(false)
	var base = Vector3i((player.global_position / 0.5).floor()) + Vector3i(0, 6, -8)
	var tool = world.Terrain.get_voxel_tool()
	var stone = world.GetBlockModel("Stone")
	for x in range(-12, 13):
		for z in range(-4, 5):
			tool.set_voxel(base + Vector3i(x, -1, z), stone)
			for y in range(0, 6):
				tool.set_voxel(base + Vector3i(x, y, z), 0)
	var center = Vector3(base) * 0.5 + Vector3(0.25, 0, 0.25)
	player.global_position = center + Vector3(0, 0, 3.6)
	var cam = Camera3D.new()
	world.add_child(cam)
	cam.global_position = center + Vector3(-0.4, 1.8, 4.8)
	cam.look_at(center + Vector3.UP * 0.7)
	cam.make_current()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)

	var front_ids = ["TinkerersWorkshop", "AlchemyTable", "BewitchingTable", "CrystalBall", "Hellforge"]
	var back_ids = ["Sawmill", "Extractinator", "SkyMill", "Cauldron"]
	for i in front_ids.size():
		player.ClearMainInventory()
		player.GiveItem(front_ids[i], 1)
		var pos = base + Vector3i(-8 + i * 4, 0, 0)
		if not player.SelectItemById(front_ids[i]) or not player.PlaceSelectedBlockAt(pos):
			push_error("Failed placing " + front_ids[i])
			quit(1)
			return
	for i in back_ids.size():
		player.ClearMainInventory()
		player.GiveItem(back_ids[i], 1)
		var pos = base + Vector3i(-6 + i * 4, 0, -3)
		if not player.SelectItemById(back_ids[i]) or not player.PlaceSelectedBlockAt(pos):
			push_error("Failed placing " + back_ids[i])
			quit(1)
			return
	player.ClearMainInventory()
	await create_timer(0.8).timeout
	await shot("placed")

	world.SaveAllState()
	world.queue_free()
	await create_timer(0.5).timeout
	world = scene.instantiate()
	root.add_child(world)
	current_scene = world
	await process_frame
	var restored = 0
	for node in get_nodes_in_group("placed_furniture"):
		if node.FurnitureId in front_ids or node.FurnitureId in back_ids:
			restored += 1
	print("Crafting stations passed: restored=", restored)
	world.queue_free()
	await create_timer(0.4).timeout
	quit(0 if restored == 9 else 1)
