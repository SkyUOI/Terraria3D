class_name TestWhipTagStack
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 TagEffectStack multi-slot whip tag stacking:
# - Up to maxTagEffects active tag types per player (newest first); applying a new
#   tag evicts the oldest effect and invalidates its per-target timers.
# - Each active tag has its own per-target duration (TagDuration * tagEffectDuration).
# - Tagged hits sum all active TagDamage values and roll each tag's CritChance
#   independently (any success crits).
# - SnakeBand extra whip with maxTagEffects>1 applies both main and secondary tags.
# - SummonMinion/XenoMinion read the summed active bonus; legacy single-tag metadata
#   remains a fallback for manually staged tests.
# - Charm of Myths inherits Band of Regeneration's natural regen interval.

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
	player.Godmode = false
	player.InvincibilityTime = 0.66
	player.IncomingDamageVarianceRollOverrideForTest = 0
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.ClearWeaponHitImmunityForTest()
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ResetSnakeBandStateForTest()
	player.WhipTagCritRollOverrideForTest = -1.0
	player.WhipTagTimeOffsetForTest = 0.0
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
	for group_name in ["magic_projectile", "summon_minion", "special_arrow_projectile",
			"arrow_projectile", "dropped_item", "vanilla_dust", "deerclops_dust",
			"moon_event_enemy", "enemy"]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _clear_accessories(player: CharacterBody3D) -> void:
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearMainInventory()

func _equip(player: CharacterBody3D, item_id: String) -> void:
	player.GiveItem(item_id, 1)
	assert_bool(player.EquipAccessory(item_id)).override_failure_message(
		"Failed to equip " + item_id).is_true()

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn tag stack dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _set_whip_slots(player: CharacterBody3D, first_whip: String, second_whip: String = "") -> void:
	player.ClearMainInventory()
	player.SetMainSlotForTest(0, first_whip, 1, 0)
	player.SetMainSlotForTest(1, second_whip, (1 if second_whip != "" else 0), 0)
	player.SelectHotbarSlot(0)

func _whip_swing(player: CharacterBody3D) -> void:
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()

