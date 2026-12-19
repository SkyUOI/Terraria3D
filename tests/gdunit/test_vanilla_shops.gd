extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-VANILLA-SHOPS-STOCK-PRICES-BATCH:
# - Vanilla Chest.SetupShop cases 1/2/3/4/12 stock order and conditions for the six
#   town shop NPCs present in the project (Tavernkeep case 21 keeps its 40-slot grid).
# - Every stock item has a buy price matching vanilla Item.cs value (Trade.Prices).
# - Representative time / blood moon / party / hardmode / boss / player-item branches.
const BASE_PRICES := {
	"Acorn": 10,
	"Ale": 100,
	"AmmoBox": 100000,
	"ApprenticeAltHead": 150000,
	"ApprenticeAltPants": 150000,
	"ApprenticeAltShirt": 150000,
	"ApprenticeHat": 150000,
	"ApprenticeRobe": 150000,
	"ApprenticeTrousers": 150000,
	"AshGrassSeeds": 150,
	"BlinkrootPlanterBox": 100,
	"BloodbathDye": 75000,
	"BlueFlare": 7,
	"Bomb": 300,
	"BrownDye": 10000,
	"BugNet": 2500,
	"CandyCorn": 5,
	"CopperAxe": 400,
	"CopperPickaxe": 500,
	"CorruptGrassEcho": 250,
	"CorruptPlanterBox": 100,
	"CorruptSeeds": 500,
	"CorruptTorch": 60,
	"CrimsonGrassEcho": 250,
	"CrimsonPlanterBox": 100,
	"CrimsonSeeds": 500,
	"CrimsonTorch": 60,
	"DD2BallistraTowerT1Popper": 750000,
	"DD2BallistraTowerT2Popper": 750000,
	"DD2BallistraTowerT3Popper": 750000,
	"DD2ElderCrystal": 2500,
	"DD2ElderCrystalStand": 10000,
	"DD2ExplosiveTrapT1Popper": 750000,
	"DD2ExplosiveTrapT2Popper": 750000,
	"DD2ExplosiveTrapT3Popper": 750000,
	"DD2FlameburstTowerT1Popper": 750000,
	"DD2FlameburstTowerT2Popper": 750000,
	"DD2FlameburstTowerT3Popper": 750000,
	"DD2LightningAuraT1Popper": 750000,
	"DD2LightningAuraT2Popper": 750000,
	"DD2LightningAuraT3Popper": 750000,
	"DayBloomPlanterBox": 100,
	"DefendersForge": 100000,
	"DirtRod": 50000,
	"DiscoBall": 10000,
	"DontHurtNatureBook": 50000,
	"DrumSet": 100000,
	"DrumStick": 5000,
	"DryBomb": 2500,
	"DryadCoverings": 30000,
	"DryadLoincloth": 30000,
	"DyeTraderRobe": 30000,
	"DyeTraderTurban": 30000,
	"DyeVat": 50000,
	"Dynamite": 2000,
	"EasterBlock": 200,
	"EmptyBullet": 5,
	"ExplosiveJackOLantern": 15,
	"ExplosivePowder": 1200,
	"FireBlossomPlanterBox": 100,
	"Flare": 7,
	"FlintlockPistol": 50000,
	"FlowerPacketBlue": 500,
	"FlowerPacketMagenta": 500,
	"FlowerPacketPink": 500,
	"FlowerPacketRed": 500,
	"FlowerPacketTallGrass": 500,
	"FlowerPacketViolet": 500,
	"FlowerPacketWhite": 500,
	"FlowerPacketWild": 500,
	"FlowerPacketYellow": 500,
	"FlowerWall": 10,
	"FogboundDye": 75000,
	"FreezeBomb": 1000,
	"Furnace": 300,
	"Glowstick": 10,
	"GoldDust": 1700,
	"GrassSeeds": 20,
	"GrassWall": 10,
	"Grenade": 75,
	"HallowedGrassEcho": 250,
	"HallowedSeeds": 2000,
	"HealingPotion": 1000,
	"HellfireArrow": 100,
	"HoneyBomb": 2500,
	"HuntressAltHead": 150000,
	"HuntressAltPants": 150000,
	"HuntressAltShirt": 150000,
	"HuntressJerkin": 150000,
	"HuntressPants": 150000,
	"HuntressWig": 150000,
	"IllegalGunParts": 200000,
	"IronAnvil": 5000,
	"JungleTorch": 60,
	"JungleWall": 10,
	"LandMine": 50000,
	"LavaBomb": 2500,
	"LesserHealingPotion": 300,
	"LesserManaPotion": 100,
	"ManaPotion": 250,
	"Marshmallow": 100,
	"MiningHelmet": 40000,
	"Minishark": 350000,
	"MiteyTitey": 250000,
	"MonkAltHead": 150000,
	"MonkAltPants": 150000,
	"MonkAltShirt": 150000,
	"MonkBrows": 150000,
	"MonkPants": 150000,
	"MonkShirt": 150000,
	"MoonglowPlanterBox": 100,
	"MushroomGrassSeeds": 150,
	"MusketBall": 7,
	"Nail": 100,
	"NegativeDye": 37500,
	"NurseHat": 30000,
	"NursePants": 30000,
	"NurseShirt": 30000,
	"PiggyBank": 10000,
	"PinWheel": 2000,
	"PortableKiln": 250000,
	"PottedForestBamboo": 30000,
	"PottedForestCedar": 30000,
	"PottedForestPalm": 30000,
	"PottedForestTree": 30000,
	"PottedHallowBamboo": 30000,
	"PottedHallowCedar": 30000,
	"PottedHallowPalm": 30000,
	"PottedHallowTree": 30000,
	"PottedJungleBamboo": 30000,
	"PottedJungleCedar": 30000,
	"PottedJunglePalm": 30000,
	"PottedJungleTree": 30000,
	"PumpkinSeed": 250,
	"PurificationPowder": 75,
	"QuadBarrelShotgun": 350000,
	"RainbowGlowstick": 20,
	"Rope": 10,
	"Safe": 200000,
	"ShadowDye": 37500,
	"SharpeningStation": 100000,
	"ShiverthornPlanterBox": 100,
	"Shotgun": 250000,
	"Shuriken": 15,
	"Sickle": 6000,
	"SilverBullet": 15,
	"SilverDye": 10000,
	"SquireAltHead": 150000,
	"SquireAltPants": 150000,
	"SquireAltShirt": 150000,
	"SquireGreatHelm": 150000,
	"SquireGreaves": 150000,
	"SquirePlating": 150000,
	"Stake": 15,
	"StyngerBolt": 75,
	"Sunflower": 5000,
	"TeamDye": 10000,
	"ThrowingKnife": 50,
	"Torch": 50,
	"TungstenBullet": 18,
	"UnholyArrow": 40,
	"ViciousPowder": 100,
	"VilePowder": 100,
	"WaterleafPlanterBox": 100,
	"WetBomb": 2500,
	"WoodenArrow": 5,
}


