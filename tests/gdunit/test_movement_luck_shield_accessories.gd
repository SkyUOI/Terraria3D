extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"LuckyHorseshoe": 158,
	"LuckyClover": 5574,
	"WiltedClover": 5575,
	"RavenFeather": 5576,
	"BandofStarpower": 111,
	"ManaRegenerationBand": 982,
	"SilverBracer": 6156,
	"SilverShield": 6183,
	"RestorationShield": 6188,
	"EoCShield": 3097,
	"ObsidianHorseshoe": 396,
	"Flipper": 187,
	"TigerClimbingGear": 976,
	"ShoeSpikes": 975,
	"ClimbingClaws": 953,
	"DivingGear": 394,
	"LavaCharm": 906,
	"ObsidianRose": 1323,
	"LavaWaders": 908,
	"CelestialShell": 3110,
	"MoonShell": 861,
	"MoonCharm": 485,
	"NeptunesShell": 497,
	"WaterWalkingBoots": 863,
	"ObsidianWaterWalkingBoots": 907,
	"HellfireTreads": 4874,
	"TerrasparkBoots": 5000,
	"AmphibianBoots": 3990,
	"FairyBoots": 3993,
	"FlowerBoots": 3017,
	"SailfishBoots": 3200,
	"FlurryBoots": 1579,
	"ShinyRedBalloon": 159,
	"CloudinaBalloon": 399,
	"BlizzardinaBalloon": 1163,
	"SandstorminaBalloon": 983,
	"BundleofBalloons": 1164,
	"BlizzardinaBottle": 987,
	"SandstorminaBottle": 857,
	"FartinaJar": 1724,
	"HoneyBalloon": 1249,
	"FrogFlipper": 3994,
	"FrogGear": 3995,
	"FrogWebbing": 3996,
	"LavaSkull": 3999,
	"MoltenSkullRose": 4003,
	"ObsidianSkullRose": 4004,
	"FlameWakerBoots": 4822,
	"WhoopieCushion": 215,
}

const RECIPES := [
	{"result": "ManaRegenerationBand", "amount": 1, "ingredients": [["BandofStarpower", 1], ["BandOfRegeneration", 1]]},
	{"result": "SilverShield", "amount": 1, "ingredients": [["SilverBracer", 1], ["ObsidianShield", 1]]},
	{"result": "RestorationShield", "amount": 1, "ingredients": [["ManaRegenerationBand", 1], ["CobaltShield", 1]]},
	{"result": "ObsidianHorseshoe", "amount": 1, "ingredients": [["LuckyHorseshoe", 1], ["ObsidianSkull", 1]]},
	{"result": "TigerClimbingGear", "amount": 1, "ingredients": [["ClimbingClaws", 1], ["ShoeSpikes", 1]]},
	{"result": "DivingGear", "amount": 1, "ingredients": [["Flipper", 1], ["DivingHelmet", 1]]},
	{"result": "LavaWaders", "amount": 1, "ingredients": [["ObsidianWaterWalkingBoots", 1], ["LavaCharm", 1], ["ObsidianRose", 1]]},
	{"result": "CelestialShell", "amount": 1, "ingredients": [["CelestialStone", 1], ["MoonShell", 1]]},
	{"result": "MoonShell", "amount": 1, "ingredients": [["MoonCharm", 1], ["NeptunesShell", 1]]},
	{"result": "ObsidianWaterWalkingBoots", "amount": 1, "ingredients": [["WaterWalkingBoots", 1], ["ObsidianSkull", 1]]},
	{"result": "HellfireTreads", "amount": 1, "ingredients": [["FlameWakerBoots", 1], ["SpectreBoots", 1]]},
	{"result": "TerrasparkBoots", "amount": 1, "ingredients": [["FrostsparkBoots", 1], ["LavaWaders", 1]]},
	{"result": "AmphibianBoots", "amount": 1, "ingredients": [["SailfishBoots", 1], ["FrogLeg", 1]]},
	{"result": "FairyBoots", "amount": 1, "ingredients": [["SpectreBoots", 1], ["FlowerBoots", 1]]},
	{"result": "CloudinaBalloon", "amount": 1, "ingredients": [["CloudInABottle", 1], ["ShinyRedBalloon", 1]]},
	{"result": "BlizzardinaBalloon", "amount": 1, "ingredients": [["BlizzardinaBottle", 1], ["ShinyRedBalloon", 1]]},
	{"result": "SandstorminaBalloon", "amount": 1, "ingredients": [["SandstorminaBottle", 1], ["ShinyRedBalloon", 1]]},
	{"result": "BundleofBalloons", "amount": 1, "ingredients": [["CloudinaBalloon", 1], ["BlizzardinaBalloon", 1], ["SandstorminaBalloon", 1]]},
	{"result": "BlizzardinaBottle", "amount": 1, "ingredients": [["CloudInABottle", 1], ["FrostCore", 1]]},
	{"result": "SandstorminaBottle", "amount": 1, "ingredients": [["CloudInABottle", 1], ["AncientBattleArmorMaterial", 1]]},
	{"result": "FartinaJar", "amount": 1, "ingredients": [["CloudInABottle", 1], ["WhoopieCushion", 1]]},
	{"result": "HoneyBalloon", "amount": 1, "ingredients": [["ShinyRedBalloon", 1], ["HoneyComb", 1]]},
	{"result": "FrogFlipper", "amount": 1, "ingredients": [["FrogLeg", 1], ["Flipper", 1]]},
	{"result": "FrogGear", "amount": 1, "ingredients": [["FrogFlipper", 1], ["TigerClimbingGear", 1]]},
	{"result": "FrogWebbing", "amount": 1, "ingredients": [["FrogLeg", 1], ["TigerClimbingGear", 1]]},
	{"result": "LavaSkull", "amount": 1, "ingredients": [["ObsidianSkull", 1], ["LavaCharm", 1]]},
	{"result": "MoltenSkullRose", "amount": 1, "ingredients": [["ObsidianSkullRose", 1], ["LavaCharm", 1]]},
	{"result": "ObsidianSkullRose", "amount": 1, "ingredients": [["ObsidianSkull", 1], ["ObsidianRose", 1]]},
]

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


