class_name TestFrostHydraAbigail
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2:
# - Staff of the Frost Hydra 1572: useTime 30, damage 100, KB 7.5, sentry=true;
#   Projectile 308 (projFrames 10, 188x78 vertical sheet), 120-tick initial delay
#   then 60-tick interval, 1000px targeting range, fires Projectile 309 ice blast
#   at 9px/tick with extraUpdates=3 (36px/tick), penetrate 3, local immunity 10
#   ticks, Frostburn (324) 300 ticks (5s).
# - Abigail's Flower 5114: useTime 36, damage 6, KB 2, slot1 per cast gem (970);
#   visible Projectile 963 4x13 grid, column 0 ghost frames (13 frames); 2000px
#   owner-centred target scan; damage = highest cast damage * (1 + (gems-1)*0.55
#   classic / 1.3 hardmode); speed 6 + 1.4*(gems-1) px/tick far, 4 + 1.4*(gems-1)
#   near; <=50px attack state max(5, 40-4*(gems-1)) ticks; 20-tick local immunity.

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
	assert_object(dummy).override_failure_message("Failed to spawn Frost Hydra/Abigail dummy").is_not_null()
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

func test_frost_hydra_sentry_fires_ice_blast_and_frostburn() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	for sprite_id in [308, 963]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing Frost Hydra/Abigail sprite Projectile_%d.png" % sprite_id).is_true()

	_select(player, "StaffoftheFrostHydra")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 30.0 / 60.0, "Frost Hydra Staff useTime 30 ticks")
	assert_int(int(player.Mana)).is_equal(500)
	var sentries := get_tree().get_nodes_in_group("player_sentry")
	assert_int(sentries.size()).is_equal(1)
	var sentry = sentries[0] if sentries.size() == 1 else null
	assert_object(sentry).is_not_null()
	if sentry == null:
		await Helper.dispose_world(self, world)
		return
	assert_str(str(sentry.SentryKind)).is_equal("FrostHydra")
	assert_str(str(sentry.ItemId)).is_equal("StaffoftheFrostHydra")
	assert_str(str(sentry.name)).is_equal("FrostHydraSentry")
	assert_int(int(sentry.BaseDamage)).is_equal(100)
	var sprite = sentry.get_node_or_null("SentrySprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("Projectile_308")
		assert_int(int(sprite.TotalFrames)).is_equal(10)

	var dummy = _spawn_dummy(world, sentry.global_position + Vector3(10.0, 0.0, 0.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	var attacked := false
	for _i in range(260):
		await get_tree().physics_frame
		if int(sentry.AttacksPerformed) >= 1:
			attacked = true
			break
	assert_bool(attacked).override_failure_message(
		"Frost Hydra sentry should fire after its 120-tick initial delay").is_true()
	sentry.set_physics_process(false)
	var blasts := _projectiles_for("FrostHydraBlast")
	assert_int(blasts.size()).is_equal(1)
	var blast = blasts[0] if blasts.size() == 1 else null
	assert_object(blast).is_not_null()
	if blast != null:
		assert_str(str(blast.name)).is_equal("FrostHydraBlast")
		assert_int(int(blast.Damage)).is_equal(100)
		assert_int(int(blast.PierceRemaining)).is_equal(3)
		assert_bool(bool(blast.UsesLocalNPCImmunity)).is_true()
		assert_float(float(blast.LocalHitCooldownSeconds)).is_equal_approx(10.0 / 60.0, 0.001)
		assert_str(str(blast.HitBuffId)).is_equal("Frostburn")
		assert_float(float(blast.HitBuffSeconds)).is_equal_approx(5.0, 0.001)
		assert_float(blast.Velocity.length()).is_equal_approx(67.5, 0.1)
		assert_float(float(blast.LifeSeconds)).is_equal_approx(1.5, 0.001)
		assert_bool(bool(blast.DieOnTerrain)).is_true()

	var hit := false
	for _i in range(180):
		await get_tree().physics_frame
		if dummy != null and int(dummy.Health.CurrentHealth) < 500000 \
				and bool(dummy.HasDebuff("Frostburn")):
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"Frost Hydra Projectile 309 should damage dummy and apply Frostburn 5s").is_true()
	if dummy != null:
		var remaining := float(dummy.GetDebuffRemaining("Frostburn"))
		assert_float(remaining).is_between(4.0, 5.0)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_abigails_flower_stacks_scaling_and_attack() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	_select(player, "AbigailsFlower")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 36.0 / 60.0, "Abigail's Flower useTime 36 ticks")
	assert_int(int(player.Mana)).is_equal(500)
	var minions := get_tree().get_nodes_in_group("summon_minion")
	assert_int(minions.size()).is_equal(1)
	var abigail = minions[0] if minions.size() == 1 else null
	assert_object(abigail).is_not_null()
	if abigail == null:
		await Helper.dispose_world(self, world)
		return
	assert_str(str(abigail.MinionKind)).is_equal("Abigail")
	assert_str(str(abigail.AiProfile)).is_equal("AbigailChaseAttack")
	assert_str(str(abigail.ActiveSpriteName)).is_equal("Projectile_963")
	assert_int(int(abigail.BaseDamage)).is_equal(6)
	assert_int(int(abigail.AbigailStacks)).is_equal(1)
	assert_int(int(abigail.MinionSlotCost)).is_equal(1)
	assert_int(int(abigail.AbigailScaledDamage)).is_equal(6)
	var sprite = abigail.get_node_or_null("AbigailMinionSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("Projectile_963")
		assert_int(int(sprite.TotalFrames)).is_equal(13)
		assert_int(int(sprite.SheetColumns)).is_equal(4)
		assert_int(int(sprite.SheetRows)).is_equal(13)
		assert_bool(bool(sprite.ColumnMajorFrames)).is_true()

	# Second and third casts add hidden 970 gems on the same Abigail and consume slots.
	for stack in range(2, 4):
		player.ResetUseCooldownForTest()
		player.UseSelectedItem()
		_close(float(player.GetUseCooldownForTest()), 36.0 / 60.0,
			"Abigail's Flower cast %d useTime 36 ticks" % stack)
		assert_int(get_tree().get_nodes_in_group("summon_minion").size()).is_equal(1)
		assert_int(int(abigail.AbigailStacks)).is_equal(stack)
		assert_int(int(abigail.MinionSlotCost)).is_equal(stack)
	assert_int(int(abigail.AbigailScaledDamage)).is_equal(12)
	world.SetHardmodeForTest(true)
	await get_tree().process_frame
	assert_int(int(abigail.AbigailScaledDamage)).override_failure_message(
		"Abigail hardmode damage scaling 1 + 2 * 1.3 on 6 base should truncate to 21").is_equal(21)
	world.SetHardmodeForTest(false)
	await get_tree().process_frame
	assert_int(int(abigail.AbigailScaledDamage)).is_equal(12)

	# At default 3-slot cap with only Abigail, a 4th cast cannot add a gem.
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(int(abigail.AbigailStacks)).is_equal(3)
	assert_int(int(abigail.MinionSlotCost)).is_equal(3)

	var dummy = _spawn_dummy(world, player.global_position + Vector3(-3.2, 1.0, 0.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hit := false
	for _i in range(180):
		await get_tree().physics_frame
		if int(abigail.HitsDealt) >= 2 and dummy != null \
				and int(dummy.Health.CurrentHealth) < 500000:
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"Abigail should chase dummy and land repeated 20-tick local immunity hits").is_true()
	assert_int(int(abigail.LastAttackDamage)).is_equal(12)
	assert_bool(str(abigail.LastAiAction) in ["AbigailHit", "AbigailAttack"]).is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)
