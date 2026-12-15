extends SceneTree

func _initialize():
	call_deferred("check_cycle")

func check_cycle():
	var world = load("res://src/main.tscn").instantiate()
	world.get_node("Player/VoxelViewer").requires_visuals = false
	world.get_node("Player/VoxelViewer").requires_collisions = false
	root.add_child(world)
	var clock = world.get_node("DayCycle")
	var sky = world.get_node("WorldEnvironment").environment.sky.sky_material
	var day = sky.sky_top_color
	clock.set_process(false)
	clock._process(675.0) # 08:15 to 19:30
	clock._process(60.0)
	if sky.sky_top_color.v >= day.v or not music_matches(clock, 1):
		push_error("Expected night after sunset")
		quit(1)
		return
	await create_timer(0.1).timeout
	clock._process(705.0) # Return to 08:15 after midnight
	if not sky.sky_top_color.is_equal_approx(day) or not music_matches(clock, 0):
		push_error("Sky did not return to daylight")
		quit(1)
		return
	# The audio thread releases a stopped stream on its next mix.
	await create_timer(0.1).timeout
	world.queue_free()
	await create_timer(0.2).timeout
	print("Day cycle passed")
	quit()

func music_matches(clock, index):
	if not (ResourceLoader.exists("res://resources/music/01 Overworld Night.ogg") and
			ResourceLoader.exists("res://resources/music/03 Overworld Day.ogg")):
		return true
	return clock.get_child_count() == 2 and clock.get_child(index).playing and not clock.get_child(1 - index).playing
