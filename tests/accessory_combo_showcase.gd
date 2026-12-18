extends SceneTree

# Rendered Vulkan showcase for COM-ACCESSORY-COMBO-BATCH (43 accessories + 38 recipes):
# 01: All 43 accessories in inventory.
# 02: Crafted watch/GPS + endgame wings + combination accessories with tooltip.
# 03: Crafted new 1.4.8.5 upgrade accessories with tooltip.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control

const ALL_ITEMS := [
	"SilverWatch",
	"GoldWatch",
	"TinWatch",
	"TungstenWatch",
	"PlatinumWatch",
	"GPS",
	"WingsSolar",
	"WingsVortex",
	"WingsNebula",
	"WingsStardust",
	"Magiluminescence",
	"JellyfishDivingGear",
	"ArcticDivingGear",
	"FartInABalloon",
	"BlueHorseshoeBalloon",
	"WhiteHorseshoeBalloon",
	"YellowHorseshoeBalloon",
	"HorseshoeBundle",
	"MagicCuffs",
	"CoinRing",
	"GreedyRing",
	"StarCloak",
	"CrossNecklace",
	"PhilosophersStone",
	"CharmofMyths",
	"StarVeil",
	"BeeCloak",
	"PanicNecklace",
	"SweetheartNecklace",
	"HarpyCharm",
	"Pyroclast",
	"ArmletOfRuin",
	"WickedClaws",
	"TwilightGrasp",
	"CrossedHeartNecklace",
	"DruidicSerpentCloak",
	"SeraphNecklace",
	"PhoenixQuiver",
	"ArcaneFlower",
	"MoltenCharm",
	"CelestialMagnet",
	"CelestialEmblem",
	"CelestialCuffs",
]

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless": return
	for _i in range(4): await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _hover_control(control: Control) -> void:
	if control == null: return
	var pos := control.get_global_rect().get_center()
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	Input.parse_input_event(motion)
	await process_frame
	await process_frame

func _page(items: Array, hover_slot: int, file_name: String) -> bool:
	player.ClearMainInventory()
	for item_id in items: player.GiveItem(str(item_id), 1)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_%d" % hover_slot, true, false))
	await shot(file_name)
	var tip = ui.find_child("Tooltip", true, false)
	var visible_now: bool = tip != null and tip.visible and tip.is_visible_in_tree()
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	return visible_now

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor(): break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"): npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy): enemy.queue_free()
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
	await create_timer(2.0).timeout
	await process_frame

	var tip1: bool = await _page(ALL_ITEMS, 0, "01_all_accessory_combo_items")

	# 02 crafted watches + GPS + endgame wings + combination accessories.
	var page2 := ["SilverWatch", "GoldWatch", "TinWatch", "TungstenWatch", "PlatinumWatch", "GPS", "WingsSolar", "WingsVortex", "WingsNebula", "WingsStardust", "MagicCuffs", "CelestialCuffs", "CharmofMyths", "StarVeil", "BlueHorseshoeBalloon", "HorseshoeBundle", "GreedyRing", "ArcaneFlower"]
	player.ClearMainInventory()
	for item_id in page2: player.GiveItem(str(item_id), 1)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_6", true, false))
	await shot("02_watches_gps_endgame_wings_and_combos")
	var tip_a = ui.find_child("Tooltip", true, false)
	var tip2: bool = tip_a != null and tip_a.visible and tip_a.is_visible_in_tree()
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 03 new 1.4.8.5 upgrade accessories.
	var page3 := ["HarpyCharm", "Pyroclast", "ArmletOfRuin", "WickedClaws", "TwilightGrasp", "CrossedHeartNecklace", "DruidicSerpentCloak", "SeraphNecklace", "PhoenixQuiver", "MoltenCharm", "CelestialMagnet", "CelestialEmblem", "JellyfishDivingGear", "ArcticDivingGear", "FartInABalloon", "BlueHorseshoeBalloon", "WhiteHorseshoeBalloon", "YellowHorseshoeBalloon"]
	player.ClearMainInventory()
	for item_id in page3: player.GiveItem(str(item_id), 1)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_7", true, false))
	await shot("03_new_148_accessory_upgrades")
	var tip_b = ui.find_child("Tooltip", true, false)
	var tip3: bool = tip_b != null and tip_b.visible and tip_b.is_visible_in_tree()
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	print("Accessory combo showcase complete: items=%d tooltips=%s/%s/%s" % [ALL_ITEMS.size(), str(tip1), str(tip2), str(tip3)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
