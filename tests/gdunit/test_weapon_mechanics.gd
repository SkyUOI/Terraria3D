class_name TestWeaponMechanics
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COMBAT-WEAPONS-UNIQUE-BEHAVIOR:
# 1. Guided/channeled staves (Magic Missile / Rainbow Rod / Flamelash) steer toward the
#    owner's aim; homing projectiles (Spirit Flame / Nebula Blaze / Bat Scepter) track targets.
# 2. Local vs global NPC immunity frames: generic projectiles respect the global 0.66s i-frame;
#    local/static immunity weapons bypass it and honor their own per-target cooldowns.
# 3. Terrarian/Kraken yoyo hovers at max range while use is held (following aim) with a chain
#    visual; Flairon flail extends/retracts with 10-tick local immunity and homing bubbles.
# 4. Whip tags use vanilla per-item tag damage/crit/duration, sweep multiple targets and expire.
# 5. Summoned minions have independent AI profiles (ranged Imp/Pygmy/MiniTwin/Xeno, swooping
#    Raven, dashing Terraprisma, vortex Sharknado, fast Blade Staff stabs) and respect tag expiry.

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
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.ClearWeaponHitImmunityForTest()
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
	var cam: Camera3D = get_tree().root.get_camera_3d()
	return cam

func _clear_combat() -> void:
	for group in ["magic_projectile", "summon_minion", "yoyo_projectile", "moon_event_enemy", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn weapon test dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
	return dummy

func _use(player: CharacterBody3D, item_id: String) -> void:
	player.ResetUseCooldownForTest()
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.UseSelectedItem()

func _projectiles() -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			out.append(node)
	return out

func _single_projectile(item_id: String) -> Node:
	for node in _projectiles():
		if str(node.SourceItemId) == item_id:
			return node
	return null

func test_guided_staves_and_homing_projectiles() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	assert_object(cam).is_not_null()
	await _clear_combat()

	# Magic Missile / Rainbow Rod / Flamelash cast with vanilla mana costs and steer to aim.
	var guided_cases := [["MagicMissile", 14], ["RainbowRod", 21], ["Flamelash", 21]]
	for entry in guided_cases:
		var item_id: String = str(entry[0])
		var expected_cost: int = int(entry[1])
		await _clear_combat()
		player.Mana = 200
		player.UseAimOverrideForTest = true
		player.AimOverrideForTest = Vector3.FORWARD
		player.ClearMainInventory()
		player.GiveItem(item_id, 1)
		assert_bool(player.SelectItemById(item_id)).is_true()
		assert_int(int(player.GetMagicManaCost(item_id))).is_equal(expected_cost)
		player.ResetUseCooldownForTest()
		player.UseSelectedItem()
		await get_tree().process_frame
		assert_int(int(player.Mana)).override_failure_message(
			"%s should consume %d mana" % [item_id, expected_cost]).is_equal(200 - expected_cost)
		var bolt = _single_projectile(item_id)
		assert_object(bolt).override_failure_message("%s projectile missing" % item_id).is_not_null()
		if bolt != null:
			assert_bool(bool(bolt.GuidedByOwner)).is_true()
			var expected_sprite := "Projectile_34" if item_id == "Flamelash" else ("Projectile_79" if item_id == "RainbowRod" else "Projectile_16")
			assert_str(str(bolt.SpriteName)).is_equal(expected_sprite)
			assert_int(int(bolt.SpriteFrames)).is_equal(8 if item_id == "Flamelash" else 1)
			assert_bool(absf(float(bolt.GuidedSpeed) - 11.25) < 0.05).is_true()
			for _i in range(3):
				await get_tree().physics_frame
			assert_int(int(bolt.GuidedSteeringTicks)).is_greater(0)
			# Turn the player's aim 90 degrees right; the guided bolt must steer toward +X.
			player.AimOverrideForTest = Vector3.RIGHT
			for _i in range(22):
				await get_tree().physics_frame
			var velocity: Vector3 = bolt.Velocity
			assert_bool(velocity.x > absf(velocity.z) * 0.5).override_failure_message(
				"%s did not steer toward the new aim (velocity=%s)" % [item_id, str(velocity)]).is_true()
			bolt.queue_free()
	await _clear_combat()

	# Spirit Flame (Projectile 659): slow homing projectile steers from forward toward a side target.
	var spirit_target = _spawn_dummy(world,
		cam.global_position + Vector3(8.0, 0.0, -14.0))
	if spirit_target != null:
		await get_tree().physics_frame
		player.Mana = 200
		player.UseAimOverrideForTest = true
		player.AimOverrideForTest = Vector3.FORWARD
		player.ClearMainInventory()
		player.GiveItem("SpiritFlame", 1)
		assert_bool(player.SelectItemById("SpiritFlame")).is_true()
		assert_int(int(player.GetMagicManaCost("SpiritFlame"))).is_equal(14)
		player.ResetUseCooldownForTest()
		player.UseSelectedItem()
		await get_tree().process_frame
		var spirit = _single_projectile("SpiritFlame")
		assert_object(spirit).is_not_null()
		if spirit != null:
			assert_bool(float(spirit.HomingRange) > 10.0).is_true()
			assert_str(str(spirit.SpriteName)).is_equal("Projectile_659")
			assert_int(int(spirit.SpriteFrames)).is_equal(6)
			# Initial velocity points forward (-Z); homing toward +X target builds +X velocity.
			for _i in range(45):
				await get_tree().physics_frame
			assert_bool(is_instance_valid(spirit)).override_failure_message(
				"Spirit Flame expired before homing could be observed").is_true()
			if is_instance_valid(spirit):
				assert_bool(spirit.Velocity.x > 1.0).override_failure_message(
					"Spirit Flame did not home toward side target (velocity=%s)" % str(spirit.Velocity)).is_true()
			spirit.queue_free()
	await Helper.dispose_world(self, world)

func test_local_and_global_immunity_frames() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	# Global i-frame: two ordinary projectiles overlapping the same target only deal one hit.
	player.ClearWeaponHitImmunityForTest()
	var dummy_g = _spawn_dummy(world, player.global_position + Vector3(0.0, 1.0, -4.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	if dummy_g != null:
		var hp_before: int = int(dummy_g.Health.CurrentHealth)
		var g1 = load("res://src/items/MagicProjectile.cs").new()
		g1.OwnerPlayer = player
		g1.Damage = 10
		g1.PierceRemaining = 5
		g1.LifeSeconds = 2.0
		g1.CollisionRadius = 1.5
		g1.Velocity = Vector3.ZERO
		g1.Kind = 2 # Magic
		world.add_child(g1)
		g1.global_position = dummy_g.global_position
		var g2 = load("res://src/items/MagicProjectile.cs").new()
		g2.OwnerPlayer = player
		g2.Damage = 10
		g2.PierceRemaining = 5
		g2.LifeSeconds = 2.0
		g2.CollisionRadius = 1.5
		g2.Velocity = Vector3.ZERO
		g2.Kind = 2
		world.add_child(g2)
		g2.global_position = dummy_g.global_position
		for _i in range(4):
			await get_tree().physics_frame
		var hp_after: int = int(dummy_g.Health.CurrentHealth)
		assert_bool(bool(g1.LastHitBypassedGlobalIFrame)).is_false()
		assert_int(hp_before - hp_after).override_failure_message(
			"Two ordinary projectiles sharing a global i-frame should only hit once (delta=%d)" % (hp_before - hp_after)).is_equal(10)
		g1.queue_free()
		g2.queue_free()
		dummy_g.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

	# Local immunity: one piercing projectile repeats hits faster than the global 0.66s i-frame.
	player.ClearWeaponHitImmunityForTest()
	var dummy_l = _spawn_dummy(world, player.global_position + Vector3(0.0, 1.0, -4.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	if dummy_l != null:
		var hp_before_l: int = int(dummy_l.Health.CurrentHealth)
		var local_proj = load("res://src/items/MagicProjectile.cs").new()
		local_proj.OwnerPlayer = player
		local_proj.Damage = 10
		local_proj.PierceRemaining = 10
		local_proj.LifeSeconds = 2.0
		local_proj.CollisionRadius = 1.5
		local_proj.Velocity = Vector3.ZERO
		local_proj.Kind = 2
		local_proj.UsesLocalNPCImmunity = true
		local_proj.LocalHitCooldownSeconds = 0.12
		world.add_child(local_proj)
		local_proj.global_position = dummy_l.global_position
		await get_tree().create_timer(0.5).timeout
		assert_int(int(local_proj.LocalImmunityHits)).override_failure_message(
			"Local immunity projectile should hit multiple times within the global i-frame").is_greater_equal(2)
		assert_bool(bool(local_proj.LastHitBypassedGlobalIFrame)).is_true()
		var hp_after_l: int = int(dummy_l.Health.CurrentHealth)
		assert_int(hp_before_l - hp_after_l).is_equal(int(local_proj.LocalImmunityHits) * 10)
		local_proj.queue_free()
		dummy_l.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

	# Static immunity: two different projectile instances sharing ImmunityKey only one hits per window.
	player.ClearWeaponHitImmunityForTest()
	var dummy_s = _spawn_dummy(world, player.global_position + Vector3(0.0, 1.0, -4.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	if dummy_s != null:
		var hp_before_s: int = int(dummy_s.Health.CurrentHealth)
		var s1 = load("res://src/items/MagicProjectile.cs").new()
		s1.OwnerPlayer = player
		s1.Damage = 10
		s1.PierceRemaining = 2
		s1.LifeSeconds = 2.0
		s1.CollisionRadius = 1.5
		s1.Velocity = Vector3.ZERO
		s1.Kind = 2
		s1.UsesStaticNPCImmunity = true
		s1.ImmunityKey = "StaticTestA"
		s1.StaticHitCooldownSeconds = 0.5
		world.add_child(s1)
		s1.global_position = dummy_s.global_position
		var s2 = load("res://src/items/MagicProjectile.cs").new()
		s2.OwnerPlayer = player
		s2.Damage = 10
		s2.PierceRemaining = 2
		s2.LifeSeconds = 2.0
		s2.CollisionRadius = 1.5
		s2.Velocity = Vector3.ZERO
		s2.Kind = 2
		s2.UsesStaticNPCImmunity = true
		s2.ImmunityKey = "StaticTestA"
		s2.StaticHitCooldownSeconds = 0.5
		world.add_child(s2)
		s2.global_position = dummy_s.global_position
		for _i in range(4):
			await get_tree().physics_frame
		var hp_after_s: int = int(dummy_s.Health.CurrentHealth)
		assert_int(hp_before_s - hp_after_s).override_failure_message(
			"Static immunity with the same key should only apply one hit per window").is_equal(10)
		assert_int(int(s1.StaticImmunityHits) + int(s2.StaticImmunityHits)).is_equal(1)
		s1.queue_free()
		s2.queue_free()
		dummy_s.queue_free()
	await Helper.dispose_world(self, world)

func test_yoyo_hover_chain_and_flairon_flail() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.ClearWeaponHitImmunityForTest()
	player.UseHeldOverrideForTest = true

	# Terrarian yoyo: flies out, hovers at max range while held and follows the aim direction.
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	_use(player, "Terrarian")
	await get_tree().process_frame
	var yoyos = get_tree().get_nodes_in_group("yoyo_projectile")
	assert_int(yoyos.size()).is_equal(1)
	if yoyos.size() == 1:
		var yoyo = yoyos[0]
		assert_str(str(yoyo.SpriteName)).is_equal("Projectile_603")
		assert_bool(bool(yoyo.ChainVisible)).override_failure_message(
			"Yoyo chain visual should be visible").is_true()
		assert_bool(bool(yoyo.IsFlail)).is_false()
		var hovered := false
		for _i in range(90):
			await get_tree().physics_frame
			if bool(yoyo.IsHovering):
				hovered = true
				break
		assert_bool(hovered).override_failure_message(
			"Held yoyo should enter hover at max range").is_true()
		assert_bool(bool(yoyo.IsReturning)).is_false()
		var hover_x_before: float = yoyo.global_position.x
		player.AimOverrideForTest = Vector3.RIGHT
		for _i in range(30):
			await get_tree().physics_frame
		assert_int(int(yoyo.HoverTicks)).is_greater(0)
		assert_bool(yoyo.global_position.x > hover_x_before + 0.4).override_failure_message(
			"Hovering yoyo should follow aim toward +X").is_true()
		player.UseHeldOverrideForTest = false
		var returning := false
		for _i in range(45):
			await get_tree().physics_frame
			if not is_instance_valid(yoyo) or bool(yoyo.IsReturning):
				returning = true
				break
		assert_bool(returning).override_failure_message(
			"Releasing use should return the yoyo").is_true()
	await _clear_combat()

	# Flairon flail: non-hovering chain flail with local immunity and homing bubbles on hit.
	player.UseHeldOverrideForTest = true
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	var cam: Camera3D = get_tree().root.get_camera_3d()
	var forward: Vector3 = -cam.global_basis.z
	forward.y = 0.0
	forward = forward.normalized()
	var target = _spawn_dummy(world, player.global_position + forward * 3.2 + Vector3.UP * 1.0)
	if target != null:
		await get_tree().physics_frame
		await get_tree().physics_frame
		_use(player, "FlaironFlail")
		await get_tree().process_frame
		var flails = get_tree().get_nodes_in_group("yoyo_projectile")
		assert_int(flails.size()).is_equal(1)
		if flails.size() == 1:
			var flail = flails[0]
			assert_str(str(flail.SpriteName)).is_equal("Projectile_1058")
			assert_bool(bool(flail.IsFlail)).is_true()
			assert_bool(bool(flail.HoverWhileHeld)).is_false()
			assert_bool(bool(flail.ChainVisible)).is_true()
			var hit_seen := false
			for _i in range(100):
				await get_tree().physics_frame
				if int(flail.HitCount) >= 1:
					hit_seen = true
					break
			assert_bool(hit_seen).override_failure_message(
				"Flairon flail should hit the dummy target").is_true()
			assert_int(int(flail.FlaironBubblesSpawned)).override_failure_message(
				"Flairon hit should spawn homing bubble projectiles").is_greater_equal(1)
			var bubble_sprite_ok := false
			for bubble in _projectiles():
				if str(bubble.SourceItemId) == "FlaironFlail" and str(bubble.SpriteName) == "Projectile_405":
					bubble_sprite_ok = true
					break
			assert_bool(bubble_sprite_ok).override_failure_message(
				"Flairon bubbles should use authentic Projectile_405 sprite").is_true()
			assert_bool(bool(flail.IsHovering)).is_false()
	await _clear_combat()
	player.UseHeldOverrideForTest = false
	await Helper.dispose_world(self, world)

func test_whip_tags_multi_target_and_expiry() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.ClearWeaponHitImmunityForTest()

	# Two dummies side-by-side in the whip arc must both be tagged in one swing.
	var cam: Camera3D = get_tree().root.get_camera_3d()
	var forward: Vector3 = -cam.global_basis.z
	var right: Vector3 = cam.global_basis.x
	var dummy_a = _spawn_dummy(world, cam.global_position + forward * 3.4 - right * 0.55)
	var dummy_b = _spawn_dummy(world, cam.global_position + forward * 3.4 + right * 0.55)
	await get_tree().physics_frame
	await get_tree().physics_frame
	if dummy_a != null and dummy_b != null:
		var before: float = Time.get_ticks_msec() * 0.001
		_use(player, "ConstellationWhip")
		await get_tree().process_frame
		assert_int(int(player.WhipTargetsHitLastSwing)).override_failure_message(
			"Whip swing should tag both targets in the arc").is_equal(2)
		for target in [dummy_a, dummy_b]:
			assert_bool(bool(target.get_meta("whip_tagged", false))).is_true()
			assert_int(int(target.get_meta("whip_tag_bonus", 0))).is_equal(15)
			assert_int(int(target.get_meta("whip_tag_crit", 0))).is_equal(15)
			var expire: float = float(target.get_meta("whip_tag_expire", 0.0))
			assert_bool(expire - before > 7.5 and expire - before < 8.5).override_failure_message(
				"Constellation Whip tag should last 8s (got %.2f)" % (expire - before)).is_true()

		# Per-whip vanilla tag damage values / crit bonuses.
		var cases := [
			["LeatherWhip", 4, 0, 4.0],
			["BoneWhip", 7, 0, 4.0],
			["MaceWhip", 8, 10, 4.0],
			["RainbowWhip", 20, 10, 4.0],
			["ScytheWhip", 15, 0, 4.0],
			["SlimeWhip", 3, 0, 4.0],
		]
		for entry in cases:
			var before_call: float = Time.get_ticks_msec() * 0.001
			_use(player, str(entry[0]))
			await get_tree().process_frame
			assert_int(int(dummy_a.get_meta("whip_tag_bonus", -1))).override_failure_message(
				"%s tag damage mismatch" % str(entry[0])).is_equal(int(entry[1]))
			assert_int(int(dummy_a.get_meta("whip_tag_crit", -1))).is_equal(int(entry[2]))
			var duration: float = float(dummy_a.get_meta("whip_tag_expire", 0.0)) - before_call
			assert_bool(absf(duration - float(entry[3])) < 0.5).override_failure_message(
				"%s tag duration mismatch (got %.3fs expected %.1fs)" % [
					str(entry[0]), duration, float(entry[3])]).is_true()
		dummy_b.queue_free()
	await _clear_combat()

	# Tag expiry: a minion hit after whip_tag_expire ignores the stale bonus/crit.
	var tag_target = _spawn_dummy(world, player.global_position + Vector3(0.0, 1.0, -3.0))
	if tag_target != null:
		tag_target.set_meta("whip_tagged", true)
		tag_target.set_meta("whip_tag_bonus", 20)
		tag_target.set_meta("whip_tag_crit", 100)
		tag_target.set_meta("whip_tag_expire", Time.get_ticks_msec() * 0.001 - 0.1)
		var minion = player.SpawnPlayerMinion("Smolstar", 20)
		assert_object(minion).is_not_null()
		if minion != null:
			minion.set_physics_process(true)
			minion.global_position = tag_target.global_position + Vector3(0.6, 0.0, 0.0)
			for _i in range(80):
				await get_tree().physics_frame
				if int(minion.HitsDealt) >= 1:
					break
			assert_int(int(minion.HitsDealt)).is_greater(0)
			assert_int(int(minion.WhipTagBonusApplied)).override_failure_message(
				"Expired whip tag must not add bonus damage").is_equal(0)
			assert_int(int(minion.WhipTagCritProcs)).is_equal(0)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_whip_speed_buffs_stack_and_apply_to_all_whips() -> void:
	# Vanilla whip player buffs: Durendal's Blessing (308) +25%, Jungle's Fury (314) +12%,
	# Harvest Time (311) +35% — 3s each, stacking additively, speeding up EVERY whip.
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.ClearWeaponHitImmunityForTest()
	var cam: Camera3D = get_tree().root.get_camera_3d()
	var forward: Vector3 = -cam.global_basis.z
	var dummy = _spawn_dummy(world, cam.global_position + forward * 3.4)
	await get_tree().physics_frame
	await get_tree().physics_frame
	if dummy != null:
		_use(player, "SwordWhip")
		await get_tree().process_frame
		assert_bool(player.HasBuff("SwordWhip")).override_failure_message(
			"Durendal hit should apply SwordWhipPlayerBuff 308").is_true()
		assert_bool(absf(float(player.GetBuffRemainingTime("SwordWhip")) - 3.0) < 0.5).is_true()

		_use(player, "ThornWhip")
		await get_tree().process_frame
		assert_bool(player.HasBuff("ThornWhip")).override_failure_message(
			"Snapthorn hit should apply ThornWhipPlayerBuff 314").is_true()
		assert_bool(absf(float(player.WhipSpeedMultiplier) - 1.37) < 0.001).override_failure_message(
			"Whip speed buffs should stack additively (got %.3f)" % float(player.WhipSpeedMultiplier)).is_true()

		# The stacked buffs speed up a third whip too (vanilla applies to all whips).
		_use(player, "ScytheWhip")
		await get_tree().process_frame
		assert_bool(float(player.UseCooldownRemaining) < 0.45).override_failure_message(
			"Whip speed buffs should speed up other whips (got %.3f)" % float(player.UseCooldownRemaining)).is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_summon_minion_independent_ai_profiles() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.ClearWeaponHitImmunityForTest()

	var target_pos: Vector3 = player.global_position + Vector3(0.0, 1.0, -3.2)
	var target = _spawn_dummy(world, target_pos)
	await get_tree().physics_frame
	await get_tree().physics_frame

	# Ranged minions: Imp, Pygmy and MiniTwin keep distance and fire their own projectiles.
	for entry in [["ImpStaff", "ImpFireball", "RangedFireball"],
			["PygmyStaff", "PygmySpear", "RangedSpear"],
			["OpticStaff", "MiniTwinLaser", "RangedLaser"]]:
		var minion = player.SpawnPlayerMinion(str(entry[0]), 30)
		assert_object(minion).override_failure_message("Failed to summon %s" % str(entry[0])).is_not_null()
		if minion == null:
			continue
		assert_str(str(minion.AiProfile)).is_equal(str(entry[2]))
		var fired := false
		for _i in range(120):
			await get_tree().physics_frame
			if int(minion.RangedShotsFired) >= 1:
				fired = true
				break
		assert_bool(fired).override_failure_message(
			"%s minion should fire ranged attacks (shots=%d)" % [str(entry[0]), int(minion.RangedShotsFired)]).is_true()
		assert_str(str(minion.LastAiAction)).is_equal(str(entry[1]))
		var shot_sprite := ""
		for shot in _projectiles():
			if str(shot.SourceItemId) == "Minion_" + str(minion.MinionKind):
				shot_sprite = str(shot.SpriteName)
				break
		assert_str(shot_sprite).override_failure_message("%s minion shot sprite mismatch" % str(entry[0])).is_equal("Projectile_376" if str(entry[0]) == "ImpStaff" else ("Projectile_195" if str(entry[0]) == "PygmyStaff" else ""))
		minion.queue_free()
		await get_tree().process_frame
	await _clear_combat()

	# Recreate target after combat cleanup.
	target = _spawn_dummy(world, target_pos)
	await get_tree().physics_frame
	await get_tree().physics_frame

	# Melee/independent profiles: Raven swoops, Terraprisma dashes, Sharknado vortex,
	# Blade Staff stabs with local immunity (multiple hits inside the global 0.66s i-frame).
	for entry in [["RavenStaff", "RavenSwoop", "SwoopMelee"],
			["EmpressBlade", "TerraprismaDash", "DashMelee"],
			["TempestStaff", "SharknadoSpin", "VortexMelee"],
			["Smolstar", "BladeStaffStab", "FastStab"]]:
		var minion = player.SpawnPlayerMinion(str(entry[0]), 20)
		assert_object(minion).is_not_null()
		if minion == null:
			continue
		assert_str(str(minion.AiProfile)).is_equal(str(entry[2]))
		# Place near target so the profile attacks promptly; Terraprisma starts farther away
		# so its dashing profile is observable before it slashes.
		var place_offset := Vector3(8.0, 0.0, 0.0) if str(entry[0]) == "EmpressBlade" else Vector3(1.3, 0.0, 0.0)
		minion.global_position = target_pos + place_offset
		var attacked := false
		var profile_ok := false
		for _i in range(120):
			await get_tree().physics_frame
			if int(minion.HitsDealt) >= 1 or int(minion.RangedShotsFired) >= 1:
				attacked = true
			if str(minion.LastAiAction) == str(entry[1]) or int(minion.DashCount) >= 1:
				profile_ok = true
			if attacked and profile_ok:
				break
		assert_bool(profile_ok).override_failure_message(
			"%s minion should report action %s (got '%s')" % [
				str(entry[0]), str(entry[1]), str(minion.LastAiAction)]).is_true()
		if str(entry[0]) == "Smolstar":
			# Blade Staff's 0.22s local cooldown bypasses the 0.66s global i-frame.
			for _i in range(80):
				if int(minion.HitsDealt) >= 2:
					break
				await get_tree().physics_frame
			assert_int(int(minion.HitsDealt)).override_failure_message(
				"Blade Staff should land multiple local-immunity hits").is_greater_equal(2)
		minion.queue_free()
		await get_tree().process_frame

	# Whip tag bonus + guaranteed crit applies once to an active minion hit.
	if target != null:
		target.set_meta("whip_tagged", true)
		target.set_meta("whip_tag_bonus", 20)
		target.set_meta("whip_tag_crit", 100)
		target.set_meta("whip_tag_expire", Time.get_ticks_msec() * 0.001 + 5.0)
		var blade = player.SpawnPlayerMinion("Smolstar", 20)
		if blade != null:
			blade.global_position = target.global_position + Vector3(0.8, 0.0, 0.0)
			for _i in range(40):
				await get_tree().physics_frame
				if int(blade.HitsDealt) >= 1:
					break
			assert_int(int(blade.WhipTagBonusApplied)).is_equal(20)
			assert_int(int(blade.WhipTagCritProcs)).is_greater_equal(1)
	await _clear_combat()
	player.UseAimOverrideForTest = false
	player.UseHeldOverrideForTest = false
	await Helper.dispose_world(self, world)
