extends SceneTree

# Rendered Vulkan showcase for Ancient armor variants and Forbidden armor:
# 01: Inventory with all 19 icons (15 Ancient armor pieces, 3 Forbidden armor pieces,
#     Forbidden Fragment).
# 02: Ancient Shadow armor equipped with Ancient armor icons in inventory.
# 03: Forbidden armor equipped with Forbidden Fragment and related icons in inventory.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")

const ALL_ITEMS := [
	"AncientIronHelmet", "AncientGoldHelmet", "AncientShadowHelmet", "AncientShadowScalemail",
	"AncientShadowGreaves", "AncientNecroHelmet", "AncientCobaltHelmet", "AncientCobaltBreastplate",
	"AncientCobaltLeggings", "AncientHallowedMask", "AncientHallowedHelmet", "AncientHallowedHeadgear",
	"AncientHallowedHood", "AncientHallowedPlateMail", "AncientHallowedGreaves",
	"AncientBattleArmorHat", "AncientBattleArmorShirt", "AncientBattleArmorPants",
	"AncientBattleArmorMaterial",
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
	for p in pieces:
		player.GiveItem(str(p), 1)
		if not player.EquipSelectedArmor(str(p)):
			push_error("Equip failed: " + str(p))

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
	for item_id in ALL_ITEMS:
		player.GiveItem(str(item_id), 1)
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await create_timer(0.35).timeout
	await shot("01_all_ancient_and_forbidden_icons")

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.ClearMainInventory()
	equip_set(player, ["AncientShadowHelmet", "AncientShadowScalemail", "AncientShadowGreaves"])
	player.GiveItem("CopperShortsword", 1)
	for item_id in ["AncientIronHelmet", "AncientGoldHelmet", "AncientNecroHelmet",
			"AncientCobaltHelmet", "AncientCobaltBreastplate", "AncientCobaltLeggings",
			"AncientHallowedMask", "AncientHallowedHelmet", "AncientHallowedHeadgear",
			"AncientHallowedHood", "AncientHallowedPlateMail", "AncientHallowedGreaves"]:
		player.GiveItem(str(item_id), 1)
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await process_frame
	await create_timer(0.35).timeout
	await shot("02_ancient_shadow_armor_equipped")
	var shadow_def := int(player.EffectiveDefense)

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.ClearMainInventory()
	equip_set(player, ["AncientBattleArmorHat", "AncientBattleArmorShirt", "AncientBattleArmorPants"])
	player.GiveItem("CopperShortsword", 1)
	player.GiveItem("AncientBattleArmorMaterial", 3)
	for item_id in ["AncientHallowedMask", "AncientHallowedPlateMail", "AncientHallowedGreaves"]:
		player.GiveItem(str(item_id), 1)
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await process_frame
	await create_timer(0.35).timeout
	await shot("03_forbidden_armor_equipped")

	print("Ancient forbidden armor showcase complete: items=%d shadow_def=%d forbidden_def=%d" % [
		ALL_ITEMS.size(), shadow_def, int(player.EffectiveDefense)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
