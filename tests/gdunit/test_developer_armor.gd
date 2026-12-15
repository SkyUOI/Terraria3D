class_name TestDeveloperArmor
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for hardmode Treasure Bag developer armor drops (vanilla Player.TryGettingDevArmor):
# - All 21 sets / 89 unique items are registered, localized, icon-mapped and grantable with
#   vanilla quantities (DevDye / LokisDye x4).
# - Developer vanity head/body/legs pieces equip into the correct armor slots (0 defense) and
#   compose distinct third-person Armor_Head_/Armor/Armor_/Armor_Legs_ appearance textures.
# - Each hardmode bag (Destroyer, Twins, Skeletron Prime, Plantera, Golem, Cultist, Moon Lord)
#   rolls the 1/16 developer armor chance; pre-hardmode bags never grant it.

const SET_DATA := [
	["Red", ["RedsHelmet", "RedsBreastplate", "RedsLeggings", "RedsWings", "RedsYoyo"]],
	["Cenx", ["CenxsTiara", "CenxsBreastplate", "CenxsLeggings", "CenxsWings"]],
	["CenxDress", ["CenxsTiara", "CenxsDress", "CenxsDressPants", "CenxsWings"]],
	["Crowno", ["CrownosMask", "CrownosBreastplate", "CrownosLeggings", "CrownosWings"]],
	["Will", ["WillsHelmet", "WillsBreastplate", "WillsLeggings", "WillsWings"]],
	["Jim", ["JimsHelmet", "JimsBreastplate", "JimsLeggings", "JimsWings"]],
	["Aaron", ["AaronsHelmet", "AaronsBreastplate", "AaronsLeggings"]],
	["DTown", ["DTownsHelmet", "DTownsBreastplate", "DTownsLeggings", "DTownsWings"]],
	["Lazure", ["BejeweledValkyrieHead", "BejeweledValkyrieBody", "BejeweledValkyrieWing", "ValkyrieYoyo"]],
	["Yoraiz0r", ["Yoraiz0rHead", "Yoraiz0rDarkness", "Yoraiz0rShirt", "Yoraiz0rPants", "Yoraiz0rWings"]],
	["Skiphs", ["SkiphsHelm", "SkiphsShirt", "SkiphsPants", "SkiphsWings", "DevDye"]],
	["Loki", ["LokisHelm", "LokisShirt", "LokisPants", "LokisWings", "LokisDye"]],
	["Arkhalis", ["Arkhalis", "ArkhalisHat", "ArkhalisShirt", "ArkhalisPants", "ArkhalisWings"]],
	["Leinfors", ["LeinforsHat", "LeinforsShirt", "LeinforsPants", "LeinforsWings", "LeinforsAccessory"]],
	["Ghostar", ["GhostarSkullPin", "GhostarShirt", "GhostarPants", "GhostarsWings"]],
	["Safeman", ["SafemanSunHair", "SafemanSunDress", "SafemanDressLeggings", "SafemanWings"]],
	["FoodBarbarian", ["FoodBarbarianHelm", "FoodBarbarianArmor", "FoodBarbarianGreaves", "FoodBarbarianWings"]],
	["GroxTheGreat", ["GroxTheGreatHelm", "GroxTheGreatArmor", "GroxTheGreatGreaves", "GroxTheGreatWings"]],
	["ChickenBones", ["ChickenBonesHead", "ChickenBonesBody", "ChickenBonesLegs", "ChickenBonesWings", "ChickenBonesRobe"]],
	["Kazzymodus", ["KazzymodusHood", "KazzymodusChestpiece", "KazzymodusLeggings", "KazzymodusWings"]],
	["Luna", ["LunasHead", "LunasBody", "LunasLegs", "LunasWings", "LunasCloak"]],
]

