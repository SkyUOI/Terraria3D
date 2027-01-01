class_name TestPhasebladesPhasesabers
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Phaseblade/Phasesaber family (18 items):
# - Phaseblades: Blue 198/1059, Red 199/1060, Green 200/1061, Purple 201/1062,
#   White 202/1063, Yellow 203/1064, Orange 4258/1071, Pink 5535/1075,
#   Rainbow 5670/1101. useStyle 1, useTime/useAnimation 18, damage 26, KB 3,
#   shootSpeed 14, autoReuse, melee, ShootsOnUseRelease; projectile damage/KB x1.25.
# - Phasesabers: Blue 3764/1065, Red 3765/1066, Green 3766/1067, Purple 3767/1068,
#   White 3768/1069, Yellow 3769/1070, Orange 4259/1072, Pink 5536/1076,
#   Rainbow 5671/1102. useTime/useAnimation 16, damage 50, KB3, shootSpeed14;
#   projectile damage/KB x1.5 (default switch case 1065-1070,1072,1076,1102).
# - Projectile defaults: width/height 38 phaseblade or 46 phasesaber, friendly,
#   penetrate -1, melee, local immunity 10 ticks; sprite 48x48 / 56x56.
# - Shared IsAPhaseblade AI: spin 0.4, Item15 sound every 14 ticks, 30-update
#   gravity 1/drag0.96/cap16, terrain embed ai0=2 damage x0.6 (x0.5 for
#   1065-1070/1072/1076) and KB x0.6, dust 88/90/89/86/91/87/138/325/267,
#   recall ai0=1 40px/tick +3 with distance extraUpdates, auto recall timeLeft<5.
#   Rainbow 1101/1102 glow masks 372/373 use multi-lerp phase color over miscCounter 0..299.
# - Phaseblade projectiles do NOT use KeyBrandStrike.

const PX := 0.5 / 16.0
const FORWARD := Vector3.FORWARD

const PHASEBLADE_SPECS := [
	{"item": "BluePhaseblade", "num": 198, "proj": 1059, "base": 26, "color": [0.10, 0.50, 1.00], "dust": 88},
	{"item": "RedPhaseblade", "num": 199, "proj": 1060, "base": 26, "color": [1.00, 0.20, 0.10], "dust": 90},
	{"item": "GreenPhaseblade", "num": 200, "proj": 1061, "base": 26, "color": [0.10, 1.00, 0.20], "dust": 89},
	{"item": "PurplePhaseblade", "num": 201, "proj": 1062, "base": 26, "color": [0.80, 0.10, 1.00], "dust": 86},
	{"item": "WhitePhaseblade", "num": 202, "proj": 1063, "base": 26, "color": [0.80, 0.90, 1.00], "dust": 91},
	{"item": "YellowPhaseblade", "num": 203, "proj": 1064, "base": 26, "color": [0.80, 0.80, 0.00], "dust": 87},
	{"item": "OrangePhaseblade", "num": 4258, "proj": 1071, "base": 26, "color": [0.90, 0.50, 0.00], "dust": 138},
	{"item": "PinkPhaseblade", "num": 5535, "proj": 1075, "base": 26, "color": [1.00, 0.10, 0.40], "dust": 325},
	{"item": "RainbowPhaseblade", "num": 5670, "proj": 1101, "base": 26, "color": [], "dust": 267},
]
const PHASESABER_SPECS := [
	{"item": "BluePhasesaber", "num": 3764, "proj": 1065, "base": 50, "color": [0.10, 0.50, 1.00], "dust": 88},
	{"item": "RedPhasesaber", "num": 3765, "proj": 1066, "base": 50, "color": [1.00, 0.20, 0.10], "dust": 90},
	{"item": "GreenPhasesaber", "num": 3766, "proj": 1067, "base": 50, "color": [0.10, 1.00, 0.20], "dust": 89},
	{"item": "PurplePhasesaber", "num": 3767, "proj": 1068, "base": 50, "color": [0.80, 0.10, 1.00], "dust": 86},
	{"item": "WhitePhasesaber", "num": 3768, "proj": 1069, "base": 50, "color": [0.80, 0.90, 1.00], "dust": 91},
	{"item": "YellowPhasesaber", "num": 3769, "proj": 1070, "base": 50, "color": [0.80, 0.80, 0.00], "dust": 87},
	{"item": "OrangePhasesaber", "num": 4259, "proj": 1072, "base": 50, "color": [0.90, 0.50, 0.00], "dust": 138},
	{"item": "PinkPhasesaber", "num": 5536, "proj": 1076, "base": 50, "color": [1.00, 0.10, 0.40], "dust": 325},
	{"item": "RainbowPhasesaber", "num": 5671, "proj": 1102, "base": 50, "color": [], "dust": 267},
]

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.Mana = 500
	player.ManaMax = 500
	player.set_physics_process(false)
	player.set_process(false)
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetFlyingKnifeKeybrandHarpoonForTest()
	player.ResetPhasebladesForTest()
	player.ResetUseCooldownForTest()
	player.ClearWeaponHitImmunityForTest()
	player.UseHeldOverrideForTest = false
	player.AutoReuseAllItemsForTest = false
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _stage(player: CharacterBody3D) -> Camera3D:
	player.global_position = player.global_position + Vector3(0.0, 27.0, -10.0)
	for _i in range(4):
		await get_tree().physics_frame
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = FORWARD
	player.SetThirdPersonView(false)
	player.velocity = Vector3.ZERO
	return get_tree().root.get_camera_3d()

