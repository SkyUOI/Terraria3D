extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"Shackle": 216,
	"JellyfishNecklace": 1303,
	"AncientHorn": 3771,
	"BatMountItem": 5597,
	"SnakeBand": 6157,
	"WickedArmlet": 6159,
	"SnappingStone": 6167,
	"UmbrellaHat": 1243,
	"Skull": 1274,
	"GiantBow": 1906,
	"DjinnsCurse": 3770,
	"RockGolemHead": 4761,
	"AntlionClaw": 3772,
	"Glowstick": 282,
	"GreaterHealingPotion": 499,
	"GreaterManaPotion": 500,
	"LunarTabletFragment": 2766,
	"SolarTablet": 2767,
	"Geode": 4400,
	"SpiffoPlush": 5332,
	"LizardEgg": 1172,
}

const DROP_EXPECTATIONS := {
	"Lihzahrd": ["LizardEgg", "LunarTabletFragment"],
	"FlyingSnake": ["LizardEgg", "LunarTabletFragment"],
	"LihzahrdCrawler": ["LizardEgg", "LunarTabletFragment"],
	"PinkJellyfish": ["JellyfishNecklace", "Glowstick"],
	"GreenJellyfish": ["JellyfishNecklace", "Glowstick"],
	"ZombieRaincoat": ["Glowstick", "Shackle"],
	"FlyingFish": ["Glowstick"],
	"BigMimicCorruption": ["GreaterHealingPotion", "GreaterManaPotion"],
	"BigMimicCrimson": ["GreaterHealingPotion", "GreaterManaPotion"],
	"BigMimicHallow": ["GreaterHealingPotion", "GreaterManaPotion"],
	"WalkingAntlion": ["AntlionClaw"],
	"FlyingAntlion": ["AntlionClaw"],
	"GiantWalkingAntlion": ["AntlionClaw"],
	"GiantFlyingAntlion": ["AntlionClaw"],
	"UmbrellaSlime": ["UmbrellaHat"],
	"SlimeRibbonWhite": ["GiantBow"],
	"SlimeRibbonYellow": ["GiantBow"],
	"SlimeRibbonGreen": ["GiantBow"],
	"SlimeRibbonRed": ["GiantBow"],
	"HeadacheSkeleton": ["Skull"],
	"SporeSkeleton": ["Skull"],
	"Zombie": ["Shackle"],
	"PincushionZombie": ["Shackle"],
	"RockGolem": ["RockGolemHead"],
	"GraniteFlyer": ["SnappingStone", "Geode"],
	"DesertBeast": ["AncientHorn"],
	"DesertDjinn": ["DjinnLamp", "DjinnsCurse"],
	"DesertLamiaLight": ["SnakeBand"],
	"DesertLamiaDark": ["SnakeBand"],
	"CrimsonAxe": ["WickedArmlet"],
	"CursedHammer": ["WickedArmlet"],
	"VampireBat": ["BatMountItem"],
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


func test_remaining_enemy_drop_items_recipe_equipment_and_bestiary() -> void:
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

	# Solar Tablet recipe: 8 Solar Tablet Fragments @ Mythril Anvil.
	player.ClearMainInventory()
	player.GiveItem("LunarTabletFragment", 8)
	assert_bool(player.CraftItem("SolarTablet")).override_failure_message("SolarTablet recipe should craft").is_true()
	assert_int(int(player.CountInventoryItem("SolarTablet"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("LunarTabletFragment"))).is_equal(0)
	player.ClearMainInventory()
	player.GiveItem("LunarTabletFragment", 7)
	assert_bool(player.CraftItem("SolarTablet")).override_failure_message("SolarTablet recipe should fail when short").is_false()

	# Shackle gives +1 defense; new accessories equip as accessories.
	player.ClearMainInventory()
	player.GiveItem("Shackle", 1)
	var base_defense := int(player.EffectiveDefense)
	assert_bool(player.EquipAccessory("Shackle")).override_failure_message("Shackle should equip as accessory").is_true()
	assert_int(int(player.EffectiveDefense)).override_failure_message(
		"Shackle should add 1 defense").is_equal(base_defense + 1)
	player.SpecialEquip.ClearAccessoriesForTest()
	for acc in ["SnakeBand", "WickedArmlet", "SnappingStone", "AncientHorn", "BatMountItem", "JellyfishNecklace"]:
		player.ClearMainInventory()
		player.GiveItem(str(acc), 1)
		assert_bool(player.EquipAccessory(str(acc))).override_failure_message(
			str(acc) + " should equip as accessory").is_true()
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
