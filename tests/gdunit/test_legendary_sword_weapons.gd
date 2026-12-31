class_name TestLegendarySwordWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2:
# - Starfury 65: useTime 40 / useAnimation 20, no autoReuse, melee swing + Projectile 9
#   falling star spawned 600 px above player near cursor X, speed 25 px/tick scaled
#   by melee speed, damage = weapon damage * 1.5, knockback 0, penetrate 2,
#   aiStyle 5 alpha 150 then fade to 0 after crossing ai[1].
# - Terra Blade 757: useTime/Animation 18, autoReuse, noMelee, shootsEveryUse:
#   Projectile 984 aiStyle190 spin slash (18 ticks, scale 1..1.6, penetrate 3,
#   local immunity -1) + Projectile 985 aiStyle191 Terra Beam (60 px/tick fixed,
#   ai1=18, ai2=scale, damage off after tick 34.25, localAI0 += 3 then, dies by
#   tick 43, 0.94 drag, wall dampening, penetrate -1, local immunity -1).
# - Meowmere 3063: useTime/Animation 14, autoReuse, melee swing + Projectile 502
#   cat (1.25x damage, 12 px/tick scaled by melee speed, penetrate 5, local
#   immunity 10 ticks, gravity 0.2 px/tick after 20 ticks, terrain bounce ai0 1..5
#   reflecting axes, bounce AoE radius 20+4*bounce px, dies after 5th bounce).
# - Star Wrath 3065: useTime/Animation 16, autoReuse, melee swing + 3 Projectile
#   503 stars (600/700/800 px above player, 0..400 px scatter, speed 8 px/tick
#   scaled by melee speed, damage 170, KB 6.5, penetrate 2, local immunity 15,
#   extraUpdates 1, aiStyle 5 alpha).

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
	player.ResetLegendarySwordWeaponsForTest()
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
		"falling_star", "meowmere_projectile", "terra_blade_beam", "true_sword_slash",
		"moon_event_enemy", "enemy", "dropped_item",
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
	assert_object(dummy).override_failure_message("Failed to spawn legendary sword dummy").is_not_null()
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

func _group_for_projectile(group_name: String, projectile_id: int) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group(group_name):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and int(node.ProjectileId) == projectile_id:
			out.append(node)
	return out

func _group_count(group_name: String) -> int:
	var count := 0
	for node in get_tree().get_nodes_in_group(group_name):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			count += 1
	return count

