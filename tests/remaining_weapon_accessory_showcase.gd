extends SceneTree

# Rendered Vulkan showcase for COM-REMAINING-WEAPONS-ACCESSORIES (46 items + 26 recipes):
# 01: All 46 weapon/string/balloon/monolith icons in inventory.
# 02: Weapons and Holy/Unholy/Blood Water with tooltip.
# 03: Strings, balloon accessories and lunar monoliths with tooltip.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control

const ALL_ITEMS := [
	"Hammush",
	"TheUndertaker",
	"Umbrella",
	"RottenEgg",
	"StarAnise",
	"DyeTradersScimitar",
	"TaxCollectorsStickOfDoom",
	"StylistKilLaKillScissorsIWish",
	"AleThrowingGlove",
	"WebSlinger",
	"Terragrim",
	"ZapinatorGray",
	"ZapinatorOrange",
	"Gladius",
	"TragicUmbrella",
	"CombatWrench",
	"PrettyMirror",
	"AcornSlingshot",
	"TrueCopperShortsword",
	"HolyWater",
	"UnholyWater",
	"BloodWater",
	"WhiteString",
	"RedString",
	"OrangeString",
	"YellowString",
	"LimeString",
	"GreenString",
	"TealString",
	"CyanString",
	"SkyBlueString",
	"BlueString",
	"PurpleString",
	"VioletString",
	"PinkString",
	"BlackString",
	"TsunamiInABottle",
	"SharkronBalloon",
	"BalloonHorseshoeFart",
	"BalloonHorseshoeHoney",
	"BalloonHorseshoeSharkron",
	"VortexMonolith",
	"NebulaMonolith",
	"StardustMonolith",
	"SolarMonolith",
	"VoidMonolith",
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
	var tip1: bool = await _page(ALL_ITEMS, 0, "01_all_weapons_accessories_strings_monoliths")
	var page2 := ["Hammush", "TheUndertaker", "Umbrella", "RottenEgg", "StarAnise", "DyeTradersScimitar", "TaxCollectorsStickOfDoom", "StylistKilLaKillScissorsIWish", "AleThrowingGlove", "WebSlinger", "Terragrim", "ZapinatorGray", "ZapinatorOrange", "Gladius", "TragicUmbrella", "CombatWrench", "PrettyMirror", "AcornSlingshot", "TrueCopperShortsword", "HolyWater", "UnholyWater", "BloodWater"]
	var tip2: bool = await _page(page2, 0, "02_remaining_weapons_and_water")
	var page3 := ["WhiteString", "RedString", "OrangeString", "YellowString", "LimeString", "GreenString", "TealString", "CyanString", "SkyBlueString", "BlueString", "PurpleString", "VioletString", "PinkString", "BlackString", "TsunamiInABottle", "SharkronBalloon", "BalloonHorseshoeFart", "BalloonHorseshoeHoney", "BalloonHorseshoeSharkron", "VortexMonolith", "NebulaMonolith", "StardustMonolith", "SolarMonolith", "VoidMonolith"]
	var tip3: bool = await _page(page3, 0, "03_strings_balloons_and_monoliths")
	print("Remaining weapon accessory showcase complete: items=%d tooltips=%s/%s/%s" % [ALL_ITEMS.size(), str(tip1), str(tip2), str(tip3)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
