extends SceneTree

# Rendered Vulkan showcase for COM-ENEMY-DROP-GEAR-VANITY (49 items):
# 01: All 49 enemy-drop gear/vanity/material icons in inventory.
# 02: Crafted Copper Watch + accessories + weapons with Chaos Cylinder tooltip.
# 03: Bestiary Big Mimic (Hallow) drop list showing new drops.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control

const ALL_ITEMS := [
	"CopperWatch",
	"DepthMeter",
	"TallyCounter",
	"WormHook",
	"TendonHook",
	"IlluminantHook",
	"AmmoCycler4",
	"BunnyHood",
	"ArchaeologistsHat",
	"RobotHat",
	"RuneHat",
	"RuneRobe",
	"MummyMask",
	"MummyShirt",
	"MummyPants",
	"MoonMask",
	"SunMask",
	"LamiaHat",
	"LamiaShirt",
	"LamiaPants",
	"UnicornonaStick",
	"PedguinHat",
	"PedguinShirt",
	"PedguinPants",
	"CarbonGuitar",
	"Harpoon",
	"SpikyBall",
	"Shroomerang",
	"DaedalusStormbow",
	"ZombieArm",
	"Rally",
	"Hook",
	"GoldenKey",
	"BoneWand",
	"BoneFeather",
	"FireFeather",
	"IceFeather",
	"BrokenBatWing",
	"RedHusk",
	"CyanHusk",
	"VioletHusk",
	"PurpleMucos",
	"BlackInk",
	"AncientCloth",
	"Coal",
	"StinkPotion",
	"RedPotion",
	"Extractinator",
	"RodofDiscord",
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

	var tip1: bool = await _page(ALL_ITEMS, 0, "01_all_enemy_drop_items")

	# 02 crafted Copper Watch + accessories + weapons.
	player.ClearMainInventory()
	player.GiveItem("CopperBar", 10)
	player.GiveItem("Chain", 1)
	player.CraftItem("CopperWatch")
	var page2 := ["CopperWatch", "DepthMeter", "TallyCounter", "WormHook", "TendonHook", "IlluminantHook", "AmmoCycler4", "Harpoon", "SpikyBall", "Shroomerang", "DaedalusStormbow", "ZombieArm", "Rally", "UnicornonaStick", "CarbonGuitar"]
	player.ClearMainInventory()
	for item_id in page2: player.GiveItem(str(item_id), 1)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_6", true, false))
	await shot("02_accessories_weapons_and_craft")
	var tip = ui.find_child("Tooltip", true, false)
	var tip2: bool = tip != null and tip.visible and tip.is_visible_in_tree()
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 03 Bestiary Hallow Mimic drops.
	for _i in range(50): world.WorldEvents.RecordBestiaryKill("BigMimicHallow")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	if book != null: book.emit_signal("pressed")
	await process_frame
	await process_frame
	var entry = ui.find_child("Entry_BigMimicHallow", true, false)
	if entry != null: entry.emit_signal("pressed")
	await process_frame
	await process_frame
	await shot("03_bestiary_hallow_mimic_drops")
	var drops := []
	var drop_list = ui.find_child("BestiaryDropList", true, false)
	if drop_list != null:
		for row in drop_list.get_children(): drops.append(str(row.get_meta("item_id", "")))
	print("Enemy drop gear showcase complete: items=%d tooltips=%s/%s drops=%s" % [ALL_ITEMS.size(), str(tip1), str(tip2), str(drops)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
