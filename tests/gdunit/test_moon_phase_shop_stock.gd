extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLD-MOON-PHASE-CLOTHIER-MECHANIC-STOCK:
# Vanilla Main.UpdateTime increments Main.moonPhase at 4:30 AM (minute 270) and
# wraps 0..7. Chest.SetupShop moon-phase branches:
# - Clothier case 5: phase 0 Plumbers/Tuxedo, phase 1 Doctor's outfit, hardmode
#   phase 2 Tam O'Shanter, 3 Blue graduation, 4 Tiara/PrincessDress, 5 Maroon
#   graduation, 6 Cowboy set, 7 Black graduation.
# - Mechanic case 8: odd phase + town Angler adds MechanicsRod.
# - Dryad case 3, Steampunker case 11, DyeTrader case 12, Stylist case 18,
#   Painter Decor case 25, Golfer case 22, Zoologist case 23 phase branches.

var world: Node
var player: CharacterBody3D
var ui: Control

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var spawned: Node = Helper.spawn_world(self)
	get_tree().current_scene = spawned
	var spawned_player: CharacterBody3D = spawned.get_node("Player")
	var spawned_ui: Control = spawned.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, spawned_player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	spawned.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.velocity = Vector3.ZERO
	spawned_player.Health = 100000
	spawned_player.HealthMax = 100000
	spawned_player.set_physics_process(false)
	spawned.SetWorldDifficulty("Classic")
	spawned.DayCycleNode.TimeFrozen = true
	spawned.DayCycleNode.SetMinutes(600.0)
	spawned.WorldEvents.AutoWeatherEnabled = false
	spawned.WorldEvents.set_process(false)
	spawned.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [spawned, spawned_player, spawned_ui]

func _find_npc(type_id: String) -> Node:
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and not npc.is_queued_for_deletion() and str(npc.TypeId) == type_id:
			return npc
	return null

func _close_ui() -> void:
	if ui.PlayerInventoryOpen or ui.IsTalking or ui.ShopOpen:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

