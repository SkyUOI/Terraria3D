extends SceneTree

# Rendered Vulkan showcase for the Hardmode ore / Chlorophyte gear batch:
# 01: Inventory with all 39 weapon/tool icons (6 ore swords, 5 polearms,
#     6 waraxes, 6 drills, 6 chainsaws, 10 Chlorophyte gear pieces).
# 02: Cobalt armor equipped with Cobalt tier weapons/tools in inventory.
# 03: Chlorophyte armor equipped with all 10 Chlorophyte weapons/tools in loadout 1.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")

const ALL_GEAR := [
	"CobaltSword", "PalladiumSword", "MythrilSword", "OrichalcumSword", "AdamantiteSword", "TitaniumSword",
	"PalladiumPike", "MythrilHalberd", "OrichalcumHalberd", "AdamantiteGlaive", "TitaniumTrident",
	"CobaltWaraxe", "PalladiumWaraxe", "MythrilWaraxe", "OrichalcumWaraxe", "AdamantiteWaraxe", "TitaniumWaraxe",
	"CobaltDrill", "PalladiumDrill", "MythrilDrill", "OrichalcumDrill", "AdamantiteDrill", "TitaniumDrill",
	"CobaltChainsaw", "PalladiumChainsaw", "MythrilChainsaw", "OrichalcumChainsaw", "AdamantiteChainsaw", "TitaniumChainsaw",
	"ChlorophyteClaymore", "ChlorophyteSaber", "ChlorophytePartisan", "ChlorophyteShotbow",
	"ChlorophytePickaxe", "ChlorophyteDrill", "ChlorophyteChainsaw", "ChlorophyteGreataxe",
	"ChlorophyteWarhammer", "ChlorophyteJackhammer",
]

const COBALT_TIER := [
	"CobaltSword", "CobaltWaraxe", "CobaltDrill", "CobaltChainsaw", "CobaltPickaxe",
	"PalladiumSword", "PalladiumPike", "PalladiumWaraxe", "PalladiumDrill", "PalladiumChainsaw", "PalladiumPickaxe",
]

const CHLOROPHYTE_GEAR := [
	"ChlorophyteClaymore", "ChlorophyteSaber", "ChlorophytePartisan", "ChlorophyteShotbow",
	"ChlorophytePickaxe", "ChlorophyteDrill", "ChlorophyteChainsaw", "ChlorophyteGreataxe",
	"ChlorophyteWarhammer", "ChlorophyteJackhammer",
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
	for item_id in ALL_GEAR:
		player.GiveItem(str(item_id), 1)
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await create_timer(0.35).timeout
	await shot("01_all_hardmode_gear_icons")

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.ClearMainInventory()
	equip_set(player, ["CobaltHelmet", "CobaltBreastplate", "CobaltLeggings"])
	player.GiveItem("CopperShortsword", 1)
	for item_id in COBALT_TIER:
		player.GiveItem(str(item_id), 1)
	player.SelectItemById("CobaltSword")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await process_frame
	await create_timer(0.35).timeout
	await shot("02_cobalt_gear_and_armor")
	var cobalt_def := int(player.EffectiveDefense)

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.ChangeLoadout(1)
	player.ClearMainInventory()
	equip_set(player, ["ChlorophyteMask", "ChlorophytePlateMail", "ChlorophyteGreaves"])
	player.GiveItem("CopperShortsword", 1)
	for item_id in CHLOROPHYTE_GEAR:
		player.GiveItem(str(item_id), 1)
	player.SelectItemById("ChlorophyteClaymore")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await process_frame
	await create_timer(0.35).timeout
	await shot("03_chlorophyte_gear_and_armor")

	print("Hardmode gear showcase complete: all_icons=%d cobalt_def=%d chlorophyte_def=%d shotbow=%s" % [
		ALL_GEAR.size(), cobalt_def, int(player.EffectiveDefense),
		str(player.CountInventoryItem("ChlorophyteShotbow"))])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
