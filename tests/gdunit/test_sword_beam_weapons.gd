class_name TestSwordBeamWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 sword projectile weapons: Beam Sword (723/116), Ice Blade (724/118),
# Frostbrand (676/119), Enchanted Sword (989/173), Ice Sickle (1306/263),
# Death Sickle (1327/274), Seedler (3018/483 + 484 seeds), Bladetongue (3211 on-hit 524).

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
	for group_name in ["vanilla_sword_projectile", "sword_projectile", "chain_weapon_projectile", "vanilla_chain_projectile", "vanilla_flail_projectile", "flail_projectile", "vanilla_yoyo_projectile", "yoyo_projectile", "magic_projectile", "magic_hazard", "boomerang_projectile", "spear_projectile", "spear_secondary_projectile", "moon_event_enemy", "dropped_item"]:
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

func _projectiles(source_item_id: String = "", projectile_id: int = -1) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("vanilla_sword_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			if source_item_id != "" and str(node.SourceItemId) != source_item_id:
				continue
			if projectile_id >= 0 and int(node.ProjectileId) != projectile_id:
				continue
			out.append(node)
	return out

func _use_sword(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()
	player.velocity = Vector3.ZERO
	player.Mana = 500

func _forward(cam: Camera3D) -> Vector3:
	return -cam.global_basis.z.normalized()

func test_sword_beam_sprites_exist() -> void:
	for sprite_id in [116, 118, 119, 173, 263, 274, 483, 484, 524]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing copied sword projectile sprite Projectile_%d.png" % sprite_id).is_true()

func test_sword_projectile_use_dispatch_and_vanilla_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	# item: [proj_id, damage, knockback, use_ticks, speed_world, pixel, pierce, life, damping, hit_buff, tile_collide]
	var cases := {
		"BeamSword": [116, 52, 6.5, 35, 20.625, 0.03125, 2, 1.8, 1.0, "", true],
		"IceBlade": [118, 17, 4.75, 55, 17.8125, 0.03125, 1, 1.6, 1.0, "", true],
		"Frostbrand": [119, 49, 4.5, 30, 22.5, 0.03125, 3, 1.6, 1.0, "Frostburn", true],
		"EnchantedSword": [173, 23, 4.25, 45, 17.8125, 0.03125, 1, 1.6, 1.0, "", true],
		"IceSickle": [263, 50, 5.5, 25, 22.5, 0.03125, 4, 3.0, 0.95, "", true],
		"DeathSickle": [274, 57, 5.0, 25, 16.875, 0.034375, 5, 3.0, 0.96, "", false],
		"Seedler": [483, 50, 6.0, 23, 22.5, 0.03125, 1, 2.0, 1.0, "", true],
	}
	player.UseHeldOverrideForTest = true
	for item_id in cases:
		await _clear_combat()
		var e = cases[item_id]
		await _use_sword(player, item_id)
		player.UseSelectedItem()
		assert_int(int(player.Mana)).override_failure_message(
			"%s should be a melee sword (no mana)" % item_id).is_equal(500)
		assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
			"%s use cooldown should be %d ticks" % [item_id, int(e[3])]).is_equal_approx(
				float(e[3]) / 60.0, 0.006)
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			"%s should not be consumed" % item_id).is_equal(1)
		var spawned := _projectiles(item_id, int(e[0]))
		assert_int(spawned.size()).override_failure_message(
			"%s UseSelectedItem should spawn one projectile" % item_id).is_equal(1)
		if spawned.size() != 1:
			continue
		var proj = spawned[0]
		assert_str(str(proj.SpriteName)).override_failure_message(
			"%s sprite" % item_id).is_equal("Projectile_%d" % int(e[0]))
		var base_damage := int(e[1])
		var damage := int(proj.Damage)
		var damage_ok := damage == base_damage
		if item_id == "IceBlade":
			damage_ok = damage == base_damage or damage == base_damage * 2
		assert_bool(damage_ok).override_failure_message(
			"%s damage expected %d, got %d" % [item_id, base_damage, damage]).is_true()
		assert_float(float(proj.Knockback)).override_failure_message(
			"%s knockback" % item_id).is_equal_approx(float(e[2]), 0.01)
		assert_float(float(proj.SpritePixelWorldSize)).override_failure_message(
			"%s sprite pixel scale" % item_id).is_equal_approx(float(e[5]), 0.0002)
		assert_int(int(proj.PierceRemaining)).override_failure_message(
			"%s pierce" % item_id).is_equal(int(e[6]))
		assert_float(float(proj.LifeSeconds)).override_failure_message(
			"%s life" % item_id).is_equal_approx(float(e[7]), 0.02)
		assert_float(float(proj.VelocityDampingPerTick)).override_failure_message(
			"%s damping" % item_id).is_equal_approx(float(e[8]), 0.001)
		assert_str(str(proj.HitBuffId)).override_failure_message(
			"%s hit buff" % item_id).is_equal(str(e[9]))
		assert_bool(bool(proj.TileCollide)).override_failure_message(
			"%s tile collide" % item_id).is_equal(bool(e[10]))
		assert_float(proj.Velocity.length()).override_failure_message(
			"%s projectile speed" % item_id).is_equal_approx(float(e[4]), 0.02)
		if item_id == "BeamSword" or item_id == "EnchantedSword":
			assert_bool(proj.OrientAlongVelocity).is_true()
		if item_id == "Frostbrand":
			assert_float(float(proj.StaticImmunitySeconds)).is_equal_approx(10.0 / 60.0, 0.002)
			assert_float(float(proj.HitBuffMinSeconds)).is_equal_approx(4.0, 0.01)
			assert_float(float(proj.HitBuffMaxSeconds)).is_equal_approx(4.0, 0.01)
			assert_float(float(proj.SpinRadiansPerSecond)).is_equal_approx(3.2, 0.01)
		if item_id == "IceSickle":
			assert_float(float(proj.StaticImmunitySeconds)).is_equal_approx(8.0 / 60.0, 0.002)
			assert_float(float(proj.CollisionRadius)).is_equal_approx(0.75, 0.01)
		if item_id == "DeathSickle":
			assert_bool(proj.TileCollide).is_false()
			assert_float(float(proj.StaticImmunitySeconds)).is_equal_approx(10.0 / 60.0, 0.002)
		if item_id == "Seedler":
			assert_bool(proj.SpawnsSeedsOnDeath).is_true()
			assert_float(float(proj.GravityWorldPerSec2)).is_equal_approx(0.3 * 0.03125 * 3600.0, 0.2)
			assert_float(float(proj.GravityDelayTicks)).is_equal_approx(5.0, 0.01)
			assert_float(float(proj.HorizontalDragPerTick)).is_equal_approx(0.99, 0.001)
	player.UseHeldOverrideForTest = false
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_bladetongue_melee_hit_spawns_ichor_spit() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()
	var forward := _forward(cam)
	var dummy = _spawn_dummy(world, cam.global_position + forward * 2.2)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	await _use_sword(player, "Bladetongue")
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("Bladetongue"))).is_equal(1)
	assert_int(int(player.SwordSwingHits)).override_failure_message(
		"Bladetongue swing should hit dummy in melee").is_greater_equal(1)
	assert_int(int(player.IchorSpitsSpawned)).override_failure_message(
		"Bladetongue hit should spawn one Projectile 524 ichor spit").is_equal(1)
	assert_int(hp_before - int(dummy.Health.CurrentHealth)).override_failure_message(
		"Bladetongue swing should deal at least 55 ±15%").is_greater_equal(47)
	var spits := _projectiles("Bladetongue", 524)
	assert_int(spits.size()).override_failure_message(
		"Bladetongue ichor projectile should exist").is_equal(1)
	if spits.size() == 1:
		var spit = spits[0]
		assert_str(str(spit.SpriteName)).is_equal("Projectile_524")
		assert_int(int(spit.Damage)).override_failure_message(
			"Ichor damage should be half of 55 rounded down = 27").is_equal(int(55 * 0.5))
		assert_float(float(spit.Knockback)).is_equal_approx(5.75 * 0.7, 0.02)
		assert_int(int(spit.PierceRemaining)).is_equal(5)
		assert_str(str(spit.HitBuffId)).is_equal("Ichor")
		assert_float(float(spit.HitBuffMinSeconds)).is_equal_approx(3.0, 0.01)
		assert_float(float(spit.HitBuffMaxSeconds)).is_equal_approx(8.0, 0.01)
		assert_float(float(spit.LifeSeconds)).is_equal_approx(0.8, 0.01)
		assert_float(float(spit.StaticImmunitySeconds)).is_equal_approx(10.0 / 60.0, 0.002)
		assert_float(spit.Velocity.length()).is_between(3.0 * 6.0 * 1.875 - 0.2, 4.0 * 6.0 * 1.875 + 0.2)
	var poisoned := false
	for _i in range(30):
		await get_tree().physics_frame
		if dummy.HasDebuff("Ichor"):
			poisoned = true
			break
	assert_bool(poisoned).override_failure_message(
		"Bladetongue ichor spit should apply Ichor 3-8s").is_true()
	dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_frostbrand_beam_hits_and_applies_frostburn() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()
	var forward := _forward(cam)
	var dummy = _spawn_dummy(world, cam.global_position + forward * 4.5)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	await _use_sword(player, "Frostbrand")
	player.UseSelectedItem()
	var beams := _projectiles("Frostbrand", 119)
	assert_int(beams.size()).is_greater_equal(1)
	if beams.size() >= 1:
		var beam = beams[0]
		var hit := false
		for _i in range(60):
			await get_tree().physics_frame
			if not is_instance_valid(beam) or beam.is_queued_for_deletion():
				break
			if int(beam.HitCount) > 0:
				hit = true
				break
		assert_bool(hit).override_failure_message(
			"Frostbrand beam should hit dummy at 4.5 units").is_true()
		if hit:
			assert_int(hp_before - int(dummy.Health.CurrentHealth)).is_greater_equal(42)
			assert_bool(dummy.HasDebuff("Frostburn")).override_failure_message(
				"Frostbrand Projectile 119 applies Frostburn 4s").is_true()
			assert_float(float(dummy.GetDebuffRemaining("Frostburn"))).is_greater(3.5)
			assert_str(str(beam.LastAppliedBuffId)).is_equal("Frostburn")
			assert_int(int(beam.PierceRemaining)).is_equal(2)
	dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_death_sickle_spins_damps_and_hits_multiple_pierce() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()
	var forward := _forward(cam)
	var dummy = _spawn_dummy(world, cam.global_position + forward * 2.4)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	await _use_sword(player, "DeathSickle")
	player.UseSelectedItem()
	var sickles := _projectiles("DeathSickle", 274)
	assert_int(sickles.size()).is_equal(1)
	if sickles.size() == 1:
		var sickle = sickles[0]
		var initial_speed := float(sickle.Velocity.length())
		var hit := false
		for _i in range(60):
			await get_tree().physics_frame
			if not is_instance_valid(sickle) or sickle.is_queued_for_deletion():
				break
			if int(sickle.HitCount) > 0:
				hit = true
				break
		assert_bool(hit).override_failure_message("Death Sickle should hit dummy").is_true()
		if hit:
			assert_int(hp_before - int(dummy.Health.CurrentHealth)).is_greater_equal(48)
			assert_int(int(sickle.HitCount)).is_equal(1)
		for _i in range(25):
			await get_tree().physics_frame
		if is_instance_valid(sickle) and not sickle.is_queued_for_deletion():
			var damped_speed := float(sickle.Velocity.length())
			assert_float(damped_speed).override_failure_message(
				"Death Sickle Projectile 274 velocity *=0.96/tick").is_less(initial_speed * 0.75)
			assert_int(int(sickle.PierceRemaining)).is_greater_equal(2)
	dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_seedler_pod_spawns_seed_projectiles_on_hit() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()
	var forward := _forward(cam)
	var dummy = _spawn_dummy(world, cam.global_position + forward * 4.5)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	await _use_sword(player, "Seedler")
	player.UseSelectedItem()
	var pods := _projectiles("Seedler", 483)
	assert_int(pods.size()).is_equal(1)
	if pods.size() == 1:
		var pod = pods[0]
		var pod_damage := int(pod.Damage)
		var seed_nodes: Array = []
		for _i in range(90):
			await get_tree().physics_frame
			seed_nodes = _projectiles("Seedler", 484)
			if seed_nodes.size() >= 4:
				break
		assert_int(hp_before - int(dummy.Health.CurrentHealth)).override_failure_message(
			"Seedler pod should hit dummy for at least 50 ±15%").is_greater_equal(42)
		assert_bool(seed_nodes.size() >= 4 and seed_nodes.size() <= 7).override_failure_message(
			"Seedler pod death should spawn 4-7 Projectile 484 seeds, got %d" % seed_nodes.size()).is_true()
		if seed_nodes.size() >= 1:
			var seed = seed_nodes[0]
			assert_str(str(seed.SpriteName)).is_equal("Projectile_484")
			assert_int(int(seed.Damage)).override_failure_message(
				"Seed damage should be 0.7x pod damage").is_equal(int(pod_damage * 0.7))
			assert_float(seed.Velocity.length()).is_between(8.0 * 1.875 - 0.1, 14.0 * 1.875 + 0.1)
			assert_float(float(seed.Knockback)).is_equal_approx(6.0 * 0.7, 0.02)
			assert_int(int(seed.PierceRemaining)).is_equal(1)
	dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)
