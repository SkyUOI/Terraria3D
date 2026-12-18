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
	var base := Vector3i((player.global_position / 0.5).floor()) + Vector3i(0,30,-8)
	var center := Vector3(base)*0.5 + Vector3(0.25,0,0.25)
	player.global_position = center + Vector3(0,0,9)
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = center + Vector3(-1.5,2.2,4.7)
	camera.look_at(center+Vector3.UP*0.45)
	camera.make_current()
	var floor_mesh := MeshInstance3D.new()
	var box := BoxMesh.new()
	box.size = Vector3(8.5,0.15,2)
	var mat := StandardMaterial3D.new()
	mat.albedo_color = Color("836344")
	box.material = mat
	floor_mesh.mesh = box
	world.add_child(floor_mesh)
	floor_mesh.global_position = center - Vector3.UP*0.075
	var light := OmniLight3D.new()
	world.add_child(light)
	light.global_position = center + Vector3(0,3,2)
	light.light_energy = 3
	var ids := ["EbonwoodWorkBench","GoldenWorkbench","ToiletEbonyWood","SolarToilet"]
	for i in ids.size():
		player.ClearMainInventory()
		player.GiveItem(ids[i],1)
		if not player.SelectItemById(ids[i]) or not player.PlaceSelectedBlockAt(base+Vector3i([-5,-2,2,5][i],0,0)):
			push_error(ids[i])
			quit(1)
			return
	await create_timer(0.4).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(OS.get_environment("SCREENSHOT_DIR").path_join("placed.png"))
	print("Furniture placement passed")
	world.queue_free()
	await create_timer(0.3).timeout
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame
	quit()
