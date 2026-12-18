extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ICONS := {
	"FlintlockPistol": 95,
	"Minishark": 98,
	"Handgun": 164,
	"StarCannon": 197,
	"PhoenixBlaster": 219,
	"ThrowingKnife": 279,
	"PoisonedKnife": 287,
	"DarkShard": 527,
	"Shotgun": 534,
	"TacticalShotgun": 679,
	"RocketLauncher": 759,
	"ProximityMineLauncher": 760,
	"FlareGun": 930,
	"SniperRifle": 1254,
	"SnowballCannon": 1319,
	"DartPistol": 3007,
	"DartRifle": 3008,
	"NailGun": 3107,
	"SkeletonBow": 4058,
	"SuperStarCannon": 4060,
	"QuadBarrelShotgun": 4703,
	"FireworksLauncher": 3546,
	"OnyxBlaster": 3788,
	"PainterPaintballGun": 3350,
	"ConfettiGun": 1000,
	"WaterGun": 2272,
	"ShimmerGun": 5495,
}

const RECIPES := [
	{"result": "StarCannon", "ingredients": [["Minishark", 1], ["MeteoriteBar", 20], ["FallenStar", 5]]},
	{"result": "PhoenixBlaster", "ingredients": [["HellstoneBar", 10], ["Handgun", 1]]},
	{"result": "PoisonedKnife", "amount": 50, "ingredients": [["ThrowingKnife", 50], ["VilePowder", 1]]},
	{"result": "SuperStarCannon", "ingredients": [["HallowedBar", 12], ["StarCannon", 1]]},
	{"result": "OnyxBlaster", "ingredients": [["Shotgun", 1], ["DarkShard", 2], ["SoulofNight", 10]]},
]

const DROP_EXPECTATIONS := {
	"SkeletonSniper": ["SniperRifle"],
	"TacticalSkeleton": ["TacticalShotgun"],
	"SkeletonCommando": ["RocketLauncher"],
	"BigMimicCrimson": ["DartPistol"],
	"BigMimicCorruption": ["DartRifle"],
	"Nailhead": ["NailGun"],
	"DarkMummy": ["DarkShard"],
	"BloodMummy": ["DarkShard"],
	"DesertGhoulCorruption": ["DarkShard"],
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


func test_remaining_ranged_weapons_icons_recipes_bow_and_drops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Vanilla names, imported original icons and inventory registration for all 27 items.
	for item_id in ICONS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(ICONS[item_id]))).override_failure_message(
			"Missing imported icon for " + str(item_id)).is_true()
		assert_str(str(TranslationServer.translate("Items.ItemName." + str(item_id)))).override_failure_message(
			"Missing item name key " + str(item_id)).is_not_equal("Items.ItemName." + str(item_id))
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Registered item missing from inventory: " + str(item_id)).is_equal(1)

	# Exact 5 recipes: craft, consume all, fail when short.
	for recipe in RECIPES:
		var result_id := str(recipe["result"])
		var expected_amount := int(recipe.get("amount", 1))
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
			var qty := int(entry[1])
			if idx == ingredients.size() - 1:
				qty -= 1
			if qty > 0:
				player.GiveItem(str(entry[0]), qty)
		assert_bool(player.CraftItem(result_id)).override_failure_message(
			result_id + " recipe should fail when short").is_false()

	# Skull Bow (SkeletonBow) uses the generic bow path: consumes WoodenArrow and spawns ArrowProjectile.
	player.ClearMainInventory()
	player.GiveItem("SkeletonBow", 1)
	player.GiveItem("WoodenArrow", 5)
	assert_bool(player.SelectItemById("SkeletonBow")).is_true()
	await get_tree().create_timer(0.20).timeout
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("WoodenArrow"))).override_failure_message(
		"Skull Bow should consume one arrow per shot").is_equal(4)
	assert_bool(get_tree().get_nodes_in_group("arrow_projectile").size() >= 1).override_failure_message(
		"Skull Bow should spawn an ArrowProjectile").is_true()

	# Bestiary drop rows verify all wired loot tables.
	var ui = world.get_node("MainGameUI")
	for type_id in DROP_EXPECTATIONS:
		for _i in range(50):
			world.WorldEvents.RecordBestiaryKill(str(type_id))
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	assert_object(book).is_not_null()
	if book != null:
		book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var drop_list = ui.find_child("BestiaryDropList", true, false)
	assert_object(drop_list).is_not_null()
	for type_id in DROP_EXPECTATIONS:
		var entry = ui.find_child("Entry_" + str(type_id), true, false)
		assert_object(entry).override_failure_message("Missing Bestiary entry " + str(type_id)).is_not_null()
		if entry == null:
			continue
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
