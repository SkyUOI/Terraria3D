extends SceneTree

# Rendered Vulkan showcase for NPC-REMAINING-12-STUBS-PARITY:
# Live AmbientCritter variants spawned through SpawnManager (real Hd2d sprites +
# Critter3dModel models): PenguinBlack 149, DuckWhite 364, Duck2 363,
# DuckWhite2 365 and Seagull2 603.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	if output.is_empty():
		output = ".godot/continuation/remaining_npc_stubs"
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(output))
	var world: Node = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	for _i in range(300):
		await physics_frame
		if player.is_on_floor(): break
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 200
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(640.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.set_physics_process(false)
	player.SetThirdPersonView(false)
	var ui := world.get_node_or_null("MainGameUI")
	if ui != null: ui.visible = false
	for group in ["npc", "enemy", "ambient_critters"]:
		for n in get_nodes_in_group(group):
			if is_instance_valid(n): n.queue_free()
	await process_frame
	await process_frame
	var cam := Camera3D.new()
	cam.fov = 50.0
	root.add_child(cam)
	cam.current = true
	var base: Vector3 = player.global_position + Vector3(0.0, 0.0, -5.5)
	var ids := ["PenguinBlack", "DuckWhite", "Duck2", "DuckWhite2", "Seagull2"]
	var spawned: Array = []
	for i in ids.size():
		var critter = world.SpawnManager.SpawnAmbientCritterForTest(
			str(ids[i]), base + Vector3((i - 2.0) * 1.15, 0.02, 0.0))
		if critter != null:
			critter.set_physics_process(false)
			spawned.append(critter)
	cam.look_at_from_position(base + Vector3(0.0, 2.0, 4.4), base + Vector3(0.0, 0.35, 0.0), Vector3.UP)
	for _i in range(6):
		await process_frame
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join("01_remaining_critter_variants.png"))
	print("Remaining NPC stubs showcase complete: spawned=%d types=%s" % [spawned.size(), ids])
	for critter in spawned:
		critter.queue_free()
	world.queue_free()
	await process_frame
	quit(0)
