extends SceneTree

# Rendered Vulkan showcase for COM-DOORS-CHESTS-BATCH (61 door/chest items + 61 recipes):
# 01: All 61 door/chest icons in inventory.
# 02: Door, trapdoor and gate items with tooltip.
# 03: Chest items and crafted door/chest sample with tooltip.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control

const ALL_ITEMS := [
	"EbonwoodChest",
	"RichMahoganyChest",
	"PearlwoodChest",
	"EbonwoodDoor",
	"RichMahoganyDoor",
	"PearlwoodDoor",
	"IceChest",
	"CactusDoor",
	"FleshDoor",
	"MushroomDoor",
	"LivingWoodDoor",
	"BoneDoor",
	"LivingWoodChest",
	"SkywareDoor",
	"SkywareChest",
	"ShadewoodDoor",
	"ShadewoodChest",
	"LihzahrdDoor",
	"LeadDoor",
	"IronDoor",
	"LihzahrdChest",
	"GlassDoor",
	"HoneyDoor",
	"SteampunkDoor",
	"PumpkinDoor",
	"SpookyDoor",
	"FrozenDoor",
	"HoneyChest",
	"SteampunkChest",
	"PalmWoodChest",
	"PalmWoodDoor",
	"MushroomChest",
	"BorealWoodChest",
	"BorealWoodDoor",
	"SlimeChest",
	"SlimeDoor",
	"GreenDungeonChest",
	"PinkDungeonChest",
	"BlueDungeonChest",
	"BoneChest",
	"CactusChest",
	"FleshChest",
	"ObsidianChest",
	"PumpkinChest",
	"SpookyChest",
	"GlassChest",
	"MartianChest",
	"MartianDoor",
	"GraniteChest",
	"MeteoriteDoor",
	"MarbleDoor",
	"GraniteDoor",
	"MeteoriteChest",
	"MarbleChest",
	"Trapdoor",
	"TallGate",
	"CrystalChest",
	"SpiderChest",
	"SpiderDoor",
	"AshWoodChest",
	"AshWoodDoor",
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
	var tip1: bool = await _page(ALL_ITEMS, 0, "01_all_doors_and_chests")
	var doors := ["EbonwoodDoor", "RichMahoganyDoor", "PearlwoodDoor", "CactusDoor", "FleshDoor", "MushroomDoor", "LivingWoodDoor", "BoneDoor", "SkywareDoor", "ShadewoodDoor", "LihzahrdDoor", "LeadDoor", "IronDoor", "GlassDoor", "HoneyDoor", "SteampunkDoor", "PumpkinDoor", "SpookyDoor", "FrozenDoor", "PalmWoodDoor", "BorealWoodDoor", "SlimeDoor", "MartianDoor", "MeteoriteDoor", "MarbleDoor", "GraniteDoor", "Trapdoor", "TallGate", "SpiderDoor", "AshWoodDoor"]
	var tip2: bool = await _page(doors, 0, "02_door_trapdoor_and_gate_items")
	var chests := ["EbonwoodChest", "RichMahoganyChest", "PearlwoodChest", "IceChest", "LivingWoodChest", "SkywareChest", "ShadewoodChest", "LihzahrdChest", "HoneyChest", "SteampunkChest", "PalmWoodChest", "MushroomChest", "BorealWoodChest", "SlimeChest", "GreenDungeonChest", "PinkDungeonChest", "BlueDungeonChest", "BoneChest", "CactusChest", "FleshChest", "ObsidianChest", "PumpkinChest", "SpookyChest", "GlassChest", "MartianChest", "GraniteChest", "MeteoriteChest", "MarbleChest", "CrystalChest", "SpiderChest", "AshWoodChest"]
	var tip3: bool = await _page(chests, 0, "03_chest_items")
	print("Door chest showcase complete: items=%d tooltips=%s/%s/%s" % [ALL_ITEMS.size(), str(tip1), str(tip2), str(tip3)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