func _clear_combat() -> void:
	for group_name in [
		"phaseblade_projectile", "keybrand_projectile", "phaseblade_dust",
		"phaseblade_hit_dust", "keybrand_dust", "keybrand_hit_dust",
		"vanilla_dust", "moon_event_enemy", "enemy", "dropped_item",
		"ranged_projectile", "magic_projectile",
	]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _select(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()

func _select_preserve_combat(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).is_true()
	player.ResetUseCooldownForTest()

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 100000, cur_hp: int = -1) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn test dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.set_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.DefensePenalty = 0
		dummy.Health.KnockbackResistance = 0.0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = cur_hp if cur_hp >= 0 else hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _spawn_melee_dummy(world: Node, cam: Camera3D, hp: int = 100000) -> Node:
	var cam_fwd := -cam.global_transform.basis.z.normalized()
	var pos: Vector3 = cam.global_position + cam_fwd * 2.4 - Vector3.UP * 0.6
	return _spawn_dummy(world, pos, hp)

func _active_group(group_name: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group(group_name):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if node.get("Finished") != null and bool(node.get("Finished")):
			continue
		out.append(node)
	return out

func _find_projectile(projectile_id: int) -> Node:
	for node in get_tree().get_nodes_in_group("phaseblade_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			if node.get("Finished") != null and bool(node.get("Finished")):
				continue
			if node.get("ProjectileId") != null and int(node.ProjectileId) == projectile_id:
				return node
	return null

func _close(actual: float, expected: float, message: String, epsilon: float = 0.003) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func _assert_normal_or_crit(dealt: int, base_damage: int, message: String) -> void:
	var normal_ok := dealt >= int(base_damage * 0.85) and dealt <= int(base_damage * 1.15) + 1
	var crit_ok := dealt >= int(base_damage * 0.85) * 2 and dealt <= int(base_damage * 1.15) * 2 + 2
	assert_bool(normal_ok or crit_ok).override_failure_message(
		"%s: got %d for base %d" % [message, dealt, base_damage]).is_true()

func _assert_normal_only(dealt: int, base_damage: int, message: String) -> void:
	var ok := dealt >= int(base_damage * 0.85) and dealt <= int(base_damage * 1.15) + 1
	assert_bool(ok).override_failure_message(
		"%s: expected normal %d +/-15%%, got %d" % [message, base_damage, dealt]).is_true()

func _is_phasesaber(proj: int) -> bool:
	return (proj >= 1065 and proj <= 1070) or proj == 1072 or proj == 1076 or proj == 1102

func _expected_embedded_multiplier(proj: int) -> float:
	if proj == 1065 or proj == 1066 or proj == 1067 or proj == 1068 or \
			proj == 1069 or proj == 1070 or proj == 1072 or proj == 1076:
		return 0.5
	return 0.6

func test_phaseblade_phasesaber_data_assets_localization_timings_all_18() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	assert_bool(ResourceLoader.exists("res://resources/images/Glow_372.png")).is_true()
	assert_bool(ResourceLoader.exists("res://resources/images/Glow_373.png")).is_true()
	var glow372: Texture2D = load("res://resources/images/Glow_372.png")
	var glow373: Texture2D = load("res://resources/images/Glow_373.png")
	assert_int(glow372.get_width()).is_equal(48)
	assert_int(glow372.get_height()).is_equal(48)
	assert_int(glow373.get_width()).is_equal(56)
	assert_int(glow373.get_height()).is_equal(56)

	for spec in PHASEBLADE_SPECS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(spec["num"]))).is_true()
		var proj_path := "res://resources/images/Projectile_%d.png" % int(spec["proj"])
		assert_bool(ResourceLoader.exists(proj_path)).override_failure_message(
			"Missing sprite " + proj_path).is_true()
		var tex: Texture2D = load(proj_path)
		assert_int(tex.get_width()).is_equal(48)
		assert_int(tex.get_height()).is_equal(48)
	for spec in PHASESABER_SPECS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(spec["num"]))).is_true()
		var proj_path := "res://resources/images/Projectile_%d.png" % int(spec["proj"])
		assert_bool(ResourceLoader.exists(proj_path)).override_failure_message(
			"Missing sprite " + proj_path).is_true()
		var tex: Texture2D = load(proj_path)
		assert_int(tex.get_width()).is_equal(56)
		assert_int(tex.get_height()).is_equal(56)

	var parsed: Variant = JSON.parse_string(
		FileAccess.get_file_as_string("res://resources/data/vanilla/items.json"))
	assert_object(parsed).is_not_null()
	if typeof(parsed) == TYPE_DICTIONARY:
		var items: Dictionary = parsed["items"]
		for spec in PHASEBLADE_SPECS + PHASESABER_SPECS:
			var entry: Dictionary = items[str(spec["item"])]
			assert_int(int(entry.get("damage", 0))).is_equal(int(spec["base"]))
			assert_float(float(entry.get("knockBack", 0.0))).is_equal_approx(3.0, 0.001)
			assert_bool(bool(entry.get("autoReuse", false))).is_true()
			assert_str(str(entry.get("useSound", ""))).is_equal("Item_15")

	var previous_locale := TranslationServer.get_locale()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		for spec in PHASEBLADE_SPECS + PHASESABER_SPECS:
			var key := "Items.ItemName." + str(spec["item"])
			var text := str(TranslationServer.translate(key))
			assert_bool(text != key and not text.is_empty()).override_failure_message(
				"Missing vanilla localization %s (%s)" % [key, locale]).is_true()
	TranslationServer.set_locale(previous_locale)

	# Phase color palette + rainbow multi-lerp helpers.
	_close(player.PhasebladeColorForTest(1059, 0).r, 0.10, "Blue r")
	_close(player.PhasebladeColorForTest(1059, 0).g, 0.50, "Blue g")
	_close(player.PhasebladeColorForTest(1059, 0).b, 1.00, "Blue b")
	_close(player.PhasebladeColorForTest(1064, 0).r, 0.80, "Yellow r")
	_close(player.PhasebladeColorForTest(1064, 0).b, 0.00, "Yellow b")
	_close(player.PhasebladeColorForTest(1075, 0).g, 0.10, "Pink g")
	assert_int(int(player.PhasebladeDustIdForTest(1059))).is_equal(88)
	assert_int(int(player.PhasebladeDustIdForTest(1102))).is_equal(267)
	var rainbow0: Color = player.PhasebladeColorForTest(1101, 0)
	var rainbow75: Color = player.PhasebladeColorForTest(1101, 75)
	var rainbow150: Color = player.PhasebladeColorForTest(1102, 150)
	var rainbow300: Color = player.PhasebladeColorForTest(1101, 300)
	assert_bool(rainbow0 != rainbow75).override_failure_message(
		"Rainbow phase color must cycle with miscCounter").is_true()
	assert_bool(rainbow75 != rainbow150).is_true()
	assert_bool(absf(rainbow0.r - rainbow300.r) < 0.001 and
		absf(rainbow0.g - rainbow300.g) < 0.001 and
		absf(rainbow0.b - rainbow300.b) < 0.001).override_failure_message(
		"Rainbow phase color wraps every 300 ticks").is_true()

	# All 18 items: timings, ShootsOnUseRelease throw, projectile stats.
	player.ResetPhasebladesForTest()
	var expected_swings := 0
	var expected_spawned := 0
	for spec in PHASEBLADE_SPECS + PHASESABER_SPECS:
		var item_id := str(spec["item"])
		var proj_id := int(spec["proj"])
		var base_damage := int(spec["base"])
		var use_ticks := 16.0 if _is_phasesaber(proj_id) else 18.0
		var damage_mult := 1.5 if _is_phasesaber(proj_id) else 1.25
		player.UseHeldOverrideForTest = true
		_select(player, item_id)
		player.UseSelectedItem()
		expected_swings += 1
		assert_int(int(player.PhasebladeSwingsForTest)).is_equal(expected_swings)
		_close(float(player.GetUseCooldownForTest()), use_ticks / 60.0,
			item_id + " useTime")
		_close(float(player.LastSwingDuration), use_ticks / 60.0,
			item_id + " useAnimation")
		assert_int(int(player.PhasebladeProjectilesSpawnedForTest)).is_equal(expected_spawned)
		assert_bool(bool(player.ProcessPhasebladeReleaseForTest())).override_failure_message(
			item_id + " must not throw while Use is held").is_false()
		player.UseHeldOverrideForTest = false
		assert_bool(bool(player.ProcessPhasebladeReleaseForTest())).override_failure_message(
			item_id + " must throw on Use release mid-swing").is_true()
		expected_spawned += 1
		assert_int(int(player.PhasebladeProjectilesSpawnedForTest)).is_equal(expected_spawned)
		assert_int(int(player.LastPhasebladeProjectileIdForTest)).is_equal(proj_id)
		var projectile = player.ActivePhasebladeProjectileForTest()
		assert_object(projectile).override_failure_message(
			item_id + " missing active projectile").is_not_null()
		if projectile == null:
			continue
		projectile.set_physics_process(false)
		assert_int(int(projectile.ProjectileId)).is_equal(proj_id)
		assert_str(str(projectile.SourceItemId)).is_equal(item_id)
		assert_int(int(projectile.Damage)).override_failure_message(
			item_id + " projectile damage multiplier").is_equal(
				int(base_damage * damage_mult))
		assert_int(int(projectile.CritChance)).is_equal(4)
		_close(float(projectile.Knockback), 3.0 * damage_mult, item_id + " KB mult")
		_close(float(projectile.VelocityPxPerUpdate.length()), 14.0, item_id + " shootSpeed")
		assert_float(float(projectile.EmbeddedDamageMultiplierValue)).is_equal_approx(
			_expected_embedded_multiplier(proj_id), 0.001)
		assert_int(int(projectile.EmbeddedDustId)).is_equal(int(spec["dust"]))
		assert_bool(bool(projectile.IsKeybrand)).is_false()
		if proj_id == 1101:
			assert_str(str(projectile.GlowMaskSpriteName)).is_equal("Glow_372")
			assert_bool(bool(projectile.UsesRainbowGlowMask)).is_true()
		elif proj_id == 1102:
			assert_str(str(projectile.GlowMaskSpriteName)).is_equal("Glow_373")
			assert_bool(bool(projectile.UsesRainbowGlowMask)).is_true()
		else:
			assert_str(str(projectile.GlowMaskSpriteName)).is_equal("")
			assert_bool(bool(projectile.UsesRainbowGlowMask)).is_false()
			var color: Array = spec["color"]
			_close(float(projectile.CurrentPhaseColor.r), float(color[0]),
				item_id + " phase r")
			_close(float(projectile.CurrentPhaseColor.g), float(color[1]),
				item_id + " phase g")
			_close(float(projectile.CurrentPhaseColor.b), float(color[2]),
				item_id + " phase b")
		await _clear_combat()

	# Melee speed scales timings and projectile speed (Feral Claws 1.12x).
	player.ClearMainInventory()
	player.GiveItem("FeralClaws", 1)
	assert_bool(player.EquipAccessory("FeralClaws")).is_true()
	player.UseHeldOverrideForTest = true
	_select(player, "BluePhaseblade")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 18.0 / 60.0 / 1.12,
		"Phaseblade cooldown 1.12x")
	_close(float(player.LastSwingDuration), 18.0 / 60.0 / 1.12,
		"Phaseblade animation 1.12x")
	player.UseHeldOverrideForTest = false
	assert_bool(bool(player.ProcessPhasebladeReleaseForTest())).is_true()
	var fast_blade = player.ActivePhasebladeProjectileForTest()
	if fast_blade != null:
		fast_blade.set_physics_process(false)
		_close(float(fast_blade.VelocityPxPerUpdate.length()), 14.0 / 1.12,
			"Phaseblade shootSpeed / meleeSpeed")
		assert_int(int(fast_blade.Damage)).is_equal(32)
	await _clear_combat()
	player.UseHeldOverrideForTest = true
	_select(player, "BluePhasesaber")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 16.0 / 60.0 / 1.12,
		"Phasesaber cooldown 1.12x")
	_close(float(player.LastSwingDuration), 16.0 / 60.0 / 1.12,
		"Phasesaber animation 1.12x")
	player.UseHeldOverrideForTest = false
	assert_bool(bool(player.ProcessPhasebladeReleaseForTest())).is_true()
	var fast_saber = player.ActivePhasebladeProjectileForTest()
	if fast_saber != null:
		fast_saber.set_physics_process(false)
		_close(float(fast_saber.VelocityPxPerUpdate.length()), 14.0 / 1.12,
			"Phasesaber shootSpeed / meleeSpeed")
		assert_int(int(fast_saber.Damage)).is_equal(75)
	await _clear_combat()
	player.ClearEquippedGear()
	player.UseHeldOverrideForTest = false
	await Helper.dispose_world(self, world)

