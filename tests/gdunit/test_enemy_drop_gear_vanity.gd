extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"CopperWatch": 15,
	"DepthMeter": 18,
	"TallyCounter": 3095,
	"WormHook": 3023,
	"TendonHook": 3020,
	"IlluminantHook": 3022,
	"AmmoCycler4": 6168,
	"BunnyHood": 243,
	"ArchaeologistsHat": 251,
	"RobotHat": 263,
	"RuneHat": 754,
	"RuneRobe": 755,
	"MummyMask": 870,
	"MummyShirt": 871,
	"MummyPants": 872,
	"MoonMask": 2801,
	"SunMask": 2802,
	"LamiaHat": 3786,
	"LamiaShirt": 3785,
	"LamiaPants": 3784,
	"UnicornonaStick": 856,
	"PedguinHat": 3757,
	"PedguinShirt": 3758,
	"PedguinPants": 3759,
	"CarbonGuitar": 4057,
	"Harpoon": 160,
	"SpikyBall": 161,
	"Shroomerang": 4764,
	"DaedalusStormbow": 3029,
	"ZombieArm": 1304,
	"Rally": 3285,
	"Hook": 118,
	"GoldenKey": 327,
	"BoneWand": 932,
	"BoneFeather": 1517,
	"FireFeather": 1518,
	"IceFeather": 1519,
	"BrokenBatWing": 1520,
	"RedHusk": 1115,
	"CyanHusk": 1116,
	"VioletHusk": 1117,
	"PurpleMucos": 1118,
	"BlackInk": 1119,
	"AncientCloth": 3794,
	"Coal": 1922,
	"StinkPotion": 2353,
	"RedPotion": 678,
	"Extractinator": 997,
	"RodofDiscord": 1326,
}

const DROP_EXPECTATIONS := {
	"JungleBat": ["DepthMeter"],
	"SporeBat": ["DepthMeter", "Shroomerang"],
	"Crawdad": ["DepthMeter", "Rally"],
	"Salamander": ["DepthMeter", "Rally"],
	"CorruptBunny": ["BunnyHood"],
	"CrimsonBunny": ["BunnyHood"],
	"CorruptPenguin": ["PedguinHat", "PedguinShirt", "PedguinPants"],
	"DoctorBones": ["ArchaeologistsHat"],
	"AnglerFish": ["RobotHat"],
	"RuneWizard": ["RuneHat", "RuneRobe"],
	"Mummy": ["MummyMask", "MummyShirt", "MummyPants"],
	"BloodMummy": ["MummyMask", "MummyShirt", "MummyPants"],
	"DesertLamiaLight": ["SunMask", "LamiaHat", "LamiaShirt", "LamiaPants"],
	"DesertLamiaDark": ["MoonMask", "LamiaHat", "LamiaShirt", "LamiaPants"],
	"Unicorn": ["UnicornonaStick"],
	"FlyingFish": ["CarbonGuitar"],
	"BigMimicCorruption": ["WormHook"],
	"BigMimicCrimson": ["TendonHook"],
	"BigMimicHallow": ["DaedalusStormbow", "IlluminantHook", "AmmoCycler4"],
	"BigMimicJungle": ["StinkPotion", "Coal", "RedPotion"],
	"CochinealBeetle": ["RedHusk"],
	"CyanBeetle": ["CyanHusk"],
	"LacBeetle": ["VioletHusk"],
	"SeaSnail": ["PurpleMucos"],
	"Squid": ["BlackInk"],
	"DesertGhoul": ["AncientCloth"],
	"DesertGhoulHallow": ["AncientCloth"],
	"RedDevil": ["FireFeather"],
	"IceGolem": ["IceFeather"],
	"VampireBat": ["BrokenBatWing"],
	"BlueArmoredBonesSword": ["BoneFeather"],
	"HellArmoredBonesMace": ["BoneFeather"],
	"RustyArmoredBonesAxe": ["BoneFeather"],
	"UndeadMiner": ["Hook"],
	"DungeonSlime": ["GoldenKey"],
	"AngryBones": ["BoneWand", "TallyCounter", "GoldenKey"],
	"AngryBonesBig": ["BoneWand", "TallyCounter", "GoldenKey"],
	"LibrarianSkeleton": ["BoneWand", "TallyCounter", "GoldenKey"],
	"IceMimic": ["Extractinator"],
	"ChaosElemental": ["RodofDiscord"],
	"GoblinPeon": ["Harpoon", "SpikyBall"],
	"GoblinArcher": ["Harpoon", "SpikyBall"],
	"Zombie": ["ZombieArm"],
	"ZombieRaincoat": ["ZombieArm"],
	"PincushionZombie": ["ZombieArm"],
}