const VANILLA_IDS := {
	"RedsHelmet": 666,
	"RedsBreastplate": 667,
	"RedsLeggings": 668,
	"RedsWings": 665,
	"RedsYoyo": 3287,
	"CenxsTiara": 1554,
	"CenxsBreastplate": 1555,
	"CenxsLeggings": 1556,
	"CenxsWings": 1586,
	"CenxsDress": 1587,
	"CenxsDressPants": 1588,
	"CrownosMask": 1557,
	"CrownosBreastplate": 1558,
	"CrownosLeggings": 1559,
	"CrownosWings": 1585,
	"WillsHelmet": 1560,
	"WillsBreastplate": 1561,
	"WillsLeggings": 1562,
	"WillsWings": 1584,
	"JimsHelmet": 1563,
	"JimsBreastplate": 1564,
	"JimsLeggings": 1565,
	"JimsWings": 3582,
	"AaronsHelmet": 1566,
	"AaronsBreastplate": 1567,
	"AaronsLeggings": 1568,
	"DTownsHelmet": 1580,
	"DTownsBreastplate": 1581,
	"DTownsLeggings": 1582,
	"DTownsWings": 1583,
	"BejeweledValkyrieHead": 3226,
	"BejeweledValkyrieBody": 3227,
	"BejeweledValkyrieWing": 3228,
	"ValkyrieYoyo": 3288,
	"Yoraiz0rHead": 3583,
	"Yoraiz0rShirt": 3578,
	"Yoraiz0rPants": 3579,
	"Yoraiz0rWings": 3580,
	"Yoraiz0rDarkness": 3581,
	"SkiphsHelm": 3585,
	"SkiphsShirt": 3586,
	"SkiphsPants": 3587,
	"SkiphsWings": 3588,
	"DevDye": 3024,
	"LokisHelm": 3589,
	"LokisShirt": 3590,
	"LokisPants": 3591,
	"LokisWings": 3592,
	"LokisDye": 3599,
	"Arkhalis": 3368,
	"ArkhalisHat": 3921,
	"ArkhalisShirt": 3922,
	"ArkhalisPants": 3923,
	"ArkhalisWings": 3924,
	"LeinforsHat": 3925,
	"LeinforsShirt": 3926,
	"LeinforsPants": 3927,
	"LeinforsWings": 3928,
	"LeinforsAccessory": 3929,
	"GhostarSkullPin": 4732,
	"GhostarShirt": 4733,
	"GhostarPants": 4734,
	"GhostarsWings": 4730,
	"SafemanSunHair": 4747,
	"SafemanSunDress": 4748,
	"SafemanDressLeggings": 4749,
	"SafemanWings": 4746,
	"FoodBarbarianHelm": 4751,
	"FoodBarbarianArmor": 4752,
	"FoodBarbarianGreaves": 4753,
	"FoodBarbarianWings": 4750,
	"GroxTheGreatHelm": 4755,
	"GroxTheGreatArmor": 4756,
	"GroxTheGreatGreaves": 4757,
	"GroxTheGreatWings": 4754,
	"ChickenBonesHead": 5583,
	"ChickenBonesBody": 5584,
	"ChickenBonesLegs": 5585,
	"ChickenBonesWings": 5586,
	"ChickenBonesRobe": 5587,
	"KazzymodusHood": 5683,
	"KazzymodusChestpiece": 5684,
	"KazzymodusLeggings": 5685,
	"KazzymodusWings": 5686,
	"LunasHead": 6137,
	"LunasBody": 6138,
	"LunasLegs": 6139,
	"LunasWings": 6140,
	"LunasCloak": 6141,
}


func _spawn_world() -> Array:
	var world := Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	player.Health = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	return [world, player]


func _contains_developer_item(player: CharacterBody3D) -> String:
	for item_id in VANILLA_IDS.keys():
		if int(player.CountInventoryItem(item_id)) > 0:
			return item_id
	return ""


func test_all_21_sets_register_icon_localization_and_vanilla_quantities() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	assert_int(SET_DATA.size()).is_equal(21)
	assert_int(VANILLA_IDS.size()).is_equal(89)
	for item_id in VANILLA_IDS.keys():
		var key: String = "Items.ItemName." + item_id
		assert_bool(TranslationServer.translate(key) != key).override_failure_message(
			"Missing name localization for " + item_id).is_true()
		var tip_key: String = "Items.ItemTooltip." + item_id
		assert_bool(TranslationServer.translate(tip_key) != tip_key).override_failure_message(
			"Missing tooltip localization for " + item_id).is_true()
		var icon_path := "res://resources/images/Item_%d.png" % int(VANILLA_IDS[item_id])
		assert_bool(ResourceLoader.exists(icon_path)).override_failure_message(
			"Missing vanilla item icon " + icon_path).is_true()
		player.ClearMainInventory()
		player.GiveItem(item_id, 1)
		assert_int(player.CountInventoryItem(item_id)).override_failure_message(
			"Developer item not registered: " + item_id).is_equal(1)

	for i in range(SET_DATA.size()):
		player.ClearMainInventory()
		var set_items: Array = SET_DATA[i][1]
		var granted: int = int(player.GrantDeveloperArmorSet(i))
		assert_int(granted).override_failure_message("Grant count mismatch for set " + str(i)).is_equal(set_items.size())
		for item_id in set_items:
			var expected: int = 4 if item_id in ["DevDye", "LokisDye"] else 1
			assert_int(player.CountInventoryItem(item_id)).override_failure_message(
				"Set %d item %s quantity mismatch" % [i, item_id]).is_equal(expected)

	# Dev dyes apply to equipped armor; dev weapons/accessories use their item categories.
	player.ClearMainInventory()
	player.GiveItem("DevDye", 4)
	assert_bool(player.SelectItemById("DevDye")).is_true()
	player.UseSelectedItem()
	assert_str(player.AppliedDyeId).is_equal("DevDye")
	assert_int(player.CountInventoryItem("DevDye")).is_equal(3)

	await Helper.dispose_world(self, world)


