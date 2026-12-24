extends SceneTree

# Rendered Vulkan showcase for UI-INFO-TOOLTIP-PLAIN-MOUSETEXT-PARITY:
# Inventory HUD with info accessory icon row and hovered Time icon showing plain
# outlined MouseText at mouse + (14,14), without the item-tooltip dark panel.

const INFO_ITEMS := [
	"CopperWatch", "WeatherRadio", "Sextant", "FishermansGuide", "Compass", "DepthMeter",
	"Radar", "TallyCounter", "MetalDetector", "LifeformAnalyzer", "Stopwatch", "DPSMeter",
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

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	root.push_input(motion, true)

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
	world.DayCycleNode.SetMinutes(605.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	player.ClearMainInventory()
	for item_id in INFO_ITEMS:
		player.GiveItem(item_id, 1)
	ui.RefreshInfoHudForTest()
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	await create_timer(0.4).timeout
	ui.RefreshInfoHudForTest()
	var row0 := ui.find_child("InfoRow_0", true, false) as Control
	var hover_ok := false
	var plain_ok := false
	if row0 != null:
		_push_motion(row0.get_global_rect().get_center())
		await process_frame
		await process_frame
		ui.RefreshInfoHudForTest()
		hover_ok = bool(ui.InfoTooltipVisible) and str(ui.InfoTooltipText) == str(TranslationServer.translate("Legacy.LegacyInterface.95"))
		var tooltip := ui.find_child("InfoTooltip", true, false) as Control
		var label := ui.find_child("InfoTooltipText", true, false) as Label
		plain_ok = tooltip != null and label != null and tooltip.find_children("*", "NinePatchRect", true, false).is_empty() \
			and label.position.is_equal_approx(Vector2.ZERO) and int(label.get_theme_constant("outline_size")) == 2
	await shot("01_info_plain_mousetext_inventory")
	print("Info tooltip plain mousetext showcase complete: hover=%s plain=%s" % [str(hover_ok), str(plain_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if hover_ok and plain_ok else 1)
