extends SceneTree

func _initialize():
	run.call_deferred()

func click(pos):
	for pressed in [true, false]:
		var event = InputEventMouseButton.new()
		event.position = pos
		event.button_index = MOUSE_BUTTON_RIGHT
		event.pressed = pressed
		Input.parse_input_event(event)
		await process_frame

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
	var base = Vector3i((player.global_position / 0.5).floor()) + Vector3i(0, 4, -8)
	var tool = world.Terrain.get_voxel_tool()
	var stone = world.GetBlockModel("Stone")
	for x in range(-10, 11):
		for z in range(-4, 5):
			tool.set_voxel(base + Vector3i(x, -1, z), stone)
			for y in range(0, 6):
				tool.set_voxel(base + Vector3i(x, y, z), 0)
	var center = Vector3(base) * 0.5 + Vector3(0.25, 0, 0.25)
	player.global_position = center + Vector3(0, 0, 2.8)
	var cam = Camera3D.new()
	world.add_child(cam)
	cam.global_position = center + Vector3(-0.4, 1.15, 3.5)
	cam.look_at(center + Vector3.UP * 0.45)
	cam.make_current()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1180.0) # Dusk so campfires glow vividly and tombstones are well-lit

	var campfires = ["Campfire", "CursedCampfire", "FrozenCampfire", "ShimmerCampfire"]
	var tombstones = ["Tombstone", "CrossGraveMarker", "Obelisk", "RichGravestone3"]
	var placed_fires = []
	for i in campfires.size():
		player.ClearMainInventory()
		player.GiveItem(campfires[i], 1)
		var pos = base + Vector3i(-6 + i * 4, 0, 0)
		if not player.SelectItemById(campfires[i]) or not player.PlaceSelectedBlockAt(pos):
			push_error("Failed placing " + campfires[i])
			quit(1)
			return
		placed_fires.append(get_nodes_in_group("placed_lights").back())
	for i in tombstones.size():
		player.ClearMainInventory()
		player.GiveItem(tombstones[i], 1)
		var pos = base + Vector3i(-5 + i * 3, 0, -2)
		if not player.SelectItemById(tombstones[i]) or not player.PlaceSelectedBlockAt(pos):
			push_error("Failed placing " + tombstones[i])
			quit(1)
			return
	player.ClearMainInventory()
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	await create_timer(1.0).timeout
	await shot("lit")

	# Right-click toggle second campfire off and verify reload persistence
	var target = placed_fires[1].get_child(0)
	await click(cam.unproject_position(target.to_global(target.mesh.get_aabb().get_center() + Vector3(0, 2.0, 0))))
	if not placed_fires[1].LightOff:
		push_error("Campfire right-click toggle failed")
		quit(1)
		return
	await shot("toggled")

	world.SaveAllState()
	world.queue_free()
	await create_timer(0.5).timeout
	world = scene.instantiate()
	root.add_child(world)
	current_scene = world
	await process_frame
	var restored_fires = 0
	var restored_tombs = 0
	for node in get_nodes_in_group("placed_furniture"):
		if node.FurnitureId in campfires:
			if node.LightOff != (node.FurnitureId == campfires[1]):
				push_error("Campfire LightOff did not survive reload: " + node.FurnitureId)
				quit(1)
				return
			restored_fires += 1
		elif node.FurnitureId in tombstones:
			restored_tombs += 1
	print("Campfires & Tombstones passed: fires=", restored_fires, " tombs=", restored_tombs)
	world.queue_free()
	await create_timer(0.4).timeout
	quit(0 if restored_fires == 4 and restored_tombs == 4 else 1)
