extends SceneTree

# Rendered Vulkan showcase for UI-ITEM-TOOLTIP-RARITY-NAME-COLOR-PARITY:
# 01: Inventory tooltip for Terra Blade (rare 8 = 255,255,10 yellow name).
# 02: Inventory tooltip for SDMG (rare 10 = 255,40,100 strong red name).
# 03: Expert item EoCShield (hoverItem.expert -> rare -12 Disco rainbow name).
# 04: Master item PirateShipMountItem (rare -13 pulsing 255, masterColor*200, 0).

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

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _push_motion(pos: Vector2) -> void:
	var ev := InputEventMouseMotion.new()
	ev.position = pos
	ev.global_position = pos
	root.push_input(ev, true)

func _center(node_name: String) -> Vector2:
	var node := ui.find_child(node_name, true, false) as Control
	if node == null:
		return Vector2.ZERO
	return node.get_global_rect().get_center()

func _hover(node_name: String) -> void:
	_push_motion(_center(node_name))
	await process_frame
	await process_frame

func _tip_name() -> Label:
	var tip := ui.find_child("Tooltip", true, false) as Control
	if tip == null or not tip.visible:
		return null
	return tip.find_child("TooltipName", false, false) as Label

func _tip_ok(item_id: String, static_color: Variant = null) -> bool:
	var tip := ui.find_child("Tooltip", true, false) as Control
	var tip_text := ui.find_child("TooltipText", true, false) as Label
	var tip_name := _tip_name()
	if tip == null or not tip.is_visible_in_tree() or tip_text == null or tip_name == null:
		return false
	if not tip_name.visible or tip_name.text != _tr("Items.ItemName." + item_id):
		return false
	if not tip_text.text.contains(_tr("Items.ItemName." + item_id)):
		return false
	if not tip_name.position.is_equal_approx(Vector2(14.0, 9.0)):
		return false
	var color := tip_name.get_theme_color("font_color")
	if static_color != null:
		return color.is_equal_approx(static_color as Color)
	return not color.is_equal_approx(Color.WHITE)

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 32
	viewer.view_distance_vertical_ratio = 0.5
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
			npc.visible = false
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
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
	ui.visible = true
	await create_timer(0.8).timeout
	await process_frame

	player.ClearMainInventory()
	player.GiveItem("Torch", 1)
	player.GiveItem("TerraBlade", 1)
	player.GiveItem("SDMG", 1)
	player.GiveItem("EoCShield", 1)
	player.GiveItem("PirateShipMountItem", 1)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await process_frame

	# 01: rare 8 Terra Blade (yellow 255,255,10).
	await _hover("InvSlot_1")
	await shot("01_item_tooltip_rare8_terrablade")
	var static_ok := _tip_ok("TerraBlade", Color(1.0, 1.0, 10.0 / 255.0))
	var terra_color := str(_tip_name().get_theme_color("font_color")) if _tip_name() != null else ""

	# 02: rare 10 SDMG (strong red 255,40,100).
	await _hover("InvSlot_2")
	await shot("02_item_tooltip_rare10_sdmg")
	static_ok = static_ok and _tip_ok("SDMG", Color(1.0, 40.0 / 255.0, 100.0 / 255.0))
	var sdmg_color := str(_tip_name().get_theme_color("font_color")) if _tip_name() != null else ""

	# 03: expert EoCShield (Disco rainbow).
	await _hover("InvSlot_3")
	await shot("03_item_tooltip_expert_eocshield_rainbow")
	var expert_ok := _tip_ok("EoCShield")
	var expert_a := _tip_name().get_theme_color("font_color") if _tip_name() != null else Color.WHITE
	await create_timer(0.2).timeout
	await process_frame
	var expert_b := _tip_name().get_theme_color("font_color") if _tip_name() != null else Color.WHITE
	expert_ok = expert_ok and not expert_a.is_equal_approx(expert_b)

	# 04: Master PirateShipMountItem (pulsing orange).
	await _hover("InvSlot_4")
	await shot("04_item_tooltip_master_pirateship_orange")
	var master_ok := _tip_ok("PirateShipMountItem")
	var master_a := _tip_name().get_theme_color("font_color") if _tip_name() != null else Color.WHITE
	var master_range_ok := absf(master_a.r - 1.0) < 0.01 and absf(master_a.b) < 0.01 \
		and master_a.g >= -0.001 and master_a.g <= 200.0 / 255.0 + 0.01
	await create_timer(0.2).timeout
	await process_frame
	var master_b := _tip_name().get_theme_color("font_color") if _tip_name() != null else Color.WHITE
	master_ok = master_ok and master_range_ok and not master_a.is_equal_approx(master_b)

	var ok := static_ok and expert_ok and master_ok
	print("Item rarity tooltip showcase complete: ok=%s static=%s expert=%s master=%s terra=%s sdmg=%s expert_a=%s expert_b=%s master_a=%s master_b=%s" % [
		str(ok), str(static_ok), str(expert_ok), str(master_ok), terra_color, sdmg_color,
		str(expert_a), str(expert_b), str(master_a), str(master_b)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
