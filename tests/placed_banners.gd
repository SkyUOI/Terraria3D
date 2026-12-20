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
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())+Vector3i(0,40,-6)
	var center: Vector3 = world.Terrain.to_global(Vector3(base)+Vector3(0.5,-1,0.5))
	player.global_position = center+Vector3.BACK*8
	var active = root.get_camera_3d()
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = center+Vector3(0,0,3.65 if root.size.x!=1024 else 4.3)
	camera.look_at(center)
	camera.make_current()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(540)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetWindForTest(0,0)
	await create_timer(4.0).timeout
	player.ClearMainInventory()
	for x in range(-7,8):
		var support := "StoneBlock" if x<0 else "WoodPlatform"
		player.GiveItem(support,1)
		if not player.SelectItemById(support) or not player.PlaceSelectedBlockAt(base+Vector3i.RIGHT*x):
			push_error("Support "+support)
			quit(1)
			return
	await create_timer(2.5).timeout
	var ids := ["RedBanner","SunBanner","RustedCompanyStandard","DiabolicSigil","WorldBanner","HellboundBanner","LavaEruptsBanner"]
	var pins := {}
	for i in ids.size():
		var support := base+Vector3i.RIGHT*(i*2-6)
		player.GiveItem(ids[i],1)
		player.SelectItemById(ids[i])
		active.global_position = world.Terrain.to_global(Vector3(support)+Vector3(0.5,-5,0.5))
		active.look_at(active.global_position+Vector3.UP,Vector3.FORWARD)
		player.UseSelectedItem()
		if get_nodes_in_group("hanging_banners").size()!=i+1:
			push_error("Ray failed "+ids[i])
			quit(1)
			return
		var flag = get_nodes_in_group("hanging_banners").back()
		pins[flag.FurnitureId] = flag.global_position
	var output := OS.get_environment("SCREENSHOT_DIR")
	await create_timer(3).timeout
	if OS.get_environment("T3_WIND_CLIP")=="1":
		Engine.max_fps = 24
		for frame in range(144):
			var speed := 0.8*sin(TAU*frame/144.0)
			world.WorldEvents.SetWindForTest(speed,speed)
			await process_frame
			await RenderingServer.frame_post_draw
			root.get_texture().get_image().save_jpg(output.path_join("flag%03d.jpg"%frame),0.96)
		Engine.max_fps = 60
	for wind in [0.0,0.8,-0.8]:
		world.WorldEvents.SetWindForTest(wind,wind)
		await create_timer(0.35).timeout
		await RenderingServer.frame_post_draw
		var values := []
		for flag in get_nodes_in_group("hanging_banners"):
			values.append(flag.BannerWind)
			if not flag.global_position.is_equal_approx(pins[flag.FurnitureId]) or sign(flag.BannerWind)!=sign(wind):
				push_error("Unexpected wind "+str(values))
				quit(1)
				return
		print("wind ",wind," values ",values)
		root.get_texture().get_image().save_png(output.path_join("calm.png" if wind==0 else "right.png" if wind>0 else "left.png"))
	camera.global_position = center+Vector3(3.0,0.15,3.8)
	camera.look_at(center)
	await create_timer(0.5).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join("angle.png"))
	world.SaveAllState()
	world.queue_free()
	await create_timer(0.3).timeout
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.Player
	for i in 900:
		await physics_frame
		if player.Enable and world.GetVoxelModel(base)!=0:
			break
	var flags := get_nodes_in_group("hanging_banners")
	if flags.size()!=ids.size():
		push_error("Banner reload count")
		quit(1)
		return
	for flag in flags:
		if not flag.global_position.is_equal_approx(pins[flag.FurnitureId]):
			push_error("Banner pin lost")
			quit(1)
			return
	active = root.get_camera_3d()
	active.global_position = center+Vector3.BACK*3
	active.look_at(center)
	player.ClearMainInventory()
	player.GiveItem("CopperPickaxe",1)
	player.SelectItemById("CopperPickaxe")
	var blocker := base + Vector3i.DOWN + Vector3i.BACK*2
	var tool = world.Terrain.get_voxel_tool()
	tool.set_voxel(blocker,world.GetBlockModel("Stone"))
	active.global_position.y += 0.25
	player.UseSelectedItem()
	if flags[3].is_queued_for_deletion():
		push_error("Mined through a solid voxel")
		quit(1)
		return
	tool.set_voxel(blocker,0)
	player.UseSelectedItem()
	await process_frame
	await process_frame
	if get_nodes_in_group("hanging_banners").size()!=6 or world.GetVoxelModel(base)==0:
		push_error("Pickaxe removal "+str([get_nodes_in_group("hanging_banners").size(),world.GetVoxelModel(base)]))
		world.queue_free()
		await create_timer(0.3).timeout
		quit(1)
		return
	player.MineVoxelAt(base+Vector3i.RIGHT*2,false)
	await process_frame
	await process_frame
	if get_nodes_in_group("hanging_banners").size()!=5:
		push_error("Unsupported flag")
		quit(1)
		return
	world.queue_free()
	await create_timer(0.3).timeout
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame
	print("Banner ray, wind, reload, pickaxe and support removal passed")
	quit()
