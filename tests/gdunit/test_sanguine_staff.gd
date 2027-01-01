class_name TestSanguineStaff
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Sanguine Staff 4269 / Sanguine Bat Projectile 755:
# - Item: damage 35, KB 3, useTime/useAnimation 36, shoot 755, shootSpeed 10,
#   buff 213 BatOfLight, autoReuse, one minion slot.
# - Projectile 755 aiStyle 156 AI_156_BatOfLight: 5-frame 44x32 sheet (frames 0..3
#   cycle every 6 updates), minionSlots 1, local immunity -1; idle arc above owner
#   radius 40px over 4.3982296 rad span; 1/20 per-tick target scan within 1000px LOS;
#   attack ai0=66 -> 65 windup (velocity*=0.8) -> curved sweep to target with contact
#   hit reset each attack; returns to idle when no target remains.
# - Buff 213 BatOfLight remains while any Sanguine Bat is active and clears with the last.

const PX := 0.5 / 16.0

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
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
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetSummonStavesForTest()
	player.ResetClassicStaffSpawnsForTest()
	player.ClearWeaponHitImmunityForTest()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _stage(player: CharacterBody3D) -> void:
	player.global_position = player.global_position + Vector3(0.0, 27.0, -10.0)
	for _i in range(4):
		await get_tree().physics_frame
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	player.SetThirdPersonView(false)
	player.velocity = Vector3.ZERO

func _clear_combat() -> void:
	for group_name in ["summon_minion", "magic_projectile", "moon_event_enemy", "enemy", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 5000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn Sanguine Bat dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.DefensePenalty = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _buff_icon_paths(ui: Control) -> Array:
	var paths: Array = []
	for i in range(12):
		var root := ui.find_child("BuffIcon_%d" % i, true, false) as Control
		if root == null or not root.visible:
			continue
		var icon := root.find_child("Icon", true, false) as TextureRect
		if icon != null and icon.texture != null:
			paths.append(str(icon.texture.resource_path))
	return paths

func test_sanguine_staff_dispatch_buff_and_assets() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	await _stage(player)
	await _clear_combat()

	# Authentic assets and dimensions.
	for path in [
		"res://resources/images/Projectile_755.png",
		"res://resources/images/Buff_213.png",
		"res://resources/images/Item_4269.png",
	]:
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing asset " + path).is_true()
	var bat_sheet: Texture2D = load("res://resources/images/Projectile_755.png")
	assert_int(bat_sheet.get_width()).is_equal(44)
	assert_int(bat_sheet.get_height()).is_equal(160)

	# Vanilla localized item and buff names exist.
	var previous_locale := TranslationServer.get_locale()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		for key in [
			"Items.ItemName.SanguineStaff", "Items.ItemTooltip.SanguineStaff",
			"Game.BuffName.BatOfLight", "Game.BuffDescription.BatOfLight",
		]:
			var text := str(TranslationServer.translate(key))
			assert_bool(text != key and not text.is_empty()).override_failure_message(
				"Missing Sanguine Staff localization %s (%s)" % [key, locale]).is_true()
	TranslationServer.set_locale(previous_locale)

	# Item dispatch: 36 tick use time, autoReuse, summon projectile 755, buff 213.
	player.ClearMainInventory()
	player.GiveItem("SanguineStaff", 1)
	assert_bool(player.SelectItemById("SanguineStaff")).is_true()
	assert_int(int(player.SelectedItemCategoryForTest)).is_equal(1)
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).is_true()
	assert_int(int(player.GetMagicManaCost("SanguineStaff"))).is_equal(-1)
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("SanguineStaff"))).is_equal(1)
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(36.0 / 60.0, 0.001)
	var minion = player.FindActiveMinionByKindForTest("SanguineBat")
	assert_object(minion).override_failure_message(
		"Sanguine Staff should summon a Sanguine Bat").is_not_null()
	if minion == null:
		await Helper.dispose_world(self, world)
		return
	minion.set_physics_process(false)
	assert_str(str(minion.MinionKind)).is_equal("SanguineBat")
	assert_str(str(minion.AiProfile)).is_equal("BatOfLightSwoop")
	assert_int(int(minion.VanillaProjectileId)).is_equal(755)
	assert_int(int(minion.MinionSlotCost)).is_equal(1)
	assert_str(str(minion.ActiveSpriteName)).is_equal("Projectile_755")
	assert_str(str(minion.SanguineBatTargetTypeId)).is_equal("")
	assert_int(int(minion.SanguineBatAi0)).is_equal(0)
	assert_bool(player.HasBuff("BatOfLight")).override_failure_message(
		"Sanguine Bat should grant permanent Buff 213 BatOfLight").is_true()
	assert_bool(is_inf(float(player.GetBuffRemainingTime("BatOfLight")))).is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(_buff_icon_paths(ui).has("res://resources/images/Buff_213.png")).override_failure_message(
		"Buff 213 BatOfLight HUD icon missing").is_true()

	# Removing the minion clears BatOfLight with the last bat.
	minion.queue_free()
	player.SyncSanguineStaffBuffForTest()
	assert_bool(player.HasBuff("BatOfLight")).override_failure_message(
		"BatOfLight buff should clear when no Sanguine Bats remain").is_false()
	await Helper.dispose_world(self, world)

