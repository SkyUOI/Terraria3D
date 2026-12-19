extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-RECIPE-APPROXIMATION-PARITY-BATCH: 55 mismatched vanilla
# Recipe.cs entries aligned to source quantities/ingredients/stations, and 10 invented
# recipes without any Recipe.cs source removed.
const RECIPES := [
	{"result": "AdamantiteForge", "amount": 1, "ingredients": [["AdamantiteOre", 30], ["Hellforge", 1]]},
	{"result": "AmethystStaff", "amount": 1, "ingredients": [["CopperBar", 7], ["Amethyst", 8]]},
	{"result": "BorealWoodSofa", "amount": 1, "ingredients": [["BorealWood", 5], ["Silk", 2]]},
	{"result": "CopperBroadsword", "amount": 1, "ingredients": [["CopperBar", 6]]},
	{"result": "CopperChainmail", "amount": 1, "ingredients": [["CopperBar", 20]]},
	{"result": "CopperGreaves", "amount": 1, "ingredients": [["CopperBar", 16]]},
	{"result": "CopperHelmet", "amount": 1, "ingredients": [["CopperBar", 12]]},
	{"result": "CrystalBed", "amount": 1, "ingredients": [["CrystalBlock", 40], ["Silk", 5]]},
	{"result": "CrystalBookCase", "amount": 1, "ingredients": [["CrystalBlock", 50], ["Book", 10]]},
	{"result": "CrystalCandelabra", "amount": 1, "ingredients": [["CrystalBlock", 10], ["Torch", 3]]},
	{"result": "CrystalCandle", "amount": 1, "ingredients": [["CrystalBlock", 8], ["Torch", 1]]},
	{"result": "CrystalChandelier", "amount": 1, "ingredients": [["CrystalBlock", 10], ["Torch", 4], ["Chain", 1]]},
	{"result": "CrystalChest", "amount": 1, "ingredients": [["CrystalBlock", 20], ["IronBar", 2]]},
	{"result": "CrystalClock", "amount": 1, "ingredients": [["IronBar", 3], ["CrystalBlock", 25]]},
	{"result": "CrystalLamp", "amount": 1, "ingredients": [["Torch", 1], ["CrystalBlock", 6]]},
	{"result": "CrystalLantern", "amount": 1, "ingredients": [["CrystalBlock", 15], ["Torch", 1]]},
	{"result": "CrystalPiano", "amount": 1, "ingredients": [["Bone", 4], ["CrystalBlock", 40], ["Book", 1]]},
	{"result": "CrystalSink", "amount": 1, "ingredients": [["CrystalBlock", 15], ["WaterBucket", 1]]},
	{"result": "CrystalSofaHowDoesThatEvenWork", "amount": 1, "ingredients": [["CrystalBlock", 12], ["Silk", 2]]},
	{"result": "DiamondStaff", "amount": 1, "ingredients": [["PlatinumBar", 7], ["Diamond", 8]]},
	{"result": "DynastySofa", "amount": 1, "ingredients": [["DynastyWood", 5], ["Silk", 2]]},
	{"result": "EmptyBucket", "amount": 1, "ingredients": [["IronBar", 2]]},
	{"result": "Excalibur", "amount": 1, "ingredients": [["HallowedBar", 12]]},
	{"result": "FleshSofa", "amount": 1, "ingredients": [["FleshBlock", 5], ["Silk", 2]]},
	{"result": "FrozenSofa", "amount": 1, "ingredients": [["IceBlock", 5], ["Silk", 2]]},
	{"result": "GoldChainmail", "amount": 1, "ingredients": [["GoldBar", 30]]},
	{"result": "GoldGreaves", "amount": 1, "ingredients": [["GoldBar", 25]]},
	{"result": "GoldHelmet", "amount": 1, "ingredients": [["GoldBar", 20]]},
	{"result": "GoldPickaxe", "amount": 1, "ingredients": [["GoldBar", 10], ["Wood", 4]]},
	{"result": "GraniteSofa", "amount": 1, "ingredients": [["GraniteBlock", 5], ["Silk", 2]]},
	{"result": "GrapplingHook", "amount": 1, "ingredients": [["Chain", 3], ["Hook", 1]]},
	{"result": "ImpStaff", "amount": 1, "ingredients": [["HellstoneBar", 17]]},
	{"result": "IronPickaxe", "amount": 1, "ingredients": [["IronBar", 10], ["Wood", 3]]},
	{"result": "LesserHealingPotion", "amount": 2, "ingredients": [["Mushroom", 1], ["Gel", 2], ["Bottle", 2]]},
	{"result": "LivingWoodSofa", "amount": 1, "ingredients": [["Wood", 5], ["Silk", 2]]},
	{"result": "MarbleSofa", "amount": 1, "ingredients": [["MarbleBlock", 5], ["Silk", 2]]},
	{"result": "MartianSofa", "amount": 1, "ingredients": [["MartianConduitPlating", 5], ["Silk", 2]]},
	{"result": "MeteoriteSofa", "amount": 1, "ingredients": [["MeteoriteBrick", 5], ["Silk", 2]]},
	{"result": "MoltenBreastplate", "amount": 1, "ingredients": [["HellstoneBar", 20]]},
	{"result": "MoltenGreaves", "amount": 1, "ingredients": [["HellstoneBar", 15]]},
	{"result": "MoltenHelmet", "amount": 1, "ingredients": [["HellstoneBar", 10]]},
	{"result": "MoltenPickaxe", "amount": 1, "ingredients": [["HellstoneBar", 20]]},
	{"result": "NightsEdge", "amount": 1, "ingredients": [["LightsBane", 1], ["Muramasa", 1], ["BladeofGrass", 1], ["FieryGreatsword", 1]]},
	{"result": "PalmWoodSofa", "amount": 1, "ingredients": [["PalmWood", 5], ["Silk", 2]]},
	{"result": "SilverChainmail", "amount": 1, "ingredients": [["SilverBar", 25]]},
	{"result": "SilverGreaves", "amount": 1, "ingredients": [["SilverBar", 20]]},
	{"result": "SilverHelmet", "amount": 1, "ingredients": [["SilverBar", 15]]},
	{"result": "SilverPickaxe", "amount": 1, "ingredients": [["SilverBar", 10], ["Wood", 4]]},
	{"result": "SlimeSofa", "amount": 1, "ingredients": [["SlimeBlock", 5], ["Silk", 2]]},
	{"result": "SuperHealingPotion", "amount": 4, "ingredients": [["GreaterHealingPotion", 4], ["FragmentNebula", 1], ["FragmentSolar", 1], ["FragmentStardust", 1], ["FragmentVortex", 1]]},
	{"result": "SuperManaPotion", "amount": 8, "ingredients": [["GreaterManaPotion", 8], ["FallenStar", 2], ["Ectoplasm", 1]]},
	{"result": "TeleportationPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["ChaosFish", 1], ["Fireblossom", 1]]},
	{"result": "TerraBlade", "amount": 1, "ingredients": [["TrueNightsEdge", 1], ["TrueExcalibur", 1], ["BrokenHeroSword", 1]]},
	{"result": "TitaniumForge", "amount": 1, "ingredients": [["TitaniumOre", 30], ["Hellforge", 1]]},
	{"result": "TorchGodPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Torch", 1], ["Daybloom", 1], ["Moonglow", 1], ["Fireblossom", 1]]},
]