func _clear_accessories(player: CharacterBody3D) -> void:
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearMainInventory()


func test_movement_luck_shield_items_icons_and_recipes() -> void:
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
	for recipe in RECIPES:
		var result_id := str(recipe["result"])
		var ingredients: Array = recipe["ingredients"]
		player.ClearMainInventory()
		for entry in ingredients:
			player.GiveItem(str(entry[0]), int(entry[1]))
		assert_bool(player.CraftItemInGraveyardForTest(result_id)).override_failure_message(
			result_id + " recipe should craft").is_true()
		assert_int(int(player.CountInventoryItem(result_id))).override_failure_message(
			result_id + " result count").is_equal(int(recipe.get("amount", 1)))
		for entry in ingredients:
			assert_int(int(player.CountInventoryItem(str(entry[0])))).override_failure_message(
				result_id + " should consume " + str(entry[0])).is_equal(0)
		player.ClearMainInventory()
		for idx in range(ingredients.size()):
			var entry = ingredients[idx]
			var qty := int(entry[1])
			if idx == ingredients.size() - 1:
				qty -= 1
			if qty > 0:
				player.GiveItem(str(entry[0]), qty)
		assert_bool(player.CraftItemInGraveyardForTest(result_id)).override_failure_message(
			result_id + " recipe should fail when short").is_false()
	await Helper.dispose_world(self, world)


func test_movement_luck_shield_equipment_hooks() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# PlayerLuck already reads these accessory ids: verify equipped luck bonus values.
	player.LuckOverrideForTest = NAN
	for row in [
		["LuckyHorseshoe", 0.05], ["LuckyClover", 0.03],
		["WiltedClover", -0.10], ["RavenFeather", -0.10],
	]:
		_clear_accessories(player)
		player.GiveItem(str(row[0]), 1)
		assert_bool(player.EquipAccessory(str(row[0]))).override_failure_message(
			"EquipAccessory failed for " + str(row[0])).is_true()
		player.RecalculateLuck()
		assert_bool(absf(float(player.EquipmentBasedLuckBonus) - float(row[1])) < 0.001).override_failure_message(
			"%s luck bonus expected %.2f got %.2f" % [str(row[0]), float(row[1]), float(player.EquipmentBasedLuckBonus)]).is_true()

	# Defense/mana/life-regen and shield-raise hooks from Item.cs fields.
	for row in [
		{"id": "BandofStarpower", "def": 0, "mana": 40, "regen": 0.0, "shield": false},
		{"id": "ManaRegenerationBand", "def": 0, "mana": 40, "regen": 2.0, "shield": false},
		{"id": "SilverShield", "def": 2, "mana": 0, "regen": 0.0, "shield": true},
		{"id": "RestorationShield", "def": 1, "mana": 40, "regen": 2.0, "shield": true},
		{"id": "EoCShield", "def": 2, "mana": 0, "regen": 0.0, "shield": true},
		{"id": "ObsidianHorseshoe", "def": 0, "mana": 0, "regen": 0.0, "shield": false},
	]:
		_clear_accessories(player)
		var base_def := int(player.EffectiveDefense)
		var base_mana := int(player.EffectiveMaxMana)
		var base_regen := float(player.LifeRegenBonus)
		var item_id := str(row["id"])
		player.GiveItem(item_id, 1)
		assert_bool(player.EquipAccessory(item_id)).override_failure_message(
			"EquipAccessory failed for " + item_id).is_true()
		assert_int(int(player.EffectiveDefense)).override_failure_message(item_id + " defense").is_equal(base_def + int(row["def"]))
		assert_int(int(player.EffectiveMaxMana)).override_failure_message(item_id + " mana").is_equal(base_mana + int(row["mana"]))
		assert_bool(absf(float(player.LifeRegenBonus) - (base_regen + float(row["regen"]))) < 0.001).override_failure_message(
			item_id + " life regen").is_true()
		assert_bool(bool(player.SpecialEquip.HasSentryBackpackShield)).override_failure_message(
			item_id + " HasRaisableShield").is_equal(bool(row["shield"]))

	player.SpecialEquip.ClearAccessoriesForTest()
	await Helper.dispose_world(self, world)
