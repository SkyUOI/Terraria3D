extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"AmethystHook": 1236,
	"TopazHook": 1237,
	"SapphireHook": 1238,
	"EmeraldHook": 1239,
	"RubyHook": 1240,
	"DiamondHook": 1241,
	"AmberHook": 4257,
	"LunarHook": 3572,
	"RainbowRod": 495,
	"FormatC": 3315,
	"GravediggerShovel": 4711,
	"HiveFive": 5294,
	"DeadCellsMushroomBoiSummonItem": 5456,
	"DeadCellsFlint": 5462,
	"PinkPhasesaber": 5536,
	"RainbowPhasesaber": 5671,
	"Petalstorm": 6154,
	"ClayPotMinion": 6161,
	"ForbiddenMinion": 6164,
	"MolotovCocktail": 2590,
	"BoneJavelin": 3378,
	"MudBallPlayer": 5572,
	"Snowball": 949,
	"CrystalDart": 3009,
	"StickyBomb": 235,
	"BouncyBomb": 3115,
}

const RECIPES := [
	{"result": "StickyBomb", "amount": 1, "ingredients": [["Bomb", 1], ["Gel", 1]]},
	{"result": "Snowball", "amount": 15, "ingredients": [["SnowBlock", 1]]},
	{"result": "MolotovCocktail", "amount": 5, "ingredients": [["Ale", 5], ["Gel", 1], ["Silk", 1], ["Torch", 1]]},
	{"result": "BouncyBomb", "amount": 1, "ingredients": [["Bomb", 1], ["PinkGel", 1]]},
	{"result": "CrystalDart", "amount": 100, "ingredients": [["CrystalShard", 1]]},
	{"result": "BoneJavelin", "amount": 20, "ingredients": [["FossilOre", 1]]},
	{"result": "RainbowRod", "amount": 1, "ingredients": [["CrystalShard", 10], ["UnicornHorn", 2], ["PixieDust", 10], ["SoulofLight", 8], ["SoulofSight", 15]]},
	{"result": "FormatC", "amount": 1, "ingredients": [["AdamantiteBar", 6], ["GoldBar", 12], ["SoulofNight", 8], ["SoulofFright", 15]]},
	{"result": "GravediggerShovel", "amount": 1, "ingredients": [["IronBar", 12], ["Wood", 3]]},
	{"result": "HiveFive", "amount": 1, "ingredients": [["BeeWax", 14]]},
	{"result": "DeadCellsMushroomBoiSummonItem", "amount": 1, "ingredients": [["GlowingMushroom", 300], ["MushroomGrassSeeds", 5], ["ShadowScale", 5]]},
	{"result": "DeadCellsFlint", "amount": 1, "ingredients": [["AdamantiteBar", 24], ["HellstoneBar", 20]]},
	{"result": "PinkPhasesaber", "amount": 1, "ingredients": [["PinkPhaseblade", 1], ["CrystalShard", 25]]},
	{"result": "RainbowPhasesaber", "amount": 1, "ingredients": [["RainbowPhaseblade", 1], ["CrystalShard", 25]]},
	{"result": "MudBallPlayer", "amount": 1, "ingredients": [["MudBlock", 1]]},
	{"result": "Petalstorm", "amount": 1, "ingredients": [["NaturesGift", 1], ["Moonglow", 2], ["Vine", 3], ["RichMahogany", 7]]},
	{"result": "ClayPotMinion", "amount": 1, "ingredients": [["ClayBlock", 30], ["LesserHealingPotion", 1], ["Daybloom", 1], ["Blinkroot", 1]]},
	{"result": "ForbiddenMinion", "amount": 1, "ingredients": [["DarkShard", 1], ["LightShard", 1], ["AncientBattleArmorMaterial", 2], ["SoulofNight", 5], ["SoulofLight", 5]]},
	{"result": "AmethystHook", "amount": 1, "ingredients": [["Amethyst", 15]]},
	{"result": "TopazHook", "amount": 1, "ingredients": [["Topaz", 15]]},
	{"result": "SapphireHook", "amount": 1, "ingredients": [["Sapphire", 15]]},
	{"result": "EmeraldHook", "amount": 1, "ingredients": [["Emerald", 15]]},
	{"result": "RubyHook", "amount": 1, "ingredients": [["Ruby", 15]]},
	{"result": "DiamondHook", "amount": 1, "ingredients": [["Diamond", 15]]},
	{"result": "AmberHook", "amount": 1, "ingredients": [["Amber", 15]]},
	{"result": "LunarHook", "amount": 1, "ingredients": [["FragmentNebula", 6], ["FragmentSolar", 6], ["FragmentStardust", 6], ["FragmentVortex", 6]]},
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


func test_craftable_gear_items_recipes_and_hooks() -> void:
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
		var expected_amount := int(recipe["amount"])
		var ingredients: Array = recipe["ingredients"]
		player.ClearMainInventory()
		for entry in ingredients:
			player.GiveItem(str(entry[0]), int(entry[1]))
		assert_bool(player.CraftItemInGraveyardForTest(result_id)).override_failure_message(
			result_id + " recipe should craft").is_true()
		assert_int(int(player.CountInventoryItem(result_id))).override_failure_message(
			result_id + " result count").is_equal(expected_amount)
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
	# Hook items are equippable accessories in this batch.
	player.ClearMainInventory()
	player.GiveItem("AmethystHook", 1)
	assert_bool(player.EquipAccessory("AmethystHook")).override_failure_message("AmethystHook should equip as accessory").is_true()
	player.SpecialEquip.ClearAccessoriesForTest()
	await Helper.dispose_world(self, world)
