extends SceneTree

# Rendered Vulkan showcase for the special Hardmode / post-Plantera armor sets:
# 01: Inventory with all 34 Hallowed/Chlorophyte/Turtle/Beetle/Shroomite/Spectre/
#     Frost/Gladiator armor pieces plus 7 vanilla crafting materials.
# 02: Chlorophyte melee set equipped (Mask / Plate Mail / Greaves).
# 03: Spectre damage set equipped in loadout 1 (Spectre Mask / Robe / Pants).
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")

const ALL_ITEMS := [
	"HallowedHelmet", "HallowedHeadgear", "HallowedMask", "HallowedHood", "HallowedPlateMail", "HallowedGreaves",
	"ChlorophyteMask", "ChlorophyteHelmet", "ChlorophyteHeadgear", "ChlorophyteVisor", "ChlorophytePlateMail", "ChlorophyteGreaves",
	"TurtleHelmet", "TurtleScaleMail", "TurtleLeggings",
	"BeetleHelmet", "BeetleScaleMail", "BeetleShell", "BeetleLeggings",
	"ShroomiteHeadgear", "ShroomiteMask", "ShroomiteHelmet", "ShroomiteBreastplate", "ShroomiteLeggings",
	"SpectreHood", "SpectreRobe", "SpectrePants", "SpectreMask",
	"FrostHelmet", "FrostBreastplate", "FrostLeggings",
	"GladiatorHelmet", "GladiatorBreastplate", "GladiatorLeggings",
	"ChlorophyteOre", "ChlorophyteBar", "TurtleShell", "ShroomiteBar",
	"GlowingMushroom", "SpectreBar", "FrostCore",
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
	await shot("01_all_hardmode_armor_and_materials")

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.ClearMainInventory()
	player.GiveItem("CopperShortsword", 1)
	equip_set(player, ["ChlorophyteMask", "ChlorophytePlateMail", "ChlorophyteGreaves"])
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await process_frame
	await create_timer(0.35).timeout
	await shot("02_chlorophyte_melee_set_equipped")
	var chloro_def := int(player.EffectiveDefense)
	var chloro_melee := float(player.MeleeDamageMultiplier)
	var chloro_crit := int(player.MeleeCritChance)

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.ChangeLoadout(1)
	player.ClearMainInventory()
	player.GiveItem("CopperShortsword", 1)
	equip_set(player, ["SpectreMask", "SpectreRobe", "SpectrePants"])
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await process_frame
	await create_timer(0.35).timeout
	await shot("03_spectre_damage_set_equipped")

	print("Hardmode armor special showcase complete: chloro_def=%d chloro_melee=%.2f chloro_crit=%d spectre_def=%d spectre_magic=%.2f spectre_mana=%d" % [
		chloro_def, chloro_melee, chloro_crit, int(player.EffectiveDefense),
		float(player.MagicDamageMultiplier), int(player.EffectiveMaxMana)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
