extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"SillyBalloonGreen": 3738,
	"LesionBathtub": 3958,
	"LesionBed": 3959,
	"LesionBookcase": 3960,
	"LesionCandelabra": 3961,
	"LesionCandle": 3962,
	"LesionChair": 3963,
	"LesionChandelier": 3964,
	"LesionChest": 3965,
	"LesionClock": 3966,
	"LesionDoor": 3967,
	"LesionDresser": 3968,
	"LesionLamp": 3969,
	"LesionLantern": 3970,
	"LesionPiano": 3971,
	"LesionSink": 3972,
	"LesionSofa": 3973,
	"LesionTable": 3974,
	"CoralBathtub": 5148,
	"CoralBed": 5149,
	"CoralBookcase": 5150,
	"CoralDresser": 5151,
	"CoralCandelabra": 5152,
	"CoralCandle": 5153,
	"CoralChair": 5154,
	"CoralChandelier": 5155,
	"CoralChest": 5156,
	"CoralClock": 5157,
	"CoralDoor": 5158,
	"CoralLamp": 5159,
	"CoralLantern": 5160,
	"CoralPiano": 5161,
	"CoralSink": 5163,
	"CoralSofa": 5164,
	"CoralTable": 5165,
	"BalloonBathtub": 5169,
	"BalloonBed": 5170,
	"BalloonBookcase": 5171,
	"BalloonDresser": 5172,
	"BalloonCandelabra": 5173,
	"BalloonCandle": 5174,
	"BalloonChair": 5175,
	"BalloonChandelier": 5176,
	"BalloonChest": 5177,
	"BalloonClock": 5178,
	"BalloonDoor": 5179,
	"BalloonLamp": 5180,
	"BalloonLantern": 5181,
	"BalloonPiano": 5182,
	"BalloonSink": 5184,
	"BalloonSofa": 5185,
	"BalloonTable": 5186,
	"ReefBlock": 5306,
}

