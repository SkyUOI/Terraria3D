extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"BottledWater": 126,
	"Mushroom": 5,
	"LesserRestorationPotion": 226,
	"RestorationPotion": 227,
	"ObsidianSkinPotion": 288,
	"GillsPotion": 291,
	"MagicPowerPotion": 294,
	"FeatherfallPotion": 295,
	"SpelunkerPotion": 296,
	"InvisibilityPotion": 297,
	"ShinePotion": 298,
	"NightOwlPotion": 299,
	"BattlePotion": 300,
	"ThornsPotion": 301,
	"WaterWalkingPotion": 302,
	"ArcheryPotion": 303,
	"HunterPotion": 304,
	"GravitationPotion": 305,
	"FlaskofVenom": 1340,
	"FlaskofCursedFlames": 1353,
	"FlaskofFire": 1354,
	"FlaskofGold": 1355,
	"FlaskofIchor": 1356,
	"FlaskofNanites": 1357,
	"FlaskofParty": 1358,
	"FlaskofPoison": 1359,
	"MiningPotion": 2322,
	"HeartreachPotion": 2323,
	"CalmingPotion": 2324,
	"BuilderPotion": 2325,
	"TitanPotion": 2326,
	"FlipperPotion": 2327,
	"SummoningPotion": 2328,
	"TrapsightPotion": 2329,
	"AmmoReservationPotion": 2344,
	"LifeforcePotion": 2345,
	"EndurancePotion": 2346,
	"RagePotion": 2347,
	"InfernoPotion": 2348,
	"WrathPotion": 2349,
	"TeleportationPotion": 2351,
	"LovePotion": 2352,
	"FishingPotion": 2354,
	"SonarPotion": 2355,
	"CratePotion": 2356,
	"WarmthPotion": 2359,
	"StrangeBrew": 3001,
	"BiomeSightPotion": 5211,
	"TorchGodPotion": 5573,
}

const RECIPES := [
	{"result": "BottledWater", "amount": 1, "ingredients": [["Bottle", 1]]},
	{"result": "RestorationPotion", "amount": 1, "ingredients": [["Mushroom", 1], ["GlowingMushroom", 1], ["PinkGel", 1], ["Bottle", 1]]},
	{"result": "ObsidianSkinPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Fireblossom", 1], ["Waterleaf", 1], ["Obsidian", 1]]},
	{"result": "GillsPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Waterleaf", 1], ["Coral", 1]]},
	{"result": "MagicPowerPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Moonglow", 1], ["Deathweed", 1], ["FallenStar", 1]]},
	{"result": "FeatherfallPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Daybloom", 1], ["Blinkroot", 1], ["Feather", 1]]},
	{"result": "SpelunkerPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Blinkroot", 1], ["Moonglow", 1], ["GoldOre", 1]]},
	{"result": "InvisibilityPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Blinkroot", 1], ["Moonglow", 1]]},
	{"result": "ShinePotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Daybloom", 1], ["GlowingMushroom", 1]]},
	{"result": "NightOwlPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Daybloom", 1], ["Blinkroot", 1]]},
	{"result": "BattlePotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Deathweed", 1], ["RottenChunk", 1]]},
	{"result": "ThornsPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Deathweed", 1], ["Cactus", 1]]},
	{"result": "WaterWalkingPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Waterleaf", 1], ["SharkFin", 1]]},
	{"result": "ArcheryPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Daybloom", 1], ["Lens", 1]]},
	{"result": "HunterPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Daybloom", 1], ["Blinkroot", 1], ["SharkFin", 1]]},
	{"result": "GravitationPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Fireblossom", 1], ["Deathweed", 1], ["Blinkroot", 1], ["Feather", 1]]},
	{"result": "FlaskofVenom", "amount": 1, "ingredients": [["BottledWater", 1], ["VialofVenom", 5]]},
	{"result": "FlaskofCursedFlames", "amount": 1, "ingredients": [["BottledWater", 1], ["CursedFlame", 2]]},
	{"result": "FlaskofFire", "amount": 1, "ingredients": [["BottledWater", 1], ["Hellstone", 3]]},
	{"result": "FlaskofGold", "amount": 1, "ingredients": [["BottledWater", 1], ["GoldDust", 5]]},
	{"result": "FlaskofIchor", "amount": 1, "ingredients": [["BottledWater", 1], ["Ichor", 2]]},
	{"result": "FlaskofNanites", "amount": 1, "ingredients": [["BottledWater", 1], ["Nanites", 5]]},
	{"result": "FlaskofParty", "amount": 1, "ingredients": [["BottledWater", 1], ["Confetti", 5]]},
	{"result": "FlaskofPoison", "amount": 1, "ingredients": [["BottledWater", 1], ["Stinger", 1]]},
	{"result": "MiningPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["AntlionMandible", 1], ["Blinkroot", 1]]},
	{"result": "HeartreachPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["CrimsonTigerfish", 1], ["Daybloom", 1]]},
	{"result": "CalmingPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Damselfish", 1], ["Daybloom", 1]]},
	{"result": "BuilderPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Blinkroot", 1], ["Shiverthorn", 1], ["Moonglow", 1]]},
	{"result": "TitanPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Bone", 1], ["Deathweed", 1], ["Shiverthorn", 1]]},
	{"result": "FlipperPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Shiverthorn", 1], ["Waterleaf", 1]]},
	{"result": "SummoningPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["VariegatedLardfish", 1], ["Moonglow", 1]]},
	{"result": "TrapsightPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Shiverthorn", 1], ["Cobweb", 10]]},
	{"result": "AmmoReservationPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["DoubleCod", 1], ["Moonglow", 1]]},
	{"result": "LifeforcePotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Prismite", 1], ["Moonglow", 1], ["Shiverthorn", 1], ["Waterleaf", 1]]},
	{"result": "EndurancePotion", "amount": 1, "ingredients": [["BottledWater", 1], ["ArmoredCavefish", 1], ["Blinkroot", 1]]},
	{"result": "RagePotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Hemopiranha", 1], ["Deathweed", 1]]},
	{"result": "InfernoPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["FlarefinKoi", 1], ["Obsidifish", 2], ["Fireblossom", 1]]},
	{"result": "WrathPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Ebonkoi", 1], ["Deathweed", 1]]},
	{"result": "TeleportationPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["ChaosFish", 1], ["Fireblossom", 1]]},
	{"result": "LovePotion", "amount": 1, "ingredients": [["BottledWater", 1], ["PrincessFish", 1], ["Shiverthorn", 1]]},
	{"result": "FishingPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["CrispyHoneyBlock", 1], ["Waterleaf", 1]]},
	{"result": "SonarPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Waterleaf", 1], ["Coral", 1]]},
	{"result": "CratePotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Amber", 1], ["Moonglow", 1], ["Shiverthorn", 1], ["Waterleaf", 1]]},
	{"result": "WarmthPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["FrostMinnow", 1], ["Shiverthorn", 1]]},
	{"result": "BiomeSightPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Fireblossom", 1], ["Blinkroot", 1], ["Moonglow", 1], ["GrassSeeds", 5]]},
	{"result": "TorchGodPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Torch", 1], ["Daybloom", 1], ["Moonglow", 1], ["Fireblossom", 1]]},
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


func test_potion_items_and_recipes() -> void:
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
			var qty := int(entry[1]) - (1 if idx == ingredients.size() - 1 else 0)
			if qty > 0: player.GiveItem(str(entry[0]), qty)
		assert_bool(player.CraftItemInGraveyardForTest(result_id)).override_failure_message(
			result_id + " recipe should fail when short").is_false()
	await Helper.dispose_world(self, world)
