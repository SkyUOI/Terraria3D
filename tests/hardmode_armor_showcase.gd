extends SceneTree

# Rendered Vulkan showcase for hardmode ore armor sets:
# 01: Inventory with all 30 Cobalt/Palladium/Mythril/Orichalcum/Adamantite/Titanium armor icons.
# 02: Titanium set equipped in the equipment panel (TitaniumMask/Breastplate/Leggings).
# 03: Cobalt magic set equipped (CobaltHat/Breastplate/Leggings).
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")

const ALL_ITEMS := [
	"CobaltHat", "CobaltHelmet", "CobaltMask", "CobaltBreastplate", "CobaltLeggings",
	"PalladiumMask", "PalladiumHelmet", "PalladiumHeadgear", "PalladiumBreastplate", "PalladiumLeggings",
	"MythrilHood", "MythrilHelmet", "MythrilHat", "MythrilChainmail", "MythrilGreaves",
	"OrichalcumMask", "OrichalcumHelmet", "OrichalcumHeadgear", "OrichalcumBreastplate", "OrichalcumLeggings",
	"AdamantiteHeadgear", "AdamantiteHelmet", "AdamantiteMask", "AdamantiteBreastplate", "AdamantiteLeggings",
	"TitaniumMask", "TitaniumHelmet", "TitaniumHeadgear", "TitaniumBreastplate", "TitaniumLeggings",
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
	for item_id in ALL_ITEMS:
		player.GiveItem(str(item_id), 1)
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await create_timer(0.35).timeout
	await shot("01_all_hardmode_armor_icons")

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.ClearMainInventory()
	player.GiveItem("CopperShortsword", 1)
	equip_set(player, ["TitaniumMask", "TitaniumBreastplate", "TitaniumLeggings"])
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await process_frame
	await create_timer(0.35).timeout
	await shot("02_titanium_set_equipped")

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.ClearMainInventory()
	player.GiveItem("CopperShortsword", 1)
	equip_set(player, ["CobaltHat", "CobaltBreastplate", "CobaltLeggings"])
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await process_frame
	await create_timer(0.35).timeout
	await shot("03_cobalt_magic_set_equipped")

	print("Hardmode armor showcase complete: defense=%d max_mana=%d magic_bonus=%.2f" % [
		int(player.EffectiveDefense), int(player.EffectiveMaxMana),
		float(player.MagicDamageMultiplier)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
