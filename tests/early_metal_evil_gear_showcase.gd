extends SceneTree

# Rendered Vulkan showcase for early metal tools and Corruption/Crimson gear:
# 01: Inventory with all 17 icons (7 Copper/Iron/Silver/Gold hammer/axe, Cactus sword/pickaxe,
#     Light's Bane/Nightmare Pickaxe/Demon Bow, Blood Butcherer/Deathbringer Pickaxe/Tendon Bow,
#     Bone Sword and Bone Pickaxe).
# 02: Shadow armor equipped with Corruption weapons/tools in inventory.
# 03: Crimson armor equipped with Crimson weapons/tools in inventory.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")

const ALL_ITEMS := [
	"CopperHammer", "IronHammer", "SilverHammer", "GoldHammer",
	"IronAxe", "SilverAxe", "GoldAxe", "CactusSword", "CactusPickaxe",
	"LightsBane", "NightmarePickaxe", "DemonBow",
	"BloodButcherer", "DeathbringerPickaxe", "TendonBow", "BoneSword", "BonePickaxe",
]

const CORRUPT_GEAR := ["LightsBane", "NightmarePickaxe", "DemonBow", "BoneSword", "BonePickaxe"]
const CRIMSON_GEAR := ["BloodButcherer", "DeathbringerPickaxe", "TendonBow", "BoneSword", "BonePickaxe"]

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
	for item_id in ALL_ITEMS:
		player.GiveItem(str(item_id), 1)
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await create_timer(0.35).timeout
	await shot("01_all_early_metal_and_evil_gear_icons")

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.ClearMainInventory()
	equip_set(player, ["ShadowHelmet", "ShadowScalemail", "ShadowGreaves"])
	player.GiveItem("CopperShortsword", 1)
	for item_id in CORRUPT_GEAR:
		player.GiveItem(str(item_id), 1)
	player.SelectItemById("LightsBane")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await process_frame
	await create_timer(0.35).timeout
	await shot("02_shadow_armor_and_corrupt_gear")
	var shadow_def := int(player.EffectiveDefense)

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.ClearMainInventory()
	equip_set(player, ["CrimsonHelmet", "CrimsonScalemail", "CrimsonGreaves"])
	player.GiveItem("CopperShortsword", 1)
	for item_id in CRIMSON_GEAR:
		player.GiveItem(str(item_id), 1)
	player.SelectItemById("BloodButcherer")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await process_frame
	await create_timer(0.35).timeout
	await shot("03_crimson_armor_and_crimson_gear")

	print("Early metal evil gear showcase complete: items=%d shadow_def=%d crimson_def=%d" % [
		ALL_ITEMS.size(), shadow_def, int(player.EffectiveDefense)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
