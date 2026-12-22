extends SceneTree

# Rendered Vulkan showcase for ITEM-STUB-TERRAIN:
# 01 Inventory with 50 representative terrain walls/blocks and Team Blocks.
# 02 Selected hotbar HUD title/icon for Red Team Block.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

const ITEMS := [
	"TeamBlockRed",
	"TeamBlockPink",
	"TeamBlockWhite",
	"Cloud",
	"Marble",
	"EbonsandBlock",
	"CrimsandBlock",
	"CandyCaneBlock",
	"GreenCandyCaneBlock",
	"BoneBlock",
	"PurpleIceBlock",
	"LivingFireBlock",
	"CorruptSandstone",
	"CrimsonSandstone",
	"HallowSandstone",
	"DirtWall",
	"GrayBrickWall",
	"RedBrickWall",
	"BlueBrickWall",
	"GreenBrickWall",
	"PinkBrickWall",
	"GoldBrickWall",
	"SilverBrickWall",
	"CopperBrickWall",
	"ObsidianBrickWall",
	"GlassWall",
	"PearlstoneBrickWall",
	"IridescentBrickWall",
	"MudstoneBrickWall",
	"CobaltBrickWall",
	"MythrilBrickWall",
	"PlankedWall",
	"CandyCaneWall",
	"GreenCandyCaneWall",
	"SnowBrickWall",
	"AdamantiteBeamWall",
	"DemoniteBrickWall",
	"SandstoneBrickWall",
	"EbonstoneBrickWall",
	"RedStuccoWall",
	"YellowStuccoWall",
	"GreenStuccoWall",
	"GrayStuccoWall",
	"EbonwoodWall",
	"RichMahoganyWall",
	"PearlwoodWall",
	"RainbowBrickWall",
	"TinBrickWall",
	"TungstenBrickWall",
	"PlatinumBrickWall",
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
	var cycle = world.DayCycleNode
	cycle.TimeFrozen = true
	cycle.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(0.6).timeout
	await process_frame

	player.ClearMainInventory()
	for item_id in ITEMS:
		player.GiveItem(item_id, 1)
	player.SelectHotbarSlot(0)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	print("TerrainBatch 01 items=%d selected=%s" % [ITEMS.size(), str(player.SelectedItemIdForTest)])
	await shot("01_terrain_inventory")

	ui.SetPlayerInventoryOpen(false)
	player.ClearMainInventory()
	player.GiveItem("TeamBlockRed", 1)
	if not player.SelectItemById("TeamBlockRed"):
		push_error("TeamBlockRed selection failed")
		quit(1)
		return
	await process_frame
	await process_frame
	print("TerrainBatch 02 selected=%s" % str(player.SelectedItemIdForTest))
	await shot("02_terrain_selected_hud")

	ui.SetPlayerInventoryOpen(false)
	await create_timer(0.2).timeout
	quit(0)
