class_name TestSummonFinchFrogTiger
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 summon staffs:
# - BabyBirdStaff 4281 (Finch): useTime 36, damage 7, KB4, slot1; Projectile 759
#   (projFrames 5, 30x24 vertical sheet), 800px scan, 15-tick local immunity,
#   6 px/tick approach / 8 px/tick near-target chase.
# - VampireFrogStaff 4273: useTime 36, damage 11, KB5, slot1; Projectile 758
#   (projFrames 24, 136x54 vertical sheet), 800px scan, 6 px/tick chase,
#   10-tick static NPC immunity (idStaticNPCHitCooldown 10).
# - StormTigerStaff 4607 (Desert Tiger): useTime 36, damage 41, KB2.5, slot1 per
#   cast gem; rank1 Projectile 833 (1-3 gems, 10 frames 54x36), rank2 Projectile
#   834 (4-6 gems, 12 frames 64x44), rank3 Projectile 835 (7+ gems, 12 frames
#   64x44); 800px scan, 10-tick local immunity, damage * (1 + 0.4*(gems-1)),
#   pounce every 360/300/240 ticks at enemies in 1600x800 owner rect for
#   damage * (1.5 + 0.4*(gems-1)), up to gems+1 targets.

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
	assert_object(dummy).override_failure_message("Failed to spawn summon batch dummy").is_not_null()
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

func _visible_sprite_names(node: Node) -> Array:
	var out: Array = []
	for child in node.get_children():
		var sname = child.get("SpriteName")
		if sname != null and str(sname) != "" and child.visible:
			out.append(str(sname))
	return out