const MERCHANT_DEFAULT := [
	"MiningHelmet", "PiggyBank", "IronAnvil", "BugNet", "CopperPickaxe", "CopperAxe",
	"Torch", "LesserHealingPotion", "LesserManaPotion", "WoodenArrow", "Shuriken",
	"Rope", "Sickle",
]
const ARMS_DEFAULT := ["MusketBall", "FlintlockPistol", "Minishark"]
const DEMO_DEFAULT := ["Grenade", "Bomb", "Dynamite", "PortableKiln", "MiteyTitey"]
const DYE_DEFAULT := ["DyeVat", "EasterBlock", "SilverDye", "BrownDye", "ShadowDye", "NegativeDye"]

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

func _open_shop(ui: Control, player: CharacterBody3D, npc_id: String) -> bool:
	await _close_ui(ui)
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

func _dryad_stock(corrupt: bool, hardmode: bool, bloodmoon: bool) -> Array:
	var s: Array = []
	if bloodmoon:
		if corrupt:
			s.append_array(["VilePowder", "CorruptSeeds", "CorruptGrassEcho"])
		else:
			s.append_array(["ViciousPowder", "CrimsonSeeds", "CrimsonGrassEcho"])
	else:
		s.append_array(["PurificationPowder", "GrassSeeds", "Sunflower", "GrassWall"])
	s.append_array(["Acorn", "DontHurtNatureBook", "DirtRod", "PumpkinSeed", "FlowerWall"])
	if hardmode:
		s.append_array(["JungleWall", "HallowedSeeds", "HallowedGrassEcho"])
	s.append_array([
		"DayBloomPlanterBox", "MoonglowPlanterBox", "BlinkrootPlanterBox",
		"CorruptPlanterBox" if corrupt else "CrimsonPlanterBox",
		"WaterleafPlanterBox", "ShiverthornPlanterBox", "FireBlossomPlanterBox",
		"FlowerPacketWhite", "FlowerPacketYellow", "FlowerPacketRed", "FlowerPacketPink",
		"FlowerPacketMagenta", "FlowerPacketViolet", "FlowerPacketBlue", "FlowerPacketWild",
		"FlowerPacketTallGrass", "PottedForestCedar", "PottedJungleCedar",
	])
	if hardmode:
		s.append("PottedHallowCedar")
	return s