func test_phaseblade_phasesaber_recall_direct_melee_and_cross_color() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()

	# Direct melee phaseblade swing deals base weapon damage (26 / 50), not the
	# thrown 1.25x/1.5x multiplier and not KeyBrandStrike.
	player.UseHeldOverrideForTest = true
	_select(player, "BluePhaseblade")
	var dummy = _spawn_melee_dummy(world, cam, 100000)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.UseSelectedItem()
	assert_int(int(player.PhasebladeSwingsForTest)).is_equal(1)
	var dealt := 100000 - int(dummy.Health.CurrentHealth)
	assert_bool(dealt > 0).override_failure_message(
		"Phaseblade direct swing must hit melee target").is_true()
	_assert_normal_or_crit(dealt, 26, "Phaseblade direct melee")
	await _clear_combat()
	player.ResetUseCooldownForTest()
	dummy = _spawn_melee_dummy(world, cam, 100000)
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "BluePhasesaber")
	player.UseSelectedItem()
	assert_int(int(player.PhasebladeSwingsForTest)).is_equal(2)
	var dealt_saber := 100000 - int(dummy.Health.CurrentHealth)
	_assert_normal_or_crit(dealt_saber, 50, "Phasesaber direct melee")
	await _clear_combat()

	# Same-type active projectile blocks new swing and recalls on Use press.
	player.UseHeldOverrideForTest = true
	_select(player, "BluePhaseblade")
	player.UseSelectedItem()
	player.UseHeldOverrideForTest = false
	assert_bool(bool(player.ProcessPhasebladeReleaseForTest())).is_true()
	var blue = _find_projectile(1059)
	assert_object(blue).is_not_null()
	var swings_before := int(player.PhasebladeSwingsForTest)
	var spawned_before := int(player.PhasebladeProjectilesSpawnedForTest)
	if blue != null:
		blue.set_physics_process(false)
		player.ResetUseCooldownForTest()
		player.UseHeldOverrideForTest = true
		player.UseSelectedItem()
		assert_int(int(player.PhasebladeSwingsForTest)).override_failure_message(
			"Active same-type projectile blocks a new swing").is_equal(swings_before)
		assert_int(int(player.PhasebladeProjectilesSpawnedForTest)).is_equal(spawned_before)
		assert_int(int(player.PhasebladeProjectileRecallsForTest)).is_equal(1)
		assert_bool(bool(blue.Returning)).is_true()
	# Cross-color: holding YellowPhaseblade with active Blue 1059 recalls Blue but
	# still allows the Yellow swing because 1064 has no active projectile.
	player.ResetUseCooldownForTest()
	player.UseHeldOverrideForTest = true
	_select_preserve_combat(player, "YellowPhaseblade")
	player.UseSelectedItem()
	assert_int(int(player.PhasebladeSwingsForTest)).is_greater_equal(swings_before + 1)
	if blue != null:
		assert_bool(bool(blue.Returning)).is_true()
	player.UseHeldOverrideForTest = false
	assert_bool(bool(player.ProcessPhasebladeReleaseForTest())).is_true()
	var yellow = _find_projectile(1064)
	assert_object(yellow).is_not_null()
	if yellow != null:
		yellow.set_physics_process(false)
		assert_int(int(yellow.ProjectileId)).is_equal(1064)
		assert_int(int(yellow.Damage)).is_equal(32)
	await _clear_combat()
	player.UseHeldOverrideForTest = false
	# Recall mid-throw with cross-color change also recalls active family projectile.
	player.UseHeldOverrideForTest = true
	_select(player, "GreenPhaseblade")
	player.UseSelectedItem()
	player.UseHeldOverrideForTest = false
	assert_bool(bool(player.ProcessPhasebladeReleaseForTest())).is_true()
	var green = _find_projectile(1061)
	if green != null:
		green.set_physics_process(false)
		_select_preserve_combat(player, "RedPhaseblade")
		player.UseHeldOverrideForTest = true
		player.ResetUseCooldownForTest()
		player.UseSelectedItem()
		assert_bool(bool(green.Returning)).override_failure_message(
			"Pressing Use with another phaseblade recalls active family projectile").is_true()
	await _clear_combat()
	player.UseHeldOverrideForTest = false
	await Helper.dispose_world(self, world)

