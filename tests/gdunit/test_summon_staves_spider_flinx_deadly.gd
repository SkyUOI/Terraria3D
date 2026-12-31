class_name TestSummonStavesSpiderFlinxDeadly
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 summon/sentry staves:
# - SpiderStaff 2551: useTime 36, damage 26, KB3, summon slot1; cycles Projectiles
#   390/391/392 (11-frame sheets); static 15-tick immunity; Venom 2-4s on hit.
# - QueenSpiderStaff 2366: sentry, useTime 30; Projectile 377 initial delay 120 ticks
#   then 60-tick interval, range 1000px; fires Projectile 378 (speed 9px/tick, life
#   60 ticks, bounce 0.5, no direct damage) which on death spawns 2-4 Projectile 379
#   (frames 4, life 300 ticks, pierce1, homing/chasing, bounce 0.6, Venom 2-4s).
# - FlinxStaff 5069: useTime 36, damage 8, KB2, Projectile 951 (12-frame sheet),
#   static 10-tick immunity, chase melee.
# - DeadlySphereStaff 3249: useTime 36, damage 55, KB2, Projectile 533 (21-frame
#   sheet), local 12-tick immunity, charge melee within 1500px.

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
	for group_name in ["magic_projectile", "magic_hazard", "summon_minion", "player_sentry",
			"moon_event_enemy", "enemy", "dropped_item"]:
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
	assert_object(dummy).override_failure_message("Failed to spawn summon staff dummy").is_not_null()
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

func _projectiles_for(item_id: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.SourceItemId) == item_id:
			out.append(node)
	return out

