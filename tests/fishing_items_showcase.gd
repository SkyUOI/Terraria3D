extends SceneTree

# Rendered Vulkan showcase for the remaining fishing items batch:
# 01: Inventory with all 36 new fishing items (9 poles, 3 bait, 24 crates) and vanilla tooltip.
# 02: Classic crate icon sheet (12 items) with localized tooltip.
# 03: Hardmode crate icon sheet (12 items) with localized tooltip.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control

const POLES := [
	"ReinforcedFishingPole", "FiberglassFishingPole", "FisherofSouls", "GoldenFishingRod",
	"MechanicsRod", "SittingDucksFishingRod", "Fleshcatcher", "HotlineFishingHook", "ScarabFishingRod",
]
const BAITS := ["ApprenticeBait", "JourneymanBait", "MasterBait"]
const CLASSIC_CRATES := [
	"IronCrate", "CorruptFishingCrate", "CrimsonFishingCrate", "DungeonFishingCrate",
	"FloatingIslandFishingCrate", "HallowedFishingCrate", "JungleFishingCrate",
	"FrozenCrate", "OasisCrate", "LavaCrate", "OceanCrate", "WoodenCrate",
]
const HARD_CRATES := [
	"WoodenCrateHard", "IronCrateHard", "GoldenCrateHard", "CorruptFishingCrateHard",
	"CrimsonFishingCrateHard", "DungeonFishingCrateHard", "FloatingIslandFishingCrateHard",
	"HallowedFishingCrateHard", "JungleFishingCrateHard", "FrozenCrateHard",
	"OasisCrateHard", "LavaCrateHard",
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

	# 01: all 36 new fishing items in the live inventory + vanilla tooltip on IronCrate.
	player.ClearMainInventory()
	for item_id in POLES: player.GiveItem(str(item_id), 1)
	for item_id in BAITS: player.GiveItem(str(item_id), 1)
	for item_id in CLASSIC_CRATES:
		if item_id == "WoodenCrate":
			player.GiveItem("WoodenCrate", 1)
		else:
			player.GiveItem(str(item_id), 1)
	for item_id in HARD_CRATES: player.GiveItem(str(item_id), 1)
	player.SelectItemById("GoldenFishingRod")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_12", true, false))
	await shot("01_all_fishing_items_inventory_tooltip")
	var tip = ui.find_child("Tooltip", true, false)
	var tip_visible: bool = tip != null and tip.visible and tip.is_visible_in_tree()
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 02: classic crate icons.
	player.ClearMainInventory()
	for item_id in CLASSIC_CRATES: player.GiveItem(str(item_id), 1)
	player.SelectItemById("IronCrate")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_0", true, false))
	await shot("02_classic_crates_inventory")
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 03: hardmode crate icons.
	player.ClearMainInventory()
	for item_id in HARD_CRATES: player.GiveItem(str(item_id), 1)
	player.SelectItemById("GoldenCrateHard")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_2", true, false))
	await shot("03_hardmode_crates_inventory")
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	var fishing = world.Fishing
	print("Fishing items showcase complete: items=%d poles=%d bait=%d classic=%d hard=%d tooltip=%s max_level=%d" % [
		POLES.size() + BAITS.size() + CLASSIC_CRATES.size() + HARD_CRATES.size(),
		POLES.size(), BAITS.size(), CLASSIC_CRATES.size(), HARD_CRATES.size(), str(tip_visible),
		int(fishing.FishingLevelForTest(50, 50, false, 300.0, false))])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
