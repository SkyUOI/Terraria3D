class_name TestClassicSummonStaves
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 classic summon staves:
# - Slime Staff 1309: useTime 28, shoot 266 BabySlime (12-frame 50x26 sheet, 24x16,
#   static 12-tick contact immunity, 0.2 px/tick^2 accel max 6, jump -6, gravity 0.4).
# - Imp Staff 2365: useTime 36, shoot 375 FlyingImp (8-frame 56x46, 6 px/tick approach
#   >200px, -4 px/tick retreat <150px, ai1 0..90 increment 1..3, fires Projectile 376
#   at 11 px/update extraUpdates 1 = 22 px/tick, penetrate 5, life 300, static 6-tick
#   immunity, OnFire 3-6s).
# - Optic Staff 2535: useTime 36, spawns pair 387 Retanimini (slot 1) + 388 Spazmamini
#   (slot 0, linked); Retinazer fires 389 at 8 px/update extraUpdates 2 = 24 px/tick,
#   damage*1.15, life 300, cooldown >90; Spazmamini charges 20 ticks at 16 px/tick,
#   cooldown >40; contact static immunity 16/12 ticks.

const PX := 0.5 / 16.0
const SLIME_HALF_H := 13.0 * PX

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
	for group_name in ["summon_minion", "magic_projectile", "mini_retina_laser",
			"moon_event_enemy", "enemy", "dropped_item"]:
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

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn summon dummy").is_not_null()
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

