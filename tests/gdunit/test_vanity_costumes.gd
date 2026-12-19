extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"TheDoctorsShirt": 325,
	"TheDoctorsPants": 326,
	"CatPants": 1751,
	"GhostShirt": 1753,
	"PumpkinShirt": 1755,
	"PumpkinPants": 1756,
	"RobotShirt": 1758,
	"RobotPants": 1759,
	"UnicornShirt": 1761,
	"UnicornPants": 1762,
	"VampireShirt": 1764,
	"VampirePants": 1765,
	"LeprechaunShirt": 1768,
	"LeprechaunPants": 1769,
	"PixieShirt": 1770,
	"PixiePants": 1771,
	"PrincessDressNew": 1773,
	"WitchDress": 1775,
	"BrideofFrankensteinDress": 1778,
	"KarateTortoiseShirt": 1780,
	"KarateTortoisePants": 1781,
	"ReaperHood": 1819,
	"FoxShirt": 1822,
	"FoxPants": 1823,
	"SpaceCreatureShirt": 1839,
	"SpaceCreaturePants": 1840,
	"WolfShirt": 1842,
	"WolfPants": 1843,
	"TreasureHunterShirt": 1851,
	"TreasureHunterPants": 1852,
	"MrsClauseShirt": 1933,
	"ParkaHood": 1935,
	"ParkaPants": 1937,
	"TreeShirt": 1941,
	"FishCostumeShirt": 2499,
	"WhiteLunaticHood": 2856,
	"BlueLunaticHood": 2857,
	"TaxCollectorPants": 3244,
	"ClothierPants": 3247,
	"FallenTuxedoShirt": 3362,
	"FallenTuxedoPants": 3363,
	"TheBrideDress": 3479,
	"FlowerBoyShirt": 3734,
	"FlowerBoyPants": 3735,
	"GolfShirt": 4136,
	"GolfPants": 4137,
	"GameMasterShirt": 4321,
	"GameMasterPants": 4322,
	"StarPrincessDress": 4324,
	"ChefShirt": 4556,
	"ChefPants": 4557,
	"PrettyPinkDressSkirt": 4664,
	"PrettyPinkDressPants": 4665,
	"FuneralPants": 4706,
	"VictorianGothDress": 4709,
	"ButcherPants": 4742,
	"MushroomPants": 4781,
	"RoyalDressBottom": 5073,
	"PrincePants": 5079,
	"LincolnsPants": 5387,
	"LincolnsHood": 5390,
	"ChippysHead": 5624,
	"ChippysLegs": 5626,
	"HeroicisHead": 5656,
	"HeroicisLegs": 5658,
	"LilacDuskHead": 5680,
	"LilacDuskBody": 5681,
	"PalworldPalMetalArmorLegs": 5736,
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


func test_vanity_costume_items_registered() -> void:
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
	await Helper.dispose_world(self, world)
