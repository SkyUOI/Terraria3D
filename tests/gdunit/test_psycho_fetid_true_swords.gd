class_name TestPsychoFetidTrueSwords
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2:
# - Fetid Baghnakhs (3013): useTime/useAnimation 8, autoReuse, damage 60, KB 6.
# - Psycho Knife (3106): useTime/useAnimation 8, autoReuse, damage 85, KB 3.5.
#   While selected, stealth mechanics (Player.cs 20896-20931): using adds 0.1/tick
#   and sets stealthTimer 15; standing with timer 0 drains 0.02/tick; moving adds
#   0.1/tick while stealth > 0; stealth reaching 0 stays 0 until hit/hurt resets to 1.
#   (1-stealth) gives +300% melee damage, +30 crit, +100% knockback, -50% move
#   speed, -750 aggro; hit or hurt resets stealth = 1.
# - True Excalibur (674): useTime 18, shoots Projectile 983 (+982 visual) aiStyle 190
#   spin 18 ticks scale 1.2..2.2 penetrate 6, damage 72, KB 4.5.
# - True Night's Edge (675): useTime 32, shoots Projectile 972 aiStyle 190 spin
#   32 ticks scale 1..1.2 penetrate 2 damage 70 KB 4.75 + Projectile 973 aiStyle 191
#   flying blade Damage/2=35, penetrate 3, local immunity 10 ticks, timeLeft 90
#   (damage zeroed at tick 80), spin/opacity/scale per AI_191.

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
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetTrueSwordWeaponsForTest()
	player.ClearWeaponHitImmunityForTest()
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
	player.AimOverrideForTest = Vector3.FORWARD
	player.SetThirdPersonView(false)
	player.velocity = Vector3.ZERO
	return get_tree().root.get_camera_3d()

func _clear_combat() -> void:
	for group_name in [
		"magic_projectile", "magic_hazard", "true_sword_slash",
		"true_nights_edge_blade", "moon_event_enemy", "enemy", "dropped_item",
	]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _select(player: CharacterBody3D, item_id: String, count: int = 1) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, count)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn melee test dummy").is_not_null()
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

func _close(actual: float, expected: float, message: String, epsilon: float = 0.002) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func _flat_forward(cam: Camera3D) -> Vector3:
	var forward: Vector3 = -cam.global_basis.z
	forward.y = 0.0
	return forward.normalized()

