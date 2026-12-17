extends SceneTree

# Rendered Vulkan showcase for the vanilla accessory batch:
# 01: Inventory with all 47 emblems/gloves/quivers/shields/boots/mana accessories.
# 02: Combat setup equipped: Warrior Emblem, Avenger Emblem, Destroyer Emblem,
#     Mechanical Glove, Celestial Stone.
# 03: Summon/ranged/defense setup equipped: Necromantic Scroll, Papyrus Scarab,
#     Magic Quiver, Ankh Shield, Lightning Boots.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")

const ALL_ACCESSORIES := ["SorcererEmblem", "WarriorEmblem", "RangerEmblem", "SummonerEmblem", "EyeoftheGolem", "NecromanticScroll", "AvengerEmblem", "DestroyerEmblem", "FeralClaws", "TitanGlove", "PowerGlove", "MechanicalGlove", "MagmaStone", "FireGauntlet", "BerserkerGlove", "CelestialStone", "PutridScent", "HerculesBeetle", "PapyrusScarab", "PygmyNecklace", "RifleScope", "SniperScope", "ReconScope", "MagicQuiver", "StalkersQuiver", "MoltenQuiver", "MoonStone", "CobaltShield", "ObsidianShield", "ObsidianSkull", "AnkhShield", "PaladinsShield", "FrozenShield", "HeroShield", "FleshKnuckles", "Aglet", "AnkletoftheWind", "RocketBoots", "SpectreBoots", "IceSkates", "LightningBoots", "FrostsparkBoots", "NaturesGift", "ManaFlower", "MagnetFlower", "ManaCloak", "DivingHelmet"]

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
	for item_id in ALL_ACCESSORIES:
		player.GiveItem(str(item_id), 1)
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await create_timer(0.35).timeout
	await shot("01_all_accessory_icons")

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.ClearMainInventory()
	player.GiveItem("CopperShortsword", 1)
	for item_id in ["WarriorEmblem", "AvengerEmblem", "DestroyerEmblem", "MechanicalGlove", "CelestialStone"]:
		player.GiveItem(str(item_id), 1)
		player.EquipAccessory(str(item_id))
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await process_frame
	await create_timer(0.35).timeout
	await shot("02_combat_accessories_equipped")
	var combat_defense := int(player.EffectiveDefense)
	var combat_melee := float(player.MeleeDamageMultiplier)
	var combat_crit := int(player.MeleeCritChance)

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.ChangeLoadout(1)
	player.ClearMainInventory()
	player.GiveItem("CopperShortsword", 1)
	for item_id in ["NecromanticScroll", "PapyrusScarab", "MagicQuiver", "AnkhShield", "LightningBoots"]:
		player.GiveItem(str(item_id), 1)
		player.EquipAccessory(str(item_id))
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await process_frame
	await create_timer(0.35).timeout
	await shot("03_support_accessories_equipped")

	print("Accessory batch showcase complete: combat_def=%d combat_melee=%.2f combat_crit=%d support_def=%d minions=%d ammo_save=%.2f" % [
		combat_defense, combat_melee, combat_crit, int(player.EffectiveDefense),
		int(player.MaxMinionCount), float(player.AmmoSaveChance)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
