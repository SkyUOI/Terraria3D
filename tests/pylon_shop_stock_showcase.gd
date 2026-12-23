extends SceneTree

# Rendered Vulkan showcase for WORLD-PYLON-SHOP-STOCK:
# 01_merchant_purity_pylon: Forest surface Merchant with 2 housed residents -> Purity pylon tail.
# 02_merchant_ocean_pylon: Ocean surface Merchant -> Ocean pylon.
# 03_merchant_underworld_pylon: Underworld Merchant -> Underworld pylon.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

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

func _find_npc(type_id: String) -> Node:
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func _stage_residents() -> void:
	var ids := ["Guide", "Nurse"]
	for i in range(2):
		var npc := _find_npc(str(ids[i]))
		if npc == null:
			continue
		var home: Vector3 = player.global_position + Vector3(1.0 + i * 0.7, 0.0, 1.8)
		npc.global_position = home
		npc.HomePosition = home
		npc.HasMovedIn = true
		npc.velocity = Vector3.ZERO

func _open_merchant() -> bool:
	if ui.IsTalking:
		ui.HandleEscape()
		await process_frame
	if ui.PlayerInventoryOpen:
		ui.SetPlayerInventoryOpen(false)
		await process_frame
	var target := _find_npc("Merchant")
	var far := player.global_position + Vector3(220.0, 0.0, 220.0)
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) not in ["Merchant", "Guide", "Nurse"]:
			npc.global_position = far
			npc.HomePosition = far
			npc.HasMovedIn = false
	if target == null:
		return false
	target.velocity = Vector3.ZERO
	if target.has_node("Ai"):
		target.get_node("Ai").set_physics_process(false)
	target.set_physics_process(false)
	target.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await physics_frame
	await physics_frame
	player.SetThirdPersonView(false)
	var camera := root.get_camera_3d()
	camera.look_at(target.global_position + Vector3.UP * 0.35)
	await process_frame
	await process_frame
	var center := root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return false
	var button = ui.find_child("Shop", true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await process_frame
	await process_frame
	return bool(ui.ShopOpen)

func _stock() -> Array:
	var result: Array = []
	for i in range(int(ui.ShopStockCount)):
		result.append(str(ui.ShopItemAt(i)))
	return result

func _scene(cell: Vector3i, file_name: String, expected_pylon: String) -> bool:
	player.global_position = world.Terrain.to_global(Vector3(cell.x + 0.5, cell.y + 0.5, cell.z + 0.5))
	await physics_frame
	await physics_frame
	await create_timer(0.7).timeout
	_stage_residents()
	await process_frame
	var opened := await _open_merchant()
	var stock := _stock() if opened else []
	var ok := opened and stock.has(expected_pylon)
	await shot(file_name)
	print("Pylon shop scene %s open=%s pylon=%s stock=%d" % [
		file_name, str(opened), str(stock.has(expected_pylon) if opened else false), stock.size()])
	if ui.IsTalking:
		ui.HandleEscape()
		await process_frame
	return ok

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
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
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.DayCycleNode.SetMoonPhaseForTest(0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.HalloweenSeasonOverrideForTest = 0
	ui.visible = true
	await create_timer(0.8).timeout

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var progress = world.get_node("WorldProgress")
	var ocean_x := 160
	var ocean_cell := Vector3i(ocean_x, int(progress.GetSurfaceHeightAt(ocean_x, 0)) + 1, 0)
	var ok1 := await _scene(base, "01_merchant_purity_pylon", "TeleportationPylonPurity")
	var ok2 := await _scene(ocean_cell, "02_merchant_ocean_pylon", "TeleportationPylonOcean")
	var ok3 := await _scene(base + Vector3i(0, -450, 0), "03_merchant_underworld_pylon", "TeleportationPylonUnderworld")
	var ok := ok1 and ok2 and ok3
	if world != null and is_instance_valid(world):
		world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
