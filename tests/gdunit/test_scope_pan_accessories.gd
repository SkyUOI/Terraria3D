class_name TestScopePanAccessories
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 accessory scope/pan parity:
# - Rifle Scope (1300), Sniper Scope (1858), Recon Scope (4005) set player.scope
#   only when the held item uses Bullet (97), CandyCorn (1783), Stake (1836),
#   Gel (23) or Solution (780) ammo.
# - GetPanControlValues: scope 0.5, Sniper Rifle 2/3, Sniper Rifle + scope 0.8,
#   Binoculars (held tool 1299) 2/3 and does not require right mouse.
# - NPC.GetSpawnArea expands spawn / safe ranges by num3 = 2 (scope), 1.5
#   (Binoculars/Sniper Rifle), 1.25 (Sniper Rifle + scope).
# - Main.UpdateCameraPan smooths pan at 36 px per 60 Hz tick.
# - Sniper/Recon Scope ranged +10% / crit +10, Recon Scope aggro -400,
#   Pygmy Necklace +1 max minion.

const ELIGIBLE_SCOPE_WEAPONS := [
	"Minishark", "Shotgun", "FlintlockPistol", "SniperRifle", "Uzi",
	"CandyCornRifle", "StakeLauncher", "Flamethrower", "ElfMelter",
	"Clentaminator", "Clentaminator2", "SDMG", "ChainGun", "Xenopopper",
	"VortexBeater", "PewMaticHorn", "QuadBarrelShotgun", "OnyxBlaster",
	"TheUndertaker", "VenusMagnum",
]

const INELIGIBLE_HELD_ITEMS := [
	"PulseBow", "DartPistol", "RocketLauncher", "SnowmanCannon", "Sandgun",
	"CoinGun", "Celeb2", "ElectrosphereLauncher", "FlareGun", "StarCannon",
	"NailGun", "Stynger", "WandOfSparking", "WoodenSword",
]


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
			npc.set_physics_process(false)
	player.set_physics_process(false)
	player.set_process(false)
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetUseCooldownForTest()
	player.ClearScopePanTestInput()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _close(actual: float, expected: float, message: String, epsilon: float = 0.001) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()


