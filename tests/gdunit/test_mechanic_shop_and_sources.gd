extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-REMOVED-RECIPE-SOURCES-MECHANIC-SHOP-BATCH:
# - Vanilla Mechanic (NPC 124): EntityType, NPC_124 23-frame sheet, Portrait_Mechanic,
#   NPC_Head_8 bestiary icon, vanilla name Town.MechanicNames.Nancy, localized greeting.
# - Vanilla Chest.SetupShop case 8: 30-item stock order, prices and purchasing, plus
#   Mechanic's Snow/Underground biome preferences and Goblin Tinkerer/Arm Dislike relations.
# - Removed-recipe sources: breakable Dungeon WaterBoltBook (tile 50 style 5 -> WaterBolt),
#   Skyware chest Starfury, and the Clothier Voodoo Doll / Guide Voodoo Doll / Slime Staff
#   Bestiary drop rows.

const MECHANIC_DEFAULT := [
	"Wrench", "BlueWrench", "GreenWrench", "YellowWrench", "WireCutter", "Wire",
	"Lever", "Switch", "RedPressurePlate", "GreenPressurePlate", "GrayPressurePlate",
	"BrownPressurePlate", "BluePressurePlate", "YellowPressurePlate", "OrangePressurePlate",
	"ProjectilePressurePad", "BoosterTrack", "Actuator", "Teleporter", "WirePipe",
	"PixelBox", "LaserRuler", "MechanicalLens", "EngineeringHelmet", "WireBulb",
	"Timer5Second", "Timer3Second", "Timer1Second", "TimerOneHalfSecond", "TimerOneFourthSecond",
]

const BASE_PRICES := {
	"Wrench": 20000,
	"BlueWrench": 20000,
	"GreenWrench": 20000,
	"YellowWrench": 20000,
	"WireCutter": 20000,
	"Wire": 500,
	"Lever": 3000,
	"Switch": 2000,
	"RedPressurePlate": 5000,
	"GreenPressurePlate": 5000,
	"GrayPressurePlate": 5000,
	"BrownPressurePlate": 5000,
	"BluePressurePlate": 5000,
	"YellowPressurePlate": 5000,
	"OrangePressurePlate": 5000,
	"ProjectilePressurePad": 20000,
	"BoosterTrack": 5000,
	"Actuator": 1000,
	"Teleporter": 25000,
	"WirePipe": 200,
	"PixelBox": 200,
	"LaserRuler": 10000,
	"MechanicalLens": 10000,
	"EngineeringHelmet": 10000,
	"WireBulb": 50000,
	"Timer5Second": 10000,
	"Timer3Second": 10000,
	"Timer1Second": 10000,
	"TimerOneHalfSecond": 20000,
	"TimerOneFourthSecond": 20000,
}

const BESTIARY_DROPS := {
	"AngryBones": "ClothierVoodooDoll",
	"DarkCaster": "ClothierVoodooDoll",
	"AngryBonesBig": "ClothierVoodooDoll",
	"AngryBonesBigMuscle": "ClothierVoodooDoll",
	"AngryBonesBigHelmet": "ClothierVoodooDoll",
	"LibrarianSkeleton": "ClothierVoodooDoll",
	"KingSlime": "SlimeStaff",
	"VoodooDemon": "GuideVoodooDoll",
}

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.velocity = Vector3.ZERO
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
	return [world, player, ui]

func _park_all_npcs_far(player: CharacterBody3D) -> void:
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.global_position = far
			npc.HomePosition = far
			npc.HasMovedIn = false

func _close_ui(ui: Control) -> void:
	if ui.PylonMenuOpen:
		ui.ClosePylonPanel()
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

func _find_npc(type_id: String) -> Node:
	return Helper.ensure_town_npc(get_tree(), type_id)

func _talk_to(ui: Control, player: CharacterBody3D, type_id: String) -> Node:
	var npc := _find_npc(type_id)
	if npc == null:
		return null
	for other in get_tree().get_nodes_in_group("npc"):
		if other != npc and other.global_position.distance_to(player.global_position) < 8.0:
			other.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	npc.velocity = Vector3.ZERO
	if npc.has_node("Ai"):
		npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(npc.global_position + Vector3.UP * 0.35)
	await get_tree().process_frame
	await get_tree().process_frame
	var center := get_tree().root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return null
	return npc

