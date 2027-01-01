class_name TestWhipTagProcs
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const PX := 0.5 / 16.0

# Vanilla 1.4.6.2 unique whip WhipTagEffect procs:
# - Dark Harvest (ScytheWhip 4680): 15 tag dmg, Projectile 916 EdgyLightning on
#   every tagged minion/sentry hit.
# - Firecracker (FireWhip 4912): 0 tag dmg, proc on whip hit -> next minion hit
#   2.75x + Projectile 918 FireExplosion (2.75x, original victim immune).
# - Kaleidoscope (RainbowWhip 4914): 20 tag / 10% crit, rainbow proc particles.
# - Vulgar Display of Flower (FlowerWhip 5477): 9 tag, 3..6 Projectile 1038 petals,
#   ceil((int)(base*2.25)/count), 30-update original-victim immunity, armorPen 50.
# - Electric Eel (EelWhip 5478): 12 tag / 5% crit, chain lightning up to 5 targets
#   within 450px for 20 each + 50 + 50*num flat damage on triggering hit.
# - Possession (MoonLordWhip 5480): 25 tag / 10% crit, Projectile 1045 20 dmg
#   projectile chaining 3 total hits (ai1 0 -> 1 -> 2), armorPen 50.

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
		"magic_projectile", "summon_minion", "player_sentry",
		"whip_tag_fire_explosion", "whip_tag_petal",
		"whip_tag_possession_proc", "whip_tag_lightning_arc",
		"whip_tag_rainbow_proc", "whip_tag_proc",
		"whip_tag_dark_harvest_proc",
		"whip_petal_dust", "whip_firecracker_dust",
		"whip_moonlord_proc_dust", "vanilla_dust",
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

