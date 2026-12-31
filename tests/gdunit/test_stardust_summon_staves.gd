class_name TestStardustSummonStaves
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Stardust summon staves:
# - StardustCellStaff 3474: useTime 36, damage 60, KB2, summon slot1, Projectile 613
#   (4-frame 24x26 vertical sheet); 2000px owner-centred target scan; 400-800px dash
#   with 60-tick localAI cooldown; fires homing Projectile 614 at <=500px; 614
#   travels 14px/tick (counter-shot starts 20px/tick), applies StardustCellBleed
#   (buff 183) for 15s (20 DPS); Player.OnHit gives each cell with localAI cooldown
#   ready a 1/2 chance to fire 614 at the victim for damage/3 and sets 30-60 tick
#   localAI cooldown.
# - StardustDragonStaff 3531: useTime 36, damage 40, KB2, summon slot1, Projectile
#   625/626/627/628 chain; first cast 4 segments, later casts insert 626+627 before
#   the 628 tail; scale 1 + 0.01*(segments-1) capped +50%; damage multiplier
#   1 + clamp((scale-1)*100, 0, 50)*0.23; shared 7-tick local NPC immunity.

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
	player.ResetStardustSummonsForTest()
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
	assert_object(dummy).override_failure_message("Failed to spawn Stardust summon dummy").is_not_null()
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

func _sprite_counts(node: Node) -> Dictionary:
	var counts := {}
	for child in node.get_children():
		var sname = child.get("SpriteName")
		if sname != null and str(sname) != "":
			var key := str(sname)
			counts[key] = int(counts.get(key, 0)) + 1
	return counts

