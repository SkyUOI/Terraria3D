extends SceneTree

# First-person rendered verification for ART-WEAPONS-TOOLS-3D-BATCH held voxel viewmodels.
func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player = world.Player
	for i in 900:
		await physics_frame
		if player.is_on_floor():
			break
	player.set_physics_process(false)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(540)
	world.WorldEvents.AutoWeatherEnabled = false
	if world.get("MainGameUi") != null:
		world.MainGameUi.hide()
	await create_timer(1.2).timeout
	var output := OS.get_environment("SCREENSHOT_DIR")
	for id in ["CopperPickaxe","TerraBlade","LastPrism"]:
		player.ClearMainInventory()
		player.GiveItem(id,1)
		player.SelectItemById(id)
		await create_timer(0.45).timeout
		await RenderingServer.frame_post_draw
		if not bool(player.HeldItemUsesVoxelModel):
			push_error("Held voxel model missing: "+id)
			quit(1)
			return
		root.get_texture().get_image().save_png(output.path_join("held_"+id+".png"))
	world.queue_free()
	await create_timer(0.3).timeout
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame
	print("Held item 3D showcase passed")
	quit()