func test_starfury_falling_star_vanilla_mechanics() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	for entry in [[9, 22, 24], [250, 14, 32], [502, 24, 24], [503, 34, 90], [984, 170, 680], [985, 170, 680]]:
		var path := "res://resources/images/Projectile_%d.png" % int(entry[0])
		assert_bool(ResourceLoader.exists(path)).override_failure_message("Missing sprite " + path).is_true()
		var tex: Texture2D = load(path)
		assert_int(tex.get_width()).is_equal(int(entry[1]))
		assert_int(tex.get_height()).is_equal(int(entry[2]))

	_select(player, "Starfury", 1)
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("Starfury"))).is_equal(1)
	_close(float(player.GetUseCooldownForTest()), 40.0 / 60.0, "Starfury useTime 40 ticks")
	_close(float(player.LastSwingDuration), 20.0 / 60.0, "Starfury useAnimation 20 ticks")
	assert_int(int(player.StarfuryStarsSpawnedForTest)).is_equal(1)
	var stars := _group_for_projectile("falling_star", 9)
	assert_int(stars.size()).is_equal(1)
	var star = stars[0] if stars.size() == 1 else null
	assert_object(star).is_not_null()
	if star == null:
		await Helper.dispose_world(self, world)
		return
	star.set_physics_process(false)
	assert_int(int(star.Damage)).is_equal(37)
	_close(float(star.Knockback), 0.0, "Starfury star knockback 0")
	assert_int(int(star.PierceRemaining)).is_equal(2)
	assert_int(int(star.ExtraUpdates)).is_equal(0)
	_close(float(star.VelocityPxPerTick.length()), 25.0, "Starfury star speed 25 px/tick")
	_close(star.global_position.y - player.global_position.y, 600.0 * (0.5 / 16.0) + 0.95,
		"Starfury spawn 600 px above player")
	assert_bool(float(star.VelocityPxPerTick.y) < 0.0).override_failure_message(
		"Starfury star should fall toward the aim point").is_true()
	var aim_delta: Vector3 = star.global_position + star.VelocityPxPerTick.normalized() * 5.0
	assert_bool(aim_delta.y < star.global_position.y).is_true()

	# Before reaching ai[1]: alpha 150 (vanilla semi-transparent), tile collision off.
	star.StepTicksForTest(1)
	_close(float(star.CurrentAlpha), 150.0, "Starfury alpha 150 above target", 0.1)
	assert_bool(bool(star.TileCollisionActive)).override_failure_message(
		"Starfury tile collision should stay off above ai[1]").is_false()

	# Two targets on the falling path: penetrate 2 kills the star after two hits.
	var dir: Vector3 = star.VelocityPxPerTick.normalized()
	var target_a = _spawn_dummy(world, star.global_position + dir * 2.2 - Vector3.UP * 0.6)
	var target_b = _spawn_dummy(world, star.global_position + dir * 4.6 - Vector3.UP * 0.6)
	await get_tree().physics_frame
	await get_tree().physics_frame
	star.StepTicksForTest(14)
	assert_int(int(target_a.Health.CurrentHealth)).is_less(500000)
	assert_int(int(target_b.Health.CurrentHealth)).is_less(500000)
	assert_int(int(star.HitsRegistered)).is_equal(2)
	assert_bool(bool(star.Finished)).override_failure_message(
		"Starfury star penetrate 2 should finish after two targets").is_true()
	var dealt_a := 500000 - int(target_a.Health.CurrentHealth)
	var dealt_b := 500000 - int(target_b.Health.CurrentHealth)
	assert_bool(dealt_a >= 28 and dealt_a <= 50).override_failure_message(
		"Starfury star damage should be 1.5x 25 = 37 (+-variance), got %d" % dealt_a).is_true()
	assert_bool(dealt_b >= 28 and dealt_b <= 50).override_failure_message(
		"Starfury second target damage should be ~37, got %d" % dealt_b).is_true()
	await _clear_combat()

	# Feral Claws (12% melee speed) scales swing, cooldown and projectile speed.
	player.GiveItem("FeralClaws", 1)
	assert_bool(player.EquipAccessory("FeralClaws")).is_true()
	_select(player, "Starfury", 1)
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 40.0 / 60.0 / 1.12, "Starfury cooldown with melee speed")
	_close(float(player.LastSwingDuration), 20.0 / 60.0 / 1.12, "Starfury swing with melee speed")
	var speed_stars := _group_for_projectile("falling_star", 9)
	var speed_star = speed_stars[0] if speed_stars.size() == 1 else null
	if speed_star != null:
		_close(float(speed_star.VelocityPxPerTick.length()), 25.0 * 1.12,
			"Starfury speed scales with melee speed", 0.05)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_terra_blade_slash_and_beam_vanilla_mechanics() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	_select(player, "TerraBlade", 1)
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("TerraBlade"))).is_equal(1)
	_close(float(player.GetUseCooldownForTest()), 18.0 / 60.0, "Terra Blade useTime 18 ticks")
	_close(float(player.LastSwingDuration), 18.0 / 60.0, "Terra Blade useAnimation 18 ticks")
	assert_int(int(player.TerraBladeSlashesSpawnedForTest)).is_equal(1)
	assert_int(int(player.TerraBladeBeamsSpawnedForTest)).is_equal(1)
	var slashes := _group_for_projectile("true_sword_slash", 984)
	var beams := _group_for_projectile("terra_blade_beam", 985)
	assert_int(slashes.size()).is_equal(1)
	assert_int(beams.size()).is_equal(1)
	var slash = slashes[0] if slashes.size() == 1 else null
	var beam = beams[0] if beams.size() == 1 else null
	assert_object(slash).is_not_null()
	assert_object(beam).is_not_null()
	if slash == null or beam == null:
		await Helper.dispose_world(self, world)
		return
	slash.set_physics_process(false)
	beam.set_physics_process(false)
	assert_int(int(slash.Damage)).is_equal(85)
	_close(float(slash.Knockback), 6.5, "Terra Blade slash KB 6.5")
	assert_int(int(slash.MaxTargets)).is_equal(3)
	assert_int(int(slash.VisualLayerCount)).is_equal(7)
	_close(float(slash.DurationSeconds), 18.0 / 60.0, "Terra Blade 984 ai1 18 ticks")

	assert_int(int(beam.Damage)).is_equal(85)
	_close(float(beam.Knockback), 6.5, "Terra Blade beam KB 6.5")
	_close(float(beam.VelocityPxPerTick.length()), 60.0, "Terra Blade 985 initial 60 px/tick")
	_close(float(beam.Ai1Ticks), 18.0, "Terra Blade beam ai1 18")
	_close(float(beam.MaxDurationTicks), 43.0, "Terra Blade beam localAI0 limit 43")
	_close(float(beam.DamageDisableTicks), 34.25, "Terra Blade beam damage disable 34.25")
	assert_bool(bool(beam.DamageActive)).is_true()
	assert_int(int(beam.VisualLayerCount)).is_equal(9)
	_close(float(beam.CurrentScale), 1.5, "Terra Blade beam initial scale 1.5")

	# Beam sweeps a target 3 world ahead; damage stays active through tick 34.
	var beam_dir: Vector3 = beam.VelocityPxPerTick.normalized()
	var target = _spawn_dummy(world, beam.global_position + beam_dir * 3.0 - Vector3.UP * 0.6)
	await get_tree().physics_frame
	await get_tree().physics_frame
	beam.StepTicksForTest(6)
	assert_int(int(target.Health.CurrentHealth)).override_failure_message(
		"Terra Blade beam should damage target in path").is_less(500000)
	assert_int(int(beam.HitsRegistered)).is_equal(1)
	assert_str(str(beam.LastHitTypeId)).is_equal(str(target.TypeId))
	assert_bool(bool(beam.DamageActive)).is_true()
	assert_bool(bool(beam.Finished)).is_false()
	assert_bool(float(beam.VelocityPxPerTick.length()) < 60.0).override_failure_message(
		"Terra Blade beam should slow down 0.94/tick").is_true()
	_close(float(beam.CurrentScale), 1.5, "Terra Blade beam scale holds 1.5 before tick 7.2", 0.01)
	_close(float(beam.ElapsedTicks), 6.0, "Terra Blade beam elapsed ticks")

	# Once damage turns off at tick >= 34.25 a fresh target in the path is ignored.
	beam.StepTicksForTest(29)
	assert_bool(bool(beam.DamageActive)).override_failure_message(
		"Terra Blade beam damage must be off after tick 34.25").is_false()
	assert_bool(bool(beam.Finished)).is_false()
	assert_bool(float(beam.CurrentScale) < 1.5).override_failure_message(
		"Terra Blade beam scale should shrink after tick 7.2").is_true()
	var fresh_dir: Vector3 = beam.VelocityPxPerTick.normalized()
	var target_b = _spawn_dummy(world, beam.global_position + fresh_dir * 1.2 - Vector3.UP * 0.6)
	await get_tree().physics_frame
	beam.StepTicksForTest(2)
	assert_int(int(target_b.Health.CurrentHealth)).override_failure_message(
		"Terra Blade beam must not damage after damage is disabled").is_equal(500000)
	beam.StepTicksForTest(4)
	assert_bool(bool(beam.Finished)).override_failure_message(
		"Terra Blade 985 beam should finish when localAI0 reaches 43").is_true()
	await _clear_combat()

	# Feral Claws scales swing/cooldown/slash duration but not 985 beam speed.
	player.GiveItem("FeralClaws", 1)
	assert_bool(player.EquipAccessory("FeralClaws")).is_true()
	_select(player, "TerraBlade", 1)
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 18.0 / 60.0 / 1.12, "Terra Blade cooldown with melee speed")
	_close(float(player.LastSwingDuration), 18.0 / 60.0 / 1.12, "Terra Blade swing with melee speed")
	var fast_slashes := _group_for_projectile("true_sword_slash", 984)
	var fast_beams := _group_for_projectile("terra_blade_beam", 985)
	if fast_slashes.size() == 1:
		_close(float(fast_slashes[0].DurationSeconds), 18.0 / 60.0 / 1.12,
			"Terra Blade 984 duration with melee speed")
	if fast_beams.size() == 1:
		_close(float(fast_beams[0].VelocityPxPerTick.length()), 60.0,
			"Terra Blade 985 speed ignores melee speed")
	await _clear_combat()

	# 984 spin slash penetrates at most 3 targets.
	player.ClearEquippedGear()
	var ring: Array = []
	for i in range(4):
		var angle := float(i) * TAU / 4.0
		ring.append(_spawn_dummy(world,
			player.global_position + Vector3(cos(angle), 0.0, sin(angle)) * 2.2))
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "TerraBlade", 1)
	player.UseSelectedItem()
	var ring_slashes := _group_for_projectile("true_sword_slash", 984)
	var ring_slash = ring_slashes[0] if ring_slashes.size() == 1 else null
	var captured_hits := 0
	for _i in range(28):
		await get_tree().physics_frame
		if is_instance_valid(ring_slash):
			captured_hits = int(ring_slash.HitsRegistered)
	assert_int(captured_hits).override_failure_message(
		"Terra Blade 984 penetrate 3 should cap at 3 targets").is_equal(3)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_meowmere_cat_gravity_direct_hit_and_bounces() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	_select(player, "Meowmere", 1)
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("Meowmere"))).is_equal(1)
	_close(float(player.GetUseCooldownForTest()), 14.0 / 60.0, "Meowmere useTime 14 ticks")
	_close(float(player.LastSwingDuration), 14.0 / 60.0, "Meowmere useAnimation 14 ticks")
	assert_int(int(player.MeowmereProjectilesSpawnedForTest)).is_equal(1)
	var cats := get_tree().get_nodes_in_group("meowmere_projectile")
	assert_int(cats.size()).is_equal(1)
	var cat = cats[0] if cats.size() == 1 else null
	assert_object(cat).is_not_null()
	if cat == null:
		await Helper.dispose_world(self, world)
		return
	cat.set_physics_process(false)
	assert_int(int(cat.Damage)).is_equal(250)
	assert_int(int(cat.PierceRemaining)).is_equal(5)
	assert_int(int(cat.LocalHitCooldownTicks)).is_equal(10)
	_close(float(cat.VelocityPxPerTick.length()), 12.0, "Meowmere speed 12 px/tick")

	# Gravity begins after 20 ticks: +0.2 px/tick downward every tick.
	cat.StepTicksForTest(19)
	var y_at_19 := float(cat.VelocityPxPerTick.y)
	cat.StepTicksForTest(1)
	assert_int(int(cat.GravityAge)).is_equal(20)
	_close(float(cat.VelocityPxPerTick.y), y_at_19 - 0.2, "Meowmere gravity tick 20", 0.001)
	cat.StepTicksForTest(5)
	_close(float(cat.VelocityPxPerTick.y), y_at_19 - 1.2, "Meowmere gravity tick 25", 0.01)

	# Direct projectile hit uses local immunity, consume one of 5 penetrate.
	var dir: Vector3 = cat.VelocityPxPerTick.normalized()
	var direct_target = _spawn_dummy(world, cat.global_position + dir * 1.0 - Vector3.UP * 0.6)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(direct_target.Health.CurrentHealth)
	cat.StepTicksForTest(3)
	assert_int(int(direct_target.Health.CurrentHealth)).override_failure_message(
		"Meowmere cat should hit direct target").is_less(hp_before)
	assert_int(int(cat.DirectHits)).is_greater_equal(1)
	assert_int(int(cat.PierceRemaining)).is_less_equal(4)
	assert_str(str(cat.LastHitTypeId)).is_equal(str(direct_target.TypeId))
	await _clear_combat()

	# Bounce branch: reflect axes, growing AoE radius 20+4*bounce, local immunity.
	_select(player, "Meowmere", 1)
	player.UseSelectedItem()
	var bounce_cats := get_tree().get_nodes_in_group("meowmere_projectile")
	var bcat = bounce_cats[0] if bounce_cats.size() == 1 else null
	assert_object(bcat).is_not_null()
	if bcat == null:
		await Helper.dispose_world(self, world)
		return
	bcat.set_physics_process(false)
	bcat.VelocityPxPerTick = Vector3(6.0, -8.0, 0.0)
	var bounce_target = _spawn_dummy(world, bcat.global_position - Vector3.UP * 0.6)
	await get_tree().physics_frame
	await get_tree().physics_frame
	bcat.ApplyTerrainBounceForTest(Vector3.UP)
	assert_int(int(bcat.BounceCount)).is_equal(1)
	_close(float(bcat.LastBounceRadiusPx), 24.0, "Meowmere bounce 1 radius 24 px")
	_close(float(bcat.VelocityPxPerTick.x), 6.0, "Meowmere bounce keeps X")
	_close(float(bcat.VelocityPxPerTick.y), 8.0, "Meowmere bounce reflects Y")
	assert_int(int(bcat.BounceHits)).is_equal(1)
	var bounce_hp := int(bounce_target.Health.CurrentHealth)
	assert_int(bounce_hp).is_less(500000)
	assert_bool(bool(bcat.Finished)).is_false()

	# Local immunity (10 ticks) blocks an immediate second bounce hit.
	bcat.ApplyTerrainBounceForTest(Vector3.UP)
	assert_int(int(bcat.BounceCount)).is_equal(2)
	_close(float(bcat.LastBounceRadiusPx), 28.0, "Meowmere bounce 2 radius 28 px")
	assert_int(int(bcat.BounceHits)).is_equal(1)
	assert_int(int(bounce_target.Health.CurrentHealth)).is_equal(bounce_hp)

	bcat.VelocityPxPerTick = Vector3.ZERO
	bcat.StepTicksForTest(10)
	var bounce_target2 = _spawn_dummy(world, bcat.global_position - Vector3.UP * 0.6)
	await get_tree().physics_frame
	await get_tree().physics_frame
	bcat.ApplyTerrainBounceForTest(Vector3.UP)
	assert_int(int(bcat.BounceCount)).is_equal(3)
	_close(float(bcat.LastBounceRadiusPx), 32.0, "Meowmere bounce 3 radius 32 px")
	assert_int(int(bcat.BounceHits)).is_equal(2)
	assert_int(int(bounce_target2.Health.CurrentHealth)).is_less(500000)

	bcat.ApplyTerrainBounceForTest(Vector3.UP)
	assert_int(int(bcat.BounceCount)).is_equal(4)
	_close(float(bcat.LastBounceRadiusPx), 36.0, "Meowmere bounce 4 radius 36 px")
	var bounce_target3 = _spawn_dummy(world, bcat.global_position - Vector3.UP * 0.6)
	await get_tree().physics_frame
	await get_tree().physics_frame
	bcat.VelocityPxPerTick = Vector3(0.0, -5.0, 0.0)
	var pos_before_final: Vector3 = bcat.global_position
	bcat.ApplyTerrainBounceForTest(Vector3.UP)
	assert_int(int(bcat.BounceCount)).is_equal(5)
	_close(float(bcat.LastBounceRadiusPx), 40.0, "Meowmere bounce 5 radius 40 px")
	_close(bcat.global_position.y, pos_before_final.y - 5.0 * (0.5 / 16.0),
		"Meowmere 5th bounce moves one final velocity step", 0.01)
	assert_int(int(bounce_target3.Health.CurrentHealth)).is_less(500000)
	assert_bool(bool(bcat.Finished)).override_failure_message(
		"Meowmere cat should die after its 5th bounce").is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_star_wrath_three_falling_stars_vanilla_mechanics() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	_select(player, "StarWrath", 1)
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("StarWrath"))).is_equal(1)
	_close(float(player.GetUseCooldownForTest()), 16.0 / 60.0, "Star Wrath useTime 16 ticks")
	_close(float(player.LastSwingDuration), 16.0 / 60.0, "Star Wrath useAnimation 16 ticks")
	assert_int(int(player.StarWrathStarsSpawnedForTest)).is_equal(3)
	var stars := _group_for_projectile("falling_star", 503)
	assert_int(stars.size()).is_equal(3)
	if stars.size() != 3:
		await Helper.dispose_world(self, world)
		return
	var star_ys: Array = []
	var center_y: float = player.global_position.y + 0.95
	for star in stars:
		star.set_physics_process(false)
		assert_int(int(star.Damage)).is_equal(170)
		_close(float(star.Knockback), 6.5, "Star Wrath KB 6.5")
		assert_int(int(star.PierceRemaining)).is_equal(2)
		assert_int(int(star.ExtraUpdates)).is_equal(1)
		assert_bool(bool(star.UsesLocalImmunity)).is_true()
		assert_int(int(star.LocalHitCooldownUpdates)).is_equal(15)
		assert_bool(float(star.VelocityPxPerTick.y) < 0.0).is_true()
		assert_bool(float(star.VelocityPxPerTick.length()) >= 7.0 \
			and float(star.VelocityPxPerTick.length()) <= 9.0).override_failure_message(
			"Star Wrath speed should be 8 px/tick (+-0.8 jitter), got %.2f" % float(star.VelocityPxPerTick.length())).is_true()
		assert_bool(float(star.TargetY) >= center_y + 200.0 * (0.5 / 16.0) - 0.01).is_true()
		star_ys.append(float(star.global_position.y))
	star_ys.sort()
	_close(float(star_ys[0]), center_y + 600.0 * (0.5 / 16.0), "Star Wrath star 1 height 600 px", 0.1)
	_close(float(star_ys[1]) - float(star_ys[0]), 100.0 * (0.5 / 16.0),
		"Star Wrath star 2 height 700 px", 0.1)
	_close(float(star_ys[2]) - float(star_ys[1]), 100.0 * (0.5 / 16.0),
		"Star Wrath star 3 height 800 px", 0.1)

	# extraUpdates 1: one tick runs two updates; alpha 255 -> 225 after first tick.
	var probe = stars[0]
	probe.StepTicksForTest(1)
	assert_int(int(probe.UpdatesElapsed)).is_equal(2)
	_close(float(probe.ElapsedTicks), 1.0, "Star Wrath extraUpdates 1 elapsed ticks")
	_close(float(probe.CurrentAlpha), 225.0, "Star Wrath alpha after 1 tick", 0.1)
	assert_bool(bool(probe.TileCollisionActive)).is_false()
	probe.StepTicksForTest(9)
	_close(float(probe.CurrentAlpha), 150.0, "Star Wrath alpha floors at 150 above ai1", 0.1)
	_close(float(probe.CurrentOpacity), 105.0 / 255.0, "Star Wrath opacity above ai1", 0.01)

	# Hit test: place dummy on the star's path and step into it.
	var dir: Vector3 = probe.VelocityPxPerTick.normalized()
	var target = _spawn_dummy(world, probe.global_position + dir * 1.5 - Vector3.UP * 0.6)
	await get_tree().physics_frame
	await get_tree().physics_frame
	probe.StepTicksForTest(12)
	assert_int(int(target.Health.CurrentHealth)).override_failure_message(
		"Star Wrath falling star should hit target").is_less(500000)
	assert_int(int(probe.HitsRegistered)).is_greater_equal(1)
	assert_str(str(probe.LastHitTypeId)).is_equal(str(target.TypeId))
	assert_int(int(probe.PierceRemaining)).is_less_equal(1)
	var dealt := 500000 - int(target.Health.CurrentHealth)
	assert_bool(dealt >= 140 and dealt <= 210).override_failure_message(
		"Star Wrath damage should be ~170 (+-variance/crit), got %d" % dealt).is_true()

	# Feral Claws scales cooldown/swing and falling star speed by melee speed.
	await _clear_combat()
	player.GiveItem("FeralClaws", 1)
	assert_bool(player.EquipAccessory("FeralClaws")).is_true()
	_select(player, "StarWrath", 1)
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 16.0 / 60.0 / 1.12, "Star Wrath cooldown with melee speed")
	_close(float(player.LastSwingDuration), 16.0 / 60.0 / 1.12, "Star Wrath swing with melee speed")
	var fast_stars := _group_for_projectile("falling_star", 503)
	if fast_stars.size() == 3:
		for star in fast_stars:
			var speed := float(star.VelocityPxPerTick.length())
			assert_bool(speed >= 8.0 * 1.12 - 0.9 and speed <= 8.0 * 1.12 + 0.9) \
				.override_failure_message("Star Wrath speed should scale with melee speed, got %.2f" % speed).is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)
