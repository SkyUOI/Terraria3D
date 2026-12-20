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
	camera.global_position = center+Vector3(1.4,2.4,7.6 if root.size.x!=1024 else 9.5)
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
	var ids = ["WoodenCrate","GoldenCrate","HallowedFishingCrate","FrozenCrate","JungleFishingCrateHard","OceanCrate","LavaCrateHard","OasisCrate"]
	for i in 8:
		player.GiveItem(ids[i],1)
		player.SelectItemById(ids[i])
		active.global_position = world.Terrain.to_global(Vector3(base)+Vector3(i*2+0.5,6,0.5))
		active.look_at(active.global_position+Vector3.DOWN,Vector3.FORWARD)
		player.UseSelectedItem()
		if get_nodes_in_group("fishing_crates").size()!=i+1 or player.CountInventoryItem(ids[i])!=0:
			return fail("Ray placement failed "+ids[i])
	player.GiveItem("CrimsonFishingCrate",1)
	player.SelectItemById("CrimsonFishingCrate")
	player.UseSelectedItem()
	if get_nodes_in_group("fishing_crates").size()!=9:
		return fail("Ray stacking failed")
	await create_timer(1).timeout
	await RenderingServer.frame_post_draw
	var output := OS.get_environment("SCREENSHOT_DIR")
	root.get_texture().get_image().save_png(output.path_join("placed.png"))
	player.GiveItem("CopperPickaxe",1)
	player.SelectItemById("CopperPickaxe")
	player.UseSelectedItem()
	await process_frame
	await process_frame
	if get_nodes_in_group("fishing_crates").size()!=8:
		return fail("Ray mining failed")
	var pins := {}
	for box in get_nodes_in_group("fishing_crates"):
		pins[box.FurnitureId] = box.global_position
	world.SaveAllState()
	world.queue_free()
	await create_timer(0.4).timeout
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	for i in 900:
		await physics_frame
		if world.Player.Enable: break
	if get_nodes_in_group("fishing_crates").size()!=8:
		return fail("Reload count failed")
	for box in get_nodes_in_group("fishing_crates"):
		if not box.FurnitureId in pins or not box.global_position.is_equal_approx(pins[box.FurnitureId]):
			return fail("Reload transform failed")
	world.queue_free()
	await create_timer(0.3).timeout
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame
	print("Ray placement, stacked crates and reload passed")
	quit()

func fail(message: String):
	push_error(message)
	quit(1)
