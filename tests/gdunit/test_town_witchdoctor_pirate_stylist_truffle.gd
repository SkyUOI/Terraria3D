extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-TOWN-WITCHDOCTOR-PIRATE-STYLIST-TRUFFLE-SHOP-BATCH:
# - Vanilla WitchDoctor (NPC 228), Pirate (NPC 229), Stylist (NPC 353), Truffle (NPC 160):
#   vanilla sprite sheets (26/26/23/23 frames), portraits, bestiary heads 18/19/20/12,
#   localized names/greetings/moods.
# - Vanilla Chest.SetupShop cases 10/16/17/18 exact stock order, condition branches and
#   prices; happiness biome/relationship additions.

const TOWN_NPCS := {
	"WitchDoctor": {
		"sprite": "NPC_228", "frames": 26, "portrait": "Portrait_WitchDoctor.png",
		"name_key": "Town.WitchDoctorNames.Abibe", "head": "NPC_Head_18.png",
	},
	"Pirate": {
		"sprite": "NPC_229", "frames": 26, "portrait": "Portrait_Pirate.png",
		"name_key": "Town.PirateNames.David", "head": "NPC_Head_19.png",
	},
	"Stylist": {
		"sprite": "NPC_353", "frames": 23, "portrait": "Portrait_Stylist.png",
		"name_key": "Town.StylistNames.Bri", "head": "NPC_Head_20.png",
	},
	"Truffle": {
		"sprite": "NPC_160", "frames": 23, "portrait": "Portrait_Truffle.png",
		"name_key": "Town.TruffleNames.Reishi", "head": "NPC_Head_12.png",
	},
}

const BASE_PRICES := {
	"Autohammer": 1000000,
	"BewitchingTable": 100000,
	"BiomeHairDye": 50000,
	"BloodWaterFountain": 40000,
	"Blowgun": 50000,
	"BunnyCannon": 500000,
	"Cannon": 250000,
	"Cannonball": 200,
	"Cauldron": 15000,
	"CavernFountain": 40000,
	"CorruptWaterFountain": 40000,
	"CrimsonWaterFountain": 40000,
	"DarkBlueSolution": 1500,
	"DepthHairDye": 50000,
	"DesertWaterFountain": 40000,
	"GiantTiki": 2500,
	"HairDyeRemover": 20000,
	"HallowedWaterFountain": 40000,
	"Hammush": 400000,
	"HerculesBeetle": 400000,
	"IcyWaterFountain": 40000,
	"ImbuingStation": 70000,
	"JellyfishBlock": 200,
	"JungleWaterFountain": 40000,
	"LeafWings": 1500000,
	"LifeHairDye": 50000,
	"ManaHairDye": 50000,
	"MartianHairDye": 300000,
	"MoneyHairDye": 100000,
	"MushroomCap": 20000,
	"MushroomSpear": 700000,
	"MySon": 10000,
	"OasisFountain": 40000,
	"ParrotCracker": 3750000,
	"PartyHairDye": 75000,
	"PirateHat": 50000,
	"PiratePants": 50000,
	"PirateShirt": 50000,
	"PrettyMirror": 10000,
	"PureWaterFountain": 40000,
	"PygmyNecklace": 200000,
	"RainbowHairDye": 150000,
	"Sail": 50,
	"SpeedHairDye": 50000,
	"Stake": 15,
	"StrangeGlowingMushroom": 450000,
	"StyngerBolt": 75,
	"TeamHairDye": 50000,
	"TikiMask": 500000,
	"TikiPants": 500000,
	"TikiShirt": 500000,
	"TikiTotem": 2000000,
	"TimeHairDye": 50000,
	"TwilightHairDye": 300000,
	"VialofVenom": 1500,
	"WilsonBeardShort": 50000,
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
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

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

func _assert_shop(ui: Control, expected: Array, label: String) -> void:
	var count := 0
	for i in range(40):
		if not str(ui.ShopItemAt(i)).is_empty():
			count += 1
	assert_int(count).override_failure_message(label + " stock size mismatch").is_equal(expected.size())
	for i in range(expected.size()):
		var actual := str(ui.ShopItemAt(i))
		assert_bool(actual == str(expected[i])).override_failure_message(
			"%s slot %d: expected %s, got %s" % [label, i, str(expected[i]), actual]).is_true()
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

func _buy_slot(ui: Control, player: CharacterBody3D, slot: int, item_id: String) -> void:
	player.ClearMainInventory()
	player.SetCoinPurseCopper(100000)
	var price := int(ui.ShopPriceAt(slot))
	assert_bool(ui.TryBuyShopSlotIntoInventory(slot)).override_failure_message(
		"Shop slot %d %s should be purchasable" % [slot, item_id]).is_true()
	assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
		"Purchase did not add " + item_id).is_equal(1)
	assert_int(int(player.TotalCopperCoins)).override_failure_message(
		item_id + " purchase should spend slot price").is_equal(100000 - price)
	player.ClearMainInventory()

