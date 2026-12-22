extends SceneTree

# Rendered Vulkan showcase for COMBAT-MOUNTS-MINECARTS-HOOKS:
# 01: voxel minecart rails (track / booster / pressure masks) with generic Minecart
# 02-06: Slime, Bee, Unicorn, UFO and Witch Broom 3D mounts with authentic sheets
# 07: multi-hook chains latched to two stone pillars while pulling the player.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless": return
	for _i in range(4): await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func mount_item(player: CharacterBody3D, item_id: String) -> void:
	if bool(player.SpecialEquip.IsMounted):
		player.ToggleMount()
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	player.SelectItemById(item_id)
	player.ToggleMount()

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor(): break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
			if npc.has_node("Ai"): npc.get_node("Ai").set_physics_process(false)
			npc.collision_layer = 0
			npc.collision_mask = 0
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy): enemy.queue_free()
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var p_local: Vector3 = terrain.to_local(player.global_position)
	var x0 := int(floor(p_local.x))
	var z0 := int(floor(p_local.z))
	var stage_y := int(floor(p_local.y)) + 30
	var rail_y := stage_y + 1
	var stone: int = int(world.GetBlockModel("Stone"))
	var feet_off_local: float = float(player.FeetOffsetY) / 0.5

	# Build a high, flat stone stage clear of terrain for unobstructed screenshots.
	tool.value = stone
	for x in range(x0 - 16, x0 + 17):
		for z in range(z0 - 8, z0 + 9):
			tool.set_voxel(Vector3i(x, stage_y - 1, z), stone)
			tool.set_voxel(Vector3i(x, stage_y, z), stone)
	tool.value = 0
	for x in range(x0 - 16, x0 + 17):
		for z in range(z0 - 8, z0 + 9):
			for y in range(rail_y, rail_y + 16):
				tool.set_voxel(Vector3i(x, y, z), 0)
	await create_timer(3.8).timeout
	for _i in range(20): await process_frame

	player.SetThirdPersonView(true)
	if player.PlayerModel != null:
		player.PlayerModel.visible = true

	var cam := Camera3D.new()
	cam.fov = 54.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

	var fill := OmniLight3D.new()
	fill.light_color = Color(1.0, 0.94, 0.86)
	fill.light_energy = 2.4
	fill.omni_range = 32.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = terrain.to_global(Vector3(x0, rail_y + 8, z0 + 2))

	# Place rails through the real hotbar placement path while the player stands aside.
	player.global_position = terrain.to_global(Vector3(x0 - 14 + 0.5, rail_y + feet_off_local, z0 + 6 + 0.5))
	var layout := [
		[-10, "MinecartTrack"], [-9, "MinecartTrack"], [-8, "MinecartTrack"], [-7, "MinecartTrack"],
		[-6, "BoosterTrack"], [-5, "MinecartTrack"], [-4, "MinecartTrack"], [-3, "MinecartTrack"],
		[-2, "MinecartTrack"], [-1, "MinecartTrack"], [0, "PressureTrack"], [1, "MinecartTrack"],
		[2, "MinecartTrack"], [3, "MinecartTrack"], [4, "MinecartTrack"], [5, "MinecartTrack"],
		[6, "MinecartTrack"],
	]
	for entry in layout:
		var id := str(entry[1])
		player.ClearMainInventory()
		player.GiveItem(id, 1)
		player.SelectItemById(id)
		player.PlaceSelectedBlockAt(Vector3i(x0 + int(entry[0]), rail_y, z0))

	# 01: generic Minecart snapped onto the rails (includes Booster/Pressure accents).
	mount_item(player, "Minecart")
	player.global_position = terrain.to_global(Vector3(x0 - 2 + 0.5, rail_y + 0.145 + feet_off_local, z0 + 0.5))
	player.velocity = Vector3.ZERO
	player.set_physics_process(true)
	await physics_frame
	await physics_frame
	player.set_physics_process(false)
	cam.global_position = terrain.to_global(Vector3(x0 - 1.0, rail_y + 3.4, z0 + 9.8))
	cam.look_at(terrain.to_global(Vector3(x0 - 1.0, rail_y + 1.8, z0 + 0.5)), Vector3.UP)
	await create_timer(2.2).timeout
	for _i in range(20): await process_frame
	await shot("01_tracks_and_minecart")

	# 02-06: authentic major mounts standing on the stage floor.
	var mount_shots := [
		["02_slime_mount", "SlimySaddle"],
		["03_bee_mount", "HoneyedGoggles"],
		["04_unicorn_mount", "BlessedApple"],
		["05_ufo_mount", "CosmicCarKey"],
		["06_witch_broom_mount", "WitchBroom"],
	]
	for row in mount_shots:
		mount_item(player, str(row[1]))
		player.global_position = terrain.to_global(Vector3(x0 + 0.5, rail_y + feet_off_local, z0 + 3.5))
		player.velocity = Vector3.ZERO
		player.rotation = Vector3.ZERO
		cam.global_position = terrain.to_global(Vector3(x0 + 0.5, rail_y + 3.3, z0 + 9.4))
		cam.look_at(terrain.to_global(Vector3(x0 + 0.5, rail_y + 1.9, z0 + 3.5)), Vector3.UP)
		await create_timer(0.55).timeout
		await shot(str(row[0]))

	# 07: multiple latched grappling hooks with 3D chains to stone pillars.
	if bool(player.SpecialEquip.IsMounted):
		player.ToggleMount()
	player.ClearMainInventory()
	player.GiveItem("GrapplingHook", 8)
	player.SelectItemById("GrapplingHook")
	var pillar_left := Vector3i(x0 - 5, rail_y + 4, z0 + 2)
	var pillar_right := Vector3i(x0 + 5, rail_y + 4, z0 + 2)
	for dy in range(0, 4):
		tool.set_voxel(pillar_left + Vector3i(0, dy, 0), stone)
		tool.set_voxel(pillar_right + Vector3i(0, dy, 0), stone)
	player.global_position = terrain.to_global(Vector3(x0 + 0.5, rail_y + 4.2, z0 + 4.5))
	player.velocity = Vector3.ZERO
	var aim_cam := Camera3D.new()
	root.add_child(aim_cam)
	aim_cam.global_position = terrain.to_global(Vector3(x0 + 0.5, rail_y + 5.0, z0 + 4.5))
	player.SpecialEquip.ReleaseHook()
	aim_cam.look_at(terrain.to_global(Vector3(pillar_left) + Vector3.ONE * 0.5), Vector3.UP)
	player.SpecialEquip.TryFireHook(aim_cam, terrain, "GrapplingHook")
	aim_cam.look_at(terrain.to_global(Vector3(pillar_right) + Vector3.ONE * 0.5), Vector3.UP)
	player.SpecialEquip.TryFireHook(aim_cam, terrain, "GrapplingHook")
	aim_cam.queue_free()
	await physics_frame
	await physics_frame
	cam.global_position = terrain.to_global(Vector3(x0 + 0.5, rail_y + 5.4, z0 + 12.5))
	cam.look_at(terrain.to_global(Vector3(x0 + 0.5, rail_y + 4.6, z0 + 3.5)), Vector3.UP)
	await create_timer(0.6).timeout
	await shot("07_multi_hook_pull")
	print("Mounts/hooks showcase complete: mounts=%d hooks=%d on_track=%s" % [
		mount_shots.size(), int(player.SpecialEquip.ActiveHookCount), str(player.SpecialEquip.IsOnMinecartTrack)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
