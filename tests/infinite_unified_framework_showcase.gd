extends SceneTree

# Offscreen visual showcase for the Unified Bounded/Infinite World Framework:
# 1. Outer Infinite-world Dungeon (Region 1,0) with its own colonnade and independent Old Man.
# 2. Infinite-world Housing panel showing multiple distinct instances (Guide, Guide#2, Merchant, Merchant#2).
# Run via: bash scripts/capture-game.sh infinite_unified_1280x720 tests/infinite_unified_framework_showcase.gd 1280x720

func _initialize() -> void:
	call_deferred("_run")

func _write_wld(world_name: String, seed_val: int) -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/%s.wld" % world_name)
	var state_path := ProjectSettings.globalize_path("user://Worlds/%s/world_state.json" % world_name)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": world_name,
		"Seed": seed_val,
		"WorldSize": "Infinite",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"CreatedAt": "2026-12-30",
	}))
	f.close()

func _run() -> void:
	var out_dir := OS.get_environment("SCREENSHOT_DIR")
	if out_dir.is_empty():
		out_dir = ProjectSettings.globalize_path("res://.godot/continuation/infinite_unified_1280x720")
	DirAccess.make_dir_recursive_absolute(out_dir)

	_write_wld("InfiniteShowcase", 77777)
	var world: Node = load("res://src/main.tscn").instantiate()
	world.WorldName = "InfiniteShowcase"
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	for _i in range(400):
		await physics_frame
		if player.is_on_floor():
			break
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.get_node("SpawnManager/SpawnTimer").stop()

	# 1. Spawn multi-instance town NPCs (Guide#2, Merchant, Merchant#2, Nurse, Nurse#2) and open Housing page!
	world.SpawnTownNpcInstanceForTest("Guide", player.global_position + Vector3(2.2, 0.0, -1.8))
	world.SpawnTownNpcInstanceForTest("Merchant", player.global_position + Vector3(-2.5, 0.0, -1.8))
	world.SpawnTownNpcInstanceForTest("Merchant", player.global_position + Vector3(0.2, 0.0, -3.2))
	world.SpawnTownNpcInstanceForTest("Nurse", player.global_position + Vector3(-1.4, 0.0, -3.2))
	world.SpawnTownNpcInstanceForTest("Nurse", player.global_position + Vector3(3.2, 0.0, -3.0))
	for _i in range(15):
		await process_frame
	ui.ShowHousingPage()
	for _i in range(40):
		await process_frame
	await RenderingServer.frame_post_draw
	root.get_viewport().get_texture().get_image().save_png(out_dir.path_join("01_infinite_multi_npc_housing.png"))
	ui.SetPlayerInventoryOpen(false)

	# 2. Teleport to Outer Region (1,0) Dungeon, materialize it, and inspect the outer Dungeon + its own Old Man!
	var d1: Dictionary = world.GetRegionDungeonSiteForTest(1, 0)
	world.MaterializeRegionSitesForTest(1, 0)
	var d1_world: Vector3 = world.Terrain.to_global(Vector3(float(d1["x"]) - 7.0, float(d1["anchor_y"]) + 1.5, float(d1["z"]) + 0.5))
	player.set_physics_process(false)
	player.global_position = d1_world + Vector3(-5.0, 2.5, 4.0)
	var outer_oldman: Node3D = null
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.NpcId) == "OldMan@Dungeon:1,0":
			outer_oldman = npc
			break
	for _i in range(95):
		await process_frame
	var cam := Camera3D.new()
	world.add_child(cam)
	cam.fov = 60.0
	var target_pos: Vector3 = d1_world + Vector3(1.5, 0.8, 0.0)
	if outer_oldman != null and is_instance_valid(outer_oldman):
		target_pos = outer_oldman.global_position + Vector3(1.2, 0.7, 0.0)
	cam.global_position = target_pos + Vector3(-5.8, 2.6, 5.2)
	cam.look_at(target_pos)
	cam.make_current()
	for _i in range(15):
		await process_frame
	await RenderingServer.frame_post_draw
	root.get_viewport().get_texture().get_image().save_png(out_dir.path_join("02_infinite_outer_dungeon_oldman.png"))

	print("[Showcase] passed outer_dungeon=%s outer_oldman=%s pos=%s" % [
		str(d1), str(outer_oldman != null), str(outer_oldman.global_position if outer_oldman != null else Vector3.ZERO)])
	world.queue_free()
	for _i in range(10):
		await process_frame
	quit(0)
