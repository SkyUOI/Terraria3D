extends SceneTree

# Rendered Vulkan showcase for WORLD-MOON-PHASE-PERSIST-SYNC-SKELETON-STOCK:
# 01_skeleton_phase2_hardmode: phase 2 hardmode blood moon night with FlareGun:
#   WandOfSparking, HealingPotion, SpelunkerFlare, PurpleCounterweight,
#   RollerSkatesGreenMountItem, Gradient, YoYoGlove, MagicString, SlapHand.
# 02_skeleton_phase5_day: phase 5 day: ClimbingClaws, ArtisanLoaf, Classic skates.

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

func _open_shop() -> bool:
	if ui.IsTalking:
		ui.HandleEscape()
		await process_frame
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	var target: Node = null
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if str(npc.TypeId) == "SkeletonMerchant":
				target = npc
			else:
				npc.global_position = far
				npc.HomePosition = far
				npc.HasMovedIn = false
	if target == null:
		target = world.SpawnManager.SpawnNpcAtPosition("SkeletonMerchant", player.global_position + Vector3(4.0, 0.0, 0.0))
		await physics_frame
		await physics_frame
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
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(0.8).timeout

	# Moon phase 2 hardmode blood moon night + FlareGun.
	world.SetHardmodeForTest(true)
	world.MarkBossDefeated("TheDestroyer")
	player.GiveItem("FlareGun", 1)
	world.DayCycleNode.SetMinutes(60.0)
	world.WorldEvents.StartBloodMoon()
	world.DayCycleNode.SetMoonPhaseForTest(2)
	var hardmode_ok := await _open_shop()
	await shot("01_skeleton_phase2_hardmode")
	world.WorldEvents.EndBloodMoon()

	# Moon phase 5 day: Climbing Claws + Artisan Loaf + Classic roller skates.
	world.SetHardmodeForTest(false)
	player.ClearMainInventory()
	world.DayCycleNode.SetMinutes(600.0)
	world.DayCycleNode.SetMoonPhaseForTest(5)
	var day_ok := await _open_shop()
	await shot("02_skeleton_phase5_day")
	print("Skeleton Merchant moon phase stock showcase complete: hardmode=%s day=%s" % [str(hardmode_ok), str(day_ok)])
	var ok := hardmode_ok and day_ok
	if world != null and is_instance_valid(world):
		world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