func test_fetid_baghnakhs_fast_use_and_direct_hit() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam := await _stage(player)
	var forward := _flat_forward(cam)
	await _clear_combat()

	_select(player, "FetidBaghnakhs", 1)
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("FetidBaghnakhs"))).is_equal(1)
	_close(float(player.GetUseCooldownForTest()), 8.0 / 60.0, "Fetid useTime 8 ticks")
	_close(float(player.LastSwingDuration), 8.0 / 60.0, "Fetid useAnimation 8 ticks")
	assert_int(int(player.ComputeMeleeDamageForTest(60))).is_equal(60)

	# 12% melee speed (Feral Claws) scales the 8-tick useTime below the old 0.12s floor.
	player.GiveItem("FeralClaws", 1)
	assert_bool(player.EquipAccessory("FeralClaws")).override_failure_message(
		"Feral Claws equip failed").is_true()
	_select(player, "FetidBaghnakhs", 1)
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 8.0 / 60.0 / 1.12,
		"Fetid useTime with meleeSpeed 1.12")
	_close(float(player.LastSwingDuration), 8.0 / 60.0 / 1.12,
		"Fetid useAnimation with meleeSpeed 1.12")

	player.ClearEquippedGear()
	var dummy = _spawn_dummy(world,
		cam.global_position + forward * 2.4 - Vector3.UP * 0.8)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth) if dummy != null else 0
	_select(player, "FetidBaghnakhs", 1)
	player.UseSelectedItem()
	assert_int(int(dummy.Health.CurrentHealth)).override_failure_message(
		"Fetid Baghnakhs should hit the dummy").is_less(hp_before)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_psycho_knife_stealth_machine_and_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam := await _stage(player)
	var forward := _flat_forward(cam)
	await _clear_combat()

	assert_bool(ResourceLoader.exists("res://resources/images/Item_3106.png")).is_true()
	_select(player, "PsychoKnife", 1)

	# Standing drain (-0.02/tick) requires stealthTimer == 0.
	player.SetPsychoStealthForTest(0.5)
	player.SetPsychoStealthTimerForTest(0)
	player.AdvancePsychoKnifeStealthForTest(1.0 / 60.0, false, false)
	assert_float(float(player.PsychoStealth)).is_equal_approx(0.48, 0.002)
	player.AdvancePsychoKnifeStealthForTest(5.0 / 60.0, false, false)
	assert_float(float(player.PsychoStealth)).is_equal_approx(0.38, 0.002)

	# Moving adds +0.1/tick and using item adds +0.1/tick setting timer 15 (14 after same-tick decrement).
	player.AdvancePsychoKnifeStealthForTest(1.0 / 60.0, false, true)
	assert_float(float(player.PsychoStealth)).is_equal_approx(0.48, 0.002)
	player.AdvancePsychoKnifeStealthForTest(1.0 / 60.0, true, false)
	assert_float(float(player.PsychoStealth)).is_equal_approx(0.58, 0.002)
	assert_int(int(player.PsychoStealthTimer)).is_equal(14)
	# Timer > 0 blocks standing drain.
	player.AdvancePsychoKnifeStealthForTest(5.0 / 60.0, false, false)
	assert_float(float(player.PsychoStealth)).is_equal_approx(0.58, 0.002)
	assert_int(int(player.PsychoStealthTimer)).is_equal(9)

	# Reaching 0 clamps and stays 0 while moving or using (vanilla only adds when > 0).
	player.SetPsychoStealthForTest(0.05)
	player.AdvancePsychoKnifeStealthForTest(5.0 / 60.0, false, false)
	assert_float(float(player.PsychoStealth)).is_equal_approx(0.0, 0.0001)
	player.AdvancePsychoKnifeStealthForTest(10.0 / 60.0, false, true)
	assert_float(float(player.PsychoStealth)).is_equal_approx(0.0, 0.0001)
	player.AdvancePsychoKnifeStealthForTest(1.0 / 60.0, true, false)
	assert_float(float(player.PsychoStealth)).is_equal_approx(0.0, 0.0001)
	assert_int(int(player.PsychoStealthTimer)).is_equal(14)

	# Clamp at 1.
	player.SetPsychoStealthForTest(0.95)
	player.AdvancePsychoKnifeStealthForTest(1.0 / 60.0, true, false)
	assert_float(float(player.PsychoStealth)).is_equal_approx(1.0, 0.0001)

	# Stealth 0 stats: +300% additive damage, +30 crit, +100% KB, 50% move speed, -750 aggro.
	player.SetPsychoStealthForTest(1.0)
	var full_speed := float(player.EffectiveSpeed)
	assert_int(int(player.ComputeMeleeDamageForTest(100))).is_equal(100)
	player.SetPsychoStealthForTest(0.0)
	assert_int(int(player.ComputeMeleeDamageForTest(100))).is_equal(400)
	assert_int(int(player.PsychoStealthBonusCrit)).is_equal(30)
	assert_float(float(player.PsychoStealthKnockbackMultiplier)).is_equal_approx(2.0, 0.001)
	assert_float(float(player.PsychoStealthMoveSpeedMultiplier)).is_equal_approx(0.5, 0.001)
	assert_int(int(player.PsychoStealthAggroOffset)).is_equal(-750)
	_close(float(player.EffectiveSpeed), full_speed * 0.5, "Psycho stealth 0 move speed")
	player.SetPsychoStealthForTest(0.5)
	assert_int(int(player.ComputeMeleeDamageForTest(100))).is_equal(250)
	assert_int(int(player.PsychoStealthBonusCrit)).is_equal(15)
	assert_int(int(player.PsychoStealthAggroOffset)).is_equal(-375)

	# Use time 8 ticks; direct hit resets stealth to 1.
	player.SetPsychoStealthForTest(0.0)
	var dummy = _spawn_dummy(world,
		cam.global_position + forward * 2.4 - Vector3.UP * 0.8)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth) if dummy != null else 0
	_select(player, "PsychoKnife", 1)
	player.SetPsychoStealthForTest(0.0)
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 8.0 / 60.0, "Psycho Knife useTime 8 ticks")
	_close(float(player.LastSwingDuration), 8.0 / 60.0, "Psycho Knife useAnimation 8 ticks")
	assert_int(int(dummy.Health.CurrentHealth)).override_failure_message(
		"Psycho Knife should hit the dummy").is_less(hp_before)
	assert_float(float(player.PsychoStealth)).is_equal_approx(1.0, 0.0001)

	# Taking damage resets stealth = 1.
	player.SetPsychoStealthForTest(0.2)
	player.TakeDamage(10, Vector3.ZERO, 0.0, 0)
	assert_float(float(player.PsychoStealth)).is_equal_approx(1.0, 0.0001)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_true_excalibur_spin_slash_penetrate_and_lifetime() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam := await _stage(player)
	var forward := _flat_forward(cam)
	await _clear_combat()
	for sprite_id in [972, 973, 982, 983]:
		var path := "res://resources/images/Projectile_%d.png" % sprite_id
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing sprite " + path).is_true()
		var tex: Texture2D = load(path)
		assert_int(tex.get_width()).is_equal(170)
		assert_int(tex.get_height()).is_equal(680)

	_select(player, "TrueExcalibur", 1)
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("TrueExcalibur"))).is_equal(1)
	_close(float(player.GetUseCooldownForTest()), 18.0 / 60.0, "True Excalibur useTime 18 ticks")
	_close(float(player.LastSwingDuration), 18.0 / 60.0, "True Excalibur useAnimation 18 ticks")
	assert_int(int(player.TrueSwordSlashesSpawnedForTest)).is_equal(1)
	var slashes := get_tree().get_nodes_in_group("true_sword_slash")
	assert_int(slashes.size()).is_equal(1)
	var slash = slashes[0] if slashes.size() == 1 else null
	assert_object(slash).is_not_null()
	if slash == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(int(slash.ProjectileId)).is_equal(983)
	assert_int(int(slash.Damage)).is_equal(72)
	assert_float(float(slash.Knockback)).is_equal_approx(4.5, 0.001)
	assert_int(int(slash.MaxTargets)).is_equal(6)
	assert_int(int(slash.VisualLayerCount)).is_equal(7)
	_close(float(slash.DurationSeconds), 18.0 / 60.0, "True Excalibur projectile 18 ticks")

	# One target in radius is hit exactly once over the full 18-tick spin.
	var dummy = _spawn_dummy(world, player.global_position + forward * 2.2)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth) if dummy != null else 0
	var hit_seen := false
	var double_hit := false
	for _i in range(24):
		await get_tree().physics_frame
		if is_instance_valid(slash) and int(slash.HitsRegistered) >= 1:
			hit_seen = true
		if is_instance_valid(slash) and int(slash.HitsRegistered) > 1:
			double_hit = true
	assert_bool(double_hit).override_failure_message(
		"Local immunity -1 must not hit one target twice").is_false()
	assert_bool(hit_seen).override_failure_message(
		"True Excalibur slash should hit the dummy").is_true()
	assert_int(int(dummy.Health.CurrentHealth)).is_less(hp_before)
	var expired := false
	for _i in range(20):
		if get_tree().get_nodes_in_group("true_sword_slash").size() == 0:
			expired = true
			break
		await get_tree().physics_frame
	assert_bool(expired).override_failure_message(
		"True Excalibur slash should expire after 18 ticks").is_true()
	await _clear_combat()

	# Penetrate 6: seven targets in the cone ring, only six may be damaged.
	var dummies: Array = []
	for i in range(7):
		var angle := float(i) * TAU / 7.0
		var pos := player.global_position + Vector3(cos(angle), 0.0, sin(angle)) * 2.2
		dummies.append(_spawn_dummy(world, pos))
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "TrueExcalibur", 1)
	player.UseSelectedItem()
	var new_slashes := get_tree().get_nodes_in_group("true_sword_slash")
	assert_int(new_slashes.size()).is_equal(1)
	var multi = new_slashes[0] if new_slashes.size() == 1 else null
	var max_hits := 0
	for _i in range(26):
		await get_tree().physics_frame
		if is_instance_valid(multi):
			max_hits = maxi(max_hits, int(multi.HitsRegistered))
	assert_int(max_hits).override_failure_message(
		"True Excalibur penetrate 6 should cap at 6 targets").is_equal(6)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_true_nights_edge_slash_and_flying_blade() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam := await _stage(player)
	var forward := _flat_forward(cam)
	await _clear_combat()

	_select(player, "TrueNightsEdge", 1)
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("TrueNightsEdge"))).is_equal(1)
	_close(float(player.GetUseCooldownForTest()), 32.0 / 60.0, "True Night's Edge useTime 32 ticks")
	_close(float(player.LastSwingDuration), 32.0 / 60.0, "True Night's Edge useAnimation 32 ticks")
	assert_int(int(player.TrueSwordSlashesSpawnedForTest)).is_equal(1)
	assert_int(int(player.TrueNightsEdgeBladesSpawnedForTest)).is_equal(1)
	var slashes := get_tree().get_nodes_in_group("true_sword_slash")
	var blades := get_tree().get_nodes_in_group("true_nights_edge_blade")
	assert_int(slashes.size()).is_equal(1)
	assert_int(blades.size()).is_equal(1)
	var slash = slashes[0] if slashes.size() == 1 else null
	var blade = blades[0] if blades.size() == 1 else null
	assert_object(slash).is_not_null()
	assert_object(blade).is_not_null()
	if slash == null or blade == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(int(slash.ProjectileId)).is_equal(972)
	assert_int(int(slash.Damage)).is_equal(70)
	assert_float(float(slash.Knockback)).is_equal_approx(4.75, 0.001)
	assert_int(int(slash.MaxTargets)).is_equal(2)
	assert_int(int(slash.VisualLayerCount)).is_equal(5)
	_close(float(slash.DurationSeconds), 32.0 / 60.0, "True Night's Edge slash 32 ticks")

	assert_int(int(blade.Damage)).is_equal(35)
	assert_int(int(blade.PierceRemaining)).is_equal(3)
	_close(float(blade.DurationSeconds), 90.0 / 60.0, "True Night's Edge blade timeLeft 90 ticks")
	_close(float(blade.LocalHitCooldownSeconds), 10.0 / 60.0, "True Night's Edge blade local immunity 10 ticks")
	assert_int(int(blade.VisualLayerCount)).is_equal(5)
	assert_bool(bool(blade.DamageActive)).is_true()
	assert_bool(int(blade.SpinDirection) == 1 or int(blade.SpinDirection) == -1).is_true()

	# AI_191 trajectory: center = owner - velocity + velocity * t^2 * 77 so the blade
	# starts behind the player and sweeps far forward along aim.
	await get_tree().physics_frame
	await get_tree().physics_frame
	var blade_pos_early: Vector3 = blade.global_position
	var forward_dot_early: float = (blade_pos_early - player.global_position).dot(forward)
	var max_dot := forward_dot_early
	for _i in range(60):
		await get_tree().physics_frame
		if not is_instance_valid(blade):
			break
		max_dot = maxf(max_dot, (blade.global_position - player.global_position).dot(forward))
	assert_bool(max_dot > 3.0).override_failure_message(
		"True Night's Edge Projectile 973 should sweep forward along aim").is_true()
	await _clear_combat()

	# Single target at 5 blocks (outside 972's ~3.5 max radius) verifies 973 damage = 35.
	var dummy = _spawn_dummy(world, player.global_position + forward * 5.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "TrueNightsEdge", 1)
	player.UseSelectedItem()
	var live_blades := get_tree().get_nodes_in_group("true_nights_edge_blade")
	var live_blade = live_blades[0] if live_blades.size() > 0 else null
	var hp_before := int(dummy.Health.CurrentHealth) if dummy != null else 0
	var blade_hit := false
	for _i in range(85):
		await get_tree().physics_frame
		if live_blade != null and is_instance_valid(live_blade) and int(live_blade.HitsRegistered) >= 1:
			blade_hit = true
			break
	assert_bool(blade_hit).override_failure_message(
		"True Night's Edge flying blade should hit a target 5 blocks ahead").is_true()
	if dummy != null:
		var dealt := hp_before - int(dummy.Health.CurrentHealth)
		assert_bool(dealt >= 25 and dealt <= 90).override_failure_message(
			"Projectile 973 damage should be half of 70 (25..90 with variance/crit), got %d" % dealt).is_true()
	if live_blade != null and is_instance_valid(live_blade):
		assert_int(int(live_blade.PierceRemaining)).is_equal(2)
		# Damage is disabled at localAI0 >= 80.
		live_blade.SetProgressForShowcase(82.0 / 90.0)
		assert_bool(bool(live_blade.DamageActive)).override_failure_message(
			"Projectile 973 damage must turn off at tick >= 80").is_false()
	await _clear_combat()

	# True Night's Edge slash penetrates 2 targets; blade has not reached the ring yet.
	var ring: Array = []
	for i in range(3):
		var angle := float(i) * TAU / 3.0
		ring.append(_spawn_dummy(world,
			player.global_position + Vector3(cos(angle), 0.0, sin(angle)) * 2.2))
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "TrueNightsEdge", 1)
	player.UseSelectedItem()
	var ring_slashes := get_tree().get_nodes_in_group("true_sword_slash")
	var ring_slash = ring_slashes[0] if ring_slashes.size() == 1 else null
	var captured_hits := 0
	for _i in range(38):
		await get_tree().physics_frame
		if is_instance_valid(ring_slash):
			captured_hits = int(ring_slash.HitsRegistered)
	assert_int(captured_hits).override_failure_message(
		"True Night's Edge slash penetrate 2 should cap at 2 targets").is_equal(2)
	await _clear_combat()

	# Projectile 973 pierces 3 targets then dies; 4 clustered targets confirm cap.
	var cluster: Array = []
	for i in range(4):
		var side := (float(i) - 1.5) * 0.25
		cluster.append(_spawn_dummy(world,
			player.global_position + forward * 5.0 + cam.global_basis.x.normalized() * side))
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "TrueNightsEdge", 1)
	player.UseSelectedItem()
	var pierce_blades := get_tree().get_nodes_in_group("true_nights_edge_blade")
	var pierce_blade = pierce_blades[0] if pierce_blades.size() > 0 else null
	var seen_valid := false
	var frames_until_freed := -1
	for _i in range(95):
		await get_tree().physics_frame
		if pierce_blade != null and is_instance_valid(pierce_blade):
			seen_valid = true
		elif seen_valid:
			frames_until_freed = _i
			break
	var damaged_count := 0
	for d in cluster:
		if is_instance_valid(d) and int(d.Health.CurrentHealth) < 500000:
			damaged_count += 1
	assert_int(damaged_count).override_failure_message(
		"Projectile 973 penetrate 3 should damage exactly 3 of 4 clustered targets, got %d" % damaged_count).is_equal(3)
	assert_bool(frames_until_freed >= 0 and frames_until_freed < 70).override_failure_message(
		"Projectile 973 should be killed after its 3rd penetrate hit (freed at frame %d)" % frames_until_freed).is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)
