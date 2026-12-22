extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-TOWN-PAINTER-PRINCESS-SANTACLAUS-SHOP-BATCH:
# - Vanilla Painter (NPC 227, two shop actions: case 15 shop + case 25 Decor),
#   Princess (NPC 663, case 24) and SantaClaus (NPC 142, case 9) sprites/portraits/heads,
#   localized names/greetings/moods and full shop stock ordering/prices/conditions.

const TOWN_NPCS := {
	"Painter": {
		"sprite": "NPC_227", "frames": 25, "portrait": "Portrait_Painter.png",
		"name_key": "Town.PainterNames.Marco", "head": "NPC_Head_17.png",
	},
	"Princess": {
		"sprite": "NPC_663", "frames": 23, "portrait": "Portrait_Princess.png",
		"name_key": "Town.PrincessNames.Ai", "head": "NPC_Head_45.png",
	},
	"SantaClaus": {
		"sprite": "NPC_142", "frames": 25, "portrait": "Portrait_SantaClaus.png",
		"name_key": "NPCs.NPCName.SantaClaus", "head": "NPC_Head_11.png",
	},
}

const BASE_PRICES := {
	"BerniePetItem": 250000,
	"BlackPaint": 25,
	"BloodyGoblet": 10000,
	"BlueAndGreenLights": 500,
	"BlueAndYellowLights": 500,
	"BlueLight": 500,
	"BlueLights": 500,
	"BluePaint": 25,
	"BowTopper": 500,
	"BrownPaint": 25,
	"BubbleWallpaper": 75,
	"ChristmasTree": 2500,
	"ColdWatersintheWhiteLand": 10000,
	"CopperPipeWallpaper": 75,
	"CyanPaint": 25,
	"DarkSideHallow": 100000,
	"Daylight": 10000,
	"DeadlandComesAlive": 10000,
	"DoNotStepontheGrass": 10000,
	"DuckyWallpaper": 75,
	"EchoCoating": 200,
	"EvilPresence": 10000,
	"FancyGreyWallpaper": 75,
	"FirstEncounter": 10000,
	"GhostManifestation": 10000,
	"GlassSlipper": 1000000,
	"GlowPaint": 200,
	"Graveyard": 10000,
	"GrayPaint": 25,
	"GreenAndWhiteGarland": 500,
	"GreenBulb": 500,
	"GreenGardland": 500,
	"GreenLight": 500,
	"GreenLights": 500,
	"GreenPaint": 25,
	"HailtotheKing": 10000,
	"IceFloeWallpaper": 75,
	"LightlessChasms": 10000,
	"LimePaint": 25,
	"MulticoloredBulb": 500,
	"MulticoloredLights": 500,
	"MusicBoxCredits": 100000,
	"MusicWallpaper": 75,
	"NegativePaint": 75,
	"Nevermore": 10000,
	"OrangePaint": 25,
	"PaintRoller": 10000,
	"PaintScraper": 10000,
	"Paintbrush": 10000,
	"PaintingOfALass": 100000,
	"PinkPaint": 25,
	"PlaceAbovetheClouds": 10000,
	"PottedCrystalPlantFern": 100000,
	"PottedCrystalPlantSpiral": 100000,
	"PottedCrystalPlantTeardrop": 100000,
	"PottedCrystalPlantTree": 100000,
	"PrinceCape": 500000,
	"PrincePants": 500000,
	"PrinceUniform": 500000,
	"Princess64": 100000,
	"PrincessStyle": 100000,
	"Purity": 10000,
	"PurplePaint": 25,
	"PurpleRainWallpaper": 75,
	"RainbowWallpaper": 75,
	"Reborn": 10000,
	"RedAndBlueLights": 500,
	"RedAndGreenBulb": 500,
	"RedAndGreenGardland": 500,
	"RedAndGreenLights": 500,
	"RedAndYellowBulb": 500,
	"RedAndYellowLights": 500,
	"RedBulb": 500,
	"RedGardland": 500,
	"RedLight": 500,
	"RedLights": 500,
	"RedPaint": 25,
	"RoyalDressBottom": 500000,
	"RoyalDressTop": 500000,
	"RoyalRomance": 100000,
	"RoyalScepter": 1000000,
	"RoyalTiara": 500000,
	"SantaHat": 150000,
	"SantaPants": 150000,
	"SantaShirt": 150000,
	"SecretoftheSands": 10000,
	"ShadowPaint": 50,
	"SkyBluePaint": 25,
	"SkyGuardian": 10000,
	"SparkleStoneWallpaper": 75,
	"StarTopper1": 500,
	"StarTopper2": 500,
	"StarTopper3": 500,
	"StarlitHeavenWallpaper": 75,
	"StillLife": 10000,
	"SuspiciouslySparkly": 100000,
	"TealPaint": 25,
	"TerraBladeChronicles": 100000,
	"TheLandofDeceivingLooks": 10000,
	"Thunderbolt": 10000,
	"VioletPaint": 25,
	"WhiteAndGreenBulb": 500,
	"WhiteAndRedBulb": 500,
	"WhiteAndRedGarland": 500,
	"WhiteAndYellowBulb": 500,
	"WhiteBulb": 500,
	"WhiteGarland": 500,
	"WhitePaint": 25,
	"WickedUndead": 10000,
	"WinterAtVaringskollen": 50000,
	"YellowAndGreenBulb": 500,
	"YellowAndGreenLights": 500,
	"YellowBulb": 500,
	"YellowLights": 500,
	"YellowPaint": 25,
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
	# Santa Claus is gated by NPC.downedFrost + Main.xMas; expose him for these shop tests.
	world.XMasSeasonOverrideForTest = 1
	world.MarkFrostLegionDefeated()
	world.TrySpawnSantaClausIfEligible()
	await get_tree().process_frame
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

func _open_shop(ui: Control, player: CharacterBody3D, npc_id: String, park: bool = true,
		action_name: String = "Shop") -> bool:
	await _close_ui(ui)
	if park:
		_park_all_npcs_far(player)
	if await _talk_to(ui, player, npc_id) == null:
		return false
	if not await _emit_named(ui, action_name):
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

func _painter_stock(hardmode: bool, graveyard: bool, echo: bool) -> Array:
	var s: Array = [
		"Paintbrush", "PaintRoller", "PaintScraper",
		"RedPaint", "OrangePaint", "YellowPaint", "LimePaint", "GreenPaint", "TealPaint",
		"CyanPaint", "SkyBluePaint", "BluePaint", "PurplePaint", "VioletPaint", "PinkPaint",
		"BlackPaint", "GrayPaint", "WhitePaint", "BrownPaint",
	]
	if hardmode:
		s.append_array(["ShadowPaint", "NegativePaint"])
	if graveyard:
		s.append("GlowPaint")
		if echo:
			s.append("EchoCoating")
	return s

func _painter_decor_stock(forest: bool, graveyard: bool, crimson: bool, corrupt: bool,
		hallow: bool, jungle: bool, snow: bool, desert: bool, bloodmoon: bool,
		sky: bool, hardmode: bool, storm: bool) -> Array:
	var s: Array = [
		"BubbleWallpaper", "CopperPipeWallpaper", "DuckyWallpaper",
		"FancyGreyWallpaper", "IceFloeWallpaper", "MusicWallpaper",
		"PurpleRainWallpaper", "RainbowWallpaper", "SparkleStoneWallpaper",
		"StarlitHeavenWallpaper",
	]
	if not graveyard:
		s.append_array(["Daylight", "FirstEncounter"])
	if forest:
		s.append("Purity")
	if crimson:
		s.append("DeadlandComesAlive")
	if corrupt:
		s.append("LightlessChasms")
	if hallow:
		s.append("TheLandofDeceivingLooks")
	if jungle:
		s.append("DoNotStepontheGrass")
	if snow:
		s.append_array(["WinterAtVaringskollen", "ColdWatersintheWhiteLand"])
	if desert:
		s.append("SecretoftheSands")
	if bloodmoon:
		s.append("EvilPresence")
	if not graveyard:
		if sky:
			s.append("PlaceAbovetheClouds")
		if sky and hardmode:
			s.append("SkyGuardian")
	if storm:
		s.append("Thunderbolt")
	if graveyard:
		s.append_array([
			"Nevermore", "Reborn", "Graveyard", "GhostManifestation", "WickedUndead",
			"HailtotheKing", "BloodyGoblet", "StillLife",
		])
	return s

func _princess_stock(royal_romance: bool, credits: bool) -> Array:
	var s: Array = [
		"RoyalTiara", "RoyalDressTop", "RoyalDressBottom", "RoyalScepter", "GlassSlipper",
		"PrinceUniform", "PrincePants", "PrinceCape", "PottedCrystalPlantFern",
		"PottedCrystalPlantSpiral", "PottedCrystalPlantTeardrop", "PottedCrystalPlantTree",
		"Princess64", "PaintingOfALass", "DarkSideHallow", "PrincessStyle",
		"SuspiciouslySparkly", "TerraBladeChronicles",
	]
	if royal_romance:
		s.append("RoyalRomance")
	if credits:
		s.append("MusicBoxCredits")
	s.append("BerniePetItem")
	return s

func _santa_stock() -> Array:
	return [
		"SantaHat", "SantaShirt", "SantaPants", "RedLight", "GreenLight", "BlueLight",
		"ChristmasTree", "StarTopper1", "StarTopper2", "StarTopper3", "BowTopper",
		"WhiteGarland", "WhiteAndRedGarland", "RedGardland", "RedAndGreenGardland",
		"GreenGardland", "GreenAndWhiteGarland", "MulticoloredBulb", "RedBulb",
		"YellowBulb", "GreenBulb", "RedAndGreenBulb", "YellowAndGreenBulb",
		"RedAndYellowBulb", "WhiteBulb", "WhiteAndRedBulb", "WhiteAndYellowBulb",
		"WhiteAndGreenBulb", "MulticoloredLights", "RedLights", "GreenLights",
		"BlueLights", "YellowLights", "RedAndYellowLights", "RedAndGreenLights",
		"YellowAndGreenLights", "BlueAndGreenLights", "RedAndBlueLights",
		"BlueAndYellowLights",
	]

func test_psp_sprites_portraits_names_and_dialogs() -> void:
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
		var raw_greeting_key: String = "Main.Terraria3D.Town." + str(type_id) + "Greeting"
		assert_bool(not greeting.is_empty() and greeting != raw_greeting_key and not greeting.begins_with("Main.Terraria3D.Town.")).override_failure_message(
			type_id + " greeting not localized (got %s)" % greeting).is_true()
		assert_object(ui.find_child("Shop", true, false)).override_failure_message(
			type_id + " missing Shop action").is_not_null()
		if type_id == "Painter":
			assert_object(ui.find_child("Decor", true, false)).override_failure_message(
				"Painter missing Decor action").is_not_null()
		var mood_btn = ui.find_child("Mood", true, false)
		assert_object(mood_btn).override_failure_message(type_id + " missing Mood action").is_not_null()
		if mood_btn != null:
			mood_btn.emit_signal("pressed")
			await get_tree().process_frame
			var mood_text := str(ui.find_child("Speech", true, false).text)
			assert_bool(not mood_text.is_empty() and not mood_text.contains("TownNPCMood")).override_failure_message(
				type_id + " mood line not localized (got %s)" % mood_text).is_true()
	await Helper.dispose_world(self, world)

func test_painter_primary_and_decor_shops_hardmode_and_purchase() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	assert_bool(await _open_shop(ui, player, "Painter")).override_failure_message(
		"Could not open Painter").is_true()
	await _assert_shop(ui, _painter_stock(false, false, true), "Painter default")
	await _buy_slot(ui, player, 0, "Paintbrush")
	await _close_ui(ui)

	world.WorldEvents.HardmodeOverrideForTest = 1
	assert_bool(await _open_shop(ui, player, "Painter")).is_true()
	await _assert_shop(ui, _painter_stock(true, false, true), "Painter hardmode")
	await _close_ui(ui)

	assert_bool(await _open_shop(ui, player, "Painter", true, "Decor")).override_failure_message(
		"Could not open Painter Decor shop").is_true()
	assert_str(str(ui.CurrentShopNpcId)).is_equal("Painter")
	await _assert_shop(ui, _painter_decor_stock(true, false, false, false, false, false, false, false, false, false, true, false),
		"Painter Decor default Forest")
	await _buy_slot(ui, player, 0, "BubbleWallpaper")
	await _close_ui(ui)
	world.WorldEvents.HardmodeOverrideForTest = -1
	await Helper.dispose_world(self, world)

func test_santaclaus_stock_prices_and_purchase() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	assert_bool(await _open_shop(ui, player, "SantaClaus")).override_failure_message(
		"Could not open SantaClaus").is_true()
	await _assert_shop(ui, _santa_stock(), "SantaClaus default")
	await _buy_slot(ui, player, 3, "RedLight")
	await _close_ui(ui)
	await Helper.dispose_world(self, world)

func test_princess_stock_boss_and_hardmode_branches() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	assert_bool(await _open_shop(ui, player, "Princess")).override_failure_message(
		"Could not open Princess").is_true()
	await _assert_shop(ui, _princess_stock(false, false), "Princess default")
	await _close_ui(ui)

	world.MarkBossDefeated("KingSlime")
	world.MarkBossDefeated("QueenSlime")
	assert_bool(await _open_shop(ui, player, "Princess")).is_true()
	await _assert_shop(ui, _princess_stock(true, false), "Princess King+Queen Slime")
	await _close_ui(ui)

	world.WorldEvents.HardmodeOverrideForTest = 1
	world.MarkBossDefeated("MoonLord")
	assert_bool(await _open_shop(ui, player, "Princess")).is_true()
	await _assert_shop(ui, _princess_stock(true, true), "Princess hardmode MoonLord")
	await _close_ui(ui)
	world.WorldEvents.HardmodeOverrideForTest = -1
	await Helper.dispose_world(self, world)

func test_painter_forest_dislike_and_dryad_love_happiness() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	_park_all_npcs_far(player)
	var painter := _find_npc("Painter")
	var dryad := _find_npc("Dryad")
	assert_object(painter).is_not_null()
	assert_object(dryad).is_not_null()
	if painter != null and dryad != null:
		painter.HomePosition = player.global_position + Vector3(1.7, 0.0, -2.0)
		painter.global_position = painter.HomePosition
		painter.HasMovedIn = true
		if await _open_shop(ui, player, "Painter", false):
			assert_bool(absf(float(ui.CurrentShopPriceMultiplier) - 1.01) < 0.001).override_failure_message(
				"Housed Painter in disliked Forest should be 1.01, got %s" % str(ui.CurrentShopPriceMultiplier)).is_true()
			await _close_ui(ui)
		dryad.HomePosition = painter.HomePosition + Vector3(1.5, 0.0, 0.0)
		dryad.global_position = dryad.HomePosition
		dryad.HasMovedIn = true
		if await _open_shop(ui, player, "Painter", false):
			assert_bool(absf(float(ui.CurrentShopPriceMultiplier) - 0.89) < 0.001).override_failure_message(
				"Painter + loved Dryad should be 0.89, got %s" % str(ui.CurrentShopPriceMultiplier)).is_true()
			assert_bool(not str(ui.CurrentShopHappinessReport).is_empty()).is_true()
			await _close_ui(ui)
	await Helper.dispose_world(self, world)
