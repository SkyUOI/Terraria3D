extends SceneTree

# Rendered Vulkan showcase for ACCESSORY-WINGS-SOARING-INSIGNIA:
# 01: Third-person player with DemonWings idle on the arena floor.
# 02: DemonWings held-jump flight mid-air.
# 03: Soaring Insignia + LongRainbowTrailWings sustained flight.
# Run: bash scripts/capture-game.sh wings-soaring tests/wings_flight_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.25).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _equip(player: CharacterBody3D, item_ids: Array) -> void:
	player.ClearEquippedGear()
	player.ClearMainInventory()
	for item_id in item_ids:
		player.GiveItem(str(item_id), 1)
		if not player.EquipAccessory(str(item_id)):
			push_error("Equip failed: " + str(item_id))
		player.ClearMainInventory()

func _settle(player: CharacterBody3D, ground_y: float) -> void:
	Input.action_release("jump")
	player.velocity = Vector3.ZERO
	player.global_position.y = ground_y
	for _i in range(8):
		await physics_frame

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for action in ["jump", "move_left", "move_right", "move_forward", "move_back"]:
		Input.action_release(action)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(700.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.set_process(false)
	await process_frame
	await process_frame

	# Clear a tall shaft around the player while keeping the original floor.
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	var feet_cell_y := int(floor(terrain.to_local(player.global_position).y - float(player.FeetOffsetY) / 0.5))
	for x in range(base.x - 4, base.x + 5):
		for z in range(base.z - 4, base.z + 5):
			for y in range(feet_cell_y, feet_cell_y + 50):
				tool.set_voxel(Vector3i(x, y, z), 0)
	await create_timer(0.5).timeout
	var ground_y := float(player.global_position.y)
	player.SetThirdPersonView(true)
	player.RefreshAppearance()
	_equip(player, ["DemonWings"])
	await create_timer(1.0).timeout
	await shot("01_demon_wings_idle")

	# DemonWings flight: hold jump until wing flight is active and rising.
	Input.action_press("jump")
	var saw_wing := false
	for _i in range(70):
		await physics_frame
		if bool(player.WingFlightActive):
			saw_wing = true
		if saw_wing and _i >= 55:
			break
	var demon_time := float(player.WingTimeTicksForTest)
	var demon_rise := float(player.global_position.y) - ground_y
	var demon_slot := int(player.ActiveWingSlot)
	await shot("02_demon_wings_flying")

	# Soaring Insignia + LongRainbowTrailWings sustained flight.
	await _settle(player, ground_y)
	_equip(player, ["LongRainbowTrailWings", "EmpressFlightBooster"])
	player.RefreshWingGroundForTest()
	Input.action_press("jump")
	var soaring_wing := false
	for _i in range(150):
		await physics_frame
		if bool(player.WingFlightActive):
			soaring_wing = true
	var soaring_time := float(player.WingTimeTicksForTest)
	var soaring_rise := float(player.global_position.y) - ground_y
	var soaring_slot := int(player.ActiveWingSlot)
	await shot("03_soaring_long_rainbow_trail_flight")
	Input.action_release("jump")
	print("Wings showcase complete: demon_slot=%d demon_wing=%s demon_time=%.1f demon_rise=%.2f soaring_slot=%d soaring_wing=%s soaring_time=%.1f soaring_rise=%.2f" % [
		demon_slot, str(saw_wing), demon_time, demon_rise, soaring_slot,
		str(soaring_wing), soaring_time, soaring_rise])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
