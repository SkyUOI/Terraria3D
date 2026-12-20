extends SceneTree

func _initialize():
	run.call_deferred()

func run():
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player = world.Player
	for i in 900:
		await physics_frame
		if player.is_on_floor():
			break
	player.set_physics_process(false)
	var size := OS.get_environment("T3_CAPTURE_SIZE").split("x")
	if size.size()==2:
		root.borderless = true
		root.size = Vector2i(int(size[0]),int(size[1]))
		await process_frame
		await process_frame
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())+Vector3i(-8,40,-5)
	var center: Vector3 = world.Terrain.to_global(Vector3(base)+Vector3(8,1,1))
	player.global_position = center+Vector3.BACK*8
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(540)
	world.WorldEvents.AutoWeatherEnabled = false
	var active = root.get_camera_3d()
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = center+Vector3(1.0,1.8,4.5 if root.size.x!=1024 else 5.5)
	camera.look_at(center)
	camera.make_current()
	await create_timer(3).timeout
	player.ClearMainInventory()
	player.GiveItem("StoneBlock",32)
	player.SelectItemById("StoneBlock")
	for x in 16:
		for z in 2:
			if not player.PlaceSelectedBlockAt(base+Vector3i(x,-1,z)):
				return fail("Support failed")
	await create_timer(1.5).timeout
	var ids = ["Barrel","IceChest","CactusChest","CloudChest","MartianChest","HallowedChest","CrystalChest","BoulderChest"]
	for i in 8:
		player.GiveItem(ids[i],1)
		player.SelectItemById(ids[i])
		active.global_position = world.Terrain.to_global(Vector3(base)+Vector3(i*2+0.5,6,0.5))
		active.look_at(active.global_position+Vector3.DOWN,Vector3.FORWARD)
		player.UseSelectedItem()
		if get_nodes_in_group("storage_chests").size()!=i+1 or player.CountInventoryItem(ids[i])!=0:
			return fail("Ray placement failed "+ids[i])
	var boxes = get_nodes_in_group("storage_chests")
	var box = boxes[5]
	var pins := {}
	for storage in boxes:
		pins[storage.ChestKey] = storage.global_position
	player.global_position = center + Vector3.BACK * 2.7
	var ui = world.MainGameUi
	var output := OS.get_environment("SCREENSHOT_DIR")
	await create_timer(0.4).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join("placed.png"))
	if not player.TryToggleFixture(camera.unproject_position(box.global_position + Vector3.UP * 0.4)) or not box.IsOpen:
		return fail("Targeted opening failed")
	box.AddItem("Wood", 35, 0)
	box.AddItem("CopperPickaxe", 1, 1)
	await create_timer(0.45).timeout
	if box.LidFrame != 2 or not ui.PlayerInventoryOpen:
		return fail("Lid did not open")
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join("open.png"))
	ui.SetPlayerInventoryOpen(false)
	await create_timer(0.3).timeout
	if box.LidFrame != 0:
		return fail("Lid did not close")
	ui.OpenChest(boxes[1])
	await create_timer(0.25).timeout
	if boxes[1].CountItem("Wood") != 0:
		return fail("Shared storage")
	player.global_position = center + Vector3.BACK * 8
	await create_timer(0.35).timeout
	if ui.PlayerInventoryOpen or boxes[1].LidFrame != 0:
		return fail("Walk-away close")
	if OS.get_environment("T3_LID_PREVIEW") == "1":
		# Render a clean close-up. Use identical world/camera transforms for each
		# pose so the animation can be reviewed at the 10-tick vanilla cadence.
		player.global_position = center + Vector3.BACK * 3.5
		camera.global_position = box.global_position + Vector3(0.72, 1.23, 1.82)
		camera.look_at(box.global_position + Vector3.UP * 0.48)
		ui.hide()
		await create_timer(0.6).timeout
		for frame in 3:
			if frame == 1:
				ui.OpenChest(box)
				box.set_physics_process(false)
				box._physics_process(1.0 / 60.0)
			if frame == 2:
				box.set_physics_process(true)
				await create_timer(0.3).timeout
			if box.LidFrame != frame:
				return fail("Bad lid pose")
			await RenderingServer.frame_post_draw
			root.get_texture().get_image().save_png(output.path_join("lid%d.png" % frame))
		ui.SetPlayerInventoryOpen(false)
		ui.show()
	world.SaveAllState()
	world.queue_free()
	await create_timer(0.4).timeout
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	for i in 900:
		await physics_frame
		if world.Player.Enable: break
	if get_nodes_in_group("storage_chests").size()!=8:
		return fail("Reload count failed")
	for stored in get_nodes_in_group("storage_chests"):
		if not stored.ChestKey in pins or not stored.global_position.is_equal_approx(pins[stored.ChestKey]):
			return fail("Reload transform failed")
		if stored.ChestKey == ids[5] and (stored.CountItem("Wood") != 35 or not stored.HasItemWithPrefix("CopperPickaxe", 1)):
			return fail("Slot or modifier lost")
	world.queue_free()
	await create_timer(0.3).timeout
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame
	print("Ray placement, targeted lid, separate slots, walk-away close and reload passed")
	quit()

func fail(message: String):
	push_error(message)
	quit(1)