func test_sanguine_bat_idle_animation_and_swoop_attack() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	player.GiveItem("SanguineStaff", 1)
	assert_bool(player.SelectItemById("SanguineStaff")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	var bat = player.FindActiveMinionByKindForTest("SanguineBat")
	assert_object(bat).is_not_null()
	if bat == null:
		await Helper.dispose_world(self, world)
		return
	bat.set_physics_process(false)

	# Idle arc above the owner (40 px = 1.25 world radius) and 5-frame sheet frames 0..3.
	bat.VanillaRandomRollOverrideForTest = 1
	bat.StepTicksForTest(24)
	var owner_center: Vector3 = player.global_position + Vector3.UP * 0.95
	var idle_spot: Vector3 = bat.SanguineBatIdleSpot
	var idle_dist := idle_spot.distance_to(owner_center)
	assert_bool(absf(idle_dist - 40.0 * PX) < 0.05).override_failure_message(
		"Idle arc radius should be 40 px (%.4f world), got %.4f" % [40.0 * PX, idle_dist]).is_true()
	assert_bool(idle_spot.y > owner_center.y).is_true()
	assert_bool(bat.global_position.distance_to(idle_spot) < 0.35).override_failure_message(
		"Sanguine Bat should settle near its idle arc spot").is_true()
	assert_bool(float(bat.SanguineBatVelocityPx.length()) < 0.001).is_true()
	assert_int(int(bat.SanguineBatFrame)).is_equal(0)
	bat.StepTicksForTest(6)
	assert_int(int(bat.SanguineBatFrame)).is_equal(1)
	bat.StepTicksForTest(6)
	assert_int(int(bat.SanguineBatFrame)).is_equal(2)
	bat.StepTicksForTest(6)
	assert_int(int(bat.SanguineBatFrame)).is_equal(3)
	bat.StepTicksForTest(6)
	assert_int(int(bat.SanguineBatFrame)).is_equal(0)

	# Spawn a target 8 blocks ahead (400 px within the 1000 px scan range).
	var dummy = _spawn_dummy(world, player.global_position + Vector3(0.0, 0.0, 8.0), 5000)
	assert_object(dummy).is_not_null()
	if dummy != null:
		bat.VanillaRandomRollOverrideForTest = 0
		bat.StepTicksForTest(1)
		assert_int(int(bat.SanguineBatAi0)).override_failure_message(
			"Sanguine Bat should start attack ai0=66 on target roll").is_equal(66)
		assert_int(int(bat.SanguineBatAttackCount)).is_equal(1)
		assert_str(str(bat.SanguineBatTargetTypeId)).is_equal("MoonEnemy_305")
		assert_bool(bool(bat.SanguineBatAttacking)).is_true()

		# Windup tick: ai0 66 -> 65, velocity damped, position saved.
		var launch_pos: Vector3 = bat.global_position
		bat.StepTicksForTest(1)
		assert_int(int(bat.SanguineBatAi0)).is_equal(65)
		assert_bool(bat.global_position.distance_to(launch_pos) < 0.001).is_true()

		var hp_before := int(dummy.Health.CurrentHealth)
		var hit_seen := false
		for _i in range(80):
			bat.StepTicksForTest(1)
			if int(bat.SanguineBatHitsLanded) >= 1:
				hit_seen = true
				break
		assert_bool(hit_seen).override_failure_message(
			"Sanguine Bat swoop should connect with the dummy").is_true()
		assert_int(int(bat.SanguineBatHitsLanded)).is_equal(1)
		assert_int(int(dummy.Health.CurrentHealth)).is_less(hp_before)
		assert_bool(bool(bat.SanguineBatAttacking) or int(bat.SanguineBatAi0) == 0).is_true()
		assert_bool(bat.global_position.distance_to(launch_pos) > 0.2).override_failure_message(
			"Sanguine Bat should sweep away from its launch position").is_true()

	# With no remaining targets, the bat returns to idle ai0=0 after the attack finishes.
	if dummy != null:
		dummy.queue_free()
	await get_tree().process_frame
	bat.VanillaRandomRollOverrideForTest = 1
	bat.StepTicksForTest(80)
	assert_int(int(bat.SanguineBatAi0)).override_failure_message(
		"Sanguine Bat should return to idle ai0=0 when target is gone").is_equal(0)
	assert_str(str(bat.SanguineBatTargetTypeId)).is_equal("")

	# Clear combat; buff clears once the last active Sanguine Bat is gone.
	await _clear_combat()
	player.SyncSanguineStaffBuffForTest()
	assert_bool(player.HasBuff("BatOfLight")).is_false()
	await Helper.dispose_world(self, world)