func _select(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()


func _equip_accessory(player: CharacterBody3D, accessory_id: String) -> void:
	player.GiveItem(accessory_id, 1)
	assert_bool(player.EquipAccessory(accessory_id)).override_failure_message(
		"Could not equip " + accessory_id).is_true()


func test_scope_flag_pan_values_binoculars_and_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	var base_ranged_dmg := float(player.RangedDamageMultiplier)
	var base_ranged_crit := int(player.RangedCritChance)
	var base_aggro := int(player.AggroReduction)
	var base_minions := int(player.MaxMinionCount)

	# Binoculars is a held tool, not an equipable accessory, and has no use action.
	_select(player, "Binoculars")
	player.GiveItem("Binoculars", 1)
	assert_bool(player.EquipAccessory("Binoculars")).override_failure_message(
		"Binoculars must not equip as an accessory").is_false()
	assert_bool(player.ScopeActive).is_false()
	_close(float(player.ScopePanFactor), 2.0 / 3.0, "Binoculars panFactor 2/3")
	assert_bool(player.ScopePanNeedsMouseRight).is_false()
	_close(float(player.ScopeSpawnAreaDivisor), 1.5, "Binoculars spawn divisor 1.5")
	player.UseSelectedItem()
	_close(float(player.UseCooldownRemaining), 0.0, "Binoculars has no use action")

	# Sniper Rifle without an accessory: no scope flag, but its own pan/spawn bonus.
	_select(player, "SniperRifle")
	assert_bool(player.ScopeActive).is_false()
	_close(float(player.ScopePanFactor), 2.0 / 3.0, "Sniper Rifle without scope panFactor 2/3")
	assert_bool(player.ScopePanNeedsMouseRight).is_true()
	_close(float(player.ScopeSpawnAreaDivisor), 1.5, "Sniper Rifle without scope spawn divisor 1.5")

	# Non-eligible held items get no pan and no spawn expansion even with scope equipped.
	_equip_accessory(player, "RifleScope")
	for held in INELIGIBLE_HELD_ITEMS:
		_select(player, str(held))
		assert_bool(player.ScopeActive).override_failure_message(
			str(held) + " must not set scope").is_false()
		_close(float(player.ScopePanFactor), -1.0, str(held) + " panFactor -1")
		_close(float(player.ScopeSpawnAreaDivisor), 0.0, str(held) + " spawn divisor 0")

	# Rifle Scope + every vanilla scope-ammo weapon type.
	for held in ELIGIBLE_SCOPE_WEAPONS:
		var item_id := str(held)
		_select(player, item_id)
		assert_bool(player.ScopeActive).override_failure_message(
			item_id + " should set scope").is_true()
		var expected_pan := 0.8 if item_id == "SniperRifle" else 0.5
		var expected_divisor := 1.25 if item_id == "SniperRifle" else 2.0
		_close(float(player.ScopePanFactor), expected_pan, item_id + " panFactor")
		assert_bool(player.ScopePanNeedsMouseRight).is_true()
		_close(float(player.ScopeSpawnAreaDivisor), expected_divisor,
			item_id + " spawn divisor")

	# Existing Sniper Scope / Recon Scope stats and aggro remain intact.
	player.ClearEquippedGear()
	assert_int(int(player.RangedCritChance)).is_equal(base_ranged_crit)
	_close(float(player.RangedDamageMultiplier), base_ranged_dmg, "base ranged damage")
	assert_int(int(player.AggroReduction)).is_equal(base_aggro)

	_equip_accessory(player, "RifleScope")
	_close(float(player.RangedDamageMultiplier), base_ranged_dmg, "RifleScope no ranged damage")
	assert_int(int(player.RangedCritChance)).is_equal(base_ranged_crit)
	assert_int(int(player.AggroReduction)).is_equal(base_aggro)
	_select(player, "Minishark")
	assert_bool(player.ScopeActive).is_true()

	player.ClearEquippedGear()
	_equip_accessory(player, "SniperScope")
	_close(float(player.RangedDamageMultiplier), base_ranged_dmg + 0.1, "SniperScope ranged +10%")
	assert_int(int(player.RangedCritChance)).is_equal(base_ranged_crit + 10)
	assert_int(int(player.AggroReduction)).is_equal(base_aggro)
	_select(player, "Minishark")
	assert_bool(player.ScopeActive).is_true()
	_close(float(player.ScopePanFactor), 0.5, "SniperScope panFactor 0.5")

	player.ClearEquippedGear()
	_equip_accessory(player, "ReconScope")
	_close(float(player.RangedDamageMultiplier), base_ranged_dmg + 0.1, "ReconScope ranged +10%")
	assert_int(int(player.RangedCritChance)).is_equal(base_ranged_crit + 10)
	assert_int(int(player.AggroReduction)).is_equal(base_aggro + 400)
	_select(player, "StakeLauncher")
	assert_bool(player.ScopeActive).is_true()
	_close(float(player.ScopePanFactor), 0.5, "ReconScope panFactor 0.5")

	player.ClearEquippedGear()
	_equip_accessory(player, "PygmyNecklace")
	assert_int(int(player.MaxMinionCount)).override_failure_message(
		"Pygmy Necklace grants +1 max minion").is_equal(base_minions + 1)

	await Helper.dispose_world(self, world)


func test_pan_smoothing_right_mouse_and_camera_mapping() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam := player.get_node("FollowPlayer") as Camera3D
	assert_object(cam).is_not_null()
	player.SetThirdPersonView(false)
	player.ApplyZoom()
	player.ClearScopePanTestInput()

	var base_forward := -cam.global_basis.z.normalized()
	var player_right := player.global_basis.x.normalized()
	var player_up := player.global_basis.y.normalized()
	var base_right_dot := base_forward.dot(player_right)
	var base_up_dot := base_forward.dot(player_up)

	_equip_accessory(player, "RifleScope")
	_select(player, "Minishark")

	# Scope requires held right mouse (default PanControl.Hold).
	player.AdvanceScopePanForTest(Vector2(1.0, 0.0), false, 1.0 / 60.0)
	assert_bool(player.ScopePanInputActiveForTest).is_false()
	_close(player.ScopePanTargetPixelsForTest.x, 0.0, "no right mouse target x")
	_close(player.ScopePanCurrentPixelsForTest.x, 0.0, "no right mouse current x")
	_close(float(player.ScopePanYawRightRadiansForTest), 0.0, "no right mouse yaw offset")

	# One 60 Hz tick moves toward the vanilla target at 36 px/tick.
	player.AdvanceScopePanForTest(Vector2(1.0, 0.0), true, 1.0 / 60.0)
	assert_bool(player.ScopePanInputActiveForTest).is_true()
	_close(player.ScopePanTargetPixelsForTest.x, 480.0, "scope target x = 960 * 0.5")
	_close(player.ScopePanTargetPixelsForTest.y, 0.0, "scope target y")
	_close(player.ScopePanCurrentPixelsForTest.x, 36.0, "one tick pan step 36 px")
	_close(player.ScopePanCurrentPixelsForTest.y, 0.0, "one tick pan y")
	assert_bool(float(player.ScopePanYawRightRadiansForTest) > 0.0).override_failure_message(
		"Positive pan x must rotate view right").is_true()

	# Reaches the vertical/horizontal target with smoothing and rotates camera basis.
	player.AdvanceScopePanForTest(Vector2(1.0, 0.5), true, 2.0)
	_close(player.ScopePanTargetPixelsForTest.x, 480.0, "pan target x after settle")
	_close(player.ScopePanTargetPixelsForTest.y, 135.0, "pan target y = 540 * 0.5 * 0.5")
	_close(player.ScopePanCurrentPixelsForTest.x, 480.0, "pan current x after settle")
	_close(player.ScopePanCurrentPixelsForTest.y, 135.0, "pan current y after settle")
	assert_bool(float(player.ScopePanYawRightRadiansForTest) > 0.0).is_true()
	assert_bool(float(player.ScopePanPitchDownRadiansForTest) > 0.0).is_true()
	var panned_forward := -cam.global_basis.z.normalized()
	assert_bool(panned_forward.dot(player_right) > base_right_dot + 0.01).override_failure_message(
		"Pan right must turn camera toward player right").is_true()
	assert_bool(panned_forward.dot(player_up) < base_up_dot - 0.01).override_failure_message(
		"Pan down must turn camera down").is_true()

	# Releasing right mouse returns CurrentPan to zero at the same max speed.
	player.AdvanceScopePanForTest(Vector2(1.0, 0.5), false, 1.0 / 60.0)
	_close(player.ScopePanTargetPixelsForTest.x, 0.0, "release target x")
	_close(player.ScopePanTargetPixelsForTest.y, 0.0, "release target y")
	assert_bool(player.ScopePanCurrentPixelsForTest.length() < 480.0).is_true()
	player.AdvanceScopePanForTest(Vector2(1.0, 0.5), false, 2.0)
	_close(player.ScopePanCurrentPixelsForTest.length(), 0.0, "pan returns to zero")
	_close(float(player.ScopePanYawRightRadiansForTest), 0.0, "yaw offset returns to zero")
	_close(float(player.ScopePanPitchDownRadiansForTest), 0.0, "pitch offset returns to zero")

	# Sniper Rifle + scope uses 0.8 panFactor.
	_select(player, "SniperRifle")
	player.ClearScopePanTestInput()
	player.AdvanceScopePanForTest(Vector2(1.0, 0.0), true, 2.0)
	_close(player.ScopePanTargetPixelsForTest.x, 768.0, "Sniper Rifle + scope target x 960*0.8")

	# Sniper Rifle without scope uses 2/3 panFactor.
	player.ClearEquippedGear()
	_select(player, "SniperRifle")
	player.ClearScopePanTestInput()
	player.AdvanceScopePanForTest(Vector2(1.0, 0.0), false, 2.0)
	assert_bool(player.ScopePanInputActiveForTest).is_false()
	player.AdvanceScopePanForTest(Vector2(1.0, 0.0), true, 2.0)
	_close(player.ScopePanTargetPixelsForTest.x, 640.0, "Sniper Rifle target x 960*2/3")

	# Binoculars pans without right mouse and uses 2/3 factor.
	_select(player, "Binoculars")
	player.ClearScopePanTestInput()
	player.AdvanceScopePanForTest(Vector2(1.0, 0.0), false, 2.0)
	assert_bool(player.ScopePanInputActiveForTest).override_failure_message(
		"Binoculars must pan without right mouse").is_true()
	_close(player.ScopePanTargetPixelsForTest.x, 640.0, "Binoculars target x 960*2/3")
	_close(player.ScopePanCurrentPixelsForTest.x, 640.0, "Binoculars settles at target")
	assert_bool(float(player.ScopePanYawRightRadiansForTest) > 0.0).is_true()

	# Negative x pans left.
	player.AdvanceScopePanForTest(Vector2(-1.0, 0.0), false, 2.0)
	_close(player.ScopePanTargetPixelsForTest.x, -640.0, "Binoculars target x -640")
	assert_bool(float(player.ScopePanYawRightRadiansForTest) < 0.0).is_true()

	await Helper.dispose_world(self, world)


func test_spawn_area_expansion_effective_ranges() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spawner = world.SpawnManager
	assert_object(spawner).is_not_null()

	_close(float(spawner.SpawnHorizontalRange), 42.0, "base horizontal range")
	_close(float(spawner.SpawnVerticalRange), 23.5, "base vertical range")
	_close(float(spawner.SafeZoneRadius), 31.0, "base safe radius")
	_close(float(spawner.EffectiveSpawnHorizontalRange), 42.0, "base effective horizontal")
	_close(float(spawner.EffectiveSpawnVerticalRange), 23.5, "base effective vertical")
	_close(float(spawner.EffectiveSafeZoneRadius), 31.0, "base effective safe radius")

	# Sniper Rifle (1254) expands with num3=1.5 even without an accessory scope.
	_select(player, "SniperRifle")
	_close(float(player.ScopeSpawnAreaDivisor), 1.5, "Sniper Rifle divisor 1.5")
	_close(float(spawner.EffectiveSpawnHorizontalRange), 62.0, "Sniper Rifle horizontal +20")
	_close(float(spawner.EffectiveSpawnVerticalRange), 34.5, "Sniper Rifle vertical +11")
	_close(float(spawner.EffectiveSafeZoneRadius), 51.0, "Sniper Rifle safe radius +20")
	_close(float(player.ScopeSpawnHorizontalIncrease), 20.0, "player horizontal increase")
	_close(float(player.ScopeSpawnVerticalIncrease), 11.0, "player vertical increase")

	# Scope flag on any eligible gun expands with num3=2.
	for accessory in ["RifleScope", "SniperScope", "ReconScope"]:
		player.ClearEquippedGear()
		_equip_accessory(player, str(accessory))
		_select(player, "Minishark")
		_close(float(player.ScopeSpawnAreaDivisor), 2.0, str(accessory) + " divisor 2")
		_close(float(spawner.EffectiveSpawnHorizontalRange), 57.0, str(accessory) + " horizontal +15")
		_close(float(spawner.EffectiveSpawnVerticalRange), 31.5, str(accessory) + " vertical +8")
		_close(float(spawner.EffectiveSafeZoneRadius), 46.0, str(accessory) + " safe radius +15")

	# Sniper Rifle + scope uses num3=1.25.
	player.ClearEquippedGear()
	_equip_accessory(player, "RifleScope")
	_select(player, "SniperRifle")
	_close(float(player.ScopeSpawnAreaDivisor), 1.25, "Sniper Rifle + scope divisor 1.25")
	_close(float(spawner.EffectiveSpawnHorizontalRange), 66.0, "Sniper Rifle + scope horizontal +24")
	_close(float(spawner.EffectiveSpawnVerticalRange), 37.0, "Sniper Rifle + scope vertical +13.5")
	_close(float(spawner.EffectiveSafeZoneRadius), 55.0, "Sniper Rifle + scope safe radius +24")

	# Binoculars uses num3=1.5 regardless of a scope accessory in an accessory slot.
	_select(player, "Binoculars")
	assert_bool(player.ScopeActive).is_false()
	_close(float(player.ScopeSpawnAreaDivisor), 1.5, "Binoculars divisor 1.5")
	_close(float(spawner.EffectiveSpawnHorizontalRange), 62.0, "Binoculars horizontal +20")
	_close(float(spawner.EffectiveSpawnVerticalRange), 34.5, "Binoculars vertical +11")
	_close(float(spawner.EffectiveSafeZoneRadius), 51.0, "Binoculars safe radius +20")

	# Non-scope held item falls back to the original fixed ranges.
	_select(player, "PulseBow")
	_close(float(player.ScopeSpawnAreaDivisor), 0.0, "Pulse Bow divisor 0")
	_close(float(spawner.EffectiveSpawnHorizontalRange), 42.0, "Pulse Bow horizontal base")
	_close(float(spawner.EffectiveSpawnVerticalRange), 23.5, "Pulse Bow vertical base")
	_close(float(spawner.EffectiveSafeZoneRadius), 31.0, "Pulse Bow safe radius base")

	# Expansion is additive on top of configured base ranges (test overrides remain respected).
	spawner.SpawnHorizontalRange = 10.0
	spawner.SpawnVerticalRange = 12.0
	spawner.SafeZoneRadius = 8.0
	player.ClearEquippedGear()
	_equip_accessory(player, "ReconScope")
	_select(player, "Minishark")
	_close(float(spawner.EffectiveSpawnHorizontalRange), 25.0, "configured base +15 horizontal")
	_close(float(spawner.EffectiveSpawnVerticalRange), 20.0, "configured base +8 vertical")
	_close(float(spawner.EffectiveSafeZoneRadius), 23.0, "configured base +15 safe")

	await Helper.dispose_world(self, world)