func _close(actual: float, expected: float, message: String, epsilon: float = 0.002) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func test_stardust_cell_staff_dash_shot_and_bleed() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	for sprite_id in [613, 614, 625, 626, 627, 628]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing Stardust summon sprite Projectile_%d.png" % sprite_id).is_true()

	# Dummy 16 units (512px) away triggers the 400-800px dash, then the <=500px shot.
	var dummy = _spawn_dummy(world, player.global_position + Vector3(-16.0, 1.0, 0.0))
	var hp_before := int(dummy.Health.CurrentHealth) if dummy != null else 0
	_select(player, "StardustCellStaff")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 36.0 / 60.0, "Stardust Cell Staff useTime 36 ticks")
	assert_int(int(player.Mana)).is_equal(500)
	var minions := get_tree().get_nodes_in_group("summon_minion")
	assert_int(minions.size()).is_equal(1)
	var cell = minions[0] if minions.size() == 1 else null
	if cell != null:
		assert_str(str(cell.MinionKind)).is_equal("StardustCell")
		assert_str(str(cell.AiProfile)).is_equal("RangedDashCell")
		assert_str(str(cell.ActiveSpriteName)).is_equal("Projectile_613")
		assert_int(int(cell.BaseDamage)).is_equal(60)
		var sprite = cell.get_node_or_null("StardustCellMinionSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal("Projectile_613")
			assert_int(int(sprite.TotalFrames)).is_equal(4)

	var shot = null
	for _i in range(240):
		await get_tree().physics_frame
		var shots := _projectiles_for("StardustCellShot")
		if shots.size() > 0:
			shot = shots[0]
			break
	assert_bool(cell != null and int(cell.DashCount) >= 1).override_failure_message(
		"Stardust Cell should dash at a 400-800px target").is_true()
	assert_bool(cell != null and int(cell.RangedShotsFired) >= 1).override_failure_message(
		"Stardust Cell should fire Projectile 614").is_true()
	assert_object(shot).override_failure_message(
		"Stardust Cell did not spawn a StardustCellShot projectile").is_not_null()
	if shot != null:
		assert_str(str(shot.SpriteName)).is_equal("Projectile_614")
		assert_int(int(shot.SpriteFrames)).is_equal(4)
		assert_int(int(shot.Damage)).is_equal(60)
		assert_float(float(shot.LifeSeconds)).is_equal_approx(5.0, 0.001)
		assert_float(float(shot.HomingRange)).is_equal_approx(62.5, 0.002)
		assert_float(float(shot.HomingSpeed)).is_equal_approx(26.25, 0.01)
		assert_float(float(shot.HitBuffSeconds)).is_equal_approx(15.0, 0.001)
		assert_str(str(shot.HitBuffId)).is_equal("StardustCellBleed")
		assert_float(shot.Velocity.length()).is_between(24.0, 27.0)

	var hit := false
	for _i in range(180):
		await get_tree().physics_frame
		if dummy != null and int(dummy.Health.CurrentHealth) < hp_before \
				and bool(dummy.HasDebuff("StardustCellBleed")):
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"Projectile 614 should damage dummy and apply StardustCellBleed").is_true()
	if dummy != null:
		var remaining := float(dummy.GetDebuffRemaining("StardustCellBleed"))
		assert_float(remaining).is_between(14.0, 15.0)
		var hp_tick := int(dummy.Health.CurrentHealth)
		dummy.AdvanceDebuffsForTest(1.0)
		assert_int(int(dummy.Health.CurrentHealth)).override_failure_message(
			"StardustCellBleed buff 183 should deal 20 DPS").is_equal(hp_tick - 20)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_stardust_cell_counter_shot_on_player_hit() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	_select(player, "StardustCellStaff")
	player.UseSelectedItem()
	var minions := get_tree().get_nodes_in_group("summon_minion")
	assert_int(minions.size()).is_equal(1)
	var cell = minions[0] if minions.size() == 1 else null
	assert_object(cell).is_not_null()
	if cell == null:
		await Helper.dispose_world(self, world)
		return
	var dummy = _spawn_dummy(world, player.global_position + Vector3(5.0, 1.0, 0.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	cell.StardustCellCounterRollForTest = 0
	player.ResetStardustSummonsForTest()
	var shots_before := int(cell.StardustCellCounterShotsFired)
	var hp_before := int(dummy.Health.CurrentHealth) if dummy != null else 0

	# Simulate a melee player hit through Entity.TakeDamage -> Player.OnHit hook.
	if dummy != null:
		dummy.TakeDamage(10, Vector3.RIGHT, 0.0, 0)
	var counter_shots := _projectiles_for("StardustCellShot")
	assert_int(int(player.StardustCellCounterShotsForTest)).is_equal(1)
	assert_int(int(cell.StardustCellCounterShotsFired)).is_equal(shots_before + 1)
	assert_float(float(cell.StardustCellCounterCooldown)).is_between(0.45, 1.0)
	assert_int(counter_shots.size()).is_greater_equal(1)
	var counter = counter_shots[counter_shots.size() - 1] if counter_shots.size() > 0 else null
	if counter != null:
		assert_str(str(counter.SpriteName)).is_equal("Projectile_614")
		assert_int(int(counter.Damage)).is_equal(20)
		assert_float(float(counter.Knockback)).is_equal_approx(0.0, 0.001)
		assert_float(counter.Velocity.length()).is_equal_approx(37.5, 0.05)
		assert_float(float(counter.HitBuffSeconds)).is_equal_approx(15.0, 0.001)

	# A failed 1/2 roll fires nothing; successful roll on cooldown reset fires again.
	cell.ResetStardustCooldownsForTest()
	cell.StardustCellCounterRollForTest = 1
	var before_fail := int(cell.StardustCellCounterShotsFired)
	assert_bool(cell.TryStardustCellCounterShot(dummy)).is_false()
	assert_int(int(cell.StardustCellCounterShotsFired)).is_equal(before_fail)
	cell.StardustCellCounterRollForTest = 0
	assert_bool(cell.TryStardustCellCounterShot(dummy)).is_true()
	assert_int(int(cell.StardustCellCounterShotsFired)).is_equal(before_fail + 1)

	var hit := false
	for _i in range(120):
		await get_tree().physics_frame
		if dummy != null and int(dummy.Health.CurrentHealth) < hp_before \
				and bool(dummy.HasDebuff("StardustCellBleed")):
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"Counter-shot Projectile 614 should hit dummy, deal damage and apply StardustCellBleed").is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_stardust_dragon_staff_chain_extension_and_damage() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	# First cast spawns Projectiles 625,626,627,628 (4 segments, 1 minion slot).
	_select(player, "StardustDragonStaff")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 36.0 / 60.0, "Stardust Dragon Staff useTime 36 ticks")
	assert_int(int(player.Mana)).is_equal(500)
	var minions := get_tree().get_nodes_in_group("summon_minion")
	assert_int(minions.size()).is_equal(1)
	var dragon = minions[0] if minions.size() == 1 else null
	assert_object(dragon).is_not_null()
	if dragon == null:
		await Helper.dispose_world(self, world)
		return
	assert_str(str(dragon.MinionKind)).is_equal("StardustDragon")
	assert_str(str(dragon.AiProfile)).is_equal("ChainDragon")
	assert_str(str(dragon.ActiveSpriteName)).is_equal("Projectile_625")
	assert_int(int(dragon.BaseDamage)).is_equal(40)
	assert_int(int(dragon.StardustDragonSegmentCount)).is_equal(4)
	assert_float(float(dragon.StardustDragonScale)).is_equal_approx(1.03, 0.0005)
	assert_int(int(dragon.StardustDragonScaledDamage)).is_equal(67)
	var counts4 := _sprite_counts(dragon)
	assert_int(int(counts4.get("Projectile_625", 0))).is_equal(1)
	assert_int(int(counts4.get("Projectile_626", 0))).is_equal(1)
	assert_int(int(counts4.get("Projectile_627", 0))).is_equal(1)
	assert_int(int(counts4.get("Projectile_628", 0))).is_equal(1)

	# Second cast extends the same dragon by 626+627 before tail; still one minion.
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 36.0 / 60.0, "Stardust Dragon Staff second cast useTime 36 ticks")
	var minions_after := get_tree().get_nodes_in_group("summon_minion")
	assert_int(minions_after.size()).is_equal(1)
	assert_object(minions_after[0]).is_same(dragon)
	assert_int(int(dragon.StardustDragonSegmentCount)).is_equal(6)
	assert_float(float(dragon.StardustDragonScale)).is_equal_approx(1.05, 0.0005)
	# float32 truncation of 40 * (1 + 4.999995 * 0.23) = 85.99995 -> 85 (vanilla int cast).
	assert_int(int(dragon.StardustDragonScaledDamage)).is_equal(85)
	var counts6 := _sprite_counts(dragon)
	assert_int(int(counts6.get("Projectile_625", 0))).is_equal(1)
	assert_int(int(counts6.get("Projectile_626", 0))).is_equal(2)
	assert_int(int(counts6.get("Projectile_627", 0))).is_equal(2)
	assert_int(int(counts6.get("Projectile_628", 0))).is_equal(1)

	# Spawn a target close to the dragon; head chases, segments hit with shared
	# 7-tick local immunity and scaled damage.
	var dummy = _spawn_dummy(world, player.global_position + Vector3(4.0, 1.0, 0.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hit := false
	for _i in range(240):
		await get_tree().physics_frame
		if int(dragon.HitsDealt) >= 1 and dummy != null \
				and int(dummy.Health.CurrentHealth) < 500000:
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"Stardust Dragon should chase dummy and land a segment hit").is_true()
	assert_int(int(dragon.LastAttackDamage)).is_equal(85)
	assert_str(str(dragon.CurrentTargetTypeId)).is_not_equal("")

	var spacing := 16.0 * 0.03125 * float(dragon.StardustDragonScale)
	for i in range(1, int(dragon.StardustDragonSegmentCount)):
		var prev: Vector3 = dragon.GetStardustDragonSegmentPositionForTest(i - 1)
		var cur: Vector3 = dragon.GetStardustDragonSegmentPositionForTest(i)
		_close(prev.distance_to(cur), spacing, "Dragon segment %d spacing" % i, 0.01)
	await _clear_combat()
	await Helper.dispose_world(self, world)
