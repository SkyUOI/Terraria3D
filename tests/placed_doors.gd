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
	var center: Vector3 = world.Terrain.to_global(Vector3(base)+Vector3(8,1.5,0.5))
	player.global_position = center+Vector3.BACK*8
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(540)
	world.WorldEvents.AutoWeatherEnabled = false
	var active = root.get_camera_3d()
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = center+Vector3(0.8,1.0,4.5 if root.size.x!=1024 else 5.5)
	camera.look_at(center)
	camera.make_current()
	await create_timer(3).timeout
	player.ClearMainInventory()
	var ids = ["EbonwoodDoor","FleshDoor","GoldenDoor","GlassDoor","PumpkinDoor","FrozenDoor","CrystalDoor","WaterDoor"]
	player.GiveItem("StoneBlock", 48)
	player.SelectItemById("StoneBlock")
	for x in 16:
		for y in [-1,3]:
			if not player.PlaceSelectedBlockAt(base + Vector3i(x,y,0)):
				return fail("Door frame failed")
	await create_timer(1.5).timeout
	player.global_position = center + Vector3.BACK * 3
	for i in 8:
		player.GiveItem(ids[i],1)
		player.SelectItemById(ids[i])
		var target: Vector3 = world.Terrain.to_global(Vector3(base) + Vector3(i*2+0.5,0,0.5))
		active.global_position = target + Vector3(0,0.8,1.9)
		active.look_at(target)
		player.UseSelectedItem()
		if get_nodes_in_group("placed_doors").size()!=i+1 or player.CountInventoryItem(ids[i])!=0:
			return fail("Ray placement failed " + ids[i])
	var output := OS.get_environment("SCREENSHOT_DIR")
	await create_timer(1.0).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join("closed.png"))
	var doors = get_nodes_in_group("placed_doors")
	var tool = world.Terrain.get_voxel_tool()
	var hinge = doors[3].get_child(0)
	var space = player.get_world_3d().direct_space_state
	var latch: Vector3 = doors[3].global_position + Vector3(0.5, 0.75, 0)
	var crossing = PhysicsRayQueryParameters3D.create(latch + Vector3.BACK, latch + Vector3.FORWARD)
	await physics_frame
	if space.intersect_ray(crossing).get("collider") != hinge:
		return fail("Closed door has no collider")
	# Block both swing sides: the door tries the preferred side, then the opposite.
	var blocked_back: Vector3i = doors[3].VoxelPos + Vector3i.BACK
	var blocked_front: Vector3i = doors[3].VoxelPos + Vector3i.FORWARD
	tool.set_voxel(blocked_back, world.GetBlockModel("Stone"))
	tool.set_voxel(blocked_front, world.GetBlockModel("Stone"))
	var point = camera.unproject_position(doors[3].global_position + Vector3(0.25,0.85,0))
	player.TryToggleFixture(point)
	if doors[3].IsOpen: return fail("Swung through an obstruction")
	tool.set_voxel(blocked_back, 0)
	tool.set_voxel(blocked_front, 0)
	for i in [1,3,5]:
		point = camera.unproject_position(doors[i].global_position + Vector3(0.25,0.85,0))
		if not player.TryToggleFixture(point) or not doors[i].IsOpen:
			return fail("Opening failed " + ids[i])
	await create_timer(0.3).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join("opened.png"))
	await physics_frame
	if not space.intersect_ray(crossing).is_empty():
		return fail("Open doorway is obstructed")
	# The player is on the +Z side, so the door opens away toward -Z.
	if int(doors[3].OpenDirection) != -1: return fail("Door did not swing away toward -Z")
	# The open leaf parks perpendicular just outside the -X jamb, clear of the doorway.
	var swept: Vector3 = doors[3].global_position + Vector3(0, 0.75, -0.5)
	var across = PhysicsRayQueryParameters3D.create(swept + Vector3.RIGHT * 0.05, swept + Vector3.LEFT * 1.0)
	if space.intersect_ray(across).get("collider") != hinge:
		return fail("Open door collider did not rotate outside the doorway")
	var pivot = doors[3].get_child(0)
	if not player.TryToggleFixture(camera.unproject_position(pivot.get_child(0).global_position + Vector3.UP * 0.7)) or doors[3].IsOpen:
		return fail("Closing failed")
	var pins := {}
	for door in doors:
		pins[door.FurnitureId] = door.get_child(0).global_transform
	world.SaveAllState()
	world.queue_free()
	await create_timer(0.4).timeout
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	for i in 900:
		await physics_frame
		if world.Player.Enable: break
	await process_frame
	if get_nodes_in_group("placed_doors").size()!=8:
		return fail("Reload count failed")
	for stored in get_nodes_in_group("placed_doors"):
		if not stored.FurnitureId in pins or not stored.get_child(0).global_transform.is_equal_approx(pins[stored.FurnitureId]):
			return fail("Reload hinge failed " + stored.FurnitureId)
	world.queue_free()
	await create_timer(0.3).timeout
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame
	print("Door placement, blocked swing, rotated collider, opening, closing and reload passed")
	quit()

func fail(message: String):
	push_error(message)
	quit(1)