func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func test_enemy_drop_items_recipe_equipment_and_bestiary() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for item_id in ITEMS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(ITEMS[item_id]))).override_failure_message(
			"Missing icon for " + str(item_id)).is_true()
		var name_key := "Items.ItemName." + str(item_id)
		var translated := str(TranslationServer.translate(name_key))
		assert_bool(translated != name_key and not translated.is_empty() and not translated.contains("{$")).override_failure_message(
			"Missing vanilla item name for " + str(item_id)).is_true()
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Registered item missing from inventory: " + str(item_id)).is_equal(1)

	# CopperWatch Recipe.cs: CopperBar x10 + Chain x1 @ WorkBench.
	player.ClearMainInventory()
	player.GiveItem("CopperBar", 10)
	player.GiveItem("Chain", 1)
	assert_bool(player.CraftItem("CopperWatch")).override_failure_message("CopperWatch recipe should craft").is_true()
	assert_int(int(player.CountInventoryItem("CopperWatch"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("CopperBar"))).is_equal(0)
	assert_int(int(player.CountInventoryItem("Chain"))).is_equal(0)
	player.ClearMainInventory()
	player.GiveItem("CopperBar", 9)
	player.GiveItem("Chain", 1)
	assert_bool(player.CraftItem("CopperWatch")).override_failure_message("CopperWatch recipe should fail when short").is_false()

	# Hooks/info accessories equip; Chaos Cylinder grants its vanilla +8% ranged damage.
	player.ClearMainInventory()
	player.GiveItem("WormHook", 1)
	assert_bool(player.EquipAccessory("WormHook")).override_failure_message("WormHook should equip as accessory").is_true()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearMainInventory()
	player.GiveItem("AmmoCycler4", 1)
	var base_ranged := float(player.RangedDamageMultiplier)
	assert_bool(player.EquipAccessory("AmmoCycler4")).override_failure_message("AmmoCycler4 should equip as accessory").is_true()
	assert_bool(absf(float(player.RangedDamageMultiplier) - (base_ranged + 0.08)) <= 0.0006).override_failure_message(
		"Chaos Cylinder should add 8%% ranged damage, got multiplier %.4f from %.4f" % [float(player.RangedDamageMultiplier), base_ranged]).is_true()
	player.SpecialEquip.ClearAccessoriesForTest()

	var ui = world.get_node("MainGameUI")
	for type_id in DROP_EXPECTATIONS:
		for _i in range(50):
			world.WorldEvents.RecordBestiaryKill(str(type_id))
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	assert_object(book).is_not_null()
	if book != null: book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var drop_list = ui.find_child("BestiaryDropList", true, false)
	assert_object(drop_list).is_not_null()
	for type_id in DROP_EXPECTATIONS:
		var entry = ui.find_child("Entry_" + str(type_id), true, false)
		assert_object(entry).override_failure_message("Missing Bestiary entry " + str(type_id)).is_not_null()
		if entry == null: continue
		entry.emit_signal("pressed")
		await get_tree().process_frame
		var found: Dictionary = {}
		if drop_list != null:
			for row in drop_list.get_children():
				found[str(row.get_meta("item_id", ""))] = true
		for item_id in DROP_EXPECTATIONS[type_id]:
			assert_bool(found.has(str(item_id))).override_failure_message(
				"Bestiary drop row missing %s for %s (has %s)" % [str(item_id), str(type_id), str(found.keys())]).is_true()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