func _close(actual: float, expected: float, message: String, epsilon: float = 0.002) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func test_spider_staff_cycles_sprites_and_applies_venom() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	for sprite_id in [377, 378, 379, 390, 391, 392, 533, 951]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing summon staff projectile sprite Projectile_%d.png" % sprite_id).is_true()

	# Cycle Projectiles 390/391/392 across spider summons; useTime 36 ticks, 26 damage.
	player.ResetSummonStavesForTest()
	for i in range(3):
		await _clear_combat()
		_select(player, "SpiderStaff")
		player.UseSelectedItem()
		_close(float(player.GetUseCooldownForTest()), 36.0 / 60.0, "Spider Staff useTime 36 ticks")
		assert_int(int(player.Mana)).is_equal(500)
		var minions := get_tree().get_nodes_in_group("summon_minion")
		assert_int(minions.size()).is_equal(1)
		if minions.size() == 1:
			var m = minions[0]
			assert_str(str(m.MinionKind)).is_equal("Spider")
			assert_str(str(m.AiProfile)).is_equal("VenomChase")
			assert_str(str(m.ActiveSpriteName)).override_failure_message(
				"Spider Staff variant %d should use Projectile_%d" % [i, 390 + i]).is_equal(
					"Projectile_%d" % (390 + i))
			assert_int(int(m.BaseDamage)).is_equal(26)
	await _clear_combat()

	# Contact hit applies Venom for 2-4s and uses SpiderLunge action.
	player.ClearWeaponHitImmunityForTest()
	player.ResetSummonStavesForTest()
	var dummy = _spawn_dummy(world, player.global_position + Vector3(0.0, 1.0, -3.2))
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "SpiderStaff")
	player.UseSelectedItem()
	var minions := get_tree().get_nodes_in_group("summon_minion")
	assert_int(minions.size()).is_equal(1)
	var spider = minions[0] if minions.size() == 1 else null
	var hit := false
	for _i in range(150):
		await get_tree().physics_frame
		if spider != null and int(spider.HitsDealt) >= 1 and dummy != null and bool(dummy.HasDebuff("Venom")):
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"Spider minion should hit dummy and apply Venom").is_true()
	if spider != null:
		assert_str(str(spider.LastAiAction)).is_equal("SpiderLunge")
		assert_int(int(spider.HitsDealt)).is_greater_equal(1)
	if dummy != null:
		assert_bool(bool(dummy.HasDebuff("Venom"))).is_true()
		var remaining := float(dummy.GetDebuffRemaining("Venom"))
		assert_float(remaining).override_failure_message(
			"Spider Venom duration should be 2-4s, got %.3f" % remaining).is_between(1.5, 4.0)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_flinx_and_deadly_sphere_staff_chase_melee() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	# Flinx Staff: 8 damage, 36-tick useTime, 12-frame Projectile 951, repeat 10-tick hits.
	player.ClearWeaponHitImmunityForTest()
	var dummy = _spawn_dummy(world, player.global_position + Vector3(0.0, 1.0, -3.2))
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "FlinxStaff")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 36.0 / 60.0, "Flinx Staff useTime 36 ticks")
	assert_int(int(player.Mana)).is_equal(500)
	var minions := get_tree().get_nodes_in_group("summon_minion")
	assert_int(minions.size()).is_equal(1)
	var flinx = minions[0] if minions.size() == 1 else null
	if flinx != null:
		assert_str(str(flinx.MinionKind)).is_equal("Flinx")
		assert_str(str(flinx.AiProfile)).is_equal("BounceMelee")
		assert_str(str(flinx.ActiveSpriteName)).is_equal("Projectile_951")
		assert_int(int(flinx.BaseDamage)).is_equal(8)
	var flinx_hits := false
	for _i in range(180):
		await get_tree().physics_frame
		if flinx != null and int(flinx.HitsDealt) >= 2:
			flinx_hits = true
			break
	assert_bool(flinx_hits).override_failure_message(
		"Flinx minion should land repeated 10-tick immunity hits").is_true()
	if flinx != null:
		assert_str(str(flinx.LastAiAction)).is_equal("FlinxBounce")
	await _clear_combat()

	# Deadly Sphere Staff: 55 damage, 36-tick useTime, 21-frame Projectile 533,
	# charge action with 12-tick local immunity hits.
	player.ClearWeaponHitImmunityForTest()
	var dummy2 = _spawn_dummy(world, player.global_position + Vector3(0.0, 1.0, -3.2))
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "DeadlySphereStaff")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 36.0 / 60.0, "Deadly Sphere Staff useTime 36 ticks")
	assert_int(int(player.Mana)).is_equal(500)
	var minions2 := get_tree().get_nodes_in_group("summon_minion")
	assert_int(minions2.size()).is_equal(1)
	var sphere = minions2[0] if minions2.size() == 1 else null
	if sphere != null:
		assert_str(str(sphere.MinionKind)).is_equal("DeadlySphere")
		assert_str(str(sphere.AiProfile)).is_equal("ChargeMelee")
		assert_str(str(sphere.ActiveSpriteName)).is_equal("Projectile_533")
		assert_int(int(sphere.BaseDamage)).is_equal(55)
	var sphere_hits := false
	for _i in range(180):
		await get_tree().physics_frame
		if sphere != null and int(sphere.HitsDealt) >= 2:
			sphere_hits = true
			break
	assert_bool(sphere_hits).override_failure_message(
		"Deadly Sphere minion should land repeated charge hits").is_true()
	if sphere != null:
		assert_str(str(sphere.LastAiAction)).is_equal("DeadlySphereCharge")
		assert_int(int(sphere.DashCount)).is_greater_equal(1)
	if dummy2 != null:
		assert_int(int(dummy2.Health.CurrentHealth)).is_less(500000)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_queen_spider_sentry_egg_spiderlings_and_venom() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	_select(player, "QueenSpiderStaff")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 30.0 / 60.0, "Queen Spider Staff useTime 30 ticks")
	assert_int(int(player.Mana)).is_equal(500)
	var sentries := get_tree().get_nodes_in_group("player_sentry")
	assert_int(sentries.size()).is_equal(1)
	var sentry = sentries[0] if sentries.size() == 1 else null
	if sentry != null:
		assert_str(str(sentry.SentryKind)).is_equal("QueenSpider")
		assert_str(str(sentry.ItemId)).is_equal("QueenSpiderStaff")
		assert_str(str(sentry.name)).is_equal("QueenSpiderSentry")
		assert_int(int(sentry.BaseDamage)).is_equal(26)
		var sprite = sentry.get_node_or_null("SentrySprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal("Projectile_377")
			assert_int(int(sprite.TotalFrames)).is_equal(9)

	# Place a dummy in range; initial attack comes after the 120-tick (2s) delay.
	var dummy = _spawn_dummy(world, sentry.global_position + Vector3(3.0, 0.0, 0.0)) if sentry != null else null
	await get_tree().physics_frame
	await get_tree().physics_frame
	var attacked := false
	for _i in range(260):
		await get_tree().physics_frame
		if sentry != null and int(sentry.AttacksPerformed) >= 1:
			attacked = true
			break
	assert_bool(attacked).override_failure_message(
		"Queen Spider sentry should fire an egg after 120-tick initial delay").is_true()
	if sentry != null:
		sentry.set_physics_process(false)
	var eggs := _projectiles_for("QueenSpiderEgg")
	assert_int(eggs.size()).is_equal(1)
	var egg = eggs[0] if eggs.size() == 1 else null
	if egg != null:
		assert_str(str(egg.SpriteName)).is_equal("Projectile_378")
		assert_int(int(egg.Damage)).is_equal(26)
		_close(egg.Velocity.length(), 9.0 * 1.875, "Queen Spider egg speed 9 px/tick")
		_close(float(egg.LifeSeconds), 1.0, "Queen Spider egg timeLeft 60 ticks", 0.001)
		assert_bool(bool(egg.IgnoreEntityHits)).is_false()
		assert_bool(bool(egg.KillOnEntityContact)).is_true()
		assert_bool(bool(egg.BounceOnTerrain)).is_true()
		assert_int(int(egg.MaxTerrainBounces)).is_equal(-1)
		assert_float(float(egg.TerrainBounceDamping)).is_equal_approx(0.5, 0.001)
		_close(float(egg.GravityScale), 0.2 * (0.5 / 16.0) * 3600.0 / 9.8, "Egg gravity 0.2", 0.005)
		_close(float(egg.GravityDelaySeconds), 5.0 / 60.0, "Egg gravity after 5 ticks", 0.001)
		assert_float(float(egg.Knockback)).is_equal_approx(7.5, 0.001)
		assert_int(int(egg.PierceRemaining)).is_equal(9999)

	# Projectile 378 cannot deal damage; hostile contact kills it and spawns 2-4
	# Projectile 379 spiderlings with Venom 2-4s (vanilla Damage_CanDealDamage
	# excludes 378; AI_014 kills it on NPC overlap).
	var hp_before := int(dummy.Health.CurrentHealth) if dummy != null else 0
	var spiderling_total := 0
	for _i in range(90):
		await get_tree().physics_frame
		spiderling_total = int(player.QueenSpiderlingsSpawnedForTest)
		if spiderling_total >= 2:
			break
	assert_bool(spiderling_total >= 2 and spiderling_total <= 4).override_failure_message(
		"Queen Spider egg should hit dummy and spawn 2-4 spiderlings, got %d" % spiderling_total).is_true()
	if dummy != null:
		assert_int(int(dummy.Health.CurrentHealth)).override_failure_message(
			"Projectile 378 egg must not deal direct damage on contact").is_equal(hp_before)
	var spiderlings := _projectiles_for("QueenSpiderling")
	assert_int(spiderlings.size()).is_equal(spiderling_total)
	for s in spiderlings:
		assert_str(str(s.SpriteName)).is_equal("Projectile_379")
		assert_int(int(s.SpriteFrames)).is_equal(4)
		assert_int(int(s.Damage)).is_equal(26)
		assert_int(int(s.PierceRemaining)).is_equal(1)
		_close(float(s.LifeSeconds), 5.0, "Spiderling timeLeft 300 ticks")
		_close(float(s.HomingRange), 62.5, "Spiderling 2000px target range")
		_close(float(s.HomingSpeed), 9.375, "Spiderling 5 px/tick speed")
		assert_bool(bool(s.BounceOnTerrain)).is_true()
		assert_float(float(s.TerrainBounceDamping)).is_equal_approx(0.6, 0.001)
		assert_str(str(s.HitBuffId)).is_equal("Venom")
		assert_float(float(s.HitBuffSeconds)).is_between(2.0, 4.0)
		assert_float(float(s.Knockback)).is_equal_approx(7.5, 0.001)
	var hit := false
	for _i in range(180):
		await get_tree().physics_frame
		if dummy != null and int(dummy.Health.CurrentHealth) < hp_before and bool(dummy.HasDebuff("Venom")):
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"Spiderling should reach dummy, deal damage and apply Venom").is_true()
	if dummy != null:
		var remaining := float(dummy.GetDebuffRemaining("Venom"))
		assert_float(remaining).is_between(1.5, 4.0)
	await _clear_combat()
	await Helper.dispose_world(self, world)
