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
	player.global_position = center + Vector3(0,0,4)
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = center + Vector3(-0.6,2.0,4.5)
	camera.look_at(center+Vector3.UP*0.5)
	camera.make_current()
	var floor_mesh := MeshInstance3D.new()
	var box := BoxMesh.new()
	box.size = Vector3(8.5,0.15,3.5)
	var mat := StandardMaterial3D.new()
	mat.albedo_color = Color("836344")
	box.material = mat
	floor_mesh.mesh = box
	world.add_child(floor_mesh)
	floor_mesh.global_position = center - Vector3.UP*0.075
	var body = StaticBody3D.new()
	var collider = CollisionShape3D.new()
	collider.shape = BoxShape3D.new()
	collider.shape.size = box.size
	body.add_child(collider)
	floor_mesh.add_child(body)
	var light := OmniLight3D.new()
	world.add_child(light)
	light.global_position = center + Vector3(0,3,2)
	light.light_energy = 3
	var ids := ["MusicBoxOverworldDay","MusicBoxSnow","MusicBoxPlantera","MusicBoxRainbowBoulder"]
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
	var target = get_nodes_in_group("placed_furniture").back()
	var visual = target.get_child(0)
	var point = camera.unproject_position(visual.to_global(visual.mesh.get_aabb().get_center()))
	if not player.TryToggleFixture(point) or not target.MusicPlaying or not player.TryToggleFixture(point) or target.MusicPlaying:
		push_error("Music box click")
		quit(1)
		return
	var switch_pos = base + Vector3i(-7,0,0)
	world.Wiring.AddDevice(switch_pos,"Switch")
	for x in range(-6,6):
		world.Wiring.PlaceWire(base+Vector3i(x,0,0))
	if world.Wiring.TriggerAt(switch_pos) != 4:
		push_error("Music box pulse")
		quit(1)
		return
	await create_timer(0.65).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(OS.get_environment("SCREENSHOT_DIR").path_join("pulse.png"))
	var cycle = world.DayCycleNode
	var audio = cycle.get_child(cycle.get_child_count()-1)
	if cycle.ActiveBoxCue != 103 or not audio.playing or audio.get_playback_position() <= 0:
		push_error("Incorrect or stalled music")
		quit(1)
		return
	print("Cue ",cycle.ActiveBoxCue," playing ",audio.get_playback_position())
	world.SaveAllState()
	world.queue_free()
	await create_timer(0.3).timeout
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	if get_nodes_in_group("playing_music_boxes").size() != 4:
		push_error("Music boxes not restored")
		quit(1)
		return
	print("Music box placement, wiring, playback and reload passed")
	if OS.get_environment("T3_ALL_MUSIC") == "1":
		if not await check_all_tracks(world):
			push_error("Music collection playback failed")
			quit(1)
			return
	world.queue_free()
	await create_timer(0.3).timeout
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame
	quit()

# Optional full playback sweep, exclusively in the disposable test world.
func check_all_tracks(world) -> bool:
	for node in get_nodes_in_group("playing_music_boxes"):
		node.SetMusicPlaying(false)
	var player = world.Player
	player.set_physics_process(false)
	var cycle = world.DayCycleNode
	cycle.set_process(false)
	var cell = Vector3i((player.global_position / 0.5).floor()) + Vector3i.UP * 8
	var seen := {}
	for file in ResourceLoader.list_directory("res://src/furniture/placed/"):
		if not file.begins_with("MusicBox") or not file.ends_with(".res"):
			continue
		var id = file.get_basename()
		player.ClearMainInventory()
		player.GiveItem(id,1)
		if not player.SelectItemById(id) or not player.PlaceSelectedBlockAt(cell):
			push_error(id)
			return false
		var box = get_nodes_in_group("placed_furniture").back()
		var cue = box.MusicCue
		if seen.has(cue):
			return false
		seen[cue] = true
		box.ToggleFixture()
		cycle._process(6.0)
		await create_timer(0.12).timeout
		var count := 0
		for channel in cycle.get_children():
			if channel.playing:
				count += 1
				if channel.get_playback_position() <= 0 or not channel.stream.loop or channel.volume_linear <= 0:
					push_error("Stalled track " + id)
					return false
		if count != int(cue != 0) or (cue != 0 and cycle.ActiveBoxCue != cue):
			push_error("Unexpected playback " + id)
			return false
		box.free()
	print("Music sweep passed for ",seen.size()," boxes")
	return seen.size() == 101
