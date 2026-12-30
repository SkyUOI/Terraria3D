extends SceneTree

# Rendered Vulkan showcase for the remaining IngameOptions real mappings:
# 01 Classic resource HUD (Default), 02 Show Item Text pickup popup,
# 03 Placement Preview ghost, 04 Lock On reticle, 05 Gamepad Instructions.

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
	await create_timer(0.2).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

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
		if npc.has_node("Ai"):
			npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()
	player.Health = 100
	player.HealthMax = 100
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await process_frame
	await process_frame

	# 01: Classic resource display (Default).
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.find_child("VanillaSettingsButton", true, false).emit_signal("pressed")
	await process_frame
	await process_frame
	var view = ui.find_child("IngameOptionsView", true, false)
	view.TriggerLeft(1)
	await process_frame
	for _i in 5:
		view.ClickRightRowForTest(8)
	await process_frame
	ui.HandleEscape()
	await process_frame
	await process_frame
	await shot("01_classic_resource_hud")
	ui.HandleEscape()
	await process_frame
	await process_frame

	# 02: Pickup text popup.
	player.ClearMainInventory()
	var drop = world.SpawnManager.SpawnDroppedItem("Gel", 5, player.global_position + Vector3(0.8, 0.5, -0.8))
	if drop != null:
		drop.PickupForTest()
	await process_frame
	await process_frame
	await shot("02_pickup_text")
	var pickup_seen: bool = int(ui.PickupTextCountForTest) > 0

	# 03: Placement preview ghost aimed at a nearby ground block.
	player.ClearMainInventory()
	player.GiveItem("DirtBlock", 10)
	player.SelectItemById("DirtBlock")
	var pvoxel := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var target_cell := pvoxel + Vector3i(0, 1, -4)
	var tool = world.Terrain.get_voxel_tool()
	var stone := int(world.GetBlockModel("Stone"))
	tool.set_voxel(target_cell, stone)
	var target_world: Vector3 = world.Terrain.to_global(Vector3(target_cell) + Vector3(0.5, 0.5, 0.5))
	var cam: Camera3D = root.get_camera_3d()
	cam.global_position = target_world + Vector3(0.0, 1.3, 3.0)
	cam.look_at(target_world, Vector3.UP)
	await process_frame
	await process_frame
	await shot("03_placement_preview")
	var placement_seen: bool = bool(ui.PlacementPreviewActiveForTest)

	# 04: Lock On reticle (ThreeDS default).
	var enemy_before := {}
	for e in get_nodes_in_group("enemy"):
		enemy_before[e.get_instance_id()] = true
	world.SpawnManager.SpawnMinion("Zombie", cam.global_position - cam.global_basis.z.normalized() * 9.0)
	await process_frame
	await process_frame
	for e in get_nodes_in_group("enemy"):
		if not enemy_before.has(e.get_instance_id()):
			e.set_physics_process(false)
			e.global_position = cam.global_position - cam.global_basis.z.normalized() * 9.0
	await process_frame
	ui.CycleLockOnTarget()
	await process_frame
	await process_frame
	await shot("04_lock_on_reticle")
	var lockon_seen: bool = bool(ui.LockOnActiveForTest)

	# 05: Gamepad instructions overlay.
	ui.SetGamepadConnectedForTest(true)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	await shot("05_gamepad_instructions")
	var gamepad_seen: bool = bool(ui.GamepadInstructionsVisibleForTest)
	print("Ingame settings extras showcase complete: pickup=%s placement=%s lockon=%s gamepad=%s" % [
		str(pickup_seen), str(placement_seen), str(lockon_seen), str(gamepad_seen)])
	world.queue_free()
	await create_timer(0.2).timeout
	quit(0 if pickup_seen and placement_seen and lockon_seen and gamepad_seen else 1)