func test_finch_staff_summon_and_peck() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	for sprite_id in [758, 759, 833, 834, 835]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing summon batch sprite Projectile_%d.png" % sprite_id).is_true()

	var dummy = _spawn_dummy(world, player.global_position + Vector3(-3.2, 1.0, 0.0))
	_select(player, "BabyBirdStaff")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 36.0 / 60.0, "Finch Staff useTime 36 ticks")
	assert_int(int(player.Mana)).is_equal(500)
	var minions := get_tree().get_nodes_in_group("summon_minion")
	assert_int(minions.size()).is_equal(1)
	var finch = minions[0] if minions.size() == 1 else null
	assert_object(finch).is_not_null()
	if finch == null:
		await Helper.dispose_world(self, world)
		return
	assert_str(str(finch.MinionKind)).is_equal("Finch")
	assert_str(str(finch.AiProfile)).is_equal("BirdPeck")
	assert_str(str(finch.ActiveSpriteName)).is_equal("Projectile_759")
	assert_int(int(finch.BaseDamage)).is_equal(7)
	var sprite = finch.get_node_or_null("FinchMinionSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("Projectile_759")
		assert_int(int(sprite.TotalFrames)).is_equal(5)

	var hit := false
	for _i in range(180):
		await get_tree().physics_frame
		if int(finch.HitsDealt) >= 2 and dummy != null \
				and int(dummy.Health.CurrentHealth) < 500000:
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"Finch should chase and land repeated 15-tick immunity hits").is_true()
	assert_str(str(finch.LastAiAction)).is_equal("FinchPeck")
	assert_int(int(finch.LastAttackDamage)).is_equal(7)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_vampire_frog_staff_summon_and_leap() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	var dummy = _spawn_dummy(world, player.global_position + Vector3(3.2, 1.0, 0.0))
	_select(player, "VampireFrogStaff")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 36.0 / 60.0, "Vampire Frog Staff useTime 36 ticks")
	assert_int(int(player.Mana)).is_equal(500)
	var minions := get_tree().get_nodes_in_group("summon_minion")
	assert_int(minions.size()).is_equal(1)
	var frog = minions[0] if minions.size() == 1 else null
	assert_object(frog).is_not_null()
	if frog == null:
		await Helper.dispose_world(self, world)
		return
	assert_str(str(frog.MinionKind)).is_equal("VampireFrog")
	assert_str(str(frog.AiProfile)).is_equal("FrogLeap")
	assert_str(str(frog.ActiveSpriteName)).is_equal("Projectile_758")
	assert_int(int(frog.BaseDamage)).is_equal(11)
	var sprite = frog.get_node_or_null("VampireFrogMinionSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("Projectile_758")
		assert_int(int(sprite.TotalFrames)).is_equal(24)

	var hit := false
	for _i in range(180):
		await get_tree().physics_frame
		if int(frog.HitsDealt) >= 2 and dummy != null \
				and int(dummy.Health.CurrentHealth) < 500000:
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"Vampire Frog should chase and land repeated 10-tick static immunity hits").is_true()
	assert_str(str(frog.LastAiAction)).is_equal("VampireFrogLeap")
	assert_int(int(frog.LastAttackDamage)).is_equal(11)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_desert_tiger_staff_stacks_ranks_and_pounce() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	_select(player, "StormTigerStaff")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 36.0 / 60.0, "Desert Tiger Staff useTime 36 ticks")
	assert_int(int(player.Mana)).is_equal(500)
	var minions := get_tree().get_nodes_in_group("summon_minion")
	assert_int(minions.size()).is_equal(1)
	var tiger = minions[0] if minions.size() == 1 else null
	assert_object(tiger).is_not_null()
	if tiger == null:
		await Helper.dispose_world(self, world)
		return
	assert_str(str(tiger.MinionKind)).is_equal("DesertTiger")
	assert_str(str(tiger.AiProfile)).is_equal("TigerPounce")
	assert_str(str(tiger.ActiveSpriteName)).is_equal("Projectile_833")
	assert_int(int(tiger.BaseDamage)).is_equal(41)
	assert_int(int(tiger.StormTigerStacks)).is_equal(1)
	assert_int(int(tiger.MinionSlotCost)).is_equal(1)
	assert_int(int(tiger.StormTigerRank)).is_equal(1)
	assert_int(int(tiger.StormTigerScaledDamage)).is_equal(41)
	assert_int(int(tiger.StormTigerPounceDamage)).is_equal(61)
	assert_int(int(tiger.StormTigerPounceIntervalTicks)).is_equal(360)
	assert_array(_visible_sprite_names(tiger)).is_equal(["Projectile_833"])
	assert_float(float(tiger.StormTigerPounceCooldown)).is_equal_approx(1.0, 0.01)

	# Two more casts stack gems on the same tiger and consume two more slots.
	for stack in range(2, 4):
		player.ResetUseCooldownForTest()
		player.UseSelectedItem()
		_close(float(player.GetUseCooldownForTest()), 36.0 / 60.0,
			"Desert Tiger Staff cast %d useTime 36 ticks" % stack)
		assert_int(get_tree().get_nodes_in_group("summon_minion").size()).is_equal(1)
		assert_int(int(tiger.StormTigerStacks)).is_equal(stack)
		assert_int(int(tiger.MinionSlotCost)).is_equal(stack)
		assert_int(int(tiger.StormTigerRank)).is_equal(1)
	assert_int(int(tiger.StormTigerScaledDamage)).is_equal(73)
	assert_int(int(tiger.StormTigerPounceDamage)).is_equal(94)

	# At the default 3-slot cap with only the tiger, a 4th cast cannot add a gem.
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(int(tiger.StormTigerStacks)).is_equal(3)
	assert_int(int(tiger.MinionSlotCost)).is_equal(3)

	# Rank 2 at 4 gems and rank 3 at 7 gems (direct stack hook after slot cap).
	tiger.AddStormTigerStack(41)
	assert_int(int(tiger.StormTigerStacks)).is_equal(4)
	assert_int(int(tiger.MinionSlotCost)).is_equal(4)
	assert_int(int(tiger.StormTigerRank)).is_equal(2)
	assert_str(str(tiger.ActiveSpriteName)).is_equal("Projectile_834")
	assert_array(_visible_sprite_names(tiger)).is_equal(["Projectile_834"])
	assert_int(int(tiger.StormTigerScaledDamage)).is_equal(90)
	assert_int(int(tiger.StormTigerPounceDamage)).is_equal(110)
	assert_int(int(tiger.StormTigerPounceIntervalTicks)).is_equal(300)
	assert_float(float(tiger.StormTigerPounceCooldown)).is_equal_approx(1.0, 0.01)
	for _i in range(3):
		tiger.AddStormTigerStack(41)
	assert_int(int(tiger.StormTigerStacks)).is_equal(7)
	assert_int(int(tiger.StormTigerRank)).is_equal(3)
	assert_str(str(tiger.ActiveSpriteName)).is_equal("Projectile_835")
	assert_array(_visible_sprite_names(tiger)).is_equal(["Projectile_835"])
	assert_int(int(tiger.StormTigerScaledDamage)).is_equal(139)
	assert_int(int(tiger.StormTigerPounceDamage)).is_equal(159)
	assert_int(int(tiger.StormTigerPounceIntervalTicks)).is_equal(240)
	assert_float(float(tiger.StormTigerPounceCooldown)).is_equal_approx(1.0, 0.01)

	# Pounce hits two enemies inside the 1600x800 owner rectangle and teleports
	# the tiger to the nearest target, then starts the 240-tick rank-3 cooldown.
	var dummy_a = _spawn_dummy(world, player.global_position + Vector3(6.0, 1.0, 0.0))
	var dummy_b = _spawn_dummy(world, player.global_position + Vector3(-5.0, 1.0, -2.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	tiger.SetStormTigerPounceCooldownForTest(0.0)
	var pounced := false
	for _i in range(90):
		await get_tree().physics_frame
		if int(tiger.StormTigerPounceCount) >= 1:
			pounced = true
			break
	assert_bool(pounced).override_failure_message(
		"Desert Tiger should pounce when its localAI cooldown reaches 0").is_true()
	if dummy_a != null:
		assert_int(int(dummy_a.Health.CurrentHealth)).is_less(500000)
	if dummy_b != null:
		assert_int(int(dummy_b.Health.CurrentHealth)).is_less(500000)
	assert_float(float(tiger.StormTigerPounceCooldown)).is_between(3.5, 4.0)
	await _clear_combat()
	await Helper.dispose_world(self, world)
