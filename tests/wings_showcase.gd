extends SceneTree

# Rendered Vulkan showcase for COM-WINGS-RECIPES (15 wings + 3 wing materials):
# 01: All 18 wing/material icons in inventory.
# 02: Crafted 15 wings in inventory with tooltip.
# 03: Bestiary Moss Hornet drop list showing Tattered Bee Wing.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control

const ALL_ITEMS := [
	"DemonWings",
	"AngelWings",
	"ButterflyWings",
	"FairyWings",
	"HarpyWings",
	"BoneWings",
	"FlameWings",
	"FrozenWings",
	"GhostWings",
	"BatWings",
	"BeeWings",
	"TatteredFairyWings",
	"SpookyWings",
	"Hoverboard",
	"BeetleWings",
	"SoulofFlight",
	"GiantHarpyFeather",
	"TatteredBeeWing",
]
const CRAFTS := [
	["DemonWings", [["Feather", 10], ["SoulofFlight", 20], ["SoulofNight", 15]]],
	["AngelWings", [["Feather", 10], ["SoulofFlight", 20], ["SoulofLight", 15]]],
	["ButterflyWings", [["SoulofFlight", 20], ["ButterflyDust", 1]]],
	["FairyWings", [["SoulofFlight", 20], ["PixieDust", 99]]],
	["HarpyWings", [["SoulofFlight", 20], ["GiantHarpyFeather", 1]]],
	["BoneWings", [["SoulofFlight", 20], ["BoneFeather", 1]]],
	["FlameWings", [["SoulofFlight", 20], ["FireFeather", 1]]],
	["FrozenWings", [["SoulofFlight", 20], ["IceFeather", 1]]],
	["GhostWings", [["SoulofFlight", 20], ["SpectreBar", 10]]],
	["BatWings", [["SoulofFlight", 20], ["BrokenBatWing", 1]]],
	["BeeWings", [["SoulofFlight", 20], ["TatteredBeeWing", 1]]],
	["TatteredFairyWings", [["SoulofFlight", 20], ["BlackFairyDust", 1]]],
	["SpookyWings", [["SoulofFlight", 20], ["SpookyTwig", 1]]],
	["Hoverboard", [["SoulofFlight", 20], ["ShroomiteBar", 18]]],
	["BeetleWings", [["SoulofFlight", 20], ["BeetleHusk", 8]]],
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

	var tip1: bool = await _page(ALL_ITEMS, 0, "01_all_wings_and_materials")

	player.ClearMainInventory()
	for craft in CRAFTS:
		for entry in craft[1]: player.GiveItem(str(entry[0]), int(entry[1]))
		player.CraftItem(str(craft[0]))
	var wings := []
	for craft in CRAFTS: wings.append(str(craft[0]))
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_7", true, false))
	await shot("02_crafted_wings")
	var tip = ui.find_child("Tooltip", true, false)
	var tip2: bool = tip != null and tip.visible and tip.is_visible_in_tree()
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	world.get_node("WorldProgress").ApplyHardmodeNow()
	for _i in range(50): world.WorldEvents.RecordBestiaryKill("MossHornet")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	if book != null: book.emit_signal("pressed")
	await process_frame
	await process_frame
	var entry = ui.find_child("Entry_MossHornet", true, false)
	if entry != null: entry.emit_signal("pressed")
	await process_frame
	await process_frame
	await shot("03_bestiary_moss_hornet_drops")
	var drops := []
	var drop_list = ui.find_child("BestiaryDropList", true, false)
	if drop_list != null:
		for row in drop_list.get_children(): drops.append(str(row.get_meta("item_id", "")))
	print("Wings showcase complete: items=%d wings=%d tooltips=%s/%s drops=%s" % [ALL_ITEMS.size(), wings.size(), str(tip1), str(tip2), str(drops)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
