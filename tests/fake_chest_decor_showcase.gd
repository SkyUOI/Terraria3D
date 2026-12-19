extends SceneTree

# Rendered Vulkan showcase for COM-FAKE-CHEST-DECOR-BATCH:
# 01-03: Three inventory pages covering all items with visible tooltips.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control

const ALL_ITEMS := [
	"GoldChest",
	"ShadowChest",
	"IvyChest",
	"WebCoveredChest",
	"JungleChest",
	"CorruptionChest",
	"CrimsonChest",
	"HallowedChest",
	"FrozenChest",
	"MonarchButterfly",
	"PurpleEmperorButterfly",
	"RedAdmiralButterfly",
	"UlyssesButterfly",
	"SulphurButterfly",
	"TreeNymphButterfly",
	"ZebraSwallowtailButterfly",
	"JuliaButterfly",
	"MonarchButterflyJar",
	"PurpleEmperorButterflyJar",
	"RedAdmiralButterflyJar",
	"UlyssesButterflyJar",
	"SulphurButterflyJar",
	"TreeNymphButterflyJar",
	"ZebraSwallowtailButterflyJar",
	"JuliaButterflyJar",
	"AmberGemsparkWall",
	"AmberGemsparkWallOff",
	"AmethystGemsparkWall",
	"AmethystGemsparkWallOff",
	"DiamondGemsparkWall",
	"DiamondGemsparkWallOff",
	"EmeraldGemsparkWall",
	"EmeraldGemsparkWallOff",
	"RubyGemsparkWall",
	"RubyGemsparkWallOff",
	"SapphireGemsparkWall",
	"SapphireGemsparkWallOff",
	"TopazGemsparkWall",
	"TopazGemsparkWallOff",
	"Fake_Chest",
	"Fake_GoldChest",
	"Fake_ShadowChest",
	"Fake_EbonwoodChest",
	"Fake_RichMahoganyChest",
	"Fake_PearlwoodChest",
	"Fake_IvyChest",
	"Fake_IceChest",
	"Fake_LivingWoodChest",
	"Fake_SkywareChest",
	"Fake_ShadewoodChest",
	"Fake_WebCoveredChest",
	"Fake_LihzahrdChest",
	"Fake_WaterChest",
	"Fake_JungleChest",
	"Fake_CorruptionChest",
	"Fake_CrimsonChest",
	"Fake_HallowedChest",
	"Fake_FrozenChest",
	"Fake_DynastyChest",
	"Fake_HoneyChest",
	"Fake_SteampunkChest",
	"Fake_PalmWoodChest",
	"Fake_MushroomChest",
	"Fake_BorealWoodChest",
	"Fake_SlimeChest",
	"Fake_GreenDungeonChest",
	"Fake_PinkDungeonChest",
	"Fake_BlueDungeonChest",
	"Fake_BoneChest",
	"Fake_CactusChest",
	"Fake_FleshChest",
	"Fake_ObsidianChest",
	"Fake_PumpkinChest",
	"Fake_SpookyChest",
	"Fake_GlassChest",
	"Fake_MartianChest",
	"Fake_MeteoriteChest",
	"Fake_GraniteChest",
	"Fake_MarbleChest",
	"Fake_CrystalChest",
	"Fake_GoldenChest",
	"CrystalDoor",
	"CrystalChair",
	"CrystalBathtub",
	"CrystalDresser",
	"CrystalTable",
	"SpiderBookcase",
	"SpiderPiano",
	"Fake_SpiderChest",
	"Fake_LesionChest",
	"Fake_SolarChest",
	"Fake_VortexChest",
	"Fake_NebulaChest",
	"Fake_StardustChest",
	"GolfChest",
	"Fake_GolfChest",
	"Fake_DesertChest",
	"BlackDragonflyJar",
	"BlueDragonflyJar",
	"GreenDragonflyJar",
	"OrangeDragonflyJar",
	"RedDragonflyJar",
	"YellowDragonflyJar",
	"Fake_BambooChest",
	"DungeonDesertChest",
	"Fake_DungeonDesertChest",
	"Fake_CoralChest",
	"Fake_BalloonChest",
	"AshWoodBookcase",
	"AshWoodPiano",
	"Fake_AshWoodChest",
	"Fake_AetheriumChest",
	"Fake_FallenStarChest",
	"Fake_FeywoodChest",
	"Fake_HallowedFurnitureChest",
	"Fake_GothicChest",
	"Fake_DemoniteChest",
	"Fake_CrimtaneChest",
	"Fake_SnowChest",
	"Fake_FlinxFurChest",
	"Fake_PineChest",
	"Fake_EasterChest",
	"Fake_StoneChest",
	"Fake_JellyfishChest",
	"Fake_HarpyChest",
	"Fake_CloudChest",
	"Fake_MoonplateChest",
	"Fake_LibrarianChest",
	"Fake_SpikeChest",
	"Fake_OfficeChest",
	"Fake_ForbiddenChest",
	"Fake_BoulderChest",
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
	var total: int = ALL_ITEMS.size()
	var tip1: bool = await _page(ALL_ITEMS.slice(0, min(50, total)), 0, "01_fake_chest_decor_page1")
	var p2_start: int = 50 if total > 50 else 0
	var tip2: bool = await _page(ALL_ITEMS.slice(p2_start, min(100, total)), 0, "02_fake_chest_decor_page2")
	var p3_start: int = 100 if total > 100 else max(0, total - 25)
	var tip3: bool = await _page(ALL_ITEMS.slice(p3_start, total), 0, "03_fake_chest_decor_page3")
	print("Fake chest decor showcase complete: items=%d tooltips=%s/%s/%s" % [total, str(tip1), str(tip2), str(tip3)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
