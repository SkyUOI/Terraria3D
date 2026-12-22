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
	# Santa Claus arrives after Frost Legion defeat during the Christmas season.
	world.XMasSeasonOverrideForTest = 1
	world.MarkFrostLegionDefeated()
	world.TrySpawnSantaClausIfEligible()
	await process_frame
	var base = Vector3i((player.global_position / 0.5).floor()) + Vector3i(0, 4, -10)
	var tool = world.Terrain.get_voxel_tool()
	var grass = world.GetBlockModel("Grass")
	for x in range(-20, 21):
		for z in range(-5, 6):
			tool.set_voxel(base + Vector3i(x, -1, z), grass)
			for y in range(0, 7):
				tool.set_voxel(base + Vector3i(x, y, z), 0)
	var center = Vector3(base) * 0.5 + Vector3(0.25, 0, 0.25)
	player.global_position = center + Vector3(0, 0, 7.5)
	var cam = Camera3D.new()
	world.add_child(cam)
	cam.global_position = center + Vector3(0.0, 2.1, 8.2)
	cam.look_at(center + Vector3.UP * 0.9)
	cam.make_current()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)

	var ids = ["Pirate", "Stylist", "Truffle", "Painter", "Princess", "SantaClaus", "SkeletonMerchant", "Angler", "TaxCollector", "TravellingMerchant", "OldMan"]
	var placed_count = 0
	for i in ids.size():
		for node in get_nodes_in_group("npc"):
			if node.TypeId == ids[i]:
				node.set_physics_process(false)
				if node.has_node("Ai"):
					node.get_node("Ai").set_physics_process(false)
				node.rotation = Vector3.ZERO
				node.global_position = center + Vector3((i - 5.0) * 1.1, 0.95, 0)
				var m = node.get_node_or_null("Npc3dModel")
				if m != null:
					m.rotation = Vector3(0, 0.35, 0)
					placed_count += 1
				break
	await create_timer(0.8).timeout
	await shot("lineup")
	print("Town NPCs Batch 3 passed: count=", placed_count)
	world.queue_free()
	await create_timer(0.4).timeout
	quit(0 if placed_count == 11 else 1)
