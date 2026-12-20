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
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())+Vector3i(-8,24,-5)
	var center: Vector3 = world.Terrain.to_global(Vector3(base)+Vector3(7.5,1,0.5))
	player.global_position = center+Vector3.BACK*8
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(540)
	world.WorldEvents.AutoWeatherEnabled = false
	var active = root.get_camera_3d()
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = center+Vector3(1.0,1.8,4.5 if root.size.x!=1024 else 5.1)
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
	# Allow the terrain worker to rebuild the support mesh before capturing.
	await create_timer(8.5).timeout
	var ids = OS.get_environment("ART_MODELS").split(",",false)
	if ids.is_empty():
		ids = PackedStringArray(["GlassPiano","PalmWoodPiano","MartianPiano","StardustPiano","BoulderPiano"])
	var anchors = OS.get_environment("ART_ANCHORS").split(",",false)
	for i in ids.size():
		player.GiveItem(ids[i],1)
		player.SelectItemById(ids[i])
		active.global_position = world.Terrain.to_global(Vector3(base)+Vector3((int(anchors[i]) if anchors.size() else i*3+1)+0.5,6,0.5))
		active.look_at(active.global_position+Vector3.DOWN,Vector3.FORWARD)
		player.UseSelectedItem()
		if get_nodes_in_group("floor_models").size()!=i+1 or player.CountInventoryItem(ids[i])!=0:
			return fail("Ray placement failed "+ids[i])
	active.global_position = player.global_position
	var boxes = get_nodes_in_group("floor_models")
	var pins := {}
	for item in boxes:
		pins[item.FurnitureId] = item.global_position
	var output := OS.get_environment("SCREENSHOT_DIR")
	world.MainGameUi.hide() # Keep tall models clear of the corner minimap.
	await create_timer(0.4).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join("placed.png"))
	camera.global_position = center + Vector3(-3.8, 2.2, 4.2)
	camera.look_at(center)
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join("angle.png"))
	world.SaveAllState()
	world.queue_free()
	await create_timer(0.4).timeout
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	for i in 900:
		await physics_frame
		if world.Player.Enable: break
	if get_nodes_in_group("floor_models").size()!=ids.size():
		return fail("Reload count failed")
	for stored in get_nodes_in_group("floor_models"):
		if not stored.FurnitureId in pins or not stored.global_position.is_equal_approx(pins[stored.FurnitureId]):
			return fail("Reload transform failed")
	world.queue_free()
	await create_timer(0.3).timeout
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame
	print("Ray placement and model reload passed")
	quit()

func fail(message: String):
	push_error(message)
	quit(1)
