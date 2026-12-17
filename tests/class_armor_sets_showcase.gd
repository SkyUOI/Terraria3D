extends SceneTree

# Rendered Vulkan showcase for the classic / class armor sets:
# 01: Inventory with all 27 armor pieces and 6 crafting material icons.
# 02: Spooky armor set equipped (summoner set: minion cap and summon damage).
# 03: Shadow armor set equipped in loadout 1 (all-class +5% crit per piece).
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")

const ALL_ITEMS := ["ShadowHelmet", "ShadowScalemail", "ShadowGreaves", "CrimsonHelmet", "CrimsonScalemail", "CrimsonGreaves", "JungleHat", "JungleShirt", "JunglePants", "BeeHeadgear", "BeeBreastplate", "BeeGreaves", "NecroHelmet", "NecroBreastplate", "NecroGreaves", "ObsidianHelm", "ObsidianShirt", "ObsidianPants", "SpookyHelmet", "SpookyBreastplate", "SpookyLeggings", "TikiMask", "TikiShirt", "TikiPants", "FossilHelm", "FossilShirt", "FossilPants", "DemoniteBar", "CrimtaneBar", "JungleSpores", "Vine", "Cobweb", "FossilOre"]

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
	await shot("01_all_class_armor_and_materials")

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.ClearMainInventory()
	player.GiveItem("CopperShortsword", 1)
	equip_set(player, ["SpookyHelmet", "SpookyBreastplate", "SpookyLeggings"])
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await process_frame
	await create_timer(0.35).timeout
	await shot("02_spooky_armor_equipped")
	var spooky_defense := int(player.EffectiveDefense)
	var spooky_minions := int(player.MaxMinionCount)
	var spooky_summon := float(player.SummonDamageMultiplier)

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.ChangeLoadout(1)
	player.ClearMainInventory()
	player.GiveItem("CopperShortsword", 1)
	equip_set(player, ["ShadowHelmet", "ShadowScalemail", "ShadowGreaves"])
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await process_frame
	await create_timer(0.35).timeout
	await shot("03_shadow_armor_equipped")

	print("Class armor showcase complete: spooky_def=%d spooky_minions=%d spooky_summon=%.2f shadow_def=%d shadow_crit=%d" % [
		spooky_defense, spooky_minions, spooky_summon, int(player.EffectiveDefense),
		int(player.MagicCritChance)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