func test_assets_and_whip_swing_tags_enable_procs() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()

	for spec in [[916, 22, 132], [918, 120, 24], [1038, 18, 160], [1045, 18, 72]]:
		var path := "res://resources/images/Projectile_%d.png" % int(spec[0])
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing sprite " + path).is_true()
		var tex: Texture2D = load(path)
		assert_int(tex.get_width()).is_equal(int(spec[1]))
		assert_int(tex.get_height()).is_equal(int(spec[2]))
	for icon in ["Item_4680", "Item_4912", "Item_4914", "Item_5477", "Item_5478", "Item_5480"]:
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % icon)
			).override_failure_message("Missing icon " + icon).is_true()

	var forward: Vector3 = -cam.global_basis.z.normalized()
	var cases := [
		["ScytheWhip", 15, 0, 4.0, false, true],
		["FireWhip", 0, 0, 4.0, true, false],
		["RainbowWhip", 20, 10, 4.0, false, false],
		["FlowerWhip", 9, 0, 4.0, true, false],
		["EelWhip", 12, 5, 4.0, true, false],
		["MoonLordWhip", 25, 10, 4.0, true, false],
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
		assert_bool(absf(duration - float(entry[3])) < 0.5).override_failure_message(
			"%s tag duration mismatch (got %.2fs)" % [item_id, duration]).is_true()
		assert_bool(player.IsWhipTagActiveForTest(dummy, item_id)).is_true()
		assert_bool(player.IsWhipTagProcActiveForTest(dummy, item_id)).is_equal(
			bool(entry[4]))
		if bool(entry[5]):
			assert_bool(bool(dummy.get_meta("scythe_whip_tagged", false))).is_true()
			assert_bool(dummy.has_meta("scythe_whip_tag_expire")).is_true()
		if item_id == "ScytheWhip":
			assert_bool(player.HasBuff("ScytheWhip")).is_true()
		if item_id != "ScytheWhip":
			assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(0.5, 0.01)
	if dummy != null and is_instance_valid(dummy):
		dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_dark_harvest_and_kaleidoscope_tag_procs() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	var dummy = _spawn_dummy(world, player.global_position + Vector3(2.0, 0.0, 0.0))
	player.ApplyWhipTagToTarget(dummy, "ScytheWhip")
	assert_bool(player.IsWhipTagActiveForTest(dummy, "ScytheWhip")).is_true()
	var hp := int(dummy.Health.CurrentHealth)
	var final_damage := int(player.ApplyWhipTagMinionHitForTest(dummy, 10, true))
	assert_int(final_damage).is_equal(25)
	assert_int(int(player.WhipProcLastTagBonusForTest)).is_equal(15)
	assert_int(int(player.DarkHarvestProcs)).is_equal(1)
	assert_bool(int(player.WhipTagProcTotal) >= 1).is_true()
	assert_bool(_all_group("whip_tag_dark_harvest_proc").size() >= 1).is_true()
	var dealt := hp - int(dummy.Health.CurrentHealth)
	_assert_damage_range(dealt, 25, "Dark Harvest 10+15 hit")
	var lashes := _all_group("magic_projectile")
	var lash = null
	for node in lashes:
		if str(node.SpriteName) == "Projectile_916":
			lash = node
			break
	assert_object(lash).override_failure_message(
		"Dark Harvest should spawn Projectile 916").is_not_null()
	if lash != null:
		assert_int(int(lash.Damage)).is_equal(15)
		assert_int(int(lash.SpriteFrames)).is_equal(6)
		assert_int(int(lash.PierceRemaining)).is_equal(3)
		assert_int(int(lash.ArmorPenetration)).is_equal(50)
		assert_int(int(lash.Kind)).is_equal(3)
		assert_bool(bool(lash.AppliesWhipTagOnHit)).is_false()
		assert_int(int(lash.ExcludedTargetId)).is_equal(int(dummy.get_instance_id()))
		assert_bool(bool(lash.SpawnsBlackLightningHitParticles)).is_true()
		lash.set_physics_process(false)

	# Dark Harvest persists across multiple tagged hits.
	hp = int(dummy.Health.CurrentHealth)
	final_damage = int(player.ApplyWhipTagMinionHitForTest(dummy, 10, true))
	assert_int(final_damage).is_equal(25)
	assert_int(int(player.DarkHarvestProcs)).is_equal(2)
	dealt = hp - int(dummy.Health.CurrentHealth)
	_assert_damage_range(dealt, 25, "Dark Harvest repeat hit")

	# Tag expiry after 4s suppresses bonus and lightning.
	player.WhipTagTimeOffsetForTest = 5.0
	assert_bool(player.IsWhipTagActiveForTest(dummy, "ScytheWhip")).is_false()
	hp = int(dummy.Health.CurrentHealth)
	final_damage = int(player.ApplyWhipTagMinionHitForTest(dummy, 10, true))
	assert_int(final_damage).is_equal(10)
	assert_int(int(player.DarkHarvestProcs)).is_equal(2)
	dealt = hp - int(dummy.Health.CurrentHealth)
	_assert_damage_range(dealt, 10, "Dark Harvest expired hit")
	player.WhipTagTimeOffsetForTest = 0.0

	# Kaleidoscope: 20 tag / 10% crit; rainbow particles on every tagged hit.
	await _clear_combat()
	player.ResetAccessoryTagStackForTest()
	player.ResetWhipTagProcsForTest()
	player.WhipTagCritRollOverrideForTest = 50.0
	var dummy2 = _spawn_dummy(world, player.global_position + Vector3(2.0, 0.0, 0.0))
	player.ApplyWhipTagToTarget(dummy2, "RainbowWhip")
	assert_bool(player.IsWhipTagProcActiveForTest(dummy2, "RainbowWhip")).is_false()
	hp = int(dummy2.Health.CurrentHealth)
	final_damage = int(player.ApplyWhipTagMinionHitForTest(dummy2, 20, true))
	assert_int(final_damage).is_equal(40)
	assert_int(int(player.WhipProcLastTagBonusForTest)).is_equal(20)
	assert_int(int(player.KaleidoscopeProcs)).is_equal(1)
	dealt = hp - int(dummy2.Health.CurrentHealth)
	_assert_damage_range(dealt, 40, "Kaleidoscope 20+20 hit")
	assert_bool(_all_group("whip_tag_rainbow_proc").size() >= 2).is_true()
	final_damage = int(player.ApplyWhipTagMinionHitForTest(dummy2, 20, true))
	assert_int(final_damage).is_equal(40)
	assert_int(int(player.KaleidoscopeProcs)).is_equal(2)

	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_firecracker_and_flower_tag_procs() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	# Firecracker: main hit x2.75 + Projectile 918 explosion hits others only.
	var target_a = _spawn_dummy(world, player.global_position + Vector3(2.0, 0.0, 0.0))
	var target_b = _spawn_dummy(world, target_a.global_position + Vector3(1.2, 0.0, 0.0))
	player.ApplyWhipTagToTarget(target_a, "FireWhip")
	assert_bool(player.IsWhipTagProcActiveForTest(target_a, "FireWhip")).is_true()
	var hp_a := int(target_a.Health.CurrentHealth)
	var hp_b := int(target_b.Health.CurrentHealth)
	var final_damage := int(player.ApplyWhipTagMinionHitForTest(target_a, 20, true))
	assert_int(final_damage).is_equal(55)
	assert_float(float(player.WhipProcLastDamageMultiplier)).is_equal_approx(2.75, 0.001)
	assert_int(int(player.FirecrackerProcs)).is_equal(1)
	assert_int(int(player.FirecrackerExplosionSpawns)).is_equal(1)
	_assert_damage_range(hp_a - int(target_a.Health.CurrentHealth), 55,
		"Firecracker main 20*2.75")
	assert_bool(player.IsWhipTagProcActiveForTest(target_a, "FireWhip")).is_false()
	assert_bool(player.IsWhipTagActiveForTest(target_a, "FireWhip")).is_true()
	var explosions := _all_group("whip_tag_fire_explosion")
	assert_int(explosions.size()).is_equal(1)
	if explosions.size() == 1:
		var expl = explosions[0]
		expl.set_physics_process(false)
		assert_int(int(expl.Damage)).is_equal(55)
		assert_str(str(expl.ExcludedTargetTypeId)).is_equal(str(target_a.TypeId))
		var hp_a_after_main := int(target_a.Health.CurrentHealth)
		hp_b = int(target_b.Health.CurrentHealth)
		expl.StepTicksForTest(1)
		assert_int(int(expl.HitsRegistered)).is_equal(1)
		assert_str(str(expl.LastHitTypeId)).is_equal(str(target_b.TypeId))
		_assert_damage_range(hp_b - int(target_b.Health.CurrentHealth), 55,
			"Firecracker explosion 2.75x")
		assert_int(int(target_a.Health.CurrentHealth)).is_equal(hp_a_after_main)
		expl.StepTicksForTest(9)
		assert_bool(bool(expl.Finished)).is_true()
	# Proc consumed: next hit is plain 20 damage (no tag damage for Firecracker).
	hp_a = int(target_a.Health.CurrentHealth)
	final_damage = int(player.ApplyWhipTagMinionHitForTest(target_a, 20, true))
	assert_int(final_damage).is_equal(20)
	assert_int(int(player.FirecrackerProcs)).is_equal(1)
	assert_bool(player.IsWhipTagProcActiveForTest(target_a, "FireWhip")).is_false()
	_assert_damage_range(hp_a - int(target_a.Health.CurrentHealth), 20,
		"Firecracker consumed proc hit")

	# Vulgar Display of Flower: 4 forced petals, each 12 dmg for base 20.
	await _clear_combat()
	player.ResetAccessoryTagStackForTest()
	player.ResetWhipTagProcsForTest()
	player.WhipTagCritRollOverrideForTest = 50.0
	var flower_target = _spawn_dummy(world, player.global_position + Vector3(2.0, 0.0, 0.0))
	player.WhipProcPetalCountOverrideForTest = 4
	player.WhipProcAngleOverrideForTest = 0.0
	player.ApplyWhipTagToTarget(flower_target, "FlowerWhip")
	assert_bool(player.IsWhipTagProcActiveForTest(flower_target, "FlowerWhip")).is_true()
	var hp_flower := int(flower_target.Health.CurrentHealth)
	final_damage = int(player.ApplyWhipTagMinionHitForTest(flower_target, 20, true))
	assert_int(final_damage).is_equal(29)
	assert_int(int(player.FlowerProcs)).is_equal(1)
	assert_int(int(player.FlowerPetalsSpawned)).is_equal(4)
	assert_int(int(player.WhipProcLastTagBonusForTest)).is_equal(9)
	_assert_damage_range(hp_flower - int(flower_target.Health.CurrentHealth), 29,
		"FlowerWhip 20+9 hit")
	assert_bool(player.IsWhipTagProcActiveForTest(flower_target, "FlowerWhip")).is_false()
	var petals := _all_group("whip_tag_petal")
	assert_int(petals.size()).is_equal(4)
	for petal in petals:
		petal.set_physics_process(false)
		assert_int(int(petal.Damage)).is_equal(12)
		assert_str(str(petal.OriginalTargetTypeId)).is_equal(str(flower_target.TypeId))
		assert_int(int(petal.OriginalTargetImmunityRemaining)).is_equal(30)
	if petals.size() == 4:
		var petal = petals[0]
		petal.VelocityPxPerUpdate = Vector3.ZERO
		petal.global_position = flower_target.global_position + Vector3.UP * 0.7
		var hp_before_petal := int(flower_target.Health.CurrentHealth)
		petal.StepTicksForTest(1)
		assert_int(int(petal.TicksProcessed)).is_equal(1)
		assert_int(int(petal.SoundCount)).is_equal(1)
		assert_int(int(petal.OriginalTargetImmunityRemaining)).is_equal(29)
		assert_int(int(petal.HitsRegistered)).is_equal(0)
		petal.StepTicksForTest(28)
		assert_int(int(petal.HitsRegistered)).is_equal(0)
		petal.StepTicksForTest(1)
		assert_int(int(petal.HitsRegistered)).is_equal(1)
		assert_bool(bool(petal.Finished)).is_true()
		_assert_damage_range(hp_before_petal - int(flower_target.Health.CurrentHealth),
			12, "Flower petal 1038 hit after 30-update immunity")
		# Far petal with no target expires at 120 updates and plays kill dust.
		var far_petal = petals[1]
		far_petal.VelocityPxPerUpdate = Vector3.ZERO
		far_petal.global_position = player.global_position + Vector3(120.0, 0.0, 0.0)
		far_petal.StepTicksForTest(119)
		assert_bool(bool(far_petal.Finished)).is_false()
		far_petal.StepTicksForTest(1)
		assert_bool(bool(far_petal.Finished)).is_true()
		assert_bool(int(far_petal.DustBurstsSpawned) >= 1).is_true()
	# Proc consumed: no new petals on next hit.
	final_damage = int(player.ApplyWhipTagMinionHitForTest(flower_target, 20, true))
	assert_int(final_damage).is_equal(29)
	assert_int(int(player.FlowerProcs)).is_equal(1)
	assert_int(int(player.FlowerPetalsSpawned)).is_equal(4)

	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_eel_and_possession_tag_procs() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	# Electric Eel: chain up to 5 other NPCs within 450px, 20 dmg each,
	# +50 + 50*num flat damage to the triggering hit.
	var origin := player.global_position + Vector3(2.0, 0.0, 0.0)
	var main_dummy = _spawn_dummy(world, origin)
	var others: Array = []
	var offsets := [
		Vector3(2.0, 0.0, 0.0), Vector3(-2.5, 0.0, 0.0), Vector3(4.0, 0.0, 0.0),
		Vector3(-4.0, 0.0, 0.0), Vector3(0.0, 0.0, 3.0), Vector3(0.0, 0.0, -3.0),
	]
	for off in offsets:
		others.append(_spawn_dummy(world, origin + off))
	var far_dummy = _spawn_dummy(world, origin + Vector3(18.0, 0.0, 0.0))
	player.ApplyWhipTagToTarget(main_dummy, "EelWhip")
	assert_bool(player.IsWhipTagProcActiveForTest(main_dummy, "EelWhip")).is_true()
	var hp_main := int(main_dummy.Health.CurrentHealth)
	var other_hps: Array = []
	for dummy in others:
		other_hps.append(int(dummy.Health.CurrentHealth))
	var far_hp := int(far_dummy.Health.CurrentHealth)
	var final_damage := int(player.ApplyWhipTagMinionHitForTest(main_dummy, 20, true))
	# Vanilla: AddedFlatDamage = 50 + num * 50 (num=5 => 300), so 20 + 12 + 300 = 332.
	assert_int(final_damage).is_equal(332)
	assert_int(int(player.WhipProcLastTagBonusForTest)).is_equal(12)
	assert_int(int(player.WhipProcLastAddedFlatDamage)).is_equal(300)
	assert_int(int(player.WhipProcLastChainCount)).is_equal(5)
	assert_int(int(player.ElectricEelProcs)).is_equal(1)
	assert_int(int(player.ElectricEelChainHits)).is_equal(5)
	assert_bool(int(player.WhipProcSoundCount) >= 1).is_true()
	assert_int(_all_group("whip_tag_lightning_arc").size()).is_equal(5)
	_assert_damage_range(hp_main - int(main_dummy.Health.CurrentHealth), 332,
		"Electric Eel 20+12+300 hit")
	var chained_20 := 0
	for i in range(others.size()):
		var delta := int(other_hps[i]) - int(others[i].Health.CurrentHealth)
		assert_bool(delta == 0 or absi(delta - 20) <= 2).override_failure_message(
			"Eel chain target %d damage should be 0 or ~20, got %d" % [i, delta]).is_true()
		if absi(delta - 20) <= 2:
			chained_20 += 1
	assert_int(chained_20).is_equal(5)
	assert_int(int(far_dummy.Health.CurrentHealth)).is_equal(far_hp)
	assert_int(int(far_hp)).is_equal(500000)
	assert_bool(player.IsWhipTagProcActiveForTest(main_dummy, "EelWhip")).is_false()
	# Next hit keeps 12 tag damage but no chain or flat bonus.
	var hp_main2 := int(main_dummy.Health.CurrentHealth)
	final_damage = int(player.ApplyWhipTagMinionHitForTest(main_dummy, 20, true))
	assert_int(final_damage).is_equal(32)
	assert_int(int(player.WhipProcLastAddedFlatDamage)).is_equal(0)
	assert_int(int(player.ElectricEelChainHits)).is_equal(5)
	_assert_damage_range(hp_main2 - int(main_dummy.Health.CurrentHealth), 32,
		"Electric Eel consumed proc hit")

	# Possession: 25 tag crit10, proc spawns Projectile 1045, which chains 3 hits.
	await _clear_combat()
	player.ResetAccessoryTagStackForTest()
	player.ResetWhipTagProcsForTest()
	player.WhipTagCritRollOverrideForTest = 50.0
	var target = _spawn_dummy(world, origin)
	player.ApplyWhipTagToTarget(target, "MoonLordWhip")
	assert_bool(player.IsWhipTagProcActiveForTest(target, "MoonLordWhip")).is_true()
	var hp_target := int(target.Health.CurrentHealth)
	final_damage = int(player.ApplyWhipTagMinionHitForTest(target, 20, true))
	assert_int(final_damage).is_equal(45)
	assert_int(int(player.WhipProcLastTagBonusForTest)).is_equal(25)
	assert_int(int(player.WhipPossessionProcs)).is_equal(1)
	assert_int(int(player.MoonLordWhipProcSpawns)).is_equal(1)
	assert_bool(player.IsWhipTagProcActiveForTest(target, "MoonLordWhip")).is_false()
	_assert_damage_range(hp_target - int(target.Health.CurrentHealth), 45,
		"Possession 20+25 hit")
	var procs := _all_group("whip_tag_possession_proc")
	assert_int(procs.size()).is_equal(1)
	if procs.size() == 1:
		var proc = procs[0]
		assert_int(int(proc.Damage)).is_equal(20)
		assert_int(int(proc.Ai1)).is_equal(0)
		var sprite = proc.get_node_or_null("MoonLordWhipProcSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal("Projectile_1045")
			assert_int(int(sprite.TotalFrames)).is_equal(4)
	var hp_after_main := int(target.Health.CurrentHealth)
	var proc_done := false
	for _i in range(180):
		await get_tree().physics_frame
		if int(player.MoonLordWhipProcHits) >= 3:
			proc_done = true
			break
	assert_bool(proc_done).override_failure_message(
		"Possession Projectile 1045 should chain 3 hits; hits=%d spawns=%d chains=%d" % [
			int(player.MoonLordWhipProcHits), int(player.MoonLordWhipProcSpawns),
			int(player.MoonLordWhipProcChainSpawns)]).is_true()
	assert_int(int(player.MoonLordWhipProcHits)).is_equal(3)
	assert_bool(int(player.MoonLordWhipProcChainSpawns) >= 2).is_true()
	var extra_dealt := hp_after_main - int(target.Health.CurrentHealth)
	assert_bool(extra_dealt >= 40).override_failure_message(
		"3 Possession proc hits should deal ~60 damage, got %d" % extra_dealt).is_true()
	# Proc consumed: next tagged hit gets tag 25 only, no new 1045.
	var spawns_before := int(player.MoonLordWhipProcSpawns)
	final_damage = int(player.ApplyWhipTagMinionHitForTest(target, 20, true))
	assert_int(final_damage).is_equal(45)
	assert_int(int(player.MoonLordWhipProcSpawns)).is_equal(spawns_before)
	assert_int(int(player.WhipPossessionProcs)).is_equal(1)

	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_magic_projectile_path_integrates_whip_tag_procs() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	var dummy = _spawn_dummy(world, player.global_position + Vector3(2.0, 0.0, 0.0))
	player.ApplyWhipTagToTarget(dummy, "FireWhip")
	assert_bool(player.IsWhipTagProcActiveForTest(dummy, "FireWhip")).is_true()
	var probe = load("res://src/items/MagicProjectile.cs").new()
	probe.OwnerPlayer = player
	probe.Kind = 3 # DamageType.Summon
	probe.Damage = 20
	probe.PierceRemaining = 1
	probe.Velocity = Vector3.ZERO
	probe.LifeSeconds = 0.3
	probe.CollisionRadius = 0.9
	probe.SkipLegacySpecDefaults = true
	probe.SourceItemId = "WhipTagProbe"
	world.add_child(probe)
	probe.global_position = dummy.global_position + Vector3.UP * 0.7
	var hit := false
	for _i in range(20):
		await get_tree().physics_frame
		if int(player.FirecrackerProcs) >= 1:
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"MagicProjectile summon hit should trigger Firecracker tag proc").is_true()
	assert_int(int(player.FirecrackerExplosionSpawns)).is_equal(1)
	assert_bool(_all_group("whip_tag_fire_explosion").size() >= 1).is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)