func test_phaseblade_1059_mechanics_spin_gravity_damage_recall_embed_and_timeout() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	player.UseHeldOverrideForTest = true
	_select(player, "BluePhaseblade")
	player.UseSelectedItem()
	player.UseHeldOverrideForTest = false
	assert_bool(bool(player.ProcessPhasebladeReleaseForTest())).is_true()
	var blade = _find_projectile(1059)
	assert_object(blade).is_not_null()
	if blade == null:
		await Helper.dispose_world(self, world)
		return
	blade.set_physics_process(false)
	_close(blade.global_position.distance_to(player.AimOrigin), 0.85, "Phaseblade spawn 0.85")

	# Spin 0.4, Item15 sound, gravity/drag at update 30.
	blade.StepTicksForTest(1)
	_close(float(blade.SpinRadians), 0.4, "Phaseblade spin 0.4")
	assert_int(int(blade.SoundCount)).is_greater_equal(1)
	blade.StepTicksForTest(29)
	assert_int(int(blade.Ai1)).is_equal(30)
	_close(float(blade.VelocityPxPerUpdate.y), -1.0, "Phaseblade gravity -1 px")
	_close(absf(float(blade.VelocityPxPerUpdate.z)), 14.0 * 0.96,
		"Phaseblade drag 0.96", 0.02)
	blade.StepTicksForTest(1)
	_close(float(blade.VelocityPxPerUpdate.y), -2.0, "Phaseblade gravity accumulates")
	await _clear_combat()

	# Hit damage 1.25x (26 -> 32), no KeyBrandStrike, local immunity 10.
	player.UseHeldOverrideForTest = true
	_select(player, "BluePhaseblade")
	player.UseSelectedItem()
	player.UseHeldOverrideForTest = false
	assert_bool(bool(player.ProcessPhasebladeReleaseForTest())).is_true()
	blade = _find_projectile(1059)
	if blade == null:
		await Helper.dispose_world(self, world)
		return
	blade.set_physics_process(false)
	var dummy = _spawn_dummy(world,
		blade.global_position + FORWARD * 0.4 - Vector3.UP * 0.6, 100000)
	await get_tree().physics_frame
	await get_tree().physics_frame
	blade.CritChance = 0
	blade.StepTicksForTest(1)
	assert_int(int(blade.HitsRegistered)).is_equal(1)
	assert_str(str(blade.LastHitTypeId)).is_equal(str(dummy.TypeId))
	_assert_normal_only(100000 - int(dummy.Health.CurrentHealth), 32,
		"BluePhaseblade projectile damage 1.25x")
	var hp_after := int(dummy.Health.CurrentHealth)
	blade.VelocityPxPerUpdate = Vector3.ZERO
	blade.global_position = dummy.global_position + Vector3.UP * 0.6
	blade.StepTicksForTest(9)
	assert_int(int(blade.HitsRegistered)).is_equal(1)
	assert_int(int(dummy.Health.CurrentHealth)).is_equal(hp_after)
	blade.StepTicksForTest(1)
	assert_int(int(blade.HitsRegistered)).is_equal(2)
	await _clear_combat()

	# Recall mid-throw: extraUpdates from distance, returns and finishes.
	player.UseHeldOverrideForTest = true
	_select(player, "BluePhaseblade")
	player.UseSelectedItem()
	player.UseHeldOverrideForTest = false
	assert_bool(bool(player.ProcessPhasebladeReleaseForTest())).is_true()
	blade = _find_projectile(1059)
	if blade != null:
		blade.set_physics_process(false)
		blade.global_position = player.global_position + Vector3.UP * 0.95 + FORWARD * 3.0
		blade.RequestRecall()
		blade.StepTicksForTest(1)
		assert_bool(bool(blade.Returning)).is_true()
		assert_bool(bool(blade.ReturnSoundPlayed)).is_true()
		assert_int(int(blade.ExtraUpdatesActive)).is_equal(1)
		blade.StepTicksForTest(80)
		assert_bool(bool(blade.Finished)).is_true()
	await _clear_combat()

	# Auto recall at timeLeft < 5.
	player.UseHeldOverrideForTest = true
	_select(player, "BluePhaseblade")
	player.UseSelectedItem()
	player.UseHeldOverrideForTest = false
	assert_bool(bool(player.ProcessPhasebladeReleaseForTest())).is_true()
	blade = _find_projectile(1059)
	if blade != null:
		blade.set_physics_process(false)
		blade.SetTicksRemainingForTest(6)
		blade.StepTicksForTest(1)
		assert_bool(bool(blade.Returning)).is_false()
		blade.StepTicksForTest(1)
		assert_bool(bool(blade.Returning)).is_true()
	await _clear_combat()

	# Terrain embed: ai0=2, dust 88, embedded 0.6x damage, 10-tick local immunity,
	# recall on Use press.
	player.UseHeldOverrideForTest = true
	_select(player, "BluePhaseblade")
	player.AimOverrideForTest = Vector3.DOWN
	player.UseSelectedItem()
	player.UseHeldOverrideForTest = false
	assert_bool(bool(player.ProcessPhasebladeReleaseForTest())).is_true()
	blade = _find_projectile(1059)
	if blade == null:
		await Helper.dispose_world(self, world)
		return
	blade.set_physics_process(false)
	blade.StepTicksForTest(120)
	assert_bool(bool(blade.Embedded)).override_failure_message(
		"BluePhaseblade should embed on terrain").is_true()
	assert_int(int(blade.DustBurstsSpawned)).is_greater_equal(1)
	assert_int(int(blade.EmbeddedDustId)).is_equal(88)
	var embedded_dummy = _spawn_dummy(world,
		blade.global_position - Vector3.UP * 0.6, 100000)
	await get_tree().physics_frame
	await get_tree().physics_frame
	blade.CritChance = 0
	var hits_before := int(blade.HitsRegistered)
	blade.StepTicksForTest(1)
	assert_int(int(blade.HitsRegistered)).is_equal(hits_before + 1)
	assert_int(int(blade.EmbeddedHits)).is_equal(1)
	# Embedded damage: (int)(32 * variance) * 0.6 = 16..22.
	_assert_normal_only(100000 - int(embedded_dummy.Health.CurrentHealth), 19,
		"Phaseblade embedded 0.6x damage")
	var embedded_hp := int(embedded_dummy.Health.CurrentHealth)
	blade.StepTicksForTest(9)
	assert_int(int(blade.HitsRegistered)).is_equal(hits_before + 1)
	assert_int(int(embedded_dummy.Health.CurrentHealth)).is_equal(embedded_hp)
	blade.StepTicksForTest(1)
	assert_int(int(blade.HitsRegistered)).is_equal(hits_before + 2)
	player.UseHeldOverrideForTest = true
	blade.StepTicksForTest(1)
	assert_bool(bool(blade.Returning)).is_true()
	blade.StepTicksForTest(100)
	assert_bool(bool(blade.Finished)).is_true()
	await _clear_combat()
	player.AimOverrideForTest = FORWARD
	player.UseHeldOverrideForTest = false
	await Helper.dispose_world(self, world)