func _close(actual: float, expected: float, message: String, epsilon: float = 0.003) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func _minions() -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("summon_minion"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			out.append(node)
	return out

func _find_minion(kind: String) -> Node:
	for m in _minions():
		if str(m.MinionKind) == kind:
			return m
	return null

func _magic_shots(source_id: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.SourceItemId) == source_id:
			out.append(node)
	return out

func test_slime_staff_babyslime() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	# Keep the player on the settled spawn floor so BabySlime voxel ground tests
	# run on flat terrain instead of the staged floating test position.
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	player.SetThirdPersonView(false)
	player.velocity = Vector3.ZERO
	await _clear_combat()

	# Assets: icons and minion sheets 50x312 (12 frames of 50x26).
	for entry in [[266, 50, 312], [375, 56, 368], [387, 50, 72], [388, 38, 72]]:
		var path := "res://resources/images/Projectile_%d.png" % int(entry[0])
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing sprite " + path).is_true()
		var tex: Texture2D = load(path)
		assert_int(tex.get_width()).is_equal(int(entry[1]))
		assert_int(tex.get_height()).is_equal(int(entry[2]))
	for icon in ["Item_1309", "Item_2365", "Item_2535"]:
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % icon)).is_true()

	_select(player, "SlimeStaff")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 28.0 / 60.0, "Slime Staff useTime 28 ticks")
	assert_int(int(player.CountInventoryItem("SlimeStaff"))).is_equal(1)
	var slime = _find_minion("BabySlime")
	assert_object(slime).override_failure_message("Slime Staff should summon BabySlime").is_not_null()
	if slime == null:
		await Helper.dispose_world(self, world)
		return
	slime.set_physics_process(false)
	slime.VanillaRandomRollOverrideForTest = 2
	assert_str(str(slime.AiProfile)).is_equal("HopMelee")
	assert_int(int(slime.VanillaProjectileId)).is_equal(266)
	assert_str(str(slime.ActiveSpriteName)).is_equal("Projectile_266")
	assert_int(int(slime.MinionSlotCost)).is_equal(1)
	assert_int(int(slime.BaseDamage)).is_equal(8)
	# Spawn frame 0 before any ticks.
	assert_int(int(slime.CurrentSpriteFrame)).is_equal(0)

	# Drop onto the real voxel floor under the spawn area and measure it.
	slime.global_position = Vector3(player.global_position.x,
		player.global_position.y, player.global_position.z - 1.0)
	var fall_ticks := 0
	while fall_ticks < 160 and not bool(slime.BabySlimeGrounded):
		slime.StepTicksForTest(1)
		fall_ticks += 1
	assert_bool(bool(slime.BabySlimeGrounded)).override_failure_message(
		"BabySlime should land on voxel terrain").is_true()
	var ground_y: float = float(slime.global_position.y) - SLIME_HALF_H
	# Owner follow point is 40*(slot+1)px = 1.25 units forward; start 0.4 units
	# behind it so the hop target is reached on the same flat ground patch.
	var start := Vector3(player.global_position.x,
		ground_y + SLIME_HALF_H, player.global_position.z - 1.25 + 0.4)
	slime.global_position = start
	# Tick 1: wantMove true, grounded hop -6 + gravity 0.4 = -5.6 px/tick.
	slime.StepTicksForTest(1)
	_close(float(slime.BabySlimeVelocityY), -5.6, "BabySlime hop impulse -6 + gravity 0.4", 0.01)
	assert_int(int(slime.BabySlimeHops)).is_equal(1)
	assert_str(str(slime.LastAiAction)).is_equal("BabySlimeHop")
	assert_bool(bool(slime.BabySlimeGrounded)).is_false()
	assert_bool(int(slime.CurrentSpriteFrame) >= 1 and int(slime.CurrentSpriteFrame) <= 7).is_true()
	assert_bool(slime.global_position.y > start.y).override_failure_message(
		"BabySlime jump tick should move upward").is_true()
	var hop_start_y: float = start.y
	# Air phase: no repeated hop impulse; land on voxel ground within ~30 ticks.
	var air_ticks := 1
	var landed := false
	while air_ticks < 80:
		slime.StepTicksForTest(1)
		air_ticks += 1
		if bool(slime.BabySlimeGrounded):
			landed = true
			break
		var vel_px = slime.ClassicVelocityPxForTest
		assert_bool(sqrt(vel_px.x * vel_px.x + vel_px.z * vel_px.z) <= 6.01).is_true()
		assert_bool(int(slime.CurrentSpriteFrame) >= 1 and int(slime.CurrentSpriteFrame) <= 7).is_true()
	assert_bool(landed).override_failure_message(
		"BabySlime should return to voxel ground (ticks=%d)" % air_ticks).is_true()
	assert_bool(air_ticks >= 15 and air_ticks <= 50).override_failure_message(
		"BabySlime hop airtime should be ~29 ticks, got %d" % air_ticks).is_true()
	assert_int(int(slime.BabySlimeHops)).override_failure_message(
		"Airborne ticks must not re-trigger jumps").is_equal(1)
	_close(float(slime.BabySlimeVelocityY), 0.0, "BabySlime landed velocity Y")
	assert_bool(absf(float(slime.global_position.y) - (ground_y + SLIME_HALF_H)) <= 0.55
		).override_failure_message(
		"BabySlime should land on the local voxel ground surface").is_true()
	assert_bool(float(slime.global_position.y) >= hop_start_y - 0.55).is_true()
	# Grounded frame set after landing is 0/5/6/7 only.
	assert_bool(int(slime.CurrentSpriteFrame) in [0, 5, 6, 7]).override_failure_message(
		"Grounded landing frame %d not in idle set" % int(slime.CurrentSpriteFrame)).is_true()

	# Chase + contact damage: dummy ahead, static 12-tick cooldown.
	var contact_pos := Vector3(player.global_position.x,
		ground_y + SLIME_HALF_H, player.global_position.z - 1.25)
	slime.global_position = contact_pos
	var dummy = _spawn_dummy(world,
		contact_pos + Vector3(0.0, -0.6 + 0.02, -0.40))
	await get_tree().physics_frame
	await get_tree().physics_frame
	slime.StepTicksForTest(1)
	assert_int(int(slime.HitsDealt)).override_failure_message(
		"BabySlime contact should hit chasing dummy").is_equal(1)
	assert_int(int(dummy.Health.CurrentHealth)).is_less(500000)
	var dealt: int = 500000 - int(dummy.Health.CurrentHealth)
	assert_bool(dealt >= 6 and dealt <= 10).override_failure_message(
		"BabySlime base damage should be ~8, got %d" % dealt).is_true()
	var anchor: Vector3 = slime.global_position
	for _i in range(11):
		slime.global_position = anchor
		slime.StepTicksForTest(1)
	assert_int(int(slime.HitsDealt)).override_failure_message(
		"BabySlime 12-tick static immunity should block ticks 2..12").is_equal(1)
	slime.global_position = anchor
	slime.StepTicksForTest(1)
	assert_int(int(slime.HitsDealt)).override_failure_message(
		"BabySlime should hit again 12 ticks after the first contact").is_equal(2)

	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_imp_staff_flyingimp_fireball_and_cooldowns() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	var origin: Vector3 = player.global_position + Vector3.UP * 0.95
	# Two aligned targets at 1.2 and 2.4 units forward from the minion.
	var d1_pos := origin + Vector3.FORWARD * 1.2 - Vector3.UP * 0.6
	var d2_pos := origin + Vector3.FORWARD * 2.4 - Vector3.UP * 0.6
	var d1 = _spawn_dummy(world, d1_pos)
	var d2 = _spawn_dummy(world, d2_pos)
	await get_tree().physics_frame
	await get_tree().physics_frame

	_select(player, "ImpStaff")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 36.0 / 60.0, "Imp Staff useTime 36 ticks")
	assert_int(int(player.CountInventoryItem("ImpStaff"))).is_equal(1)
	var imp = _find_minion("Imp")
	assert_object(imp).override_failure_message("Imp Staff should summon FlyingImp").is_not_null()
	if imp == null:
		await Helper.dispose_world(self, world)
		return
	imp.set_physics_process(false)
	imp.VanillaRandomRollOverrideForTest = 2
	assert_str(str(imp.AiProfile)).is_equal("RangedFireball")
	assert_int(int(imp.VanillaProjectileId)).is_equal(375)
	assert_str(str(imp.ActiveSpriteName)).is_equal("Projectile_375")
	assert_int(int(imp.MinionSlotCost)).is_equal(1)
	assert_int(int(imp.BaseDamage)).is_equal(17)
	assert_int(int(imp.ImpOrdinalForTest)).is_equal(1)
	imp.global_position = origin

	# Target present on tick 1 with ai1==0: fire immediately.
	imp.StepTicksForTest(1)
	assert_int(int(imp.RangedShotsFired)).is_equal(1)
	assert_str(str(imp.LastAiAction)).is_equal("ImpFireball")
	assert_int(int(imp.ImpCooldownTicks)).is_equal(1)
	assert_int(int(imp.CurrentSpriteFrame)).is_equal(4)
	var shots := _magic_shots("Minion_Imp")
	assert_int(shots.size()).is_equal(1)
	if shots.size() != 1:
		await Helper.dispose_world(self, world)
		return
	var shot = shots[0]
	shot.set_physics_process(false)
	assert_str(str(shot.SpriteName)).is_equal("Projectile_376")
	assert_int(int(shot.PierceRemaining)).is_equal(5)
	_close(float(shot.LifeSeconds), 5.0, "Imp fireball timeLeft 300 ticks")
	assert_bool(bool(shot.UsesStaticNPCImmunity)).is_true()
	_close(float(shot.StaticHitCooldownSeconds), 6.0 / 60.0, "Imp fireball static 6-tick immunity")
	assert_str(str(shot.HitBuffId)).is_equal("OnFire")
	assert_bool(float(shot.HitBuffSeconds) >= 3.0 and float(shot.HitBuffSeconds) <= 6.0).is_true()
	_close(float(shot.Velocity.length()), 11.0 * 2.0 * PX * 60.0,
		"Projectile 376 speed 22 px/tick", 0.02)
	_close(float(shot.Knockback), 2.0, "Imp fireball knockback 2")
	assert_bool(bool(shot.DieOnTerrain)).is_true()
	_close(float(shot.GravityScale), 0.0, "Projectile 376 has no gravity")
	# Let the fireball fly through both aligned dummies and apply OnFire.
	shot.set_physics_process(true)
	for _i in range(18):
		await get_tree().physics_frame
	assert_bool(int(d1.Health.CurrentHealth) < 500000).override_failure_message(
		"Imp fireball should damage first aligned dummy").is_true()
	assert_bool(int(d2.Health.CurrentHealth) < 500000).override_failure_message(
		"Imp fireball penetrate 5 should continue to second aligned dummy").is_true()
	assert_bool(bool(d1.HasDebuff("OnFire"))).override_failure_message(
		"Imp fireball should inflict On Fire!").is_true()
	var burn := float(d1.GetDebuffRemaining("OnFire"))
	assert_bool(burn >= 2.0 and burn <= 6.2).override_failure_message(
		"OnFire duration should be 3-6s, got %.2f" % burn).is_true()
	var hit_damage: int = 500000 - int(d1.Health.CurrentHealth)
	assert_bool(hit_damage >= 14 and hit_damage <= 20).override_failure_message(
		"Imp fireball base damage should be ~17, got %d" % hit_damage).is_true()
	await _clear_combat()

	# Hover spacing: >200px approach uses 40/41 easing toward 6 px/tick; <150px
	# retreats toward -4 px/tick using the same vanilla easing.
	imp = player.SpawnPlayerMinion("ImpStaff", 17)
	assert_object(imp).is_not_null()
	if imp == null:
		await Helper.dispose_world(self, world)
		return
	imp.set_physics_process(false)
	imp.VanillaRandomRollOverrideForTest = 2
	imp.global_position = origin
	var far_dummy = _spawn_dummy(world,
		origin + Vector3.FORWARD * 9.0 - Vector3.UP * 0.6)
	await get_tree().physics_frame
	await get_tree().physics_frame
	imp.StepTicksForTest(20)
	var vel = imp.ClassicVelocityPxForTest
	var approach_expected := 6.0 * (1.0 - pow(40.0 / 41.0, 20.0))
	_close(-float(vel.z), approach_expected,
		"Imp 6 px/tick approach with 40/41 easing after 20 ticks", 0.05)
	await _clear_combat()
	imp = player.SpawnPlayerMinion("ImpStaff", 17)
	imp.set_physics_process(false)
	imp.VanillaRandomRollOverrideForTest = 2
	imp.global_position = origin
	var close_dummy = _spawn_dummy(world,
		origin + Vector3.FORWARD * 3.125 - Vector3.UP * 0.6)
	await get_tree().physics_frame
	await get_tree().physics_frame
	imp.StepTicksForTest(20)
	vel = imp.ClassicVelocityPxForTest
	var retreat_expected := 4.0 * (1.0 - pow(40.0 / 41.0, 20.0))
	_close(float(vel.z), retreat_expected,
		"Imp -4 px/tick retreat with 40/41 easing after 20 ticks", 0.05)
	await _clear_combat()

	# Cooldown ai1: 1 -> >90 with +1/tick at override 2 (no Next(3)==0 bonus).
	imp = player.SpawnPlayerMinion("ImpStaff", 17)
	imp.set_physics_process(false)
	imp.VanillaRandomRollOverrideForTest = 2
	imp.global_position = origin
	var hover_dummy = _spawn_dummy(world,
		origin + Vector3.FORWARD * 5.0 - Vector3.UP * 0.6)
	await get_tree().physics_frame
	await get_tree().physics_frame
	imp.StepTicksForTest(1)
	assert_int(int(imp.RangedShotsFired)).is_equal(1)
	assert_int(int(imp.ImpCooldownTicks)).is_equal(1)
	imp.StepTicksForTest(89)
	assert_int(int(imp.ImpCooldownTicks)).override_failure_message(
		"Imp cooldown should reach 90 after 89 more ticks").is_equal(90)
	assert_int(int(imp.RangedShotsFired)).override_failure_message(
		"Imp must not fire at cooldown 90").is_equal(1)
	imp.StepTicksForTest(1)
	assert_int(int(imp.RangedShotsFired)).override_failure_message(
		"Imp fires on the tick ai1 resets above 90").is_equal(2)
	assert_int(int(imp.ImpCooldownTicks)).is_equal(1)

	# Idle follow sets ai1=80 every tick (then increments by 1 => 81 with override 2).
	hover_dummy.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	imp.StepTicksForTest(1)
	assert_int(int(imp.ImpCooldownTicks)).override_failure_message(
		"Idle Imp sets ai1=80 then increments").is_equal(81)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_optic_staff_twins_laser_charge_link_and_eviction() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	_select(player, "OpticStaff")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 36.0 / 60.0, "Optic Staff useTime 36 ticks")
	assert_int(int(player.CountInventoryItem("OpticStaff"))).is_equal(1)
	assert_int(int(player.ClassicSummonPairSpawnsForTest)).is_equal(1)
	var minions := _minions()
	assert_int(minions.size()).override_failure_message(
		"Optic Staff should spawn exactly 2 linked minions").is_equal(2)
	var retina = _find_minion("Retanimini")
	var spazma = _find_minion("Spazmamini")
	assert_object(retina).is_not_null()
	assert_object(spazma).is_not_null()
	if retina == null or spazma == null:
		await Helper.dispose_world(self, world)
		return
	retina.set_physics_process(false)
	spazma.set_physics_process(false)
	retina.VanillaRandomRollOverrideForTest = 2
	spazma.VanillaRandomRollOverrideForTest = 2
	assert_str(str(retina.AiProfile)).is_equal("RetinaLaser")
	assert_str(str(spazma.AiProfile)).is_equal("SpazmaCharge")
	assert_int(int(retina.VanillaProjectileId)).is_equal(387)
	assert_int(int(spazma.VanillaProjectileId)).is_equal(388)
	assert_str(str(retina.ActiveSpriteName)).is_equal("Projectile_387")
	assert_str(str(spazma.ActiveSpriteName)).is_equal("Projectile_388")
	assert_int(int(retina.MinionSlotCost)).is_equal(1)
	assert_int(int(spazma.MinionSlotCost)).is_equal(0)
	assert_int(int(retina.BaseDamage)).is_equal(24)
	assert_int(int(spazma.BaseDamage)).is_equal(24)
	var pair_id := int(retina.TwinPairId)
	assert_bool(pair_id != 0).is_true()
	assert_int(int(spazma.TwinPairId)).is_equal(pair_id)

	var origin: Vector3 = player.global_position + Vector3.UP * 0.95
	var target_center := origin + Vector3.FORWARD * 6.0
	var target = _spawn_dummy(world, target_center - Vector3.UP * 0.6)
	await get_tree().physics_frame
	await get_tree().physics_frame

	# Retinazer fires Projectile 389 laser immediately at ai1==0.
	retina.global_position = origin + Vector3.FORWARD * 1.0
	retina.StepTicksForTest(1)
	assert_int(int(retina.RangedShotsFired)).is_equal(1)
	assert_str(str(retina.LastAiAction)).is_equal("RetinaLaser")
	assert_int(int(retina.TwinCooldownTicks)).is_equal(1)
	var lasers: Array = []
	for node in get_tree().get_nodes_in_group("mini_retina_laser"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			lasers.append(node)
	assert_int(lasers.size()).is_equal(1)
	if lasers.size() != 1:
		await Helper.dispose_world(self, world)
		return
	var laser = lasers[0]
	laser.set_physics_process(false)
	assert_int(int(laser.ProjectileId)).is_equal(389)
	assert_int(int(laser.WidthPx)).is_equal(4)
	assert_int(int(laser.HeightPx)).is_equal(4)
	_close(float(laser.ScaleFactor), 1.2, "Projectile 389 scale 1.2")
	_close(float(laser.VanillaSpeedPxPerUpdate), 8.0, "Projectile 389 8 px/update")
	assert_int(int(laser.ExtraUpdates)).is_equal(2)
	_close(float(laser.SpeedPxPerTick), 24.0, "Projectile 389 24 px/tick", 0.01)
	_close(float(laser.VelocityWorldPerTick), 0.75, "Projectile 389 0.75 world/tick", 0.01)
	assert_int(int(laser.LifeTicks)).is_equal(300)
	assert_int(int(laser.Damage)).is_equal(27) # (int)(24 * 1.15)
	assert_int(int(laser.ElapsedUpdates)).is_equal(0)
	# Swept hit through a dummy center 1.2 units along the laser path.
	var laser_dir: Vector3 = laser.Velocity.normalized()
	var laser_dummy = _spawn_dummy(world,
		laser.global_position + laser_dir * 1.2 - Vector3.UP * 0.6)
	await get_tree().physics_frame
	await get_tree().physics_frame
	laser.StepTicksForTest(1)
	assert_int(int(laser.HitsRegistered)).override_failure_message(
		"Projectile 389 should hit dummy on its first 0.75-unit swept tick").is_equal(1)
	assert_bool(bool(laser.Finished)).override_failure_message(
		"Projectile 389 penetrate 1 should finish after hitting one target").is_true()
	assert_int(int(laser.ElapsedUpdates)).is_equal(3)
	_close(float(laser.CurrentOpacity), 3.0 * 15.0 / 255.0, "Projectile 389 alpha fade-in", 0.002)
	assert_bool(int(laser_dummy.Health.CurrentHealth) < 500000).is_true()
	var laser_damage: int = 500000 - int(laser_dummy.Health.CurrentHealth)
	assert_bool(laser_damage >= 22 and laser_damage <= 32).override_failure_message(
		"Retinazer laser damage should be ~27, got %d" % laser_damage).is_true()
	laser_dummy.queue_free()
	await get_tree().process_frame

	# Retinazer cooldown: ai1 1 -> >90 with +2/tick at override 2 fires on tick 45.
	retina.StepTicksForTest(44)
	assert_int(int(retina.TwinCooldownTicks)).is_equal(89)
	assert_int(int(retina.RangedShotsFired)).is_equal(1)
	retina.StepTicksForTest(1)
	assert_int(int(retina.TwinCooldownTicks)).is_equal(1)
	assert_int(int(retina.RangedShotsFired)).override_failure_message(
		"Retinazer should fire again when ai1 resets above 90").is_equal(2)

	# Spazmamini charge: trigger moves 8 px once, then 20 ticks at 16 px/tick.
	var charge_center := origin + Vector3.FORWARD * 3.0
	var charge_dummy = _spawn_dummy(world, charge_center - Vector3.UP * 0.6)
	await get_tree().physics_frame
	await get_tree().physics_frame
	spazma.global_position = origin + Vector3.FORWARD * 1.0
	spazma.StepTicksForTest(1)
	assert_int(int(spazma.TwinState)).is_equal(2)
	assert_int(int(spazma.SpazmaChargeTicksRemaining)).is_equal(20)
	assert_int(int(spazma.DashCount)).is_equal(1)
	assert_str(str(spazma.LastAiAction)).is_equal("SpazmaCharge")
	assert_int(int(spazma.TwinCooldownTicks)).is_equal(1)
	_close(float(spazma.ClassicVelocityPxForTest.length()), 8.0,
		"Spazma charge velocity 8 px/update", 0.05)
	var after_trigger: Vector3 = spazma.global_position
	spazma.StepTicksForTest(1)
	assert_int(int(spazma.SpazmaChargeTicksRemaining)).is_equal(19)
	assert_int(int(spazma.TwinState)).is_equal(2)
	assert_int(int(spazma.TwinCooldownTicks)).is_equal(3)
	_close(after_trigger.distance_to(spazma.global_position), 0.5,
		"Spazma charge moves 16 px/tick = 0.5 world", 0.01)
	spazma.StepTicksForTest(19)
	assert_int(int(spazma.SpazmaChargeTicksRemaining)).is_equal(0)
	assert_int(int(spazma.TwinState)).override_failure_message(
		"Spazma charge should end after 20 ticks").is_equal(0)
	assert_int(int(spazma.TwinCooldownTicks)).is_equal(1)
	assert_bool(int(charge_dummy.Health.CurrentHealth) < 500000).override_failure_message(
		"Spazma charge should contact-damage the dummy in its path").is_true()
	assert_int(int(spazma.HitsDealt)).is_greater_equal(1)
	# Post-charge cooldown >40 with +2/tick: 19 ticks -> 39, 20th resets and recharges.
	spazma.StepTicksForTest(19)
	assert_int(int(spazma.TwinCooldownTicks)).is_equal(39)
	assert_int(int(spazma.DashCount)).is_equal(1)
	spazma.StepTicksForTest(1)
	assert_int(int(spazma.DashCount)).override_failure_message(
		"Spazma should re-trigger once cooldown resets above 40").is_equal(2)
	assert_int(int(spazma.TwinState)).is_equal(2)

	# 388 dies when its linked 387 is gone.
	retina.queue_free()
	await get_tree().process_frame
	spazma.StepTicksForTest(1)
	assert_bool(bool(spazma.DespawnedByTwinLink)).override_failure_message(
		"Spazmamini must despawn when linked Retanimini is gone").is_true()
	await get_tree().process_frame
	assert_int(_minions().size()).is_equal(0)
	await _clear_combat()

	# At the base 3-slot cap, pair (1) + two slimes (1+1) fills all slots. Recasting
	# Optic Staff evicts the old twin pair (0-slot Spazmamini + linked Retanimini)
	# and spawns a fresh linked pair while keeping the slimes.
	player.ResetClassicStaffSpawnsForTest()
	player.ClearEquippedGear()
	_select(player, "OpticStaff")
	player.UseSelectedItem()
	await get_tree().process_frame
	var old_retina = _find_minion("Retanimini")
	var old_spazma = _find_minion("Spazmamini")
	assert_object(old_retina).is_not_null()
	assert_object(old_spazma).is_not_null()
	player.SpawnPlayerMinion("SlimeStaff", 8)
	player.SpawnPlayerMinion("SlimeStaff", 8)
	await get_tree().process_frame
	assert_int(_minions().size()).override_failure_message(
		"Pair + 2 slimes should be 4 minion nodes at 3 slots").is_equal(4)
	if old_retina != null and old_spazma != null:
		var old_pair_id := int(old_retina.TwinPairId)
		_select(player, "OpticStaff")
		player.UseSelectedItem()
		await get_tree().process_frame
		assert_int(int(player.ClassicSummonPairSpawnsForTest)).is_equal(2)
		assert_int(_minions().size()).override_failure_message(
			"Recasting Optic Staff at the cap should leave 2 slimes + one fresh pair").is_equal(4)
		var retina_count := 0
		var spazma_count := 0
		var slime_count := 0
		for m in _minions():
			match str(m.MinionKind):
				"Retanimini":
					retina_count += 1
				"Spazmamini":
					spazma_count += 1
				"BabySlime":
					slime_count += 1
		assert_int(retina_count).is_equal(1)
		assert_int(spazma_count).is_equal(1)
		assert_int(slime_count).is_equal(2)
		var new_retina = _find_minion("Retanimini")
		var new_spazma = _find_minion("Spazmamini")
		assert_object(new_retina).is_not_null()
		assert_object(new_spazma).is_not_null()
		if new_retina != null and new_spazma != null:
			assert_bool(int(new_retina.TwinPairId) != old_pair_id).is_true()
			assert_int(int(new_spazma.TwinPairId)).is_equal(int(new_retina.TwinPairId))
			assert_bool(is_instance_valid(old_retina)).is_false()
			assert_bool(is_instance_valid(old_spazma)).is_false()
	await _clear_combat()
	await Helper.dispose_world(self, world)
