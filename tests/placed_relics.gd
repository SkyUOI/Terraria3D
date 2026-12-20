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
	var base := Vector3i((player.global_position / 0.5).floor()) + Vector3i(0,27,-8)
	var center := Vector3(base)*0.5 + Vector3(0.25,0,0.25)
	player.global_position = center + Vector3(0,0,9)
	var active_camera = root.get_camera_3d()
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = center + Vector3(-0.55,1.9,5.1)
	camera.look_at(center+Vector3.UP*1.05)
	camera.make_current()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(540)
	var tool = world.Terrain.get_voxel_tool()
	for x in range(-8,9):
		for z in range(-2,3):
			tool.set_voxel(base+Vector3i(x,-1,z),world.GetBlockModel("Stone"))
	var stand := MeshInstance3D.new()
	var box := BoxMesh.new()
	box.size = Vector3(10,0.55,4)
	var mat := StandardMaterial3D.new()
	mat.albedo_color = Color("563e2c")
	box.material = mat
	stand.mesh = box
	world.add_child(stand)
	stand.global_position = center - Vector3.UP*0.27
	var ids := ["EyeofCthulhuMasterTrophy","MoonLordMasterTrophy","PumpkingMasterTrophy","DeerclopsMasterTrophy"]
	for i in ids.size():
		player.ClearMainInventory()
		player.GiveItem(ids[i],1)
		var cell = base + Vector3i(-6+i*4,0,0)
		if not player.SelectItemById(ids[i]):
			quit(1)
			return
		# Exercise the real hotbar ray against the supporting voxel.
		active_camera.global_position = world.Terrain.to_global(Vector3(cell) + Vector3(0.5, 5, 0.5))
		active_camera.look_at(active_camera.global_position + Vector3.DOWN, Vector3.FORWARD)
		player.UseSelectedItem()
		if player.CountInventoryItem(ids[i]) != 0 or get_nodes_in_group("placed_moon_boss_trophy").size() != i+1:
			push_error(ids[i])
			quit(1)
			return
	var output := OS.get_environment("SCREENSHOT_DIR")
	await create_timer(1).timeout
	var sparks := 0
	for item in get_nodes_in_group("placed_moon_boss_trophy"):
		for part in item.get_children():
			if part is Sprite3D and part.visible:
				sparks += 1
	print("Visible glints ",sparks)
	if sparks == 0:
		quit(1)
		return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join("day.png"))
	camera.global_position = center + Vector3(3,2.6,6.2)
	camera.look_at(center + Vector3.UP*1.05)
	await create_timer(2.5).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join("angle.png"))
	if OS.get_environment("T3_RELIC_VIDEO") == "1":
		camera.global_position = center + Vector3(-0.55,1.9,5.1)
		camera.look_at(center + Vector3.UP*1.05)
		for node in get_nodes_in_group("placed_moon_boss_trophy"):
			node.set_process(false)
		for i in 120:
			for node in get_nodes_in_group("placed_moon_boss_trophy"):
				node._process(1.0/24)
			await RenderingServer.frame_post_draw
			root.get_texture().get_image().save_png(output.path_join("frame%03d.png"%i))
	world.SaveAllState()
	world.queue_free()
	await create_timer(0.3).timeout
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	if get_nodes_in_group("placed_moon_boss_trophy").size() != 4:
		push_error("Relic reload failed")
		quit(1)
		return
	world.queue_free()
	await create_timer(0.3).timeout
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame
	print("Relic placement, dust and reload passed")
	quit()