func test_phasesaber_1065_and_rainbow_1102_mechanics() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	# Phasesaber projectile 1065: 1.5x damage (50 -> 75) and no KeyBrandStrike at
	# <=10% health; embedded damage x0.5.
	player.UseHeldOverrideForTest = true
	_select(player, "BluePhasesaber")
	player.UseSelectedItem()
	player.UseHeldOverrideForTest = false
	assert_bool(bool(player.ProcessPhasebladeReleaseForTest())).is_true()
	var saber = _find_projectile(1065)
	assert_object(saber).is_not_null()
	if saber == null:
		await Helper.dispose_world(self, world)
		return
	saber.set_physics_process(false)
	assert_int(int(saber.Damage)).is_equal(75)
	assert_float(float(saber.EmbeddedDamageMultiplierValue)).is_equal_approx(0.5, 0.001)
	var low_dummy = _spawn_dummy(world,
		saber.global_position + FORWARD * 0.4 - Vector3.UP * 0.6, 100000, 10000)
	await get_tree().physics_frame
	await get_tree().physics_frame
	saber.CritChance = 0
	saber.StepTicksForTest(1)
	assert_int(int(saber.HitsRegistered)).is_equal(1)
	# 75 +/-15% normal only; KeyBrandStrike would push 127..173.
	_assert_normal_only(10000 - int(low_dummy.Health.CurrentHealth), 75,
		"Phasesaber 1065 projectile 1.5x damage (no KeyBrandStrike)")
	await _clear_combat()

	# Phasesaber embed: damage x0.5 and KB x0.6, dust 88.
	player.UseHeldOverrideForTest = true
	_select(player, "BluePhasesaber")
	player.AimOverrideForTest = Vector3.DOWN
	player.UseSelectedItem()
	player.UseHeldOverrideForTest = false
	assert_bool(bool(player.ProcessPhasebladeReleaseForTest())).is_true()
	saber = _find_projectile(1065)
	if saber != null:
		saber.set_physics_process(false)
		saber.StepTicksForTest(120)
		assert_bool(bool(saber.Embedded)).is_true()
		assert_int(int(saber.DustBurstsSpawned)).is_greater_equal(1)
		var emb_dummy = _spawn_dummy(world,
			saber.global_position - Vector3.UP * 0.6, 100000)
		await get_tree().physics_frame
		await get_tree().physics_frame
		saber.CritChance = 0
		saber.StepTicksForTest(1)
		assert_int(int(saber.EmbeddedHits)).is_equal(1)
		# 75*0.5=37 with variance => 31..43.
		_assert_normal_only(100000 - int(emb_dummy.Health.CurrentHealth), 37,
			"Phasesaber embedded 0.5x damage")
	await _clear_combat()
	player.AimOverrideForTest = FORWARD

	# Rainbow Phasesaber 1102: glow mask 373, 267 dust, 0.6 embedded multiplier
	# (vanilla switch default), 1.5x damage and multi-lerp color.
	player.UseHeldOverrideForTest = true
	_select(player, "RainbowPhasesaber")
	player.UseSelectedItem()
	player.UseHeldOverrideForTest = false
	assert_bool(bool(player.ProcessPhasebladeReleaseForTest())).is_true()
	var rainbow = _find_projectile(1102)
	assert_object(rainbow).is_not_null()
	if rainbow != null:
		rainbow.set_physics_process(false)
		assert_int(int(rainbow.Damage)).is_equal(75)
		assert_str(str(rainbow.GlowMaskSpriteName)).is_equal("Glow_373")
		assert_bool(bool(rainbow.UsesRainbowGlowMask)).is_true()
		assert_int(int(rainbow.EmbeddedDustId)).is_equal(267)
		assert_float(float(rainbow.EmbeddedDamageMultiplierValue)).is_equal_approx(0.6, 0.001)
		rainbow.MiscCounterForPhaseColorForTest = 0
		var c0: Color = rainbow.CurrentPhaseColor
		rainbow.MiscCounterForPhaseColorForTest = 100
		var c1: Color = rainbow.CurrentPhaseColor
		assert_bool(c0 != c1).override_failure_message(
			"Rainbow phasesaber color changes with miscCounter").is_true()
		_close(float(c0.r), 0.10, "Rainbow c0 r")
		_close(float(c0.g), 0.50, "Rainbow c0 g")
		_close(float(c0.b), 1.00, "Rainbow c0 b")
	# Rainbow Phaseblade 1101: glow mask 372, bluish damage 32, 0.6 embedded.
	await _clear_combat()
	player.UseHeldOverrideForTest = true
	_select(player, "RainbowPhaseblade")
	player.UseSelectedItem()
	player.UseHeldOverrideForTest = false
	assert_bool(bool(player.ProcessPhasebladeReleaseForTest())).is_true()
	var rainbow_blade = _find_projectile(1101)
	if rainbow_blade != null:
		rainbow_blade.set_physics_process(false)
		assert_int(int(rainbow_blade.Damage)).is_equal(32)
		assert_str(str(rainbow_blade.GlowMaskSpriteName)).is_equal("Glow_372")
		assert_int(int(rainbow_blade.EmbeddedDustId)).is_equal(267)
		assert_float(float(rainbow_blade.EmbeddedDamageMultiplierValue)).is_equal_approx(0.6, 0.001)
	await _clear_combat()
	player.UseHeldOverrideForTest = false
	await Helper.dispose_world(self, world)
