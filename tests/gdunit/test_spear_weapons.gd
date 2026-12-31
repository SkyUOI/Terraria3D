class_name TestSpearWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 spear / jousting-lance family (Projectile.cs aiStyle 19 / AI_019_Spears):
# 20 weapons from Item.cs + Projectile.SetDefaults with exact useTime/shootSpeed/knockback,
# thrust offset curve, extension hitbox, child projectiles (131/228/732/1107-1109) and
# channeled lances (877-879).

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
	player.velocity = Vector3.ZERO
	return get_tree().root.get_camera_3d()

func _clear_combat() -> void:
	for group_name in ["spear_projectile", "spear_secondary_projectile", "spear_display", "magic_projectile", "magic_hazard", "boomerang_projectile", "moon_event_enemy", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group_name):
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

func _all(group_name: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group(group_name):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			out.append(node)
	return out

func _primary(item_id: String) -> Node:
	for node in _all("spear_projectile"):
		if str(node.SourceItemId) == item_id:
			return node
	return null

func _secondaries(source_id: int) -> Array:
	var out: Array = []
	for node in _all("spear_secondary_projectile"):
		if int(node.SourceProjectileId) == source_id:
			out.append(node)
	return out

func _use_melee(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()
	player.UseHeldOverrideForTest = false
	player.velocity = Vector3.ZERO
	player.Mana = 500

func _wait_for_hit(proj: Node, max_frames: int = 90) -> bool:
	for _i in range(max_frames):
		await get_tree().physics_frame
		if not is_instance_valid(proj) or proj.is_queued_for_deletion():
			return false
		if int(proj.HitCount) > 0:
			return true
	return false

func test_spear_sprites_exist() -> void:
	for sprite_id in [46, 47, 49, 64, 66, 97, 105, 130, 153, 212, 215, 218, 222, 367, 368, 730, 877, 878, 879, 1103, 131, 228, 732, 1107, 1108, 1109]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing copied spear sprite Projectile_%d.png" % sprite_id).is_true()

func test_spear_use_dispatch_and_vanilla_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	# item: [projectile_id, damage, use_ticks, shoot_speed_px, knockback, scale, is_lance]
	var cases := {
		"DarkLance": [46, 34, 22, 6.0, 5.0, 1.1, false],
		"Trident": [47, 14, 31, 4.0, 6.0, 1.1, false],
		"Spear": [49, 8, 31, 3.7, 6.5, 1.2, false],
		"MythrilHalberd": [64, 45, 26, 4.5, 5.0, 1.25, false],
		"AdamantiteGlaive": [66, 49, 25, 5.0, 6.0, 1.27, false],
		"CobaltNaginata": [97, 44, 28, 4.3, 4.0, 1.1, false],
		"Gungnir": [105, 61, 22, 5.6, 6.4, 1.3, false],
		"MushroomSpear": [130, 60, 40, 5.5, 6.2, 1.2, false],
		"TheRottedFork": [153, 17, 31, 4.0, 5.0, 1.1, false],
		"PalladiumPike": [212, 44, 27, 4.4, 4.5, 1.12, false],
		"OrichalcumHalberd": [215, 46, 25, 4.5, 5.5, 1.27, false],
		"TitaniumTrident": [218, 48, 23, 5.0, 6.2, 1.28, false],
		"ChlorophytePartisan": [222, 49, 23, 5.0, 6.2, 1.3, false],
		"ObsidianSwordfish": [367, 70, 20, 4.0, 6.5, 1.1, false],
		"Swordfish": [368, 19, 20, 4.0, 4.25, 1.0, false],
		"ThunderSpear": [730, 14, 28, 3.5, 6.0, 1.0, false],
		"JoustingLance": [877, 60, 24, 3.5, 12.0, 1.0, true],
		"ShadowJoustingLance": [878, 130, 24, 3.5, 14.0, 1.0, true],
		"HallowJoustingLance": [879, 90, 24, 3.5, 13.0, 1.0, true],
		"SlimeSpear": [1103, 12, 24, 5.5, 6.5, 1.2, false],
	}
	for item_id in cases:
		await _clear_combat()
		var e = cases[item_id]
		await _use_melee(player, item_id)
		player.UseSelectedItem()
		assert_int(int(player.Mana)).override_failure_message(
			"%s should be a melee spear (no mana)" % item_id).is_equal(500)
		assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
			"%s use cooldown should be %d ticks" % [item_id, int(e[2])]).is_equal_approx(
				float(e[2]) / 60.0, 0.006)
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			"%s should not be consumed" % item_id).is_equal(1)
		var proj = _primary(item_id)
		assert_object(proj).override_failure_message(
			"%s UseSelectedItem did not spawn a SpearProjectile" % item_id).is_not_null()
		if proj == null:
			continue
		assert_int(int(proj.ProjectileId)).override_failure_message(
			"%s projectile id" % item_id).is_equal(int(e[0]))
		assert_str(str(proj.SpriteName)).override_failure_message(
			"%s sprite" % item_id).is_equal("Projectile_%d" % int(e[0]))
		var base_damage := int(e[1])
		var actual_damage := int(proj.Damage)
		var damage_ok := actual_damage == base_damage
		if item_id == "ObsidianSwordfish":
			damage_ok = actual_damage == base_damage or actual_damage == base_damage * 2
		assert_bool(damage_ok).override_failure_message(
			"%s damage expected %d, got %d" % [item_id, base_damage, actual_damage]).is_true()
		assert_float(float(proj.Knockback)).override_failure_message(
			"%s knockback" % item_id).is_equal_approx(float(e[4]), 0.01)
		assert_float(float(proj.ShootSpeedPxPerTick)).override_failure_message(
			"%s shoot speed" % item_id).is_equal_approx(float(e[3]), 0.01)
		assert_float(float(proj.SpritePixelWorldSize)).override_failure_message(
			"%s sprite scale" % item_id).is_equal_approx(0.03125 * float(e[5]), 0.0002)
		assert_float(float(proj.AnimationMax)).override_failure_message(
			"%s thrust animation length" % item_id).is_equal_approx(float(e[2]), 0.01)
		assert_bool(bool(proj.IsLance)).override_failure_message(
			"%s lance flag" % item_id).is_equal(bool(e[6]))
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_spear_thrust_hitbox_advances_hits_and_retracts() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()
	var forward := -cam.global_basis.z.normalized()
	var origin := cam.global_position
	var dummy = _spawn_dummy(world, origin + forward * 2.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	await _use_melee(player, "Spear")
	player.UseSelectedItem()
	var proj = _primary("Spear")
	assert_object(proj).override_failure_message("Spear thrust did not spawn").is_not_null()
	if proj != null:
		var saw_active := false
		var max_tip_distance := 0.0
		var saw_hit := false
		var gone := false
		for _i in range(90):
			await get_tree().physics_frame
			if not is_instance_valid(proj) or proj.is_queued_for_deletion():
				gone = true
				break
			if bool(proj.HitboxActive):
				saw_active = true
			max_tip_distance = max(max_tip_distance, origin.distance_to(proj.TipCenterWorld))
			if int(proj.HitCount) > 0:
				saw_hit = true
		assert_bool(saw_active).override_failure_message(
			"Spear extension hitbox should be active during thrust").is_true()
		assert_bool(gone).override_failure_message(
			"Spear thrust should despawn after useTime ticks").is_true()
		assert_bool(saw_hit).override_failure_message(
			"Spear thrust should hit the dummy at 2.7 units").is_true()
		assert_float(max_tip_distance).override_failure_message(
			"Spear tip should extend away from the owner").is_greater(2.5)
		var taken := hp_before - int(dummy.Health.CurrentHealth)
		assert_bool(taken >= 8).override_failure_message(
			"Spear should deal at least 8 damage, got %d" % taken).is_true()
		dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_mushroom_spear_spawns_seven_child_projectiles() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	await _use_melee(player, "MushroomSpear")
	player.UseSelectedItem()
	var proj = _primary("MushroomSpear")
	assert_object(proj).override_failure_message("Mushroom Spear thrust did not spawn").is_not_null()
	if proj != null:
		var spear_damage := int(proj.Damage)
		var spawned := 0
		for _i in range(80):
			await get_tree().physics_frame
			if not is_instance_valid(proj) or proj.is_queued_for_deletion():
				spawned = int(proj.MushroomsSpawned) if is_instance_valid(proj) else spawned
				break
			spawned = int(proj.MushroomsSpawned)
		if is_instance_valid(proj):
			spawned = int(proj.MushroomsSpawned)
		assert_int(spawned).override_failure_message(
			"Mushroom Spear should spawn 7 Projectile 131 mushrooms on ticks 0..24").is_equal(7)
		var children := _secondaries(131)
		assert_int(children.size()).override_failure_message(
			"Mushroom Spear should leave 7 child projectiles").is_equal(7)
		for child in children:
			assert_str(str(child.SpriteName)).is_equal("Projectile_131")
			assert_str(str(child.SourceItemId)).is_equal("MushroomSpear")
			assert_int(int(child.Damage)).is_equal(int(spear_damage / 3))
			assert_float(float(child.Knockback)).is_equal_approx(0.0, 0.001)
			assert_bool(child.TileCollide).is_false()
			assert_float(child.Velocity.length()).is_equal_approx(5.5 * 1.875, 0.05)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_chlorophyte_partisan_spawns_spore_cloud() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	await _use_melee(player, "ChlorophytePartisan")
	player.UseSelectedItem()
	var proj = _primary("ChlorophytePartisan")
	assert_object(proj).override_failure_message("Chlorophyte Partisan thrust did not spawn").is_not_null()
	if proj != null:
		var spear_damage := int(proj.Damage)
		var clouds_spawned := 0
		for _i in range(60):
			await get_tree().physics_frame
			if is_instance_valid(proj) and not proj.is_queued_for_deletion():
				clouds_spawned = int(proj.SporeCloudsSpawned)
			if clouds_spawned > 0:
				break
		assert_int(clouds_spawned).override_failure_message(
			"Chlorophyte Partisan should spawn one Projectile 228 cloud").is_equal(1)
		var clouds := _secondaries(228)
		assert_int(clouds.size()).override_failure_message(
			"Chlorophyte spore cloud should exist").is_equal(1)
		if clouds.size() == 1:
			var cloud = clouds[0]
			assert_str(str(cloud.SpriteName)).is_equal("Projectile_228")
			assert_str(str(cloud.SourceItemId)).is_equal("ChlorophytePartisan")
			assert_int(int(cloud.SpriteFrames)).is_equal(5)
			assert_int(int(cloud.Damage)).is_equal(spear_damage)
			assert_float(float(cloud.Knockback)).is_equal_approx(6.2, 0.01)
			assert_int(int(cloud.PierceRemaining)).is_equal(-1)
			assert_bool(cloud.UsesStaticImmunity).is_true()
			assert_float(cloud.DragPerTick).is_equal_approx(0.96, 0.001)
			assert_float(cloud.StaticImmunitySeconds).is_equal_approx(10.0 / 60.0, 0.002)
			assert_float(cloud.LifeSeconds).is_equal_approx(101.0 / 60.0, 0.01)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_obsidian_swordfish_and_storm_spear_specials() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()
	# Storm Spear (4061 -> Projectile 730) launches Projectile 732 once at x4 speed,
	# x1.6 damage, x0.5 knockback.
	await _use_melee(player, "ThunderSpear")
	player.UseSelectedItem()
	var storm = _primary("ThunderSpear")
	assert_object(storm).override_failure_message("Storm Spear thrust did not spawn").is_not_null()
	if storm != null:
		var storm_damage := int(storm.Damage)
		var bolt_damage := int(storm_damage * 1.6)
		for _i in range(4):
			await get_tree().physics_frame
		assert_int(int(storm.LightningSpearsSpawned)).is_equal(1)
		var bolts := _secondaries(732)
		assert_int(bolts.size()).is_equal(1)
		if bolts.size() == 1:
			var bolt = bolts[0]
			assert_str(str(bolt.SpriteName)).is_equal("Projectile_732")
			assert_int(int(bolt.SpriteFrames)).is_equal(4)
			assert_int(int(bolt.Damage)).is_equal(bolt_damage)
			assert_float(float(bolt.Knockback)).is_equal_approx(3.0, 0.02)
			assert_float(bolt.Velocity.length()).is_equal_approx(3.5 * 4.0 * 1.875, 0.1)
			assert_bool(bolt.TileCollide).is_true()
			assert_float(bolt.LifeSeconds).is_equal_approx(22.0 / 60.0, 0.02)
	# Obsidian Swordfish (2331 -> Projectile 367) spawns 1-3 fire fish with half damage.
	await _clear_combat()
	await _use_melee(player, "ObsidianSwordfish")
	player.UseSelectedItem()
	var swordfish = _primary("ObsidianSwordfish")
	assert_object(swordfish).override_failure_message("Obsidian Swordfish thrust did not spawn").is_not_null()
	if swordfish != null:
		var fish_base_damage := int(swordfish.Damage)
		for _i in range(4):
			await get_tree().physics_frame
		var fish_spawned := int(swordfish.FishSpawned) if is_instance_valid(swordfish) else 0
		assert_bool(fish_spawned >= 1 and fish_spawned <= 3).override_failure_message(
			"Obsidian Swordfish should spawn 1-3 fish, got %d" % fish_spawned).is_true()
		var fish_nodes: Array = []
		for n in _all("spear_secondary_projectile"):
			if int(n.SourceProjectileId) >= 1107 and int(n.SourceProjectileId) <= 1109:
				fish_nodes.append(n)
		assert_int(fish_nodes.size()).is_equal(fish_spawned)
		for fish in fish_nodes:
			assert_int(int(fish.Damage)).is_equal(int(fish_base_damage * 0.5))
			assert_float(float(fish.Knockback)).is_equal_approx(0.0, 0.001)
			assert_bool(int(fish.PierceRemaining) <= 3).is_true()
			assert_str(str(fish.HitBuffId)).is_equal("OnFire3")
			assert_float(float(fish.LifeSeconds)).is_between(0.45, 2.6)
	# Direct fish hit verifies the OnFire3 (Hellfire) debuff and piercing damage.
	await _clear_combat()
	await get_tree().physics_frame
	await get_tree().physics_frame
	var forward := -cam.global_basis.z.normalized()
	var dummy = _spawn_dummy(world, cam.global_position + forward * 1.8)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	var fish = load("res://src/items/SpearSecondaryProjectile.cs").new()
	fish.SourceItemId = "ObsidianSwordfish"
	fish.SourceProjectileId = 1107
	fish.SpriteName = "Projectile_1107"
	fish.Damage = 35
	fish.Knockback = 0.0
	fish.Velocity = forward * 12.0
	fish.CollisionRadius = 0.45
	fish.LifeSeconds = 1.5
	fish.PierceRemaining = 3
	fish.TileCollide = false
	fish.HitBuffId = "OnFire3"
	fish.HitBuffMinSeconds = 3.0
	fish.HitBuffMaxSeconds = 6.0
	world.add_child(fish)
	fish.global_position = cam.global_position + forward * 0.8
	var hit := false
	for _i in range(30):
		await get_tree().physics_frame
		if int(fish.HitCount) > 0:
			hit = true
			break
	assert_bool(hit).override_failure_message("Fish projectile should hit dummy").is_true()
	assert_bool(dummy.HasDebuff("OnFire3")).override_failure_message(
		"Obsidian Swordfish fish should apply OnFire3 for 3-6s").is_true()
	assert_int(hp_before - int(dummy.Health.CurrentHealth)).is_equal(35)
	assert_str(str(fish.LastAppliedBuffId)).is_equal("OnFire3")
	dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_jousting_lance_channel_hold_and_velocity_scaling() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()
	var forward := -cam.global_basis.z.normalized()
	var dummy = _spawn_dummy(world, cam.global_position + forward * 4.8)
	await get_tree().physics_frame
	await get_tree().physics_frame
	await _use_melee(player, "JoustingLance")
	player.UseHeldOverrideForTest = true
	player.velocity = Vector3.ZERO
	player.UseSelectedItem()
	var spear = _primary("JoustingLance")
	assert_object(spear).override_failure_message("Jousting Lance thrust did not spawn").is_not_null()
	if spear != null:
		assert_bool(spear.IsLance).is_true()
		assert_int(int(spear.Damage)).is_equal(60)
		assert_float(float(spear.Knockback)).is_equal_approx(12.0, 0.01)
		assert_float(float(spear.AnimationMax)).is_equal_approx(24.0, 0.01)
		var first_hit_seen := false
		for _i in range(40):
			await get_tree().physics_frame
			if not is_instance_valid(spear) or spear.is_queued_for_deletion():
				break
			if int(spear.HitCount) > 0:
				first_hit_seen = true
				assert_int(int(spear.LastHitDamage)).override_failure_message(
					"Resting lance should deal 10% of 60 (6 ±15% DamageVar)").is_between(5, 7)
				assert_float(float(spear.LastHitKnockback)).is_equal_approx(0.0, 0.01)
				break
		assert_bool(first_hit_seen).override_failure_message(
			"Jousting Lance line hitbox should hit dummy at 4.8 units").is_true()
		# Hold the channel until full extension; the lance must remain alive and held.
		for _i in range(30):
			await get_tree().physics_frame
			if not is_instance_valid(spear) or spear.is_queued_for_deletion():
				break
		assert_bool(is_instance_valid(spear) and not spear.is_queued_for_deletion()).override_failure_message(
			"Channeled lance should stay alive while use button is held").is_true()
		if is_instance_valid(spear):
			assert_bool(spear.IsHoldingExtended).override_failure_message(
				"Held lance should stay fully extended").is_true()
		# Repeated held-use calls while channeling must not spawn a second lance.
		player.ResetUseCooldownForTest()
		player.UseSelectedItem()
		assert_int(_all("spear_projectile").size()).override_failure_message(
			"Held lance must not duplicate on channeled re-use").is_equal(1)
		# Release: retract and finish.
		player.UseHeldOverrideForTest = false
		var released_gone := false
		for _i in range(60):
			await get_tree().physics_frame
			if not is_instance_valid(spear) or spear.is_queued_for_deletion():
				released_gone = true
				break
		assert_bool(released_gone).override_failure_message(
			"Jousting Lance should retract after releasing channel").is_true()
	dummy.queue_free()
	await _clear_combat()
	# Charged hit at 7 px/tick (13.125 world/s): damage multiplier 1.0, knockback x1.
	await _use_melee(player, "JoustingLance")
	player.UseHeldOverrideForTest = true
	player.velocity = forward * 13.125
	var dummy2 = _spawn_dummy(world, cam.global_position + forward * 4.8)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.UseSelectedItem()
	var charged = null
	for n in _all("spear_projectile"):
		if str(n.SourceItemId) == "JoustingLance":
			charged = n
	assert_object(charged).override_failure_message("Charged lance did not spawn").is_not_null()
	if charged != null:
		var charged_hit := false
		for _i in range(40):
			await get_tree().physics_frame
			if not is_instance_valid(charged) or charged.is_queued_for_deletion():
				break
			if int(charged.HitCount) > 0:
				charged_hit = true
				assert_int(int(charged.LastHitDamage)).override_failure_message(
					"7 px/tick lance charge should deal 60 ±15% damage").is_between(51, 69)
				assert_float(float(charged.LastHitKnockback)).is_equal_approx(12.0, 0.05)
				break
		assert_bool(charged_hit).override_failure_message(
			"Charged lance should hit dummy").is_true()
	player.UseHeldOverrideForTest = false
	player.velocity = Vector3.ZERO
	if is_instance_valid(dummy2):
		dummy2.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)
