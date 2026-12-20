extends SceneTree

func _initialize():
	run.call_deferred()

func click(pos):
	for pressed in [true,false]:
		var event = InputEventMouseButton.new()
		event.position=pos
		event.button_index=MOUSE_BUTTON_RIGHT
		event.pressed=pressed
		Input.parse_input_event(event)
		await process_frame

func shot(name):
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(OS.get_environment("SCREENSHOT_DIR").path_join(name+".png"))

func run():
	if OS.get_environment("SCREENSHOT_DIR").is_empty():
		quit(1)
		return
	var scene=load("res://src/main.tscn")
	var world=scene.instantiate()
	root.add_child(world)
	current_scene=world
	var player=world.Player
	for i in 900:
		await physics_frame
		if player.is_on_floor():
			break
	player.set_physics_process(false)
	var base=Vector3i((player.global_position/0.5).floor())+Vector3i(0,32,-8)
	var center=Vector3(base)*0.5+Vector3(0.25,0,0.25)
	player.global_position=center+Vector3(0,0,5)
	var cam=Camera3D.new()
	world.add_child(cam)
	cam.global_position=center+Vector3(-0.45,1.4,3.9)
	cam.look_at(center+Vector3.UP*1.1)
	cam.make_current()
	world.DayCycleNode.TimeFrozen=true
	world.DayCycleNode.SetMinutes(0.0)
	for j in 3:
		var panel=MeshInstance3D.new()
		panel.mesh=BoxMesh.new()
		panel.mesh.size=Vector3(7,0.12,2) if j!=1 else Vector3(7,3,0.12)
		var mat=StandardMaterial3D.new()
		mat.albedo_color=Color("967358") if j!=1 else Color("7c7779")
		panel.material_override=mat
		world.add_child(panel)
		panel.global_position=center+[Vector3(0,-0.06,0),Vector3(0,1.5,-0.83),Vector3(0,2.56,0)][j]
	var ids=["GoldenLamp","ShadewoodChandelier","GoldenCandelabra","FrozenLantern","CactusLamp"]
	if OS.get_environment("GLASS_TEST")=="1":
		ids=["GlassLamp","ShadewoodChandelier","GlassCandelabra","GlassLantern","GlassCandle"]
	elif OS.get_environment("LIGHT_SET_TEST")=="1":
		ids=["SnowCandle","Jackelier","JellyfishCandle","StarinaBottle","MartianLamppost"]
	var fixtures=[]
	for i in ids.size():
		player.ClearMainInventory()
		player.GiveItem(ids[i],1)
		var pos=base+Vector3i(-4+2*i,4 if i%2 else 0,0)
		if not player.SelectItemById(ids[i]) or not player.PlaceSelectedBlockAt(pos):
			push_error(ids[i])
			quit(1)
			return
		fixtures.append(get_nodes_in_group("placed_lights").back())
	player.ClearMainInventory()
	Input.mouse_mode=Input.MOUSE_MODE_VISIBLE
	await shot("on")
	var target=fixtures[2].get_child(0)
	await click(cam.unproject_position(target.to_global(target.mesh.get_aabb().get_center())))
	if not fixtures[2].LightOff:
		push_error("Right click failed")
		quit(1)
		return
	for light in fixtures:
		light.SetLight(false)
	await shot("off")
	world.Wiring.PlaceWire(base)
	world.Wiring.AddDevice(base+Vector3i.RIGHT,"Switch")
	await click(cam.unproject_position(center+Vector3(0.5,0.125,0)))
	if fixtures[2].LightOff:
		push_error("Switch click failed")
		quit(1)
		return
	world.SaveAllState()
	world.queue_free()
	await create_timer(0.5).timeout
	world=scene.instantiate()
	root.add_child(world)
	current_scene=world
	await process_frame
	var restored=0
	for light in get_nodes_in_group("placed_lights"):
		if light.FurnitureId in ids:
			if light.LightOff != (light.FurnitureId!=ids[2]):
				push_error("State did not survive reload")
				quit(1)
				return
			restored+=1
	print("Click and switch passed, restored ",restored)
	world.queue_free()
	await create_timer(0.4).timeout
	quit(0 if restored==5 else 1)