func _emit_named(ui: Control, node_name: String) -> bool:
	var button = ui.find_child(node_name, true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return true

func _open_shop(ui: Control, player: CharacterBody3D, npc_id: String, park: bool = true) -> bool:
	await _close_ui(ui)
	if park:
		_park_all_npcs_far(player)
	if await _talk_to(ui, player, npc_id) == null:
		return false
	if not await _emit_named(ui, "Shop"):
		return false
	return bool(ui.ShopOpen)

func _round_half_even(value: float) -> int:
	var lo := int(floor(value))
	var frac := value - float(lo)
	if absf(frac - 0.5) < 0.000001:
		return lo if lo % 2 == 0 else lo + 1
	return int(floor(value + 0.5))

func _assert_mechanic_stock(ui: Control, expected: Array, label: String) -> void:
	var count := 0
	for i in range(40):
		if not str(ui.ShopItemAt(i)).is_empty():
			count += 1
	assert_int(count).override_failure_message(label + " stock size mismatch").is_equal(expected.size())
	for i in range(expected.size()):
		var actual := str(ui.ShopItemAt(i))
		assert_bool(actual == str(expected[i])).override_failure_message(
			"%s slot %d: expected %s, got %s" % [label, i, str(expected[i]), actual]).is_true()
	assert_str(str(ui.ShopItemAt(expected.size()))).override_failure_message(
		label + " should not include unavailable conditional stock").is_equal("")
	var adj := float(ui.CurrentShopPriceMultiplier)
	for i in range(expected.size()):
		var item_id := str(ui.ShopItemAt(i))
		assert_bool(BASE_PRICES.has(item_id)).override_failure_message(
			label + " missing vanilla base price for " + item_id).is_true()
		if not BASE_PRICES.has(item_id):
			continue
		var expected_price := maxi(1, _round_half_even(float(int(BASE_PRICES[item_id])) * adj))
		var actual_price := int(ui.ShopPriceAt(i))
		assert_int(actual_price).override_failure_message(
			"%s slot %d %s price mismatch (adj %.3f)" % [label, i, item_id, adj]).is_equal(expected_price)
		assert_str(str(ui.ShopCurrencyAt(i))).is_equal("coins")

func test_mechanic_npc_sprites_dialog_and_vanilla_shop() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	await _close_ui(ui)

	# 1. Vanilla Mechanic registration, sprite sheet, portrait, head icon and localized name.
	var mechanic := _find_npc("Mechanic")
	assert_object(mechanic).override_failure_message("Mechanic town NPC should spawn near spawn").is_not_null()
	if mechanic == null:
		await Helper.dispose_world(self, world)
		return
	var expected_name := str(TranslationServer.translate("Town.MechanicNames.Nancy"))
	assert_bool(expected_name != "" and expected_name != "Town.MechanicNames.Nancy").is_true()
	assert_str(str(mechanic.GivenName)).override_failure_message(
		"Mechanic should use vanilla MechanicNames.Nancy").is_equal(expected_name)
	var sprite = mechanic.get_node("Hd2dSprite")
	assert_str(str(sprite.SpriteName)).override_failure_message("Mechanic should use NPC_124").is_equal("NPC_124")
	assert_int(int(sprite.TotalFrames)).override_failure_message("Mechanic should use 23 frames").is_equal(23)
	for asset_path in [
		"res://resources/images/NPC_124.png",
		"res://resources/images/TownNPCs/Portraits/Portrait_Mechanic.png",
		"res://resources/images/NPC_Head_8.png",
	]:
		assert_object(load(asset_path)).override_failure_message("Missing asset " + asset_path).is_not_null()

	# 2. Dialog portrait/name/greeting/mood and the 30-slot vanilla shop stock.
	_park_all_npcs_far(player)
	var talked := await _talk_to(ui, player, "Mechanic")
	assert_object(talked).override_failure_message("Could not talk to Mechanic").is_not_null()
	if talked == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(ui.IsTalking).is_true()
	assert_str(str(ui.find_child("NpcName", true, false).text)).is_equal(expected_name)
	var portrait = ui.find_child("Portrait", true, false)
	assert_object(portrait.texture).is_not_null()
	assert_str(portrait.texture.resource_path.get_file()).is_equal("Portrait_Mechanic.png")
	var greeting := str(ui.find_child("Speech", true, false).text)
	assert_bool(not greeting.is_empty() and not greeting.contains("MechanicGreeting") and not greeting.contains("Main.Terraria3D.Town.")).override_failure_message(
		"Mechanic greeting should be localized (got %s)" % greeting).is_true()
	assert_object(ui.find_child("Shop", true, false)).is_not_null()
	var mood_btn = ui.find_child("Mood", true, false)
	assert_object(mood_btn).is_not_null()
	if mood_btn != null:
		mood_btn.emit_signal("pressed")
		await get_tree().process_frame
		var mood_text := str(ui.find_child("Speech", true, false).text)
		assert_bool(not mood_text.is_empty() and not mood_text.contains("TownNPCMood")).override_failure_message(
			"Mechanic mood line should be localized (got %s)" % mood_text).is_true()
	if not await _emit_named(ui, "Shop"):
		await Helper.dispose_world(self, world)
		return
	assert_bool(ui.ShopOpen).is_true()
	assert_str(str(ui.CurrentShopNpcId)).is_equal("Mechanic")
	await _assert_mechanic_stock(ui, MECHANIC_DEFAULT, "Mechanic default")

	# 3. Purchase Wire (slot 5) with the shop's adjusted price.
	player.ClearMainInventory()
	player.SetCoinPurseCopper(100000)
	var wire_price := int(ui.ShopPriceAt(5))
	assert_bool(ui.TryBuyShopSlotIntoInventory(5)).override_failure_message(
		"Mechanic Wire slot should be purchasable").is_true()
	assert_int(int(player.CountInventoryItem("Wire"))).is_equal(1)
	assert_int(int(player.TotalCopperCoins)).override_failure_message(
		"Wire purchase should spend slot price").is_equal(100000 - wire_price)
	await _close_ui(ui)

	# 4. Housed Mechanic in Forest (no biome modifier): LoveSpace 0.95; loves nearby Goblin Tinkerer 0.88 -> 0.84.
	_park_all_npcs_far(player)
	mechanic.HomePosition = player.global_position + Vector3(1.7, 0.0, -2.0)
	mechanic.HasMovedIn = true
	if await _open_shop(ui, player, "Mechanic", false):
		assert_bool(absf(float(ui.CurrentShopPriceMultiplier) - 0.95) < 0.001).override_failure_message(
			"Housed Mechanic alone should be 0.95, got %s" % str(ui.CurrentShopPriceMultiplier)).is_true()
		assert_int(int(ui.ShopPriceAt(5))).is_equal(475)
		await _close_ui(ui)
	var tinkerer := _find_npc("GoblinTinkerer")
	assert_object(tinkerer).is_not_null()
	if tinkerer != null:
		tinkerer.HomePosition = mechanic.HomePosition + Vector3(1.5, 0.0, 0.0)
		tinkerer.global_position = tinkerer.HomePosition
		tinkerer.HasMovedIn = true
		if await _open_shop(ui, player, "Mechanic", false):
			assert_bool(absf(float(ui.CurrentShopPriceMultiplier) - 0.84) < 0.001).override_failure_message(
				"Mechanic + Goblin Tinkerer should be 0.84, got %s" % str(ui.CurrentShopPriceMultiplier)).is_true()
			assert_bool(not str(ui.CurrentShopHappinessReport).is_empty()).is_true()
			await _close_ui(ui)
	await Helper.dispose_world(self, world)

func test_removed_recipe_chest_and_bestiary_sources() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Control = holder[2]
	await _close_ui(ui)

	# 1. Breakable Dungeon WaterBoltBook and Skyware chest Starfury.
	var chests := {}
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node) and str(node.ChestKey) in ["Dungeon", "Skyware"]:
			chests[str(node.ChestKey)] = node
	assert_bool(chests.has("Dungeon")).override_failure_message("Missing Dungeon structure chest").is_true()
	var waterbolt_books := 0
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "WaterBoltBook":
			waterbolt_books += 1
	assert_bool(waterbolt_books >= 1).override_failure_message(
		"Dungeon must place a breakable WaterBoltBook source").is_true()
	assert_bool(chests.has("Skyware")).override_failure_message("Missing Skyware floating island chest").is_true()
	if chests.has("Skyware"):
		assert_bool(chests["Skyware"].CountItem("Starfury") >= 1).override_failure_message(
			"Skyware chest should contain Starfury").is_true()

	# 2. Bestiary drop rows for removed-recipe items with vanilla sources.
	for type_id in BESTIARY_DROPS:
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
	for type_id in BESTIARY_DROPS:
		var entry = ui.find_child("Entry_" + str(type_id), true, false)
		assert_object(entry).override_failure_message(
			"Missing Bestiary entry " + str(type_id)).is_not_null()
		if entry == null:
			continue
		entry.emit_signal("pressed")
		await get_tree().process_frame
		var found: Dictionary = {}
		if drop_list != null:
			for row in drop_list.get_children():
				found[str(row.get_meta("item_id", ""))] = true
		var expected_item := str(BESTIARY_DROPS[type_id])
		assert_bool(found.has(expected_item)).override_failure_message(
			"Bestiary drop row missing %s for %s (has %s)" % [expected_item, str(type_id), str(found.keys())]).is_true()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