func _truffle_stock(mech_any: bool, plantera: bool) -> Array:
	var s: Array = []
	if mech_any:
		s.append_array(["MushroomSpear", "Hammush"])
	s.append("MushroomCap")
	if plantera:
		s.append("Autohammer")
	s.append_array(["StrangeGlowingMushroom", "MySon", "DarkBlueSolution"])
	return s

func _witchdoctor_stock(day: bool, hardmode: bool, plantera: bool, jungle: bool,
		wizard: bool, stake: bool, stynger: bool) -> Array:
	var s: Array = ["ImbuingStation", "Blowgun"]
	if wizard:
		s.append("BewitchingTable")
	if jungle:
		s.append("GiantTiki")
	if not day:
		s.append("PygmyNecklace")
	if hardmode and plantera:
		s.append_array(["TikiMask", "TikiShirt", "TikiPants"])
		if jungle:
			s.append("HerculesBeetle")
		s.append("VialofVenom")
	if hardmode and jungle:
		s.append("TikiTotem")
		if not day and plantera:
			s.append("LeafWings")
	s.append_array([
		"PureWaterFountain", "DesertWaterFountain", "JungleWaterFountain", "IcyWaterFountain",
		"CorruptWaterFountain", "CrimsonWaterFountain", "HallowedWaterFountain",
		"BloodWaterFountain", "CavernFountain", "OasisFountain",
	])
	if stake:
		s.append("Stake")
	if stynger:
		s.append("StyngerBolt")
	return s

func _pirate_stock(graveyard: bool, beach: bool, hardmode: bool, mech_any: bool, partygirl: bool) -> Array:
	var s: Array = ["Cannon", "Cannonball", "PirateHat", "PirateShirt", "PiratePants", "Sail"]
	if graveyard:
		s.append("JellyfishBlock")
	if beach:
		s.append("ParrotCracker")
	if hardmode and mech_any and partygirl:
		s.append("BunnyCannon")
	return s

func _stylist_stock(day: bool, life: bool, mana: bool, money: bool, hardmode: bool,
		partygirl: bool, trio: bool, mech_any: bool, martians: bool, graveyard: bool) -> Array:
	var s: Array = ["HairDyeRemover", "DepthHairDye"]
	if life:
		s.append("LifeHairDye")
	if mana:
		s.append("ManaHairDye")
	if money:
		s.append("MoneyHairDye")
	if day:
		s.append("TimeHairDye")
	if hardmode:
		s.append("BiomeHairDye")
	if partygirl:
		s.append("PartyHairDye")
	if hardmode and trio:
		s.append("RainbowHairDye")
	if hardmode and mech_any:
		s.append("SpeedHairDye")
	if hardmode and martians:
		s.append_array(["MartianHairDye", "TwilightHairDye"])
	s.append("WilsonBeardShort")
	if graveyard:
		s.append("PrettyMirror")
	return s

