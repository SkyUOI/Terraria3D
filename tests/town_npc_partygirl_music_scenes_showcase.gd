extends SceneTree

# Rendered Vulkan showcase for COM-TOWN-PARTYGIRL-OTHERWORLD-MUSIC-SCENES-BATCH:
# 01: Party Girl Music swap active in daytime Forest -> Otherworld Day (Music_63.ogg).
# 02: Same session during Blood Moon -> Otherworld Eerie (Music_79.ogg), red night sky.
# 03: Same session during daytime rain -> Otherworld Rain (Music_62.ogg), overcast sky.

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
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _close_ui() -> void:
	if ui.PylonMenuOpen:
		ui.ClosePylonPanel()
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await process_frame

func _find_npc(type_id: String) -> Node:
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func _talk_to(type_id: String) -> Node:
	await _close_ui()
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.global_position = far
			npc.HomePosition = far
			npc.HasMovedIn = false
	var npc := _find_npc(type_id)
	if npc == null:
		return null
	npc.velocity = Vector3.ZERO
	if npc.has_node("Ai"):
		npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await physics_frame
	await physics_frame
	player.SetThirdPersonView(false)
	var camera := root.get_camera_3d()
	camera.look_at(npc.global_position + Vector3.UP * 0.35)
	await process_frame
	await process_frame
	var center := root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return null
	return npc

func _press_music() -> bool:
	var button = ui.find_child("Music", true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	for _i in range(3):
		await process_frame
	return true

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
	world.DayCycleNode.BloodMoonActive = false
	world.DayCycleNode.RainActive = false
	world.DayCycleNode.BossActive = false
	world.DayCycleNode.CurrentDepth = 0
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	if bool(world.WorldEvents.IsBloodMoon):
		world.WorldEvents.EndBloodMoon()
	if bool(world.WorldEvents.IsSolarEclipse):
		world.WorldEvents.StopEclipse()
	ui.visible = true
	await create_timer(2.0).timeout
	await process_frame
	player.ClearMainInventory()
	player.SelectHotbarSlot(0)
	var ok1 := false
	var ok2 := false
	var ok3 := false
	if await _talk_to("PartyGirl") != null:
		ok1 = await _press_music()
		var controller = world.find_child("MusicSwapController", true, false)
		var track := str(controller.SelectedSwapTrack) if controller != null else ""
		var speech := str(ui.find_child("Speech", true, false).text)
		await shot("01_partygirl_otherworld_day")
		print("Otherworld day track=%s swap=%s speech=%s" % [
			track, str(controller.SwapActive if controller != null else false), speech])
		ok1 = ok1 and controller != null and bool(controller.SwapActive) and track == "Music_63.ogg"

		# Blood Moon: StartBloodMoon sets night 1220; Eerie 79 and red sky.
		world.WorldEvents.StartBloodMoon()
		for _i in range(3):
			await process_frame
		track = str(controller.SelectedSwapTrack) if controller != null else ""
		await shot("02_partygirl_otherworld_bloodmoon")
		print("Otherworld bloodmoon track=%s blood=%s" % [
			track, str(bool(world.DayCycleNode.BloodMoonActive))])
		ok2 = controller != null and track == "Music_79.ogg" and bool(world.DayCycleNode.BloodMoonActive)

		# End Blood Moon, restore daytime, then rain -> Otherworld Rain 62 with overcast sky.
		world.WorldEvents.EndBloodMoon()
		world.DayCycleNode.SetMinutes(600.0)
		world.WorldEvents.SetRain(true)
		for _i in range(4):
			await process_frame
		track = str(controller.SelectedSwapTrack) if controller != null else ""
		await shot("03_partygirl_otherworld_rain")
		print("Otherworld rain track=%s rain=%s" % [
			track, str(bool(world.DayCycleNode.RainActive))])
		ok3 = controller != null and track == "Music_62.ogg" and bool(world.DayCycleNode.RainActive)
		await _close_ui()
	else:
		await _close_ui()
	print("Town NPC PartyGirl Otherworld music scenes showcase complete: day=%s bloodmoon=%s rain=%s" % [
		str(ok1), str(ok2), str(ok3)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok1 and ok2 and ok3 else 1)
