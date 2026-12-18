extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ICONS := {
	"DemonTorch": 433,
	"IceTorch": 974,
	"BoneTorch": 3004,
	"DesertTorch": 4383,
	"CorruptTorch": 4385,
	"CrimsonTorch": 4386,
	"HallowedTorch": 4387,
	"JungleTorch": 4388,
	"MushroomTorch": 5293,
	"ShimmerTorch": 5353,
}

const RECIPES := [
	{"result": "DemonTorch", "amount": 3, "ingredients": [["Torch", 3], ["Obsidian", 1]]},
	{"result": "JungleTorch", "amount": 25, "ingredients": [["Torch", 25], ["JungleSpores", 1]]},
	{"result": "MushroomTorch", "amount": 3, "ingredients": [["Torch", 3], ["GlowingMushroom", 1]]},
]


func test_biome_torches_icons_recipes_and_registration() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path): DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"): npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 100000
	player.set_physics_process(false)
	world.WorldEvents.set_process(false)
	for item_id in ICONS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(ICONS[item_id]))).override_failure_message("Missing imported icon " + str(item_id)).is_true()
		assert_str(str(TranslationServer.translate("Items.ItemName." + str(item_id)))).override_failure_message("Missing item name " + str(item_id)).is_not_equal("Items.ItemName." + str(item_id))
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message("Missing registered torch " + str(item_id)).is_equal(1)
	for recipe in RECIPES:
		var res := str(recipe["result"])
		var amt := int(recipe["amount"])
		var ings: Array = recipe["ingredients"]
		player.ClearMainInventory()
		for e in ings: player.GiveItem(str(e[0]), int(e[1]))
		assert_bool(player.CraftItem(res)).override_failure_message(res + " should craft").is_true()
		assert_int(int(player.CountInventoryItem(res))).override_failure_message(res + " output").is_equal(amt)
		for e in ings: assert_int(int(player.CountInventoryItem(str(e[0])))).is_equal(0)
		player.ClearMainInventory()
		for idx in range(ings.size()):
			var qty := int(ings[idx][1]) - (1 if idx == ings.size() - 1 else 0)
			if qty > 0: player.GiveItem(str(ings[idx][0]), qty)
		assert_bool(player.CraftItem(res)).override_failure_message(res + " should fail short").is_false()
	await Helper.dispose_world(self, world)
