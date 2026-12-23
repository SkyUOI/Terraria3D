extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-HERBBAG-WORMS-OYSTER-CONTAINERS:
# HerbBag(3093) gives 2..5 rolls of 14 herbs/seeds each 2..8 items; CanOfWorms(4345)
# gives Worm 5..8 + optional EnchantedNightcrawler 1..2 + optional GoldWorm; Oyster(4410)
# gives ShuckedOyster plus optional Pink/Black/White Pearl. Using each consumes one item.

const HERBS := [
	"Daybloom", "Moonglow", "Blinkroot", "Waterleaf", "Deathweed", "Fireblossom",
	"Shiverthorn", "DaybloomSeeds", "MoonglowSeeds", "BlinkrootSeeds", "WaterleafSeeds",
	"DeathweedSeeds", "FireblossomSeeds", "ShiverthornSeeds",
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

func _use_one(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message("Could not select " + item_id).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
		item_id + " must be consumed").is_equal(0)

func _distinct_present(player: CharacterBody3D, ids: Array) -> Dictionary:
	var present := {}
	for id in ids:
		var count := int(player.CountInventoryItem(str(id)))
		if count > 0:
			present[str(id)] = count
	return present

func test_herb_bag_worm_can_and_oyster_consume_and_grant_vanilla_rewards() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# HerbBag: 2..5 rolls, each roll x2..8; duplicate herbs merge into one inventory stack.
	for _i in range(12):
		await _use_one(player, "HerbBag")
		var present := _distinct_present(player, HERBS)
		assert_int(present.size()).override_failure_message(
			"HerbBag should grant 1..5 distinct herb/seed stacks, got %s" % str(present)).is_between(1, 5)
		var total_items := 0
		for id in present:
			var amount := int(present[id])
			total_items += amount
			assert_int(amount).override_failure_message(
				"%s total amount must fit 1..5 rolls of 2..8 (<=40)" % str(id)).is_between(2, 40)
		assert_int(total_items).override_failure_message(
			"HerbBag total herbs must be 4..40 (2..5 rolls x2..8)").is_between(4, 40)

	# CanOfWorms: Worm 5..8 always; optional EnchantedNightcrawler 1..2 and GoldWorm 1.
	for _i in range(20):
		await _use_one(player, "CanOfWorms")
		var worms := int(player.CountInventoryItem("Worm"))
		assert_int(worms).override_failure_message("Worm amount 5..8").is_between(5, 8)
		var enchanted := int(player.CountInventoryItem("EnchantedNightcrawler"))
		assert_int(enchanted).override_failure_message("EnchantedNightcrawler 0 or 1..2").is_between(0, 2)
		if enchanted > 0:
			assert_int(enchanted).is_greater_equal(1)
		var gold := int(player.CountInventoryItem("GoldWorm"))
		assert_int(gold).is_between(0, 1)

	# Oyster: ShuckedOyster always; optional Pink/Black/White Pearl at 1/4.
	var saw_pearl := false
	for _i in range(40):
		await _use_one(player, "Oyster")
		assert_int(int(player.CountInventoryItem("ShuckedOyster"))).override_failure_message(
			"Oyster must always grant ShuckedOyster x1").is_equal(1)
		var pearl_count := int(player.CountInventoryItem("PinkPearl")) + int(player.CountInventoryItem("BlackPearl")) + int(player.CountInventoryItem("WhitePearl"))
		assert_int(pearl_count).override_failure_message("Oyster grants 0 or 1 pearl").is_between(0, 1)
		if pearl_count == 1:
			saw_pearl = true
	assert_bool(saw_pearl).override_failure_message("No pearl seen in 40 Oyster opens").is_true()
	await Helper.dispose_world(self, world)
