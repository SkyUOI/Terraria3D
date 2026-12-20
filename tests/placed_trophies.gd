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
	var resolution := OS.get_environment("T3_CAPTURE_SIZE")
	if not resolution.is_empty():
		var size := resolution.split("x")
		root.borderless = true
		root.size = Vector2i(int(size[0]),int(size[1]))
		await process_frame
		await process_frame
	var base := Vector3i((player.global_position / 0.5).floor()) + Vector3i(0,27,-8)
	var normal := Vector3i.BACK
	match root.size.x:
		1536: normal = Vector3i.LEFT
		1024: normal = Vector3i.FORWARD
		1440: normal = Vector3i.RIGHT
	var across := Vector3i(normal.z,0,-normal.x)
	var rotation := Basis(Vector3.UP,atan2(normal.x,normal.z))
	print("Wall normal ",normal," viewport ",root.size)
	var wide := OS.get_environment("T3_LARGE_ART")=="1"
	var rows := 10 if wide else 5
	var offsets := [Vector3i(-4,1,0),Vector3i(2,1,0),Vector3i(-4,-3,0),Vector3i(2,-3,0)] if wide else [Vector3i(-5,0,0),Vector3i(-2,0,0),Vector3i(1,0,0),Vector3i(4,0,0)]
	var anchors: Array[Vector3i] = []
	for offset in offsets:
		anchors.append(base+across*offset.x+Vector3i.UP*offset.y)
	var center := Vector3(base)*0.5 + Vector3(0.25,0,0.25)
	player.global_position = center + rotation * Vector3(0,0,9)
	var active_camera = root.get_camera_3d()
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = center + rotation * Vector3(-0.25,0.4,4.9 if wide else 4.3)
	camera.look_at(center+rotation * Vector3(-0.25,0 if wide else 0.25,0))
	camera.make_current()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(540)
	player.ClearMainInventory()
	player.GiveItem("StoneBlock",14*rows)
	player.SelectItemById("StoneBlock")
	for x in range(-7,7):
		for y in range(-5 if wide else -2,5 if wide else 3):
			var backing := base + across*x + Vector3i.UP*y
			player.PlaceSelectedBlockAt(backing)
	for x in range(-7,7):
		var wall := "StoneWall" if x>=0 else "WoodWall"
		player.GiveItem(wall,rows)
		player.SelectItemById(wall)
		for y in range(-5 if wide else -2,5 if wide else 3):
			var backing := base + across*x + Vector3i.UP*y
			active_camera.global_position = world.Terrain.to_global(Vector3(backing)+Vector3.ONE*0.5+Vector3(normal)*4.5)
			active_camera.look_at(active_camera.global_position-Vector3(normal))
			player.UseSelectedItem()
			if not world.Walls.HasWall(backing,normal):
				push_error("Could not place "+wall)
				quit(1)
				return
	var ids := ["EyeofCthulhuTrophy","PumpkingTrophy","SwordfishTrophy","DeerclopsTrophy"]
	if OS.get_environment("T3_PAINTINGS") == "1":
		ids = ["Sunflowers","OminousPresence","DarkSideHallow","BennyWarhol"]
	if OS.get_environment("T3_WALL_DECOR") == "1":
		ids = ["WallSkeleton","SwordRack","LifePreserver","SunOrnament"]
	var rect := OS.get_environment("T3_RECT_ART") == "1"
	var growth := rect and root.size.x==1536
	if rect:
		ids = ["Waldo","FirstEncounter","StrangeGrowth","BloodyGoblet"]
	if growth:
		ids.fill("StrangeGrowth")
	if wide:
		ids = ["StarryNight","TigerSkin","PrehistoryPreserved","GreatWave"]
	var saved := {}
	for i in ids.size():
		player.ClearMainInventory()
		player.GiveItem(ids[i],1)
		var cell = anchors[i]
		if not player.SelectItemById(ids[i]):
			quit(1)
			return
		# Exercise the real hotbar ray against the supporting voxel.
		active_camera.global_position = world.Terrain.to_global(Vector3(cell) + Vector3.ONE*0.5 + Vector3(normal)*4.5)
		active_camera.look_at(active_camera.global_position - Vector3(normal))
		player.UseSelectedItem()
		if player.CountInventoryItem(ids[i]) != 0 or get_nodes_in_group("placed_moon_boss_trophy").size() != i+1:
			push_error(ids[i])
			quit(1)
			return
		var mounted = get_nodes_in_group("placed_moon_boss_trophy").back()
		# For the four-variant contact sheet only, reroll duplicates by placing again.
		if growth:
			for attempt in 128:
				if mounted.StyleIndex not in saved.values():
					break
				mounted.free()
				player.GiveItem(ids[i],1)
				player.SelectItemById(ids[i])
				player.UseSelectedItem()
				mounted = get_nodes_in_group("placed_moon_boss_trophy").back()
			if mounted.StyleIndex in saved.values():
				quit(1)
				return
		saved[mounted.VoxelPos] = mounted.StyleIndex
	print("Mounted styles ",saved)
	var output := OS.get_environment("SCREENSHOT_DIR")
	await create_timer(1).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join("day.png"))
	camera.global_position = center + rotation * Vector3(3.5,1.55,5.0 if wide else 3.3)
	camera.look_at(center + rotation * Vector3(0.35,0.25,0))
	await create_timer(2.5).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join("angle.png"))
	world.SaveAllState()
	world.queue_free()
	await create_timer(0.3).timeout
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	if get_nodes_in_group("placed_moon_boss_trophy").size() != 4:
		push_error("Trophy reload failed")
		quit(1)
		return
	for trophy in get_nodes_in_group("placed_moon_boss_trophy"):
		if saved.get(trophy.VoxelPos) != trophy.StyleIndex or trophy.ItemId not in ids or trophy.WallNormal != normal or not world.Walls.HasWall(trophy.VoxelPos-normal,normal):
			push_error("Mount lost on reload")
			quit(1)
			return
	player = world.Player
	for i in 900:
		await physics_frame
		if world.GetVoxelModel(anchors[3]) != 0:
			break
	player.ClearMainInventory()
	player.GiveItem("CopperPickaxe",1)
	player.SelectItemById("CopperPickaxe")
	active_camera = root.get_camera_3d()
	active_camera.global_position = world.Terrain.to_global(Vector3(anchors[3])+Vector3.ONE*0.5+Vector3(normal)*4.5)
	active_camera.look_at(active_camera.global_position-Vector3(normal))
	player.UseSelectedItem()
	await process_frame
	await process_frame
	if get_nodes_in_group("placed_moon_boss_trophy").size()!=3 or not world.Walls.HasWall(anchors[3],normal):
		push_error("Pickaxe removal failed")
		quit(1)
		return
	player.ClearMainInventory()
	player.GiveItem("WoodenHammer",1)
	player.SelectItemById("WoodenHammer")
	var corner := anchors[2] + (across*3 + Vector3i.UP*2 if wide else across + Vector3i.UP)
	active_camera.global_position = world.Terrain.to_global(Vector3(corner)+Vector3.ONE*0.5+Vector3(normal)*4.5)
	active_camera.look_at(active_camera.global_position-Vector3(normal))
	player.UseSelectedItem()
	await process_frame
	await process_frame
	if world.Walls.HasWall(corner,normal) or get_nodes_in_group("placed_moon_boss_trophy").size()!=2:
		push_error("Hammer did not detach the overlapping trophy")
		quit(1)
		return
	var backing := anchors[1]
	player.MineVoxelAt(backing,false)
	await process_frame
	await process_frame
	if world.Walls.HasWall(backing,normal) or get_nodes_in_group("placed_moon_boss_trophy").size()!=1:
		push_error("Mining left unsupported wall decoration")
		quit(1)
		return
	world.queue_free()
	await create_timer(0.3).timeout
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame
	print("Wall and decoration placement, reload, pickaxe, hammer and support removal passed")
	quit()