func test_multi_tag_stack_sum_crit_expiry_eviction_and_minion_bonus() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := -cam.global_basis.z.normalized()
	await _clear_combat()
	_clear_accessories(player)
	_equip(player, "SnakeBand")
	_equip(player, "SilverBracer")
	player.ResetSnakeBandStateForTest()
	player.ResetAccessoryTagStackForTest()
	assert_int(int(player.MaxTagEffects)).is_equal(2)
	var dummy = _spawn_dummy(world, cam.global_position + forward * 3.4)
	await get_tree().physics_frame
	await get_tree().physics_frame

	# Swing 1: main MaceWhip (tag 8 dmg / 10% crit) + SnakeBand extra LeatherWhip
	# (tag 4 dmg / 0% crit) both apply on the same target with SilverBracer 2 slots.
	_set_whip_slots(player, "MaceWhip", "LeatherWhip")
	player.WhipTagCritRollOverrideForTest = 5.0
	_whip_swing(player)
	assert_int(int(player.ActiveWhipTagCount)).override_failure_message(
		"Both whips should occupy the 2 active tag slots").is_equal(2)
	assert_str(player.ActiveWhipTagItemAtForTest(0)).is_equal("LeatherWhip")
	assert_str(player.ActiveWhipTagItemAtForTest(1)).is_equal("MaceWhip")
	assert_str(str(dummy.get_meta("whip_tag_item", ""))).is_equal("LeatherWhip")
	assert_int(int(player.ReadWhipTagBonusForTest(dummy))).override_failure_message(
		"Stacked MaceWhip 8 + LeatherWhip 4 tag bonus should sum to 12").is_equal(12)
	# Roll override 5 < MaceWhip crit 10 => any active crit succeeds.
	assert_bool(player.RollWhipTagCritForTest(dummy)).override_failure_message(
		"Stacked tag crit should pass when any active tag's CritChance roll succeeds").is_true()
	player.WhipTagCritRollOverrideForTest = 50.0
	assert_bool(player.RollWhipTagCritForTest(dummy)).override_failure_message(
		"Stacked tag crit should fail when no active tag passes its CritChance roll").is_false()

	# Swing 2 (counter 1, no SnakeBand extra): BoneWhip new tag evicts oldest MaceWhip;
	# target should keep only LeatherWhip 4 + BoneWhip 7 = 11 (stale MaceWhip ignored).
	player.WhipTagCritRollOverrideForTest = 50.0
	_set_whip_slots(player, "BoneWhip", "")
	_whip_swing(player)
	assert_int(int(player.ActiveWhipTagCount)).is_equal(2)
	assert_str(player.ActiveWhipTagItemAtForTest(0)).is_equal("BoneWhip")
	assert_str(player.ActiveWhipTagItemAtForTest(1)).is_equal("LeatherWhip")
	assert_int(int(player.ReadWhipTagBonusForTest(dummy))).override_failure_message(
		"Evicted MaceWhip tag must be invalidated; BoneWhip 7 + LeatherWhip 4 = 11"
		).is_equal(11)

	# SilverBracer makes tag durations 3x: normal 4s -> 12s. Advance time to verify expiry.
	player.WhipTagTimeOffsetForTest = 13.0
	assert_int(int(player.ReadWhipTagBonusForTest(dummy))).override_failure_message(
		"Tags should expire after 12s with SilverBracer").is_equal(0)
	player.WhipTagTimeOffsetForTest = 0.0
	assert_int(int(player.ReadWhipTagBonusForTest(dummy))).is_equal(11)

	# Reducing maxTagEffects from 2 to 1 trims active list to the newest tag and
	# invalidates the evicted LeatherWhip entry on the target.
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearMainInventory()
	_equip(player, "SnakeBand")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.MaxTagEffects)).is_equal(1)
	assert_int(int(player.ActiveWhipTagCount)).is_equal(1)
	assert_str(player.ActiveWhipTagItemAtForTest(0)).is_equal("BoneWhip")
	assert_int(int(player.ReadWhipTagBonusForTest(dummy))).override_failure_message(
		"Trimmed tag stack should keep only BoneWhip 7 bonus").is_equal(7)

	# Legacy per-target meta fallback still works when no stack-mode meta is present.
	var legacy = _spawn_dummy(world, cam.global_position + forward * 4.0)
	legacy.set_meta("whip_tagged", true)
	legacy.set_meta("whip_tag_bonus", 9)
	legacy.set_meta("whip_tag_crit", 0)
	legacy.set_meta("whip_tag_expire", Time.get_ticks_msec() * 0.001 + 5.0)
	assert_int(int(player.ReadWhipTagBonusForTest(legacy))).is_equal(9)
	legacy.set_meta("whip_tag_expire", Time.get_ticks_msec() * 0.001 - 1.0)
	assert_int(int(player.ReadWhipTagBonusForTest(legacy))).is_equal(0)
	legacy.queue_free()
	dummy.queue_free()
	await get_tree().process_frame

	# SummonMinion reads summed active tag bonus: MaceWhip 8 + LeatherWhip 4 = 12.
	await _clear_combat()
	_clear_accessories(player)
	_equip(player, "SnakeBand")
	_equip(player, "SilverBracer")
	player.ResetSnakeBandStateForTest()
	player.ResetAccessoryTagStackForTest()
	dummy = _spawn_dummy(world, cam.global_position + forward * 3.4)
	await get_tree().physics_frame
	await get_tree().physics_frame
	_set_whip_slots(player, "MaceWhip", "LeatherWhip")
	player.WhipTagCritRollOverrideForTest = 50.0
	_whip_swing(player)
	assert_int(int(player.ReadWhipTagBonusForTest(dummy))).is_equal(12)
	var minion = player.SpawnPlayerMinion("Smolstar", 20)
	assert_object(minion).override_failure_message("Smolstar minion spawn failed").is_not_null()
	if minion != null:
		minion.set_physics_process(true)
		minion.global_position = dummy.global_position + Vector3(0.6, 0.0, 0.0)
		for _i in range(120):
			await get_tree().physics_frame
			if int(minion.HitsDealt) >= 1:
				break
		assert_int(int(minion.HitsDealt)).is_greater(0)
		assert_int(int(minion.WhipTagBonusApplied)).override_failure_message(
			"SummonMinion should apply summed 12 tag bonus from two active tags"
			).is_equal(12)
		assert_int(int(minion.WhipTagCritProcs)).is_equal(0)
		minion.queue_free()

	player.WhipTagCritRollOverrideForTest = -1.0
	player.WhipTagTimeOffsetForTest = 0.0
	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_charm_of_myths_natural_regen_interval() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	_clear_accessories(player)
	assert_float(float(player.NaturalHealthRegenInterval)).override_failure_message(
		"Base natural regen interval should be 4.5s").is_equal_approx(4.5, 0.01)
	_equip(player, "CharmofMyths")
	assert_float(float(player.NaturalHealthRegenInterval)).override_failure_message(
		"Charm of Myths should inherit Band of Regeneration 1.0s natural regen interval"
		).is_equal_approx(1.0, 0.01)
	assert_float(float(player.LifeRegenBonus)).is_equal_approx(2.0, 0.01)
	_clear_accessories(player)
	assert_float(float(player.NaturalHealthRegenInterval)).is_equal_approx(4.5, 0.01)
	await Helper.dispose_world(self, world)
