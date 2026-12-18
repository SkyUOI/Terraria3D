extends SceneTree

# Rendered Vulkan showcase for COM-CRAFTABLE-GEAR-ITEMS (26 craftable weapons/hooks/bombs):
# 01: All 26 item icons in inventory.
# 02: Crafted ammo/consumables and phasesabers in inventory.
# 03: All 8 gem/lunar hooks inventory with tooltip.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control

const ITEMS := [
	"AmethystHook",
	"TopazHook",
	"SapphireHook",
	"EmeraldHook",
	"RubyHook",
	"DiamondHook",
	"AmberHook",
	"LunarHook",
	"RainbowRod",
	"FormatC",
	"GravediggerShovel",
	"HiveFive",
	"DeadCellsMushroomBoiSummonItem",
	"DeadCellsFlint",
	"PinkPhasesaber",
	"RainbowPhasesaber",
	"Petalstorm",
	"ClayPotMinion",
	"ForbiddenMinion",
	"MolotovCocktail",
	"BoneJavelin",
	"MudBallPlayer",
	"Snowball",
	"CrystalDart",
	"StickyBomb",
	"BouncyBomb",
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

	# 01 all 26 items.
	player.ClearMainInventory()
	for item_id in ITEMS: player.GiveItem(str(item_id), 1)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_8", true, false))
	await shot("01_craftable_weapons_hooks_and_consumables")
	var tip = ui.find_child("Tooltip", true, false)
	var tip1: bool = tip != null and tip.visible and tip.is_visible_in_tree()
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 02 crafted ammo, consumables and phasesabers.
	player.ClearMainInventory()
	player.GiveItem("SnowBlock", 1)
	player.CraftItem("Snowball")
	player.GiveItem("CrystalShard", 1)
	player.CraftItem("CrystalDart")
	player.GiveItem("Ale", 5); player.GiveItem("Gel", 1); player.GiveItem("Silk", 1); player.GiveItem("Torch", 1)
	player.CraftItem("MolotovCocktail")
	player.GiveItem("FossilOre", 1)
	player.CraftItem("BoneJavelin")
	player.GiveItem("PinkPhaseblade", 1); player.GiveItem("CrystalShard", 25)
	player.CraftItem("PinkPhasesaber")
	player.GiveItem("RainbowPhaseblade", 1); player.GiveItem("CrystalShard", 25)
	player.CraftItem("RainbowPhasesaber")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_1", true, false))
	await shot("02_crafted_ammo_consumables_phasesabers")
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 03 hooks inventory.
	player.ClearMainInventory()
	for item_id in ["AmethystHook", "TopazHook", "SapphireHook", "EmeraldHook", "RubyHook", "DiamondHook", "AmberHook", "LunarHook"]:
		player.GiveItem(str(item_id), 1)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_7", true, false))
	await shot("03_gem_and_lunar_hooks")
	print("Craftable gear showcase complete: items=%d hooks=8 tooltip=%s" % [ITEMS.size(), str(tip1)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