func test_vanilla_shop_stock_prices_and_conditions() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	await _close_ui(ui)

	# 1. Default daytime, normal world, no player inventory conditions.
	assert_bool(await _open_shop(ui, player, "Merchant")).override_failure_message("Could not open Merchant").is_true()
	await _assert_shop(ui, MERCHANT_DEFAULT, "Merchant default")
	var price := int(ui.ShopPriceAt(3))
	player.ClearMainInventory()
	player.SetCoinPurseCopper(100000)
	assert_bool(ui.TryBuyShopSlotIntoInventory(3)).override_failure_message(
		"Merchant BugNet slot should be purchasable").is_true()
	assert_int(int(player.CountInventoryItem("BugNet"))).is_equal(1)
	assert_int(int(player.TotalCopperCoins)).override_failure_message(
		"BugNet purchase should spend slot price").is_equal(100000 - price)
	player.ClearMainInventory()
	player.SetCoinPurseCopper(0)
	await _close_ui(ui)

	assert_bool(await _open_shop(ui, player, "ArmsDealer")).override_failure_message("Could not open ArmsDealer").is_true()
	await _assert_shop(ui, ARMS_DEFAULT, "ArmsDealer default")
	await _close_ui(ui)

	assert_bool(await _open_shop(ui, player, "Dryad")).override_failure_message("Could not open Dryad").is_true()
	var corrupt := str(ui.ShopItemAt(12)) == "CorruptPlanterBox"
	await _assert_shop(ui, _dryad_stock(corrupt, false, false), "Dryad default")
	await _close_ui(ui)

	assert_bool(await _open_shop(ui, player, "Demolitionist")).override_failure_message("Could not open Demolitionist").is_true()
	await _assert_shop(ui, DEMO_DEFAULT, "Demolitionist default")
	await _close_ui(ui)

	assert_bool(await _open_shop(ui, player, "DyeTrader")).override_failure_message("Could not open DyeTrader").is_true()
	await _assert_shop(ui, DYE_DEFAULT, "DyeTrader default")
	await _close_ui(ui)

	# 2. Night (no blood moon) adds Glowstick / IllegalGunParts.
	world.DayCycleNode.SetMinutes(60.0)
	assert_bool(await _open_shop(ui, player, "Merchant")).is_true()
	await _assert_shop(ui, [
		"MiningHelmet", "PiggyBank", "IronAnvil", "BugNet", "CopperPickaxe", "CopperAxe",
		"Torch", "LesserHealingPotion", "LesserManaPotion", "WoodenArrow", "Shuriken",
		"Rope", "Glowstick", "Sickle",
	], "Merchant night")
	await _close_ui(ui)
	assert_bool(await _open_shop(ui, player, "ArmsDealer")).is_true()
	await _assert_shop(ui, ["MusketBall", "FlintlockPistol", "Minishark", "IllegalGunParts"], "ArmsDealer night")
	await _close_ui(ui)
	world.DayCycleNode.SetMinutes(600.0)

	# 3. Player-held weapon/ammo-adjacent items unlock merchant stock.
	player.ClearMainInventory()
	for item_id in ["FlareGun", "NailGun"]:
		player.GiveItem(item_id, 1)
	assert_bool(await _open_shop(ui, player, "Merchant")).is_true()
	await _assert_shop(ui, [
		"MiningHelmet", "PiggyBank", "IronAnvil", "BugNet", "CopperPickaxe", "CopperAxe",
		"Torch", "LesserHealingPotion", "LesserManaPotion", "WoodenArrow", "Shuriken",
		"Rope", "Flare", "BlueFlare", "Sickle", "Nail",
	], "Merchant player items")
	await _close_ui(ui)
	player.ClearMainInventory()
	for item_id in ["Stynger", "StakeLauncher", "NailGun", "CandyCornRifle", "JackOLanternLauncher"]:
		player.GiveItem(item_id, 1)
	assert_bool(await _open_shop(ui, player, "ArmsDealer")).is_true()
	await _assert_shop(ui, [
		"MusketBall", "FlintlockPistol", "Minishark", "StyngerBolt", "Stake", "Nail",
		"CandyCorn", "ExplosiveJackOLantern",
	], "ArmsDealer player items")
	await _close_ui(ui)
	player.ClearMainInventory()
	for item_id in ["DryBomb", "WetBomb", "LavaBomb", "HoneyBomb"]:
		player.GiveItem(item_id, 1)
	assert_bool(await _open_shop(ui, player, "Demolitionist")).is_true()
	await _assert_shop(ui, [
		"Grenade", "Bomb", "Dynamite", "PortableKiln", "MiteyTitey",
		"DryBomb", "WetBomb", "LavaBomb", "HoneyBomb",
	], "Demolitionist player items")
	await _close_ui(ui)
	player.ClearMainInventory()

	# 4. Party active adds RainbowGlowstick to the daytime Merchant stock.
	assert_bool(world.WorldEvents.StartParty()).is_true()
	assert_bool(await _open_shop(ui, player, "Merchant")).is_true()
	await _assert_shop(ui, [
		"MiningHelmet", "PiggyBank", "IronAnvil", "BugNet", "CopperPickaxe", "CopperAxe",
		"Torch", "LesserHealingPotion", "LesserManaPotion", "WoodenArrow", "Shuriken",
		"Rope", "RainbowGlowstick", "Sickle",
	], "Merchant party")
	await _close_ui(ui)
	world.WorldEvents.ToggleParty()

	# 5. Blood Moon (night) switches Dryad stock, adds DyeTrader BloodbathDye and night/ammo entries.
	world.WorldEvents.StartBloodMoon()
	assert_bool(await _open_shop(ui, player, "Merchant")).is_true()
	await _assert_shop(ui, [
		"MiningHelmet", "PiggyBank", "IronAnvil", "BugNet", "CopperPickaxe", "CopperAxe",
		"Torch", "LesserHealingPotion", "LesserManaPotion", "WoodenArrow", "Shuriken",
		"Rope", "ThrowingKnife", "Glowstick", "Sickle",
	], "Merchant blood moon")
	await _close_ui(ui)
	assert_bool(await _open_shop(ui, player, "ArmsDealer")).is_true()
	await _assert_shop(ui, [
		"MusketBall", "SilverBullet", "FlintlockPistol", "Minishark", "IllegalGunParts",
	], "ArmsDealer blood moon")
	await _close_ui(ui)
	assert_bool(await _open_shop(ui, player, "Dryad")).is_true()
	await _assert_shop(ui, _dryad_stock(corrupt, false, true), "Dryad blood moon")
	await _close_ui(ui)
	assert_bool(await _open_shop(ui, player, "DyeTrader")).is_true()
	await _assert_shop(ui, [
		"DyeVat", "EasterBlock", "SilverDye", "BrownDye", "ShadowDye", "NegativeDye", "BloodbathDye",
	], "DyeTrader blood moon")
	await _close_ui(ui)
	world.WorldEvents.EndBloodMoon()
	world.DayCycleNode.SetMinutes(600.0)

	# 6. King Slime defeated + night adds FreezeBomb for the Demolitionist.
	world.MarkBossDefeated("KingSlime")
	world.DayCycleNode.SetMinutes(60.0)
	assert_bool(await _open_shop(ui, player, "Demolitionist")).is_true()
	await _assert_shop(ui, [
		"Grenade", "Bomb", "FreezeBomb", "Dynamite", "PortableKiln", "MiteyTitey",
	], "Demolitionist night slime king")
	await _close_ui(ui)
	world.DayCycleNode.SetMinutes(600.0)

	# 7. Hardmode progressive stock for Merchant/ArmsDealer/Dryad/Demolitionist.
	world.WorldEvents.HardmodeOverrideForTest = 1
	assert_bool(await _open_shop(ui, player, "Merchant")).is_true()
	await _assert_shop(ui, [
		"MiningHelmet", "PiggyBank", "IronAnvil", "BugNet", "CopperPickaxe", "CopperAxe",
		"Torch", "LesserHealingPotion", "HealingPotion", "LesserManaPotion", "ManaPotion",
		"WoodenArrow", "Shuriken", "Rope", "DiscoBall", "Sickle", "GoldDust",
		"SharpeningStation", "DrumSet", "DrumStick",
	], "Merchant hardmode")
	await _close_ui(ui)
	assert_bool(await _open_shop(ui, player, "ArmsDealer")).is_true()
	await _assert_shop(ui, [
		"MusketBall", "SilverBullet", "UnholyArrow", "FlintlockPistol", "Minishark",
		"Shotgun", "EmptyBullet", "AmmoBox",
	], "ArmsDealer hardmode")
	await _close_ui(ui)
	assert_bool(await _open_shop(ui, player, "Dryad")).is_true()
	await _assert_shop(ui, _dryad_stock(corrupt, true, false), "Dryad hardmode")
	await _close_ui(ui)
	assert_bool(await _open_shop(ui, player, "Demolitionist")).is_true()
	await _assert_shop(ui, [
		"Grenade", "Bomb", "Dynamite", "HellfireArrow", "PortableKiln", "MiteyTitey", "ExplosivePowder",
	], "Demolitionist hardmode")
	await _close_ui(ui)
	world.MarkBossDefeated("Plantera")
	world.MarkPirateInvasionDefeated()
	assert_bool(await _open_shop(ui, player, "Demolitionist")).is_true()
	await _assert_shop(ui, [
		"Grenade", "Bomb", "Dynamite", "HellfireArrow", "PortableKiln", "MiteyTitey",
		"LandMine", "ExplosivePowder",
	], "Demolitionist hardmode plantera pirates")
	await _close_ui(ui)

	await Helper.dispose_world(self, world)
