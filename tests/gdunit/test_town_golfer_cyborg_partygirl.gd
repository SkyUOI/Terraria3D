extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-TOWN-GOLFER-CYBORG-PARTYGIRL-SHOP-BATCH:
# - Vanilla Golfer (NPC 588), Cyborg (NPC 209), PartyGirl (NPC 208): EntityType, vanilla
#   NPC_588 25-frame / NPC_209 26-frame / NPC_208 23-frame sheets, Portraits, bestiary
#   heads 25/16/15, localized names/greetings/moods.
# - Vanilla Chest.SetupShop cases 22/14/13 exact stock order, all condition branches and
#   prices, including golferScoreAccumulated thresholds, hardmode/blood moon/Martians
#   Cyborg stock, PartyGirl day/night/party/golem/self-grenade/hardmode stock and the
#   Clothier HunterCloak score branch parity.

const TOWN_NPCS := {
	"Golfer": {
		"sprite": "NPC_588", "frames": 25, "portrait": "Portrait_Golfer.png",
		"name_key": "Town.GolferNames.Name_1", "head": "NPC_Head_25.png",
	},
	"Cyborg": {
		"sprite": "NPC_209", "frames": 26, "portrait": "Portrait_Cyborg.png",
		"name_key": "Town.CyborgNames.Alpha", "head": "NPC_Head_16.png",
	},
	"PartyGirl": {
		"sprite": "NPC_208", "frames": 23, "portrait": "Portrait_PartyGirl.png",
		"name_key": "Town.PartyGirlNames.Candy", "head": "NPC_Head_15.png",
	},
}

