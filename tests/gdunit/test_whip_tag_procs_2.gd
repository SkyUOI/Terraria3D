class_name TestWhipTagProcs2
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 remaining unique whip WhipTagEffect implementations:
# - Durendal (SwordWhip 4678): tag 9 / 4s, buff 308; proc enabled on whip hit;
#   next minion/sentry hit adds +30 flat damage and TrueExcalibur sparkle, consumes proc.
# - Starcrash (MeteorWhip 5476): tag 2 / 4s; proc enabled on whip hit; next
#   minion/sentry hit spawns Projectile 1037 meteor: damage int(base*1.33),
#   spawned 280px above target rotated +-45deg, 8px/update extraUpdates 1,
#   explosion 64x64 hitbox, sound Item89, dust 31/6.
# - Constellation (ConstellationWhip 5479): tag 15 / 15% crit / 8s; tagged
#   minion/sentry hit enables proc; next Constellation whip hit on proc spawns
#   6 Projectile 1039 stars along whip path, each damage int(whipDamage*2*0.22),
#   AI_171 drift/homing, then clears all tag-5479 procs.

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
	player.ClearWeaponHitImmunityForTest()
	player.ResetAccessoryTagStackForTest()
	player.ResetWhipTagProcsForTest()
	player.ResetUseCooldownForTest()
	player.WhipTagCritRollOverrideForTest = 50.0
	player.WhipTagTimeOffsetForTest = 0.0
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
	player.set_process(false)
	return get_tree().root.get_camera_3d()

func _clear_combat() -> void:
	for group_name in [
		"whip_meteor", "whip_constellation_star",
		"whip_tag_true_excalibur_proc",
		"whip_meteor_explosion_dust",
		"whip_constellation_spawn_dust",
		"whip_constellation_hit_dust",
		"whip_constellation_kill_dust",
		"whip_tag_fire_explosion", "whip_tag_petal",
		"whip_tag_possession_proc", "whip_tag_lightning_arc",
		"whip_tag_rainbow_proc", "whip_tag_dark_harvest_proc",
		"whip_tag_proc", "magic_projectile", "summon_minion",
		"player_sentry", "vanilla_dust",
		"moon_event_enemy", "enemy", "dropped_item",
	]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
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
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _use(player: CharacterBody3D, item_id: String) -> void:
	player.ResetUseCooldownForTest()
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.UseSelectedItem()

func _assert_damage_range(dealt: int, base_damage: int, message: String) -> void:
	var ok := dealt >= int(base_damage * 0.84) and dealt <= int(base_damage * 1.16) + 2
	assert_bool(ok).override_failure_message(
		"%s: expected ~%d +/-15%%, got %d" % [message, base_damage, dealt]).is_true()