const REMOVED_RECIPES := {
	"ClothierVoodooDoll": [["GoldBar", 4], ["Wood", 12]],
	"GuideVoodooDoll": [["GoldBar", 6], ["Torch", 10]],
	"LeatherWhip": [["Wood", 8], ["Gel", 8]],
	"SlimeStaff": [["Wood", 10], ["Gel", 15]],
	"Starfury": [["GoldBar", 12], ["Torch", 8]],
	"Switch": [["IronBar", 1], ["Wood", 2]],
	"Teleporter": [["GoldBar", 4], ["Wire", 5]],
	"WandOfSparking": [["Wood", 6], ["Torch", 3]],
	"WaterBolt": [["SilverBar", 8], ["LesserManaPotion", 2]],
	"Wire": [["CopperBar", 1]],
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


func test_aligned_recipes_craft_and_removed_invented_recipes_absent() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	assert_int(RECIPES.size()).is_equal(55)
	for recipe in RECIPES:
		var result_id := str(recipe["result"])
		var expected_amount := int(recipe["amount"])
		var ingredients: Array = recipe["ingredients"]
		player.ClearMainInventory()
		for entry in ingredients:
			player.GiveItem(str(entry[0]), int(entry[1]))
		assert_bool(player.CraftItem(result_id)).override_failure_message(
			result_id + " aligned vanilla recipe should craft").is_true()
		assert_int(int(player.CountInventoryItem(result_id))).override_failure_message(
			result_id + " aligned result count").is_equal(expected_amount)
		for entry in ingredients:
			assert_int(int(player.CountInventoryItem(str(entry[0])))).override_failure_message(
				result_id + " should consume all " + str(entry[0])).is_equal(0)
		player.ClearMainInventory()
		for idx in range(ingredients.size()):
			var entry = ingredients[idx]
			var qty := int(entry[1]) - (1 if idx == ingredients.size() - 1 else 0)
			if qty > 0:
				player.GiveItem(str(entry[0]), qty)
		assert_bool(player.CraftItem(result_id)).override_failure_message(
			result_id + " should fail with short ingredients").is_false()
	for result_id in REMOVED_RECIPES:
		player.ClearMainInventory()
		for entry in REMOVED_RECIPES[result_id]:
			player.GiveItem(str(entry[0]), int(entry[1]))
		assert_bool(player.CraftItem(str(result_id))).override_failure_message(
			str(result_id) + " should not have an invented craft recipe").is_false()
	await Helper.dispose_world(self, world)