func test_developer_vanity_armor_equips_and_changes_third_person_composite() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.SetThirdPersonView(true)
	await get_tree().process_frame
	var quad_before: MeshInstance3D = player.get_node_or_null("PlayerModel/PlayerHd2dQuad")
	var tex_before: int = 0
	if quad_before != null and quad_before.material_override is StandardMaterial3D and quad_before.material_override.albedo_texture != null:
		tex_before = int(quad_before.material_override.albedo_texture.get_instance_id())

	var samples := [
		["Red", ["RedsHelmet", "RedsBreastplate", "RedsLeggings"]],
		["CenxDress", ["CenxsTiara", "CenxsDress", "CenxsDressPants"]],
		["Luna", ["LunasHead", "LunasBody", "LunasLegs"]],
		["Kazzymodus", ["KazzymodusHood", "KazzymodusChestpiece", "KazzymodusLeggings"]],
	]
	var last_tex := tex_before
	for sample in samples:
		player.ClearMainInventory()
		for piece in sample[1]:
			player.GiveItem(piece, 1)
			assert_bool(player.EquipSelectedArmor(piece)).override_failure_message(
				"Could not equip developer vanity piece " + piece).is_true()
		await get_tree().process_frame
		player.RefreshAppearance()
		assert_str(player.GetEquippedArmorId(0)).is_equal(sample[1][0])
		assert_str(player.GetEquippedArmorId(1)).is_equal(sample[1][1])
		assert_str(player.GetEquippedArmorId(2)).is_equal(sample[1][2])
		assert_int(player.EffectiveDefense).override_failure_message(
			"Developer vanity armor pieces should provide 0 defense").is_equal(0)
		var quad: MeshInstance3D = player.get_node_or_null("PlayerModel/PlayerHd2dQuad")
		assert_object(quad).override_failure_message("Third-person composite missing for " + str(sample[0])).is_not_null()
		if quad != null and quad.material_override is StandardMaterial3D and quad.material_override.albedo_texture != null:
			var tex_id := int(quad.material_override.albedo_texture.get_instance_id())
			assert_int(tex_id).override_failure_message(
				"Developer armor composite texture did not change for " + str(sample[0])).is_not_equal(last_tex)
			last_tex = tex_id

	player.ClearMainInventory()
	player.GiveItem("RedsWings", 1)
	assert_bool(player.EquipAccessory("RedsWings")).is_true()
	player.ClearMainInventory()
	player.GiveItem("Arkhalis", 1)
	assert_bool(player.SelectItemById("Arkhalis")).is_true()
	await Helper.dispose_world(self, world)


func test_hardmode_boss_bags_roll_1_in_16_developer_armor_and_early_bags_do_not() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var hardmode_bags := [
		"DestroyerBossBag", "TwinsBossBag", "SkeletronPrimeBossBag", "PlanteraBossBag",
		"GolemBossBag", "CultistBossBag", "MoonLordBossBag", "FishronBossBag",
	]
	for bag_id in hardmode_bags:
		var found_item := ""
		for _i in range(220):
			player.ClearMainInventory()
			player.GiveItem(bag_id, 1)
			assert_bool(player.SelectItemById(bag_id)).override_failure_message("Could not select " + bag_id).is_true()
			player.UseSelectedItem()
			await get_tree().process_frame
			found_item = _contains_developer_item(player)
			if found_item != "":
				break
		assert_bool(found_item != "").override_failure_message(
			"Hardmode bag never rolled developer armor in 220 opens: " + bag_id).is_true()

	# Non-hardmode bags must not call TryGettingDevArmor.
	for bag_id in ["KingSlimeBossBag", "EyeOfCthulhuBossBag", "WallOfFleshBossBag"]:
		for _i in range(40):
			player.ClearMainInventory()
			player.GiveItem(bag_id, 1)
			player.SelectItemById(bag_id)
			player.UseSelectedItem()
			await get_tree().process_frame
			assert_str(_contains_developer_item(player)).override_failure_message(
				"Pre-hardmode bag granted developer armor: " + bag_id).is_equal("")

	await Helper.dispose_world(self, world)