func _all_group(group_name: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group(group_name):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			out.append(node)
	return out

func _clear_accessories(player: CharacterBody3D) -> void:
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearMainInventory()

func test_assets_and_swing_tags_enable_procs() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()

	for spec in [[1037, 36, 36], [1039, 36, 36]]:
		var path := "res://resources/images/Projectile_%d.png" % int(spec[0])
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing sprite " + path).is_true()
		var tex: Texture2D = load(path)
		assert_int(tex.get_width()).is_equal(int(spec[1]))
		assert_int(tex.get_height()).is_equal(int(spec[2]))
	for icon in ["Item_4678", "Item_5476", "Item_5479"]:
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % icon)
			).override_failure_message("Missing icon " + icon).is_true()

	var forward: Vector3 = -cam.global_basis.z.normalized()
	var cases := [
		["SwordWhip", 9, 0, 4.0, true, 28.0 / 60.0],
		["MeteorWhip", 2, 0, 4.0, true, 30.0 / 60.0],
		["ConstellationWhip", 15, 15, 8.0, false, 30.0 / 60.0],
	]
	var dummy = null
	for entry in cases:
		if dummy != null and is_instance_valid(dummy):
			dummy.queue_free()
		dummy = _spawn_dummy(world, cam.global_position + forward * 3.4)
		await get_tree().physics_frame
		await get_tree().physics_frame
		player.ClearAllBuffsForTest()
		player.ResetAccessoryTagStackForTest()
		player.ResetWhipTagProcsForTest()
		player.WhipTagCritRollOverrideForTest = 50.0
		player.WhipTagTimeOffsetForTest = 0.0
		var item_id := str(entry[0])
		var before := Time.get_ticks_msec() * 0.001
		_use(player, item_id)
		assert_str(str(dummy.get_meta("whip_tag_item", ""))).override_failure_message(
			"%s swing should apply its tag" % item_id).is_equal(item_id)
		assert_int(int(dummy.get_meta("whip_tag_bonus", -1))).override_failure_message(
			"%s tag damage mismatch" % item_id).is_equal(int(entry[1]))
		assert_int(int(dummy.get_meta("whip_tag_crit", -1))).is_equal(int(entry[2]))
		var duration: float = float(dummy.get_meta("whip_tag_expire", 0.0)) - before
		assert_bool(absf(duration - float(entry[3])) < 0.6).override_failure_message(
			"%s tag duration mismatch (got %.2fs)" % [item_id, duration]).is_true()
		assert_bool(player.IsWhipTagActiveForTest(dummy, item_id)).is_true()
		assert_bool(player.IsWhipTagProcActiveForTest(dummy, item_id)).is_equal(
			bool(entry[4]))
		if item_id == "SwordWhip":
			assert_bool(player.HasBuff("SwordWhip")).is_true()
		assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
			"%s useTime cooldown mismatch" % item_id).is_equal_approx(
			float(entry[5]), 0.02)
	if dummy != null and is_instance_valid(dummy):
		dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_durendal_flat_damage_and_combined_multiplier() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	var dummy = _spawn_dummy(world, player.global_position + Vector3(2.0, 0.0, 0.0))
	player.ApplyWhipTagToTarget(dummy, "SwordWhip")
	assert_bool(player.IsWhipTagActiveForTest(dummy, "SwordWhip")).is_true()
	assert_bool(player.IsWhipTagProcActiveForTest(dummy, "SwordWhip")).is_true()
	var hp := int(dummy.Health.CurrentHealth)
	var final_damage := int(player.ApplyWhipTagMinionHitForTest(dummy, 20, true))
	assert_int(final_damage).is_equal(59) # 20 base + 9 tag + 30 MegaSlash flat
	assert_int(int(player.WhipProcLastTagBonusForTest)).is_equal(9)
	assert_int(int(player.WhipProcLastAddedFlatDamage)).is_equal(30)
	assert_int(int(player.SwordWhipProcs)).is_equal(1)
	assert_bool(int(player.WhipTagProcTotal) >= 1).is_true()
	_assert_damage_range(hp - int(dummy.Health.CurrentHealth), 59,
		"Durendal 20+9+30 hit")
	assert_bool(_all_group("whip_tag_true_excalibur_proc").size() >= 1).is_true()
	assert_bool(player.IsWhipTagProcActiveForTest(dummy, "SwordWhip")).is_false()
	assert_bool(player.IsWhipTagActiveForTest(dummy, "SwordWhip")).is_true()

	# Proc consumed: next tagged hit only has tag damage 9.
	hp = int(dummy.Health.CurrentHealth)
	final_damage = int(player.ApplyWhipTagMinionHitForTest(dummy, 20, true))
	assert_int(final_damage).is_equal(29)
	assert_int(int(player.WhipProcLastAddedFlatDamage)).is_equal(0)
	assert_int(int(player.SwordWhipProcs)).is_equal(1)
	_assert_damage_range(hp - int(dummy.Health.CurrentHealth), 29,
		"Durendal consumed proc hit")

	# Tag/proc expiry after 4s removes both.
	player.WhipTagTimeOffsetForTest = 5.0
	assert_bool(player.IsWhipTagProcActiveForTest(dummy, "SwordWhip")).is_false()
	assert_bool(player.IsWhipTagActiveForTest(dummy, "SwordWhip")).is_false()
	final_damage = int(player.ApplyWhipTagMinionHitForTest(dummy, 20, true))
	assert_int(final_damage).is_equal(20)
	player.WhipTagTimeOffsetForTest = 0.0

	# Combined Firecracker + Durendal: tag 9 and flat 30 are added before x2.75.
	await _clear_combat()
	player.ResetAccessoryTagStackForTest()
	player.ResetWhipTagProcsForTest()
	player.WhipTagCritRollOverrideForTest = 50.0
	_clear_accessories(player)
	player.GiveItem("SilverBracer", 1)
	assert_bool(player.EquipAccessory("SilverBracer")).is_true()
	var combo = _spawn_dummy(world, player.global_position + Vector3(2.0, 0.0, 0.0))
	player.ApplyWhipTagToTarget(combo, "FireWhip")
	player.ApplyWhipTagToTarget(combo, "SwordWhip")
	assert_bool(player.IsWhipTagProcActiveForTest(combo, "FireWhip")).is_true()
	assert_bool(player.IsWhipTagProcActiveForTest(combo, "SwordWhip")).is_true()
	final_damage = int(player.ApplyWhipTagMinionHitForTest(combo, 20, true))
	# (20 + Fire 0 + Sword 9 + flat 30) * 2.75 = 162.25 -> 162.
	assert_int(final_damage).is_equal(162)
	assert_int(int(player.WhipProcLastAddedFlatDamage)).is_equal(30)
	assert_float(float(player.WhipProcLastDamageMultiplier)).is_equal_approx(2.75, 0.001)
	assert_int(int(player.WhipProcLastChainCount)).is_equal(0)
	assert_bool(player.IsWhipTagProcActiveForTest(combo, "FireWhip")).is_false()
	assert_bool(player.IsWhipTagProcActiveForTest(combo, "SwordWhip")).is_false()
	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_constellation_tagged_proc_and_whip_stars() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()
	var forward: Vector3 = -cam.global_basis.z.normalized()
	var dummy = _spawn_dummy(world, cam.global_position + forward * 3.4)
	await get_tree().physics_frame
	await get_tree().physics_frame

	_use(player, "ConstellationWhip")
	assert_str(str(dummy.get_meta("whip_tag_item", ""))).is_equal("ConstellationWhip")
	assert_int(int(dummy.get_meta("whip_tag_bonus", -1))).is_equal(15)
	assert_int(int(dummy.get_meta("whip_tag_crit", -1))).is_equal(15)
	assert_bool(player.IsWhipTagActiveForTest(dummy, "ConstellationWhip")).is_true()
	assert_bool(player.IsWhipTagProcActiveForTest(dummy, "ConstellationWhip")).is_false()
	assert_int(int(player.ConstellationTriggerCount)).is_equal(0)

	# 15% crit roll: override 10 < 15 succeeds, 50 fails.
	player.WhipTagCritRollOverrideForTest = 10.0
	assert_bool(player.RollWhipTagCritForTest(dummy)).is_true()
	player.WhipTagCritRollOverrideForTest = 50.0
	assert_bool(player.RollWhipTagCritForTest(dummy)).is_false()

	# Tagged minion hit applies tag 15 and enables proc for the next whip hit.
	var hp := int(dummy.Health.CurrentHealth)
	var final_damage := int(player.ApplyWhipTagMinionHitForTest(dummy, 20, true))
	assert_int(final_damage).is_equal(35)
	assert_int(int(player.WhipProcLastTagBonusForTest)).is_equal(15)
	assert_int(int(player.ConstellationProcs)).is_equal(1)
	_assert_damage_range(hp - int(dummy.Health.CurrentHealth), 35,
		"Constellation 20+15 hit")
	assert_bool(player.IsWhipTagProcActiveForTest(dummy, "ConstellationWhip")).is_true()
	assert_int(_all_group("whip_constellation_star").size()).is_equal(0)

	# Constellation whip swing on active proc spawns 6 Projectile 1039 stars
	# along the swing and clears all tag-5479 procs.
	player.ResetUseCooldownForTest()
	player.ClearMainInventory()
	player.GiveItem("ConstellationWhip", 1)
	assert_bool(player.SelectItemById("ConstellationWhip")).is_true()
	player.UseSelectedItem()
	var spawns_after_swing := int(player.ConstellationStarSpawns)
	assert_int(spawns_after_swing).override_failure_message(
		"Constellation whip swing should spawn 6 stars").is_equal(6)
	assert_int(int(player.ConstellationTriggerCount)).is_equal(1)
	assert_int(int(player.ConstellationLastStarCount)).is_equal(6)
	assert_bool(player.IsWhipTagProcActiveForTest(dummy, "ConstellationWhip")).is_false()
	assert_bool(player.IsWhipTagActiveForTest(dummy, "ConstellationWhip")).is_true()
	var stars := _all_group("whip_constellation_star")
	assert_int(stars.size()).is_equal(6)
	for star in stars:
		star.set_physics_process(false)
		assert_int(int(star.ProjectileId)).is_equal(1039)
		assert_str(str(star.SpriteName)).is_equal("Projectile_1039")
		assert_int(int(star.TimeLeftUpdatesRemaining)).is_equal(240)
		assert_str(str(star.TargetTypeId)).is_equal(str(dummy.TypeId))
	var whip_damage_star := int(stars[0].Damage) if stars.size() > 0 else 0
	assert_bool(whip_damage_star > 0).is_true()
	for star in stars:
		assert_int(int(star.Damage)).is_equal(whip_damage_star)

	# Direct deterministic trigger: whipDamage 100 -> star damage int(100*2*0.22)=44.
	for star in stars:
		star.queue_free()
	await get_tree().process_frame
	player.ApplyWhipTagToTarget(dummy, "ConstellationWhip")
	player.ApplyWhipTagMinionHitForTest(dummy, 20, true)
	assert_bool(player.IsWhipTagProcActiveForTest(dummy, "ConstellationWhip")).is_true()
	var triggers_before := int(player.ConstellationTriggerCount)
	var spawned_before := int(player.ConstellationStarSpawns)
	assert_bool(player.TryTriggerConstellationWhipProc(dummy, 100, 0.0)).is_true()
	assert_int(int(player.ConstellationTriggerCount)).is_equal(triggers_before + 1)
	assert_int(int(player.ConstellationStarSpawns)).is_equal(spawned_before + 6)
	assert_bool(player.IsWhipTagProcActiveForTest(dummy, "ConstellationWhip")).is_false()
	assert_bool(player.TryTriggerConstellationWhipProc(dummy, 100, 0.0)).is_false()
	var direct_stars := _all_group("whip_constellation_star")
	assert_int(direct_stars.size()).is_equal(6)
	for star in direct_stars:
		star.set_physics_process(false)
		assert_int(int(star.Damage)).is_equal(44)

	# Star AI: fade-in, birth dust at update 238, homing in updates 21..180,
	# damage on hit, kill sound + dust.
	if direct_stars.size() > 0:
		var star = direct_stars[0]
		for other in direct_stars:
			if other != star:
				other.queue_free()
		star.VelocityPxPerUpdate = Vector3.ZERO
		star.Damage = 44
		star.global_position = dummy.global_position + Vector3(1.5, 0.9, 0.0)
		var hp_before_star := int(dummy.Health.CurrentHealth)
		star.StepTicksForTest(1) # 2 updates -> timeLeft 238, birth dust
		assert_int(int(star.UpdatesProcessed)).is_equal(2)
		assert_int(int(star.TimeLeftUpdatesRemaining)).is_equal(238)
		assert_int(int(star.DustBurstsSpawned)).is_greater_equal(1)
		assert_float(float(star.Opacity)).is_equal_approx(0.1, 0.02)
		star.StepTicksForTest(9) # 20 updates -> timeLeft 220, opacity 1
		assert_int(int(star.TimeLeftUpdatesRemaining)).is_equal(220)
		assert_bool(absf(float(star.Opacity) - 1.0) < 0.02).is_true()
		star.StepTicksForTest(30) # 80 updates -> timeLeft 160, homing phase
		assert_bool(bool(star.HomingPhaseActive)).is_true()
		star.StepTicksForTest(90)
		assert_bool(bool(star.Finished)).override_failure_message(
			"Constellation star should home to and hit its target").is_true()
		assert_int(int(star.HitsRegistered)).is_equal(1)
		assert_str(str(star.LastHitTypeId)).is_equal(str(dummy.TypeId))
		assert_bool(int(star.SoundCount) >= 1).is_true()
		assert_bool(int(star.DustBurstsSpawned) >= 2).is_true()
		_assert_damage_range(hp_before_star - int(dummy.Health.CurrentHealth), 44,
			"Constellation star damage 44")

	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_starcrash_meteor_proc_and_explosion() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	var target = _spawn_dummy(world, player.global_position + Vector3(2.0, 0.0, 0.0))
	var nearby = _spawn_dummy(world, target.global_position + Vector3(0.4, 0.0, 0.0))
	var far = _spawn_dummy(world, target.global_position + Vector3(3.5, 0.0, 0.0))
	player.ApplyWhipTagToTarget(target, "MeteorWhip")
	assert_bool(player.IsWhipTagActiveForTest(target, "MeteorWhip")).is_true()
	assert_bool(player.IsWhipTagProcActiveForTest(target, "MeteorWhip")).is_true()
	var hp := int(target.Health.CurrentHealth)
	var final_damage := int(player.ApplyWhipTagMinionHitForTest(target, 20, true))
	assert_int(final_damage).is_equal(22) # tag 2, proc spawns meteor but no hit flat
	assert_int(int(player.WhipProcLastTagBonusForTest)).is_equal(2)
	assert_int(int(player.WhipProcLastAddedFlatDamage)).is_equal(0)
	assert_int(int(player.MeteorWhipProcs)).is_equal(1)
	assert_int(int(player.MeteorSpawns)).is_equal(1)
	_assert_damage_range(hp - int(target.Health.CurrentHealth), 22,
		"Starcrash 20+2 main hit")
	assert_bool(player.IsWhipTagProcActiveForTest(target, "MeteorWhip")).is_false()
	assert_bool(player.IsWhipTagActiveForTest(target, "MeteorWhip")).is_true()
	var meteors := _all_group("whip_meteor")
	assert_int(meteors.size()).is_equal(1)
	if meteors.size() == 1:
		var meteor = meteors[0]
		meteor.set_physics_process(false)
		assert_int(int(meteor.ProjectileId)).is_equal(1037)
		assert_str(str(meteor.SpriteName)).is_equal("Projectile_1037")
		assert_int(int(meteor.Damage)).is_equal(26) # int(20*1.33)
		assert_str(str(meteor.TargetTypeId)).is_equal(str(target.TypeId))
		var target_center: Vector3 = target.global_position + Vector3.UP * 0.7
		var spawn_dist: float = meteor.global_position.distance_to(target_center)
		assert_bool(absf(spawn_dist - 8.75) < 0.05).override_failure_message(
			"Meteor spawn distance should be 280px=8.75wu, got %.3f" % spawn_dist).is_true()
		assert_bool(meteor.global_position.y > target_center.y).is_true()
		var to_target: Vector3 = (target_center - meteor.global_position).normalized()
		assert_float(float(meteor.VelocityPxPerUpdate.length())).is_equal_approx(8.0, 0.05)
		assert_bool(float(meteor.VelocityPxPerUpdate.normalized().dot(to_target)) > 0.99).is_true()
		var hp_near := int(nearby.Health.CurrentHealth)
		var hp_far := int(far.Health.CurrentHealth)
		var hp_target_before_meteor := int(target.Health.CurrentHealth)
		meteor.StepTicksForTest(60)
		assert_bool(bool(meteor.Finished)).is_true()
		assert_int(int(meteor.ExplosionCount)).is_equal(1)
		assert_bool(int(meteor.SoundCount) >= 1).is_true()
		assert_bool(int(meteor.DustBurstsSpawned) >= 2).is_true()
		assert_int(int(meteor.HitsRegistered)).is_equal(2)
		_assert_damage_range(hp_target_before_meteor - int(target.Health.CurrentHealth),
			26, "Meteor 1037 explosion original target")
		_assert_damage_range(hp_near - int(nearby.Health.CurrentHealth), 26,
			"Meteor 1037 explosion nearby target")
		assert_int(int(far.Health.CurrentHealth)).is_equal(hp_far)
		assert_int(int(hp_far)).is_equal(500000)
		assert_bool(_all_group("whip_meteor_explosion_dust").size() >= 1).is_true()

	# Proc consumed: next tagged hit gets tag 2 only and spawns no meteor.
	var spawns_before := int(player.MeteorSpawns)
	final_damage = int(player.ApplyWhipTagMinionHitForTest(target, 20, true))
	assert_int(final_damage).is_equal(22)
	assert_int(int(player.MeteorSpawns)).is_equal(spawns_before)
	assert_int(int(player.MeteorWhipProcs)).is_equal(1)
	# Expiry after 4s removes tag and proc.
	player.WhipTagTimeOffsetForTest = 5.0
	final_damage = int(player.ApplyWhipTagMinionHitForTest(target, 20, true))
	assert_int(final_damage).is_equal(20)
	assert_int(int(player.MeteorSpawns)).is_equal(spawns_before)
	player.WhipTagTimeOffsetForTest = 0.0

	await _clear_combat()
	await Helper.dispose_world(self, world)
