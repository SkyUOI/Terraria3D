extends SceneTree

# Rendered Vulkan showcase for ITEM-STUB-TEMPLE-TRAPS:
# 01: Natural Jungle Temple Golem chamber with LihzahrdPressurePlate (1151) and the
#     four Lihzahrd traps (SuperDartTrap 1146 / FlameTrap 1147 / SpikyBallTrap 1148 /
#     SpearTrap 1149) connected by red wire.
# 02: Real pressure plate trip: all four traps fire their projectiles together.
# 03: Real camera-ray Picksaw mining collected all five mechanism items with their
#     vanilla Item_1146..1149/1151 icons; inventory tooltip for Lihzahrd Pressure Plate.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var free_cam: Camera3D
var player_cam: Camera3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _push_motion(pos: Vector2) -> void:
	var ev := InputEventMouseMotion.new()
	ev.position = pos
	ev.global_position = pos
	root.push_input(ev, true)

func _hover(node_name: String) -> void:
	var node := ui.find_child(node_name, true, false) as Control
	if node == null:
		return
	_push_motion(node.get_global_rect().get_center())
	await process_frame
	await process_frame

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _local(cx: int, floor_y: int, cz: int) -> Vector3:
	return world.Terrain.to_global(Vector3(cx, floor_y + 0.5, cz))

func _trap_positions() -> Array:
	var positions: Array = []
	for raw in Array(world.GetTempleTrapPositionsForTest()):
		var parts := str(raw).split(",")
		positions.append(Vector3i(int(parts[0]), int(parts[1]), int(parts[2])))
	return positions

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	player_cam = player.get_node("FollowPlayer") as Camera3D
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
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.SetSmartCursorWanted(false, false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
	ui.visible = true
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	player.SelectItemById("Picksaw")
	await create_timer(0.8).timeout

	var positions := _trap_positions()
	var types := Array(world.GetTempleTrapTypesForTest())
	var wiring = world.Wiring
	var cx := int(world.TempleCenterX)
	var cz := int(world.TempleCenterZ)
	var floor_y := int(world.TempleTopY) - 30
	var plate: Vector3i = positions[0]

	# Move the player/VoxelViewer into the Jungle Temple chamber to stream chunks.
	player.global_position = _local(cx, floor_y, cz)
	for _i in range(360):
		await physics_frame
	world.Lighting.RebuildNow()
	player.visible = false

	var lamp_a := OmniLight3D.new()
	lamp_a.light_color = Color(1.0, 0.82, 0.58)
	lamp_a.light_energy = 3.2
	lamp_a.omni_range = 18.0
	lamp_a.shadow_enabled = false
	world.add_child(lamp_a)
	lamp_a.global_position = world.Terrain.to_global(Vector3(cx, floor_y + 3.2, cz + 4.0))
	var lamp_b := OmniLight3D.new()
	lamp_b.light_color = Color(1.0, 0.68, 0.38)
	lamp_b.light_energy = 2.4
	lamp_b.omni_range = 14.0
	lamp_b.shadow_enabled = false
	world.add_child(lamp_b)
	lamp_b.global_position = world.Terrain.to_global(Vector3(cx, floor_y + 3.0, cz - 4.5))

	free_cam = Camera3D.new()
	free_cam.fov = 66.0
	free_cam.near = 0.05
	world.add_child(free_cam)
	free_cam.global_position = world.Terrain.to_global(Vector3(cx, floor_y + 2.5, cz + 8.6))
	free_cam.look_at(world.Terrain.to_global(Vector3(cx, floor_y + 0.65, cz + 0.3)), Vector3.UP)
	free_cam.current = true
	await create_timer(0.3).timeout
	for _i in range(12):
		await process_frame

	var wiring_ok := true
	for i in range(5):
		wiring_ok = wiring_ok and str(wiring.GetDeviceTypeAt(positions[i])) == str(types[i])
		wiring_ok = wiring_ok and bool(wiring.HasAnyWire(positions[i]))
		wiring_ok = wiring_ok and bool(wiring.HasAnyWire(positions[i] + Vector3i.UP))
	await shot("01_temple_trap_chamber_wired")

	# Real pressure plate trip fires all four connected Lihzahrd traps.
	player.global_position = _local(plate.x, plate.y, plate.z)
	var shots_before := int(wiring.TrapShotsFired)
	var projectiles_before := get_nodes_in_group("magic_projectile").size()
	wiring.AdvanceMechanismsForTest(0.05)
	var plate_pressed := bool(wiring.GetDeviceStateAt(plate))
	for _i in range(2):
		await physics_frame
	for node in get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node):
			node.set_physics_process(false)
	var fire_counts_ok := true
	for i in range(1, 5):
		fire_counts_ok = fire_counts_ok and int(wiring.GetDeviceFireCount(positions[i])) == 1
	var projectiles_after := get_nodes_in_group("magic_projectile").size()
	var trigger_ok := plate_pressed and int(wiring.TrapShotsFired) == shots_before + 4 \
		and fire_counts_ok and projectiles_after == projectiles_before + 4
	await shot("02_plate_tripped_four_traps_firing")

	# Break all five natural mechanisms with real camera-ray Picksaw swings.
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	var picked_ok := bool(player.SelectItemById("Picksaw"))
	ui.visible = false
	var mining_ok := true
	for i in range(5):
		var cell: Vector3i = positions[i]
		var center: Vector3 = world.Terrain.to_global(Vector3(cell) + Vector3.ONE * 0.5)
		var z_offset := 1.6 if i == 0 else -1.6
		player_cam.global_position = center + Vector3(0.0, 0.45, z_offset)
		player_cam.look_at(center, Vector3.UP)
		player.ResetUseCooldownForTest()
		player.UseSelectedItem()
		await process_frame
		mining_ok = mining_ok and str(wiring.GetDeviceTypeAt(cell)) == "" \
			and int(player.CountInventoryItem(str(types[i]))) == 1 \
			and bool(world.IsTempleTrapHarvestedForTest(cell))

	# Inventory shows the collected vanilla mechanism icons and localized tooltip.
	ui.visible = true
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover("InvSlot_1")
	await shot("03_temple_trap_items_inventory_tooltip")
	var tip := ui.find_child("Tooltip", true, false) as Control
	var tip_text := ui.find_child("TooltipText", true, false) as Label
	var plate_name := _tr("Items.ItemName.LihzahrdPressurePlate")
	var tooltip_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(plate_name)
	var names_ok := true
	for type_id in types:
		var translated := _tr("Items.ItemName." + str(type_id))
		names_ok = names_ok and not translated.is_empty() \
			and not translated.begins_with("Items.ItemName.")

	print("Temple traps showcase complete: wiring=%s trigger=%s mined=%s tooltip=%s names=%s" % [
		str(wiring_ok), str(trigger_ok), str(mining_ok and picked_ok), str(tooltip_ok), str(names_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if wiring_ok and trigger_ok and mining_ok and picked_ok and tooltip_ok and names_ok else 1)
