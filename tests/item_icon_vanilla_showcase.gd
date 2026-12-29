extends SceneTree

# Rendered Vulkan showcase for UI-ITEM-ICON-VANILLA-TEXTURE-AUDIT:
# 01: Inventory page with corrected WoodenHammer/Switch/Teleporter icons,
#     Feywood fake-chest copy and restored sprites (deprecated/icon-only IDs are
#     covered by ItemIconVanillaAuditTests and stay out of inventory acquisition).
# 02: Remaining restored paintings, dyes, trophies and wrecks/practice items.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

const ITEMS := [
	"WoodenHammer",
	"Switch",
	"Teleporter",
	"FeywoodChest",
	"Fake_FeywoodChest",
	"AngelStatue",
	"ClayBlock",
	"DynastyWood",
	"LifePreserver",
	"ShipsWheel",
	"CompassRose",
	"WallAnchor",
	"GoldfishTrophy",
	"BunnyfishTrophy",
	"SwordfishTrophy",
	"SharkteethTrophy",
	"TreasureMap",
	"PillaginMePixels",
	"MartianArmorDye",
	"LivingFlameDye",
	"LivingRainbowDye",
	"ShadowDye",
	"NegativeDye",
	"LivingOceanDye",
	"WispDye",
	"PixieDye",
	"ChlorophyteDye",
	"UnicornWispDye",
	"InfernalWispDye",
	"PurpleOozeDye",
	"ReflectiveSilverDye",
	"ReflectiveGoldDye",
	"BlueAcidDye",
	"HadesDye",
	"TwilightDye",
	"AcidDye",
	"MushroomDye",
	"PhaseDye",
	"ReflectiveDye",
	"ShiftingSandsDye",
	"MirageDye",
	"ReflectiveCopperDye",
	"ReflectiveObsidianDye",
	"ReflectiveMetalDye",
	"MidnightRainbowDye",
	"RedAcidDye",
	"GelDye",
	"BurningHadesDye",
	"GrimDye",
	"ShadowflameHadesDye",
	"BambooBlock",
	"Requiem",
	"AMachineforTerrarians",
	"NotSoLostInParadise",
	"OcularResonance",
	"WingsofEvil",
	"Eyezorhead",
	"Crustography",
	"Fangs",
	"WhatLurksBelow",
	"ThisIsGettingOutOfHand",
	"Buddies",
	"MidnightSun",
	"CouchGag",
	"SilentFish",
	"TheDuke",
]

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

func _hover_control(control: Control) -> void:
	if control == null:
		return
	var pos := control.get_global_rect().get_center()
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	Input.parse_input_event(motion)
	await process_frame
	await process_frame

func _page(items: Array, hover_slot: int, file_name: String) -> bool:
	player.ClearMainInventory()
	for item_id in items:
		player.GiveItem(str(item_id), 1)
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
	ui.visible = true
	await create_timer(1.0).timeout
	await process_frame

	var total: int = ITEMS.size()
	var page1 := ITEMS.slice(0, 50)
	var page2 := ITEMS.slice(50, total)
	var tip1: bool = await _page(page1, 45, "01_item_icon_audit_page1")
	var tip2: bool = await _page(page2, min(12, page2.size() - 1), "02_item_icon_audit_page2")
	print("Item icon vanilla showcase complete: items=%d page1=%d page2=%d tooltips=%s/%s" % [
		total, page1.size(), page2.size(), str(tip1), str(tip2)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