func test_wdst_sprites_portraits_names_and_dialogs() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	await _close_ui(ui)
	for type_id in TOWN_NPCS:
		var cfg: Dictionary = TOWN_NPCS[type_id]
		var npc := _find_npc(type_id)
		assert_object(npc).override_failure_message("Missing town NPC " + type_id).is_not_null()
		if npc == null:
			continue
		var expected_name := str(TranslationServer.translate(str(cfg["name_key"])))
		assert_bool(expected_name != "" and expected_name != str(cfg["name_key"])).is_true()
		assert_str(str(npc.GivenName)).override_failure_message(
			type_id + " should use " + str(cfg["name_key"])).is_equal(expected_name)
		var sprite = npc.get_node("Hd2dSprite")
		assert_str(str(sprite.SpriteName)).override_failure_message(
			type_id + " sprite mismatch").is_equal(str(cfg["sprite"]))
		assert_int(int(sprite.TotalFrames)).override_failure_message(
			type_id + " frame count mismatch").is_equal(int(cfg["frames"]))
		for asset_path in [
			"res://resources/images/%s.png" % str(cfg["sprite"]),
			"res://resources/images/TownNPCs/Portraits/%s" % str(cfg["portrait"]),
			"res://resources/images/%s" % str(cfg["head"]),
		]:
			assert_object(load(asset_path)).override_failure_message("Missing asset " + asset_path).is_not_null()
	_park_all_npcs_far(player)
	for type_id in TOWN_NPCS:
		var cfg: Dictionary = TOWN_NPCS[type_id]
		await _close_ui(ui)
		var talked := await _talk_to(ui, player, type_id)
		assert_object(talked).override_failure_message("Could not talk to " + type_id).is_not_null()
		if talked == null:
			continue
		assert_bool(ui.IsTalking).is_true()
		var expected_name := str(TranslationServer.translate(str(cfg["name_key"])))
		assert_str(str(ui.find_child("NpcName", true, false).text)).is_equal(expected_name)
		var portrait = ui.find_child("Portrait", true, false)
		assert_object(portrait.texture).override_failure_message(type_id + " missing portrait").is_not_null()
		if portrait.texture != null:
			assert_str(portrait.texture.resource_path.get_file()).is_equal(str(cfg["portrait"]))
		var greeting := str(ui.find_child("Speech", true, false).text)
		assert_bool(not greeting.is_empty() and not greeting.contains("Greeting") and not greeting.contains("Main.Terraria3D.Town.")).override_failure_message(
			type_id + " greeting not localized (got %s)" % greeting).is_true()
		assert_object(ui.find_child("Shop", true, false)).override_failure_message(
			type_id + " missing Shop action").is_not_null()
		var mood_btn = ui.find_child("Mood", true, false)
		assert_object(mood_btn).override_failure_message(type_id + " missing Mood action").is_not_null()
		if mood_btn != null:
			mood_btn.emit_signal("pressed")
			await get_tree().process_frame
			var mood_text := str(ui.find_child("Speech", true, false).text)
			assert_bool(not mood_text.is_empty() and not mood_text.contains("TownNPCMood")).override_failure_message(
				type_id + " mood line not localized (got %s)" % mood_text).is_true()
	await Helper.dispose_world(self, world)

func test_truffle_stock_mech_and_plantera_branches() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	assert_bool(await _open_shop(ui, player, "Truffle")).override_failure_message(
		"Could not open Truffle").is_true()
	await _assert_shop(ui, _truffle_stock(false, false), "Truffle default")
	await _buy_slot(ui, player, 0, "MushroomCap")
	await _close_ui(ui)

	world.MarkBossDefeated("TheDestroyer")
	world.MarkBossDefeated("Plantera")
	assert_bool(await _open_shop(ui, player, "Truffle")).is_true()
	await _assert_shop(ui, _truffle_stock(true, true), "Truffle mech Plantera")
	await _close_ui(ui)
	await Helper.dispose_world(self, world)

func test_witchdoctor_stock_hardmode_plantera_night_and_player_items() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	assert_bool(await _open_shop(ui, player, "WitchDoctor")).override_failure_message(
		"Could not open WitchDoctor").is_true()
	await _assert_shop(ui, _witchdoctor_stock(true, false, false, false, true, false, false),
		"WitchDoctor default")
	await _buy_slot(ui, player, 1, "Blowgun")
	await _close_ui(ui)

	world.WorldEvents.HardmodeOverrideForTest = 1
	world.MarkBossDefeated("Plantera")
	world.DayCycleNode.SetMinutes(60.0)
	player.GiveItem("StakeLauncher", 1)
	player.GiveItem("Stynger", 1)
	assert_bool(await _open_shop(ui, player, "WitchDoctor")).is_true()
	await _assert_shop(ui, _witchdoctor_stock(false, true, true, false, true, true, true),
		"WitchDoctor hardmode plantera night items")
	await _close_ui(ui)
	world.WorldEvents.HardmodeOverrideForTest = -1
	await Helper.dispose_world(self, world)

