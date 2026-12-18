extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"VampireKnives": 1569,
	"ScourgeoftheCorruptor": 1571,
	"StaffoftheFrostHydra": 1572,
	"Flairon": 2611,
	"Anchor": 2424,
	"SlapHand": 3258,
	"TheEyeOfCthulhu": 3292,
	"Cascade": 3282,
	"Code1": 3262,
	"Code2": 3284,
	"Yelets": 3286,
	"Amarok": 3289,
	"HelFire": 3290,
	"Gradient": 3316,
	"Valor": 3317,
	"TentacleSpike": 5094,
	"HamBat": 5096,
	"BatBat": 5097,
	"AbigailsFlower": 5114,
	"DeadCellsKillingDeck": 5461,
	"GlacierFang": 6153,
	"Axearang": 5519,
	"WaffleIron": 5382,
	"BouncingShield": 4760,
	"ToxicFlask": 3105,
	"MedusaHead": 3269,
	"DirtRod": 114,
	"BubbleWand": 1450,
	"DualHook": 437,
	"BatHook": 1800,
	"CandyCaneHook": 1915,
	"SquirrelHook": 4759,
	"StaticHook": 3623,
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


func test_hardmode_special_weapons_and_hooks() -> void:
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
	for acc in ["DualHook", "BatHook", "CandyCaneHook", "SquirrelHook", "StaticHook"]:
		player.ClearMainInventory()
		player.GiveItem(str(acc), 1)
		assert_bool(player.EquipAccessory(str(acc))).override_failure_message(
			str(acc) + " should equip as hook accessory").is_true()
		player.SpecialEquip.ClearAccessoriesForTest()
	await Helper.dispose_world(self, world)
