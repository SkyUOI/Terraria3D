extends SceneTree

# Rendered Vulkan showcase for biome wood and alternate metal gear:
# 01: Inventory with all 42 weapon/tool icons (6 wood sets x sword/hammer/bow +
#     Tin/Lead/Tungsten/Platinum x bow/hammer/axe/shortsword/broadsword/pickaxe).
# 02: Ebonwood armor equipped with all 18 biome-wood weapons/tools in inventory.
# 03: Platinum armor equipped with all 24 alternate-metal weapons/tools in inventory.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")

const WOOD_GEAR := [
	"EbonwoodSword", "EbonwoodHammer", "EbonwoodBow",
	"RichMahoganySword", "RichMahoganyHammer", "RichMahoganyBow",
	"PearlwoodSword", "PearlwoodHammer", "PearlwoodBow",
	"ShadewoodSword", "ShadewoodHammer", "ShadewoodBow",
	"PalmWoodSword", "PalmWoodHammer", "PalmWoodBow",
	"BorealWoodSword", "BorealWoodHammer", "BorealWoodBow",
]

const ORE_GEAR := [
	"PlatinumBow", "PlatinumHammer", "PlatinumAxe", "PlatinumShortsword", "PlatinumBroadsword", "PlatinumPickaxe",
	"TungstenBow", "TungstenHammer", "TungstenAxe", "TungstenShortsword", "TungstenBroadsword", "TungstenPickaxe",
	"LeadBow", "LeadHammer", "LeadAxe", "LeadShortsword", "LeadBroadsword", "LeadPickaxe",
	"TinBow", "TinHammer", "TinAxe", "TinShortsword", "TinBroadsword", "TinPickaxe",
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
	for item_id in WOOD_GEAR + ORE_GEAR:
		player.GiveItem(str(item_id), 1)
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await create_timer(0.35).timeout
	await shot("01_all_wood_and_altore_gear_icons")

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.ClearMainInventory()
	equip_set(player, ["EbonwoodHelmet", "EbonwoodBreastplate", "EbonwoodGreaves"])
	player.GiveItem("CopperShortsword", 1)
	for item_id in WOOD_GEAR:
		player.GiveItem(str(item_id), 1)
	player.SelectItemById("EbonwoodSword")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await process_frame
	await create_timer(0.35).timeout
	await shot("02_ebonwood_armor_and_wood_gear")
	var ebon_def := int(player.EffectiveDefense)

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.ClearMainInventory()
	equip_set(player, ["PlatinumHelmet", "PlatinumChainmail", "PlatinumGreaves"])
	player.GiveItem("CopperShortsword", 1)
	for item_id in ORE_GEAR:
		player.GiveItem(str(item_id), 1)
	player.SelectItemById("PlatinumBroadsword")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await process_frame
	await create_timer(0.35).timeout
	await shot("03_platinum_armor_and_altore_gear")

	print("Wood alt-ore gear showcase complete: wood=%d ore=%d all_icons=%d ebonwood_def=%d platinum_def=%d" % [
		WOOD_GEAR.size(), ORE_GEAR.size(), WOOD_GEAR.size() + ORE_GEAR.size(),
		ebon_def, int(player.EffectiveDefense)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
