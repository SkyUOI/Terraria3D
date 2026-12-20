extends SceneTree

func _initialize():
	run.call_deferred()

func right_click(point: Vector2):
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	for pressed in [true,false]:
		var event := InputEventMouseButton.new()
		event.position = point
		event.global_position = point
		event.button_index = MOUSE_BUTTON_RIGHT
		event.pressed = pressed
		root.push_input(event,true)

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
	var rows := 5
	var offsets := [Vector3i(-5,0,0),Vector3i(-2,0,0),Vector3i(1,0,0),Vector3i(4,0,0)]
	var anchors: Array[Vector3i] = []
	for offset in offsets:
		anchors.append(base+across*offset.x+Vector3i.UP*offset.y)
	var center := Vector3(base)*0.5 + Vector3(0.25,0,0.25)
	player.global_position = center + rotation * Vector3(0,0,9)
	var active_camera = root.get_camera_3d()
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = center + rotation * Vector3(-0.25,0.4,4.3)
	camera.look_at(center+rotation * Vector3(-0.25,0.25,0))
	camera.make_current()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(540)
	player.ClearMainInventory()
	player.GiveItem("StoneBlock",14*rows)
	player.SelectItemById("StoneBlock")
	for x in range(-7,7):
		for y in range(-2,3):
			var backing := base + across*x + Vector3i.UP*y
			player.PlaceSelectedBlockAt(backing)
	for x in range(-7,7):
		var wall := "StoneWall" if x>=0 else "WoodWall"
		player.GiveItem(wall,rows)
		player.SelectItemById(wall)
		for y in range(-2,3):
			var backing := base + across*x + Vector3i.UP*y
			active_camera.global_position = world.Terrain.to_global(Vector3(backing)+Vector3.ONE*0.5+Vector3(normal)*4.5)
			active_camera.look_at(active_camera.global_position-Vector3(normal))
			player.UseSelectedItem()
			if not world.Walls.HasWall(backing,normal):
				push_error("Could not place "+wall)
				quit(1)
				return
	var ids := ["GemLockRuby","GemLockSapphire","GemLockEmerald","Catacomb"]
	var gems := ["LargeRuby","LargeSapphire","LargeEmerald"]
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
		saved[mounted.VoxelPos] = mounted.StyleIndex
	print("Mounted styles ",saved)
	var output := OS.get_environment("SCREENSHOT_DIR")
	await create_timer(1).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join("day.png"))
	player.global_position = center + rotation * Vector3(0,0,4)
	player.visible = false
	var wire := anchors[1]+normal+Vector3i.UP
	var device := wire+Vector3i.UP
	player.GiveItem("Wire",1)
	player.SelectItemById("Wire")
	active_camera.global_position = world.Terrain.to_global(Vector3(wire)+Vector3.ONE*0.5+Vector3(normal)*4.5)
	active_camera.look_at(active_camera.global_position-Vector3(normal))
	player.UseSelectedItem()
	if world.Wiring.WireCount!=1 or player.CountInventoryItem("Wire")!=0:
		push_error("Wire placement failed")
		quit(1)
		return
	world.Wiring.AddDevice(device,"Switch")
	for i in range(3):
		player.GiveItem(gems[i],1)
		var socket = get_nodes_in_group("placed_moon_boss_trophy")[i]
		var point := camera.unproject_position(socket.global_position)
		right_click(point)
		if not socket.GemInserted or player.CountInventoryItem(gems[i])!=0:
			push_error("Insert failed "+str([i,point,player.Enable]))
			quit(1)
			return
	if not world.Wiring.GetDeviceStateAt(device) or world.Wiring.TriggeredCount!=1:
		push_error("Switch did not receive exactly one pulse")
		quit(1)
		return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join("filled.png"))
	camera.global_position = center + rotation * Vector3(3.5,1.55,3.3)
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
		if trophy.Kind=="GemLock" and (not trophy.GemInserted or trophy.get_child(0).mesh.resource_name!=trophy.ItemId+"_1"):
			push_error("Gem lost on reload")
			quit(1)
			return
	if not world.Wiring.GetDeviceStateAt(device) or world.Wiring.TriggeredCount!=0:
		push_error("Unexpected pulse on load")
		quit(1)
		return
	player = world.Player
	for i in 900:
		await physics_frame
		if player.Enable and world.GetVoxelModel(anchors[3]) != 0 and world.GetVoxelModel(anchors[1]+across) != 0:
			break
	player.ClearMainInventory()
	player.global_position = center + rotation * Vector3(0,0,4)
	active_camera = root.get_camera_3d()
	active_camera.global_position = world.Terrain.to_global(Vector3(anchors[1]+across)+Vector3.ONE*0.5+Vector3(normal)*4.5)
	active_camera.look_at(active_camera.global_position-Vector3(normal))
	right_click(Vector2(root.size)*0.5)
	if world.Wiring.GetDeviceStateAt(device) or world.Wiring.TriggeredCount!=1:
		push_error("Eject failed "+str([player.Enable,world.Wiring.TriggeredCount,active_camera.global_position]))
		quit(1)
		return
	var drop = get_nodes_in_group("dropped_item").back()
	var found_mesh := false
	for child in drop.get_children():
		if child is MeshInstance3D and child.mesh is ArrayMesh and child.mesh.resource_name==drop.ItemId:
			found_mesh = true
	if drop.ItemId!="LargeSapphire" or not found_mesh:
		push_error("Expected a 3D sapphire drop")
		quit(1)
		return
	print("Gem insert, circuit, reload and eject passed")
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
	var corner := anchors[2] + (across + Vector3i.UP)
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