func test_pirate_stock_mech_hardmode_partygirl_branch() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	assert_bool(await _open_shop(ui, player, "Pirate")).override_failure_message(
		"Could not open Pirate").is_true()
	await _assert_shop(ui, _pirate_stock(false, false, false, false, true), "Pirate default")
	await _buy_slot(ui, player, 1, "Cannonball")
	await _close_ui(ui)

	world.WorldEvents.HardmodeOverrideForTest = 1
	world.MarkBossDefeated("TheDestroyer")
	assert_bool(await _open_shop(ui, player, "Pirate")).is_true()
	await _assert_shop(ui, _pirate_stock(false, false, true, true, true), "Pirate hardmode mech PartyGirl")
	await _close_ui(ui)
	world.WorldEvents.HardmodeOverrideForTest = -1
	await Helper.dispose_world(self, world)

func test_stylist_stock_stats_and_progression_branches() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	assert_bool(await _open_shop(ui, player, "Stylist")).override_failure_message(
		"Could not open Stylist").is_true()
	await _assert_shop(ui, _stylist_stock(true, true, false, false, false, true, false, false, false, false),
		"Stylist default")
	await _buy_slot(ui, player, 0, "HairDyeRemover")
	await _close_ui(ui)

	player.ManaMax = 200
	player.SetCoinPurseCopper(1000000)
	world.WorldEvents.HardmodeOverrideForTest = 1
	world.MarkBossDefeated("EyeOfCthulhu")
	world.MarkBossDefeated("EaterOfWorlds")
	world.MarkBossDefeated("Skeletron")
	world.MarkBossDefeated("TheDestroyer")
	world.MarkMartianMadnessDefeated()
	assert_bool(await _open_shop(ui, player, "Stylist")).is_true()
	await _assert_shop(ui, _stylist_stock(true, true, true, true, true, true, true, true, true, false),
		"Stylist full progression stats")
	await _close_ui(ui)
	world.WorldEvents.HardmodeOverrideForTest = -1
	await Helper.dispose_world(self, world)

func test_witchdoctor_happiness_likes_dryad_in_forest() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	_park_all_npcs_far(player)
	var witchdoctor := _find_npc("WitchDoctor")
	var dryad := _find_npc("Dryad")
	assert_object(witchdoctor).is_not_null()
	assert_object(dryad).is_not_null()
	if witchdoctor != null and dryad != null:
		witchdoctor.HomePosition = player.global_position + Vector3(1.7, 0.0, -2.0)
		witchdoctor.global_position = witchdoctor.HomePosition
		witchdoctor.HasMovedIn = true
		if await _open_shop(ui, player, "WitchDoctor", false):
			assert_bool(absf(float(ui.CurrentShopPriceMultiplier) - 0.95) < 0.001).override_failure_message(
				"Housed WitchDoctor alone in Forest should be 0.95, got %s" % str(ui.CurrentShopPriceMultiplier)).is_true()
			await _close_ui(ui)
		dryad.HomePosition = witchdoctor.HomePosition + Vector3(1.5, 0.0, 0.0)
		dryad.global_position = dryad.HomePosition
		dryad.HasMovedIn = true
		if await _open_shop(ui, player, "WitchDoctor", false):
			assert_bool(absf(float(ui.CurrentShopPriceMultiplier) - 0.89) < 0.001).override_failure_message(
				"WitchDoctor + liked Dryad should be 0.89, got %s" % str(ui.CurrentShopPriceMultiplier)).is_true()
			assert_bool(not str(ui.CurrentShopHappinessReport).is_empty()).is_true()
			await _close_ui(ui)
	await Helper.dispose_world(self, world)
