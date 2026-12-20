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
	var base = Vector3i((player.global_position / 0.5).floor()) + Vector3i(0, 6, -8)
	var tool = world.Terrain.get_voxel_tool()
	var stone = world.GetBlockModel("Stone")
	for x in range(-10, 11):
		for z in range(-3, 4):
			tool.set_voxel(base + Vector3i(x, -1, z), stone)
			for y in range(0, 8):
				tool.set_voxel(base + Vector3i(x, y, z), 0)
	var center = Vector3(base) * 0.5 + Vector3(0.25, 0, 0.25)
	player.global_position = center + Vector3(0, 0, 2.8)
	var cam = Camera3D.new()
	world.add_child(cam)
	cam.global_position = center + Vector3(-0.4, 1.5, 3.8)
	cam.look_at(center + Vector3.UP * 0.95)
	cam.make_current()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0) # Bright daytime

	var ids = ["PureWaterFountain", "JungleWaterFountain", "IcyWaterFountain", "HallowedWaterFountain", "OasisFountain"]
	var placed = []
	for i in ids.size():
		player.ClearMainInventory()
		player.GiveItem(ids[i], 1)
		var pos = base + Vector3i(-6 + i * 3, 0, 0)
		if not player.SelectItemById(ids[i]) or not player.PlaceSelectedBlockAt(pos):
			push_error("Failed placing " + ids[i])
			quit(1)
			return
		placed.append(get_nodes_in_group("placed_furniture").back())
	player.ClearMainInventory()
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	await create_timer(0.8).timeout
	await shot("active")

	# Right-click toggle 2nd fountain off & wire-toggle 3rd fountain off
	var target = placed[1].get_child(0)
	await click(cam.unproject_position(target.to_global(target.mesh.get_aabb().get_center() + Vector3(0, 4.0, 0))))
	if not placed[1].LightOff:
		push_error("Fountain right-click toggle failed")
		quit(1)
		return
	var wire_pos = base + Vector3i(0, 0, 0)
	world.Wiring.PlaceWire(wire_pos)
	world.Wiring.AddDevice(wire_pos + Vector3i.BACK, "Switch")
	if world.Wiring.TriggerAt(wire_pos + Vector3i.BACK) < 1 or not placed[2].LightOff:
		push_error("Fountain wire toggle failed")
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
	var restored = 0
	for node in get_nodes_in_group("placed_furniture"):
		if node.FurnitureId in ids:
			var expect_off = node.FurnitureId in [ids[1], ids[2]]
			if node.LightOff != expect_off:
				push_error("Fountain state did not survive reload: " + node.FurnitureId)
				quit(1)
				return
			restored += 1
	print("Water Fountains passed: restored=", restored)
	world.queue_free()
	await create_timer(0.4).timeout
	quit(0 if restored == 5 else 1)