func _open_shop(type_id: String, action_name: String = "Shop") -> bool:
	await _close_ui()
	var target := _find_npc(type_id)
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and npc != target:
			npc.global_position = far
			npc.HomePosition = far
			npc.HasMovedIn = false
	if target == null:
		target = world.SpawnManager.SpawnNpcAtPosition(type_id, player.global_position + Vector3(4.0, 0.0, 0.0))
		await get_tree().physics_frame
		await get_tree().physics_frame
	if target == null:
		return false
	target.velocity = Vector3.ZERO
	if target.has_node("Ai"):
		target.get_node("Ai").set_physics_process(false)
	target.set_physics_process(false)
	target.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(target.global_position + Vector3.UP * 0.35)
	await get_tree().process_frame
	await get_tree().process_frame
	var center := get_tree().root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return false
	var button = ui.find_child(action_name, true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return bool(ui.ShopOpen)

func _stock() -> Array:
	var result: Array = []
	for i in range(int(ui.ShopStockCount)):
		result.append(str(ui.ShopItemAt(i)))
	return result

func _expect_stock(type_id: String, label: String, present: Array, absent: Array,
		action_name: String = "Shop") -> void:
	var opened := await _open_shop(type_id, action_name)
	assert_bool(opened).override_failure_message("Could not open %s shop (%s)" % [type_id, label]).is_true()
	if not opened:
		return
	var stock := _stock()
	for id in present:
		assert_bool(stock.has(id)).override_failure_message(
			"%s %s missing %s; stock=%s" % [type_id, label, id, str(stock)]).is_true()
	for id in absent:
		assert_bool(stock.has(id)).override_failure_message(
			"%s %s must not stock %s; stock=%s" % [type_id, label, id, str(stock)]).is_false()
	await _close_ui()

func _advance(cycle: Node, delta: float) -> void:
	cycle.TimeSpeedMultiplier = 1.0
	cycle.TimeFrozen = false
	cycle._Process(delta)
	cycle.TimeFrozen = true

func test_day_cycle_moon_phase_advances_at_dawn_not_midnight() -> void:
	var holder: Array = await _spawn_world()
	world = holder[0]
	player = holder[1]
	ui = holder[2]
	var cycle: Node = world.DayCycleNode
	assert_int(int(cycle.MoonPhase)).is_equal(0)
	assert_int(int(cycle.DayCount)).is_equal(0)

	# 4:29 AM -> 4:31 AM crosses dawn (minute 270): phase 0 -> 1.
	cycle.SetMinutes(269.0)
	_advance(cycle, 2.0)
	assert_int(int(cycle.MoonPhase)).override_failure_message("Crossing 04:30 must advance phase").is_equal(1)
	assert_int(int(cycle.DayCount)).is_equal(1)
	assert_bool(absf(float(cycle.Minutes) - 271.0) < 0.001).is_true()

	# Midnight wrap does not advance the moon phase.
	cycle.SetMinutes(1439.0)
	_advance(cycle, 2.0)
	assert_bool(absf(float(cycle.Minutes) - 1.0) < 0.001).is_true()
	assert_int(int(cycle.MoonPhase)).override_failure_message("Midnight must not advance phase").is_equal(1)

	# Next dawn advances to phase 2, then 8 full days wrap back to 2.
	_advance(cycle, 269.0)
	assert_int(int(cycle.MoonPhase)).is_equal(2)
	assert_int(int(cycle.DayCount)).is_equal(2)
	_advance(cycle, 8.0 * 1440.0)
	assert_int(int(cycle.MoonPhase)).override_failure_message("8-day wrap").is_equal(2)
	assert_int(int(cycle.DayCount)).is_equal(10)
	cycle.SetMoonPhaseForTest(9)
	assert_int(int(cycle.MoonPhase)).is_equal(1)
	await Helper.dispose_world(self, world)

func test_clothier_moon_phase_stock_matches_vanilla() -> void:
	var holder: Array = await _spawn_world()
	world = holder[0]
	player = holder[1]
	ui = holder[2]
	var cycle: Node = world.DayCycleNode

	# Phase 0 day: Plumbers outfit, no Doctor outfit or hardmode phase outfits.
	await _expect_stock("Clothier", "phase0 day", ["PlumbersShirt", "PlumbersPants"],
		["TheDoctorsShirt", "TheDoctorsPants", "Tiara", "PrincessDress", "CowboyHat", "TamOShanter"])
	# Phase 0 night: white tuxedo variants.
	cycle.SetMinutes(60.0)
	await _expect_stock("Clothier", "phase0 night", ["PlumbersShirt", "PlumbersPants", "WhiteTuxedoShirt", "WhiteTuxedoPants"], [])
	cycle.SetMinutes(600.0)

	# Phase 1: Doctor's outfit replaces Plumbers; hardmode outfits still gated off.
	cycle.SetMoonPhaseForTest(1)
	await _expect_stock("Clothier", "phase1 classic", ["TheDoctorsShirt", "TheDoctorsPants"],
		["PlumbersShirt", "PlumbersPants", "Tiara"])

	# Hardmode phase 2..7 outfit variants.
	world.SetHardmodeForTest(true)
	cycle.SetMoonPhaseForTest(2)
	await _expect_stock("Clothier", "hardmode phase2", ["TamOShanter"],
		["Tiara", "PrincessDress", "CowboyHat", "GraduationCapBlue", "PlumbersShirt"])
	cycle.SetMoonPhaseForTest(3)
	await _expect_stock("Clothier", "hardmode phase3", ["GraduationCapBlue", "GraduationGownBlue"], ["TamOShanter", "Tiara"])
	cycle.SetMoonPhaseForTest(4)
	await _expect_stock("Clothier", "hardmode phase4", ["Tiara", "PrincessDress"], ["CowboyHat", "GraduationCapMaroon"])
	cycle.SetMoonPhaseForTest(5)
	await _expect_stock("Clothier", "hardmode phase5", ["GraduationCapMaroon", "GraduationGownMaroon"], ["Tiara", "GraduationCapBlack"])
	cycle.SetMoonPhaseForTest(6)
	await _expect_stock("Clothier", "hardmode phase6", ["CowboyHat", "CowboyJacket", "CowboyPants"], ["Tiara", "GraduationCapBlack"])
	cycle.SetMoonPhaseForTest(7)
	await _expect_stock("Clothier", "hardmode phase7", ["GraduationCapBlack", "GraduationGownBlack"], ["CowboyHat", "TamOShanter"])

	# Classic phase 4 must not stock the hardmode Tiara/PrincessDress.
	world.SetHardmodeForTest(false)
	cycle.SetMoonPhaseForTest(4)
	await _expect_stock("Clothier", "classic phase4", [], ["Tiara", "PrincessDress", "PlumbersShirt", "TheDoctorsShirt"])
	await Helper.dispose_world(self, world)

func test_mechanic_rod_moon_phase_and_angler_condition() -> void:
	var holder: Array = await _spawn_world()
	world = holder[0]
	player = holder[1]
	ui = holder[2]
	var cycle: Node = world.DayCycleNode

	assert_object(_find_npc("Angler")).override_failure_message("Angler should spawn in test world").is_not_null()
	cycle.SetMoonPhaseForTest(0)
	await _expect_stock("Mechanic", "phase0", ["Wrench"], ["MechanicsRod"])
	for phase in [1, 3, 5, 7]:
		cycle.SetMoonPhaseForTest(phase)
		await _expect_stock("Mechanic", "odd phase %d" % phase, ["MechanicsRod"], [])
	for phase in [2, 4, 6]:
		cycle.SetMoonPhaseForTest(phase)
		await _expect_stock("Mechanic", "even phase %d" % phase, [], ["MechanicsRod"])

	# No town Angler: odd phase does not add Mechanic's Rod.
	var angler := _find_npc("Angler")
	if angler != null:
		angler.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	cycle.SetMoonPhaseForTest(1)
	await _expect_stock("Mechanic", "phase1 no Angler", [], ["MechanicsRod"])

	var respawned: Node = world.SpawnManager.SpawnNpcAtPosition("Angler", player.global_position + Vector3(4.0, 0.0, 0.0))
	assert_object(respawned).is_not_null()
	if respawned != null:
		if respawned.has_node("Ai"):
			respawned.get_node("Ai").set_physics_process(false)
		respawned.set_physics_process(false)
	await get_tree().physics_frame
	await _expect_stock("Mechanic", "phase1 with Angler", ["MechanicsRod"], [])
	await Helper.dispose_world(self, world)

func test_other_town_shops_follow_vanilla_moon_phase_stock() -> void:
	var holder: Array = await _spawn_world()
	world = holder[0]
	player = holder[1]
	ui = holder[2]
	var cycle: Node = world.DayCycleNode

	# Dryad case 3: potted tree group by moonPhase / 2; hardmode adds third variant.
	world.SetHardmodeForTest(true)
	cycle.SetMoonPhaseForTest(0)
	await _expect_stock("Dryad", "hardmode phase0", ["PottedForestCedar", "PottedJungleCedar", "PottedHallowCedar"], ["PottedForestPalm"])
	cycle.SetMoonPhaseForTest(2)
	await _expect_stock("Dryad", "hardmode phase2", ["PottedForestTree", "PottedJungleTree", "PottedHallowTree"], ["PottedForestCedar"])
	cycle.SetMoonPhaseForTest(4)
	await _expect_stock("Dryad", "hardmode phase4", ["PottedForestPalm", "PottedJunglePalm", "PottedHallowPalm"], ["PottedForestCedar"])
	cycle.SetMoonPhaseForTest(6)
	await _expect_stock("Dryad", "hardmode phase6", ["PottedForestBamboo", "PottedJungleBamboo", "PottedHallowBamboo"], ["PottedForestPalm"])
	world.SetHardmodeForTest(false)
	cycle.SetMoonPhaseForTest(2)
	await _expect_stock("Dryad", "classic phase2", ["PottedForestTree", "PottedJungleTree"], ["PottedHallowTree", "PottedForestCedar"])

	# Steampunker case 11: hardmode moonPhase >= 4 replaces outfit with Jetpack.
	world.SetHardmodeForTest(true)
	cycle.SetMoonPhaseForTest(0)
	await _expect_stock("Steampunker", "hardmode phase0", ["SteampunkHat", "SteampunkShirt", "SteampunkPants"], ["Jetpack"])
	cycle.SetMoonPhaseForTest(4)
	await _expect_stock("Steampunker", "hardmode phase4", ["Jetpack"], ["SteampunkHat", "SteampunkShirt", "SteampunkPants"])
	world.SetHardmodeForTest(false)
	cycle.SetMoonPhaseForTest(4)
	await _expect_stock("Steampunker", "classic phase4", ["SteampunkHat", "SteampunkShirt", "SteampunkPants"], ["Jetpack"])

	# Dye Trader case 12: ShadowDye/NegativeDye only on new moon (phase 0).
	cycle.SetMoonPhaseForTest(0)
	await _expect_stock("DyeTrader", "phase0", ["ShadowDye", "NegativeDye"], [])
	cycle.SetMoonPhaseForTest(1)
	await _expect_stock("DyeTrader", "phase1", ["DyeVat"], ["ShadowDye", "NegativeDye"])

	# Stylist case 18: TimeHairDye on even phase day or odd phase night.
	world.SetHardmodeForTest(false)
	cycle.SetMoonPhaseForTest(0)
	cycle.SetMinutes(600.0)
	await _expect_stock("Stylist", "phase0 day", ["TimeHairDye"], [])
	cycle.SetMinutes(60.0)
	await _expect_stock("Stylist", "phase0 night", ["HairDyeRemover"], ["TimeHairDye"])
	cycle.SetMoonPhaseForTest(1)
	await _expect_stock("Stylist", "phase1 night", ["TimeHairDye"], [])
	cycle.SetMinutes(600.0)
	await _expect_stock("Stylist", "phase1 day", ["HairDyeRemover"], ["TimeHairDye"])

	# Painter second ("Decor") shop case 25: moon-phase paintings.
	cycle.SetMoonPhaseForTest(0)
	await _expect_stock("Painter", "decor phase0", ["Daylight", "FirstEncounter"], ["GoodMorning"], "Decor")
	cycle.SetMoonPhaseForTest(2)
	await _expect_stock("Painter", "decor phase2", ["Daylight", "GoodMorning"], ["FirstEncounter", "UndergroundReward"], "Decor")
	cycle.SetMoonPhaseForTest(4)
	await _expect_stock("Painter", "decor phase4", ["Daylight", "UndergroundReward"], ["GoodMorning", "ThroughtheWindow"], "Decor")
	cycle.SetMoonPhaseForTest(6)
	await _expect_stock("Painter", "decor phase6", ["Daylight", "ThroughtheWindow"], ["UndergroundReward", "FirstEncounter"], "Decor")

	# Golfer case 22: GolfPainting1..4 by moon phase at score >= 2000.
	world.WorldEvents.GolferScoreOverrideForTest = 2001
	cycle.SetMoonPhaseForTest(0)
	await _expect_stock("Golfer", "score2001 phase0", ["GolfPainting1"], ["GolfPainting2"])
	cycle.SetMoonPhaseForTest(2)
	await _expect_stock("Golfer", "score2001 phase2", ["GolfPainting2"], ["GolfPainting1", "GolfPainting3"])
	cycle.SetMoonPhaseForTest(4)
	await _expect_stock("Golfer", "score2001 phase4", ["GolfPainting3"], ["GolfPainting2", "GolfPainting4"])
	cycle.SetMoonPhaseForTest(6)
	await _expect_stock("Golfer", "score2001 phase6", ["GolfPainting4"], ["GolfPainting3"])
	world.WorldEvents.GolferScoreOverrideForTest = 0
	await _expect_stock("Golfer", "score0", ["GolfHat"], ["GolfPainting1", "GolfPainting4"])

	# Zoologist case 23: The Werewolf phase 0 night; ears/tail pair by phase.
	cycle.SetMoonPhaseForTest(0)
	cycle.SetMinutes(60.0)
	await _expect_stock("BestiaryGirl", "phase0 night", ["TheWerewolf", "DogEars", "DogTail"], ["FoxEars"])
	cycle.SetMoonPhaseForTest(1)
	await _expect_stock("BestiaryGirl", "phase1 night", ["DogEars", "DogTail"], ["TheWerewolf"])
	cycle.SetMoonPhaseForTest(2)
	cycle.SetMinutes(600.0)
	await _expect_stock("BestiaryGirl", "phase2 day", ["FoxEars", "FoxTail"], ["DogEars", "TheWerewolf"])
	cycle.SetMoonPhaseForTest(4)
	await _expect_stock("BestiaryGirl", "phase4 day", ["LizardEars", "LizardTail"], ["FoxEars"])
	cycle.SetMoonPhaseForTest(6)
	await _expect_stock("BestiaryGirl", "phase6 day", ["BunnyEars", "BunnyTail"], ["LizardEars"])

	world.SetHardmodeForTest(false)
	await Helper.dispose_world(self, world)

func _expect_stock_exact(type_id: String, label: String, expected: Array,
		action_name: String = "Shop") -> void:
	var opened := await _open_shop(type_id, action_name)
	assert_bool(opened).override_failure_message("Could not open %s shop (%s)" % [type_id, label]).is_true()
	if not opened:
		return
	var stock := _stock()
	assert_int(stock.size()).override_failure_message(
		"%s %s stock size; expected=%s actual=%s" % [type_id, label, str(expected), str(stock)]).is_equal(expected.size())
	var count := mini(stock.size(), expected.size())
	for i in range(count):
		assert_str(str(stock[i])).override_failure_message(
			"%s %s slot %d expected %s got %s" % [type_id, label, i, str(expected[i]), str(stock[i])]).is_equal(str(expected[i]))
	await _close_ui()

func test_skeleton_merchant_stock_follows_all_moon_phases() -> void:
	var holder: Array = await _spawn_world()
	world = holder[0]
	player = holder[1]
	ui = holder[2]
	var cycle: Node = world.DayCycleNode

	var phase_day := {
		0: ["WoodenBoomerang", "StrangeBrew", "SpelunkerGlowstick", "BoneTorch", "BoneArrow",
			"BlueCounterweight", "Bomb", "Rope"],
		1: ["Umbrella", "LesserHealingPotion", "Glowstick", "BoneTorch", "BoneArrow",
			"RedCounterweight", "RollerSkatesGreenMountItem", "Bomb", "Rope"],
		2: ["WandOfSparking", "StrangeBrew", "Glowstick", "BoneTorch", "WoodenArrow",
			"PurpleCounterweight", "RollerSkatesGreenMountItem", "Bomb", "Rope"],
		3: ["PortableStool", "LesserHealingPotion", "Glowstick", "BoneTorch", "WoodenArrow",
			"GreenCounterweight", "RollerSkatesClassicMountItem", "Bomb", "Rope", "ArtisanLoaf"],
		4: ["Aglet", "StrangeBrew", "Glowstick", "BoneTorch", "BoneArrow",
			"BlueCounterweight", "Bomb", "Rope", "ArtisanLoaf"],
		5: ["ClimbingClaws", "LesserHealingPotion", "Glowstick", "BoneTorch", "BoneArrow",
			"RedCounterweight", "RollerSkatesClassicMountItem", "Bomb", "Rope", "ArtisanLoaf"],
		6: ["CordageGuide", "StrangeBrew", "Glowstick", "BoneTorch", "WoodenArrow",
			"PurpleCounterweight", "RollerSkatesPartyMountItem", "Bomb", "Rope"],
		7: ["Radar", "LesserHealingPotion", "Glowstick", "BoneTorch", "WoodenArrow",
			"GreenCounterweight", "RollerSkatesPartyMountItem", "Bomb", "Rope"],
	}
	cycle.SetMinutes(600.0)
	for phase in range(8):
		cycle.SetMoonPhaseForTest(phase)
		await _expect_stock_exact("SkeletonMerchant", "day phase %d" % phase, phase_day[phase])

	# Phase 0 night adds MagicLantern after Rope; phase 1 night does not.
	cycle.SetMoonPhaseForTest(0)
	cycle.SetMinutes(60.0)
	await _expect_stock_exact("SkeletonMerchant", "phase0 night",
		["WoodenBoomerang", "StrangeBrew", "SpelunkerGlowstick", "BoneTorch", "BoneArrow",
		"BlueCounterweight", "Bomb", "Rope", "MagicLantern"])
	cycle.SetMoonPhaseForTest(1)
	await _expect_stock_exact("SkeletonMerchant", "phase1 night",
		["Umbrella", "LesserHealingPotion", "SpelunkerGlowstick", "BoneTorch", "BoneArrow",
		"RedCounterweight", "RollerSkatesGreenMountItem", "Bomb", "Rope"])

	# Second half of the in-game minute sells Torch instead of BoneTorch.
	cycle.SetMoonPhaseForTest(0)
	cycle.SetMinutes(600.75)
	await _expect_stock_exact("SkeletonMerchant", "phase0 second half minute",
		["WoodenBoomerang", "StrangeBrew", "SpelunkerGlowstick", "Torch", "BoneArrow",
		"BlueCounterweight", "Bomb", "Rope"])

	# Hardmode + mech + blood moon + night + FlareGun on odd phase 5.
	cycle.SetMinutes(60.0)
	cycle.SetMoonPhaseForTest(5)
	world.WorldEvents.HardmodeOverrideForTest = 1
	world.MarkBossDefeated("TheDestroyer")
	player.GiveItem("FlareGun", 1)
	world.WorldEvents.StartBloodMoon()
	await _expect_stock_exact("SkeletonMerchant", "phase5 hardmode bloodmoon night flaregun",
		["ClimbingClaws", "LesserHealingPotion", "HealingPotion", "SpelunkerGlowstick",
		"SpelunkerFlare", "BoneTorch", "BoneArrow", "RedCounterweight",
		"RollerSkatesClassicMountItem", "Bomb", "Rope", "Gradient", "YoYoGlove",
		"MagicString", "SlapHand", "ArtisanLoaf"])
	world.WorldEvents.EndBloodMoon()
	world.WorldEvents.HardmodeOverrideForTest = -1
	player.ClearMainInventory()
	await Helper.dispose_world(self, world)
