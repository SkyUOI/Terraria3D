extends SceneTree

# Rendered Vulkan showcase for COM-TOWN-DYETRADER-EXOTIC-PLANT-EXCHANGE-BATCH:
# Vanilla Hardmode Dye Trader dialog with localized Strange Plants action, then the
# HasPlant exchange line after consuming a Strange Plant and receiving 6 reward dyes.

const DYES := [
	"RedAcidDye", "BlueAcidDye", "MushroomDye", "AcidDye", "PurpleOozeDye",
	"ReflectiveDye", "ReflectiveGoldDye", "ReflectiveSilverDye", "ReflectiveObsidianDye",
	"ReflectiveCopperDye", "ReflectiveMetalDye", "NegativeDye", "MirageDye", "ShadowDye",
	"TwilightDye", "HadesDye", "GrimDye", "BurningHadesDye", "ShadowflameHadesDye",
	"PhaseDye", "ShiftingSandsDye", "GelDye",
]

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

func _dye_total() -> int:
	var sum := 0
	for id in DYES:
		sum += int(player.CountInventoryItem(id))
	return sum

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
	world.SetHardmodeForTest(true)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(2.0).timeout
	await process_frame
	var ok1 := false
	var ok2 := false
	player.ClearMainInventory()
	player.GiveItem("StrangePlant1", 1)
	if await _talk_to("DyeTrader") != null:
		var plants_btn = ui.find_child("StrangePlants", true, false)
		await shot("01_dyetrader_dialog")
		print("Dialog DyeTrader speaker=%s speech=%s plants=%s" % [
			str(ui.find_child("NpcName", true, false).text),
			str(ui.find_child("Speech", true, false).text),
			str(plants_btn.text if plants_btn != null else "")])
		ok1 = plants_btn != null and plants_btn.is_visible_in_tree() and str(plants_btn.text) == str(TranslationServer.translate("Legacy.LegacyInterface.107"))
		if plants_btn != null:
			var dyes_before := _dye_total()
			plants_btn.emit_signal("pressed")
			await process_frame
			await process_frame
			await shot("02_dyetrader_exchange")
			var gained := _dye_total() - dyes_before
			var remaining := int(player.CountInventoryItem("StrangePlant1"))
			print("Exchanged DyeTrader speech=%s gained_dyes=%d remaining_plants=%d" % [
				str(ui.find_child("Speech", true, false).text), gained, remaining])
			ok2 = gained == 6 and remaining == 0
	await _close_ui()
	print("Town NPC DyeTrader showcase complete: dialog=%s exchange=%s" % [str(ok1), str(ok2)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok1 and ok2 else 1)
