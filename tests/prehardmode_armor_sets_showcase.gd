extends SceneTree

# Rendered Vulkan showcase for pre-Hardmode armor sets and materials:
# 01: Inventory with 17 materials + 18 wood armor + 12 alt-metal armor pieces (plus starter sword).
# 02: Inventory with Cactus, Pumpkin, Spider, Ninja, Snow, Pink Snow and Rain armor icons.
# 03: Pumpkin armor set equipped in the equipment panel.
# 04: Spider armor set equipped in the equipment panel.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")

const SHOT1_ITEMS := [
	"Ebonwood", "RichMahogany", "Pearlwood", "Shadewood", "BorealWood", "PalmWood",
	"TinOre", "LeadOre", "TungstenOre", "PlatinumOre",
	"TinBar", "LeadBar", "TungstenBar", "PlatinumBar", "Cactus", "SpiderFang", "PinkThread",
	"EbonwoodHelmet", "EbonwoodBreastplate", "EbonwoodGreaves",
	"RichMahoganyHelmet", "RichMahoganyBreastplate", "RichMahoganyGreaves",
	"PearlwoodHelmet", "PearlwoodBreastplate", "PearlwoodGreaves",
	"ShadewoodHelmet", "ShadewoodBreastplate", "ShadewoodGreaves",
	"BorealWoodHelmet", "BorealWoodBreastplate", "BorealWoodGreaves",
	"PalmWoodHelmet", "PalmWoodBreastplate", "PalmWoodGreaves",
	"TinHelmet", "TinChainmail", "TinGreaves",
	"LeadHelmet", "LeadChainmail", "LeadGreaves",
	"TungstenHelmet", "TungstenChainmail", "TungstenGreaves",
	"PlatinumHelmet", "PlatinumChainmail", "PlatinumGreaves",
]

const SHOT2_ITEMS := [
	"CactusHelmet", "CactusBreastplate", "CactusLeggings",
	"PumpkinHelmet", "PumpkinBreastplate", "PumpkinLeggings",
	"SpiderMask", "SpiderBreastplate", "SpiderGreaves",
	"NinjaHood", "NinjaShirt", "NinjaPants",
	"EskimoHood", "EskimoCoat", "EskimoPants",
	"PinkEskimoHood", "PinkEskimoCoat", "PinkEskimoPants",
	"RainHat", "RainCoat",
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

func equip_set(player: CharacterBody3D, pieces: Array) -> void:
	for piece in pieces:
		player.GiveItem(str(piece), 1)
		if not player.EquipSelectedArmor(str(piece)):
			push_error("Equip failed: " + str(piece))

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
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
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	await process_frame
	await process_frame
	await create_timer(2.5).timeout

	var ui = world.get_node("MainGameUI")
	player.ClearMainInventory()
	player.GiveItem("CopperShortsword", 1)
	for item_id in SHOT1_ITEMS:
		player.GiveItem(str(item_id), 1)
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await create_timer(0.35).timeout
	await shot("01_materials_wood_and_metal_armor_icons")

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.ClearMainInventory()
	player.GiveItem("CopperShortsword", 1)
	for item_id in SHOT2_ITEMS:
		player.GiveItem(str(item_id), 1)
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await create_timer(0.35).timeout
	await shot("02_cactus_pumpkin_spider_ninja_snow_rain_icons")

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.ClearMainInventory()
	player.GiveItem("CopperShortsword", 1)
	equip_set(player, ["PumpkinHelmet", "PumpkinBreastplate", "PumpkinLeggings"])
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await process_frame
	await create_timer(0.35).timeout
	await shot("03_pumpkin_set_equipped")
	var pumpkin_def := int(player.EffectiveDefense)
	var pumpkin_melee := float(player.MeleeDamageMultiplier)
	var pumpkin_summon := float(player.SummonDamageMultiplier)

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.ClearMainInventory()
	player.GiveItem("CopperShortsword", 1)
	equip_set(player, ["SpiderMask", "SpiderBreastplate", "SpiderGreaves"])
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await process_frame
	await create_timer(0.35).timeout
	await shot("04_spider_set_equipped")

	print("Pre-hardmode armor showcase complete: shot1=%d shot2=%d pumpkin_def=%d pumpkin_melee=%.2f pumpkin_summon=%.2f spider_def=%d spider_summon=%.2f" % [
		SHOT1_ITEMS.size(), SHOT2_ITEMS.size(), pumpkin_def, pumpkin_melee, pumpkin_summon,
		int(player.EffectiveDefense), float(player.SummonDamageMultiplier)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