const RECIPES := [
	{"result": "LesionBathtub", "amount": 1, "ingredients": [["LesionBlock", 14]]},
	{"result": "LesionBed", "amount": 1, "ingredients": [["LesionBlock", 15], ["Silk", 5]]},
	{"result": "LesionBookcase", "amount": 1, "ingredients": [["LesionBlock", 20], ["Book", 10]]},
	{"result": "LesionCandelabra", "amount": 1, "ingredients": [["LesionBlock", 5], ["Torch", 3]]},
	{"result": "LesionCandle", "amount": 1, "ingredients": [["LesionBlock", 4], ["Torch", 1]]},
	{"result": "LesionChair", "amount": 1, "ingredients": [["LesionBlock", 4]]},
	{"result": "LesionChandelier", "amount": 1, "ingredients": [["LesionBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "LesionChest", "amount": 1, "ingredients": [["LesionBlock", 8], ["IronBar", 2]]},
	{"result": "LesionClock", "amount": 1, "ingredients": [["IronBar", 3], ["Glass", 6], ["LesionBlock", 10]]},
	{"result": "LesionDoor", "amount": 1, "ingredients": [["LesionBlock", 6]]},
	{"result": "LesionDresser", "amount": 1, "ingredients": [["LesionBlock", 16]]},
	{"result": "LesionLamp", "amount": 1, "ingredients": [["LesionBlock", 3], ["Torch", 1]]},
	{"result": "LesionLantern", "amount": 1, "ingredients": [["LesionBlock", 6], ["Torch", 1]]},
	{"result": "LesionPiano", "amount": 1, "ingredients": [["Bone", 4], ["LesionBlock", 15], ["Book", 1]]},
	{"result": "LesionSink", "amount": 1, "ingredients": [["LesionBlock", 6], ["WaterBucket", 1]]},
	{"result": "LesionSofa", "amount": 1, "ingredients": [["LesionBlock", 5], ["Silk", 2]]},
	{"result": "LesionTable", "amount": 1, "ingredients": [["LesionBlock", 8]]},
	{"result": "CoralBathtub", "amount": 1, "ingredients": [["ReefBlock", 14]]},
	{"result": "CoralBed", "amount": 1, "ingredients": [["ReefBlock", 15], ["Silk", 5]]},
	{"result": "CoralBookcase", "amount": 1, "ingredients": [["ReefBlock", 20], ["Book", 10]]},
	{"result": "CoralDresser", "amount": 1, "ingredients": [["ReefBlock", 16]]},
	{"result": "CoralCandelabra", "amount": 1, "ingredients": [["ReefBlock", 5], ["Torch", 3]]},
	{"result": "CoralCandle", "amount": 1, "ingredients": [["ReefBlock", 4], ["Torch", 1]]},
	{"result": "CoralChair", "amount": 1, "ingredients": [["ReefBlock", 4]]},
	{"result": "CoralChandelier", "amount": 1, "ingredients": [["ReefBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "CoralChest", "amount": 1, "ingredients": [["ReefBlock", 8], ["IronBar", 2]]},
	{"result": "CoralClock", "amount": 1, "ingredients": [["ReefBlock", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "CoralDoor", "amount": 1, "ingredients": [["ReefBlock", 6]]},
	{"result": "CoralLamp", "amount": 1, "ingredients": [["Torch", 1], ["ReefBlock", 3]]},
	{"result": "CoralLantern", "amount": 1, "ingredients": [["ReefBlock", 6], ["Torch", 1]]},
	{"result": "CoralPiano", "amount": 1, "ingredients": [["ReefBlock", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "CoralSink", "amount": 1, "ingredients": [["ReefBlock", 6], ["WaterBucket", 1]]},
	{"result": "CoralSofa", "amount": 1, "ingredients": [["ReefBlock", 5], ["Silk", 2]]},
	{"result": "CoralTable", "amount": 1, "ingredients": [["ReefBlock", 8]]},
	{"result": "BalloonBathtub", "amount": 1, "ingredients": [["SillyBalloonGreen", 14]]},
	{"result": "BalloonBed", "amount": 1, "ingredients": [["SillyBalloonGreen", 15], ["Silk", 5]]},
	{"result": "BalloonBookcase", "amount": 1, "ingredients": [["SillyBalloonGreen", 20], ["Book", 10]]},
	{"result": "BalloonDresser", "amount": 1, "ingredients": [["SillyBalloonGreen", 16]]},
	{"result": "BalloonCandelabra", "amount": 1, "ingredients": [["SillyBalloonGreen", 5], ["Torch", 3]]},
	{"result": "BalloonCandle", "amount": 1, "ingredients": [["SillyBalloonGreen", 4], ["Torch", 1]]},
	{"result": "BalloonChair", "amount": 1, "ingredients": [["SillyBalloonGreen", 4]]},
	{"result": "BalloonChandelier", "amount": 1, "ingredients": [["SillyBalloonGreen", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "BalloonChest", "amount": 1, "ingredients": [["SillyBalloonGreen", 8], ["IronBar", 2]]},
	{"result": "BalloonClock", "amount": 1, "ingredients": [["SillyBalloonGreen", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "BalloonDoor", "amount": 1, "ingredients": [["SillyBalloonGreen", 6]]},
	{"result": "BalloonLamp", "amount": 1, "ingredients": [["Torch", 1], ["SillyBalloonGreen", 3]]},
	{"result": "BalloonLantern", "amount": 1, "ingredients": [["SillyBalloonGreen", 6], ["Torch", 1]]},
	{"result": "BalloonPiano", "amount": 1, "ingredients": [["SillyBalloonGreen", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "BalloonSink", "amount": 1, "ingredients": [["SillyBalloonGreen", 6], ["WaterBucket", 1]]},
	{"result": "BalloonSofa", "amount": 1, "ingredients": [["SillyBalloonGreen", 5], ["Silk", 2]]},
	{"result": "BalloonTable", "amount": 1, "ingredients": [["SillyBalloonGreen", 8]]},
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


func test_remaining_furniture_batch6_items_and_recipes() -> void:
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
		assert_bool(player.CraftItem(result_id)).override_failure_message(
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
		assert_bool(player.CraftItem(result_id)).override_failure_message(
			result_id + " recipe should fail when short").is_false()
	await Helper.dispose_world(self, world)