const BASE_PRICES := {
	"ArrowSign": 2000,
	"BeachBall": 20,
	"BlueRocket": 1500,
	"Bubble": 200,
	"BubbleMachine": 40000,
	"BubbleWand": 50000,
	"CRTMonolith": 250000,
	"ClusterRocketI": 750,
	"ClusterRocketII": 1500,
	"Confetti": 200,
	"ConfettiCannon": 250000,
	"ConfettiGun": 100,
	"CyborgHelmet": 30000,
	"CyborgPants": 30000,
	"CyborgShirt": 30000,
	"DryRocket": 5000,
	"EchoBlock": 1000,
	"FireworkFountain": 30000,
	"FireworksBox": 50000,
	"FireworksLauncher": 800000,
	"FogMachine": 40000,
	"Football": 20,
	"GolfBall": 10000,
	"GolfCart": 500000,
	"GolfChest": 30000,
	"GolfClubBronzeWedge": 1000,
	"GolfClubChlorophyteDriver": 250000,
	"GolfClubDiamondWedge": 250000,
	"GolfClubDriver": 10000,
	"GolfClubGoldWedge": 100000,
	"GolfClubIron": 10000,
	"GolfClubLeadPutter": 100000,
	"GolfClubMythrilIron": 100000,
	"GolfClubPearlwoodDriver": 100000,
	"GolfClubPutter": 10000,
	"GolfClubRustyPutter": 1000,
	"GolfClubShroomitePutter": 250000,
	"GolfClubStoneIron": 1000,
	"GolfClubTitaniumIron": 250000,
	"GolfClubWedge": 10000,
	"GolfClubWoodDriver": 1000,
	"GolfCup": 10000,
	"GolfCupFlagBlue": 2000,
	"GolfCupFlagGreen": 2000,
	"GolfCupFlagPurple": 2000,
	"GolfCupFlagRed": 2000,
	"GolfCupFlagWhite": 2000,
	"GolfCupFlagYellow": 2000,
	"GolfHat": 25000,
	"GolfPainting1": 10000,
	"GolfPainting2": 10000,
	"GolfPainting3": 10000,
	"GolfPainting4": 10000,
	"GolfPants": 25000,
	"GolfShirt": 25000,
	"GolfTee": 10000,
	"GolfTrophyBronze": 10000,
	"GolfTrophyGold": 10000,
	"GolfTrophySilver": 10000,
	"GolfVisor": 25000,
	"GolfWhistle": 100000,
	"GreenRocket": 1500,
	"HiTekSunglasses": 50000,
	"JimsDrone": 100000,
	"JimsDroneVisor": 100000,
	"KiteSpectrum": 20000,
	"LavaLamp": 20000,
	"LawnMower": 10000,
	"Nanites": 1500,
	"NightVisionHelmet": 50000,
	"PaintedArrowSign": 2000,
	"PartyGirlGrenade": 250,
	"PartyHat": 10000,
	"PartyMinecart": 100000,
	"PartyMonolith": 200000,
	"PartyPresent": 2000,
	"Pigronata": 10000,
	"PlasmaLamp": 20000,
	"PogoStick": 250000,
	"PortalGunStation": 100000,
	"ProximityMineLauncher": 350000,
	"RedRocket": 1500,
	"ReleaseDoves": 100,
	"ReleaseLantern": 100,
	"RemoteControlCar": 100000,
	"RetroMonolith": 250000,
	"RocketI": 50,
	"RocketII": 250,
	"RocketIII": 100,
	"RocketIV": 500,
	"SillyBalloonGreen": 100,
	"SillyBalloonMachine": 50000,
	"SillyBalloonPink": 100,
	"SillyBalloonPurple": 100,
	"SillyBalloonTiedGreen": 1000,
	"SillyBalloonTiedPink": 1000,
	"SillyBalloonTiedPurple": 1000,
	"SillyStreamerBlue": 50,
	"SillyStreamerGreen": 50,
	"SillyStreamerPink": 50,
	"SmokeBlock": 100,
	"SmokeBomb": 20,
	"SpectreGoggles": 100000,
	"ToyBreakerBlock": 200,
	"YellowRocket": 1500,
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

func _golfer_stock(score: int, downed_boss3: bool) -> Array:
	var s: Array = [
		"GolfClubStoneIron", "GolfClubWoodDriver", "GolfClubBronzeWedge", "GolfClubRustyPutter",
		"GolfCupFlagWhite", "GolfCupFlagRed", "GolfCupFlagGreen", "GolfCupFlagBlue",
		"GolfCupFlagYellow", "GolfCupFlagPurple",
	]
	if score >= 500:
		s.append_array(["GolfClubIron", "GolfClubDriver", "GolfClubWedge", "GolfClubPutter"])
	s.append_array(["GolfTee", "GolfBall", "GolfWhistle", "GolfCup", "ArrowSign", "PaintedArrowSign"])
	if score > 1000:
		s.append_array(["GolfClubMythrilIron", "GolfClubPearlwoodDriver", "GolfClubGoldWedge", "GolfClubLeadPutter"])
	s.append_array(["GolfHat", "GolfVisor", "GolfShirt", "GolfPants", "LawnMower"])
	if score > 500:
		s.append("GolfChest")
	if score > 2000:
		s.append_array(["GolfClubTitaniumIron", "GolfClubChlorophyteDriver", "GolfClubDiamondWedge", "GolfClubShroomitePutter"])
		if downed_boss3:
			s.append("GolfCart")
	if score > 500:
		s.append("GolfTrophyBronze")
	if score >= 1000:
		s.append("GolfTrophySilver")
	if score >= 2000:
		s.append("GolfTrophyGold")
	if score >= 2000:
		s.append("GolfPainting1")
	return s

func _cyborg_stock(day: bool, hardmode: bool, bloodmoon: bool, eclipse: bool,
		martians: bool, graveyard: bool, portal: bool) -> Array:
	var s: Array = ["RocketI"]
	if bloodmoon:
		s.append("RocketII")
	if not day or eclipse:
		s.append("RocketIII")
	if eclipse:
		s.append("RocketIV")
	if martians:
		s.append("ClusterRocketI")
		if bloodmoon or eclipse:
			s.append("ClusterRocketII")
	if hardmode:
		s.append_array([
			"DryRocket", "ProximityMineLauncher", "Nanites", "JimsDroneVisor",
			"JimsDrone", "RemoteControlCar",
		])
	s.append_array(["CRTMonolith", "RetroMonolith"])
	if graveyard:
		s.append_array(["SpectreGoggles", "EchoBlock"])
	if martians:
		s.append_array(["HiTekSunglasses", "NightVisionHelmet"])
	if portal:
		s.append("PortalGunStation")
	s.append("ToyBreakerBlock")
	return s

func _partygirl_stock(day: bool, hardmode: bool, party: bool, golem: bool,
		lantern: bool, self_grenade: bool, score: int) -> Array:
	var s: Array = ["BeachBall"]
	if score >= 500:
		s.append("Football")
	s.append_array(["ConfettiGun", "SmokeBomb"])
	s.append("BubbleMachine" if day else "FogMachine")
	s.append_array([
		"Confetti", "BubbleWand", "LavaLamp", "PlasmaLamp", "FireworksBox",
		"FireworkFountain", "PartyMinecart", "KiteSpectrum",
	])
	if lantern:
		s.append("ReleaseLantern")
	if self_grenade:
		s.append("PartyGirlGrenade")
	s.append("ConfettiCannon")
	if golem:
		s.append("FireworksLauncher")
	if hardmode:
		s.append_array([
			"Bubble", "SmokeBlock", "RedRocket", "GreenRocket", "BlueRocket", "YellowRocket",
		])
	s.append_array(["PogoStick", "PartyMonolith", "PartyHat", "SillyBalloonMachine"])
	if party:
		s.append_array([
			"PartyPresent", "Pigronata", "SillyStreamerBlue", "SillyStreamerGreen",
			"SillyStreamerPink", "SillyBalloonPurple", "SillyBalloonGreen",
			"SillyBalloonPink", "SillyBalloonTiedGreen", "SillyBalloonTiedPurple",
			"SillyBalloonTiedPink",
		])
	return s

func test_golfer_cyborg_partygirl_sprites_portraits_and_dialogs() -> void:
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

func test_golfer_stock_score_branches_and_purchase() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	world.WorldEvents.GolferScoreOverrideForTest = 0
	assert_bool(await _open_shop(ui, player, "Golfer")).override_failure_message(
		"Could not open Golfer").is_true()
	await _assert_shop(ui, _golfer_stock(0, false), "Golfer score 0")
	await _buy_slot(ui, player, 11, "GolfBall")
	await _close_ui(ui)

	world.WorldEvents.GolferScoreOverrideForTest = 500
	assert_bool(await _open_shop(ui, player, "Golfer")).is_true()
	await _assert_shop(ui, _golfer_stock(500, false), "Golfer score 500")
	await _close_ui(ui)

	world.WorldEvents.GolferScoreOverrideForTest = 2001
	world.MarkBossDefeated("Skeletron")
	assert_bool(await _open_shop(ui, player, "Golfer")).is_true()
	await _assert_shop(ui, _golfer_stock(2001, true), "Golfer score 2001 Skeletron")
	await _close_ui(ui)
	world.WorldEvents.GolferScoreOverrideForTest = 0
	await Helper.dispose_world(self, world)

func test_cyborg_stock_conditions_and_hardmode_blood_moon() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	assert_bool(await _open_shop(ui, player, "Cyborg")).override_failure_message(
		"Could not open Cyborg").is_true()
	await _assert_shop(ui, _cyborg_stock(true, false, false, false, false, false, false), "Cyborg default")
	await _buy_slot(ui, player, 0, "RocketI")
	await _close_ui(ui)

	world.WorldEvents.HardmodeOverrideForTest = 1
	world.MarkMartianMadnessDefeated()
	player.GiveItem("PortalGun", 1)
	world.WorldEvents.StartBloodMoon()
	assert_bool(await _open_shop(ui, player, "Cyborg")).is_true()
	await _assert_shop(ui, _cyborg_stock(false, true, true, false, true, false, true),
		"Cyborg hardmode blood moon Martians portal")
	await _close_ui(ui)
	world.WorldEvents.EndBloodMoon()
	world.WorldEvents.HardmodeOverrideForTest = -1
	await Helper.dispose_world(self, world)

func test_partygirl_stock_conditions_and_party_mode() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.GolferScoreOverrideForTest = 0
	assert_bool(await _open_shop(ui, player, "PartyGirl")).override_failure_message(
		"Could not open PartyGirl").is_true()
	await _assert_shop(ui, _partygirl_stock(true, false, false, false, false, false, 0),
		"PartyGirl day default")
	await _close_ui(ui)

	world.DayCycleNode.SetMinutes(60.0)
	assert_bool(await _open_shop(ui, player, "PartyGirl")).is_true()
	await _assert_shop(ui, _partygirl_stock(false, false, false, false, false, false, 0),
		"PartyGirl night")
	await _close_ui(ui)

	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.GolferScoreOverrideForTest = 500
	world.WorldEvents.HardmodeOverrideForTest = 1
	world.MarkBossDefeated("Golem")
	player.GiveItem("PartyGirlGrenade", 1)
	assert_bool(world.WorldEvents.StartParty()).is_true()
	assert_bool(await _open_shop(ui, player, "PartyGirl")).is_true()
	await _assert_shop(ui, _partygirl_stock(true, true, true, true, false, true, 500),
		"PartyGirl hardmode Golem party self grenade")
	await _close_ui(ui)
	world.WorldEvents.ToggleParty()
	world.WorldEvents.HardmodeOverrideForTest = -1
	world.WorldEvents.GolferScoreOverrideForTest = 0
	await Helper.dispose_world(self, world)

func test_cyborg_happiness_likes_steampunker_in_forest() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	_park_all_npcs_far(player)
	var cyborg := _find_npc("Cyborg")
	var steampunker := _find_npc("Steampunker")
	assert_object(cyborg).is_not_null()
	assert_object(steampunker).is_not_null()
	if cyborg != null and steampunker != null:
		cyborg.HomePosition = player.global_position + Vector3(1.7, 0.0, -2.0)
		cyborg.global_position = cyborg.HomePosition
		cyborg.HasMovedIn = true
		if await _open_shop(ui, player, "Cyborg", false):
			assert_bool(absf(float(ui.CurrentShopPriceMultiplier) - 0.95) < 0.001).override_failure_message(
				"Housed Cyborg alone in Forest should be 0.95, got %s" % str(ui.CurrentShopPriceMultiplier)).is_true()
			await _close_ui(ui)
		steampunker.HomePosition = cyborg.HomePosition + Vector3(1.5, 0.0, 0.0)
		steampunker.global_position = steampunker.HomePosition
		steampunker.HasMovedIn = true
		if await _open_shop(ui, player, "Cyborg", false):
			assert_bool(absf(float(ui.CurrentShopPriceMultiplier) - 0.89) < 0.001).override_failure_message(
				"Cyborg + liked Steampunker should be 0.89, got %s" % str(ui.CurrentShopPriceMultiplier)).is_true()
			assert_bool(not str(ui.CurrentShopHappinessReport).is_empty()).is_true()
			await _close_ui(ui)
	await Helper.dispose_world(self, world)
