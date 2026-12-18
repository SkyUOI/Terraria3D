extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"TopHat": 239,
	"TuxedoShirt": 240,
	"TuxedoPants": 241,
	"SummerHat": 242,
	"RedHat": 260,
	"PlumbersHat": 244,
	"PlumbersShirt": 245,
	"PlumbersPants": 246,
	"HerosHat": 247,
	"HerosShirt": 248,
	"HerosPants": 249,
	"FamiliarShirt": 269,
	"FamiliarPants": 270,
	"FamiliarWig": 271,
	"MimeMask": 322,
	"ClownHat": 503,
	"ClownShirt": 504,
	"ClownPants": 505,
	"SantaHat": 588,
	"SantaShirt": 589,
	"SantaPants": 590,
	"SteampunkHat": 839,
	"SteampunkShirt": 840,
	"SteampunkPants": 841,
	"PharaohsMask": 848,
	"PharaohsRobe": 866,
	"Tiara": 864,
	"PrincessDress": 865,
	"CowboyHat": 873,
	"CowboyJacket": 874,
	"CowboyPants": 875,
	"PirateHat": 876,
	"PirateShirt": 877,
	"PiratePants": 878,
	"BallaHat": 1275,
	"GangstaHat": 1276,
	"WhiteTuxedoShirt": 1288,
	"WhiteTuxedoPants": 1289,
	"SWATHelmet": 1514,
	"NurseHat": 1736,
	"NurseShirt": 1737,
	"NursePants": 1738,
	"WizardsHat": 1739,
	"GuyFawkesMask": 1740,
	"DyeTraderRobe": 1741,
	"CyborgHelmet": 1743,
	"CyborgShirt": 1744,
	"CyborgPants": 1745,
	"CreeperMask": 1746,
	"CreeperShirt": 1747,
	"CreeperPants": 1748,
	"CatMask": 1749,
	"CatShirt": 1750,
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


func test_vanity_outfit2_items() -> void:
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
