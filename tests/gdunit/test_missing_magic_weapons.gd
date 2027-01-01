class_name TestMissingMagicWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Source audit: vanilla 1.4.6.2 magic weapons added by MAGIC-WEAPONS-MISSING-EFFECTS.
# Stats come from Item.cs SetDefaults and Projectile.cs SetDefaults/AI; sprites are
# copied from vanilla-resource/Images via scripts/copy_magic_weapon_sprites.py.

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
	return get_tree().root.get_camera_3d()

func _clear_combat() -> void:
	for group_name in ["magic_projectile", "magic_hazard", "summon_minion", "yoyo_projectile", "moon_event_enemy", "dropped_item"]:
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

func _cast(player: CharacterBody3D, item_id: String, base_damage: int) -> Node:
	player.Mana = 500
	player.ResetUseCooldownForTest()
	assert_bool(player.CastCatalogMagicWeaponForTest(item_id, base_damage)).override_failure_message(
		"Catalog cast failed for " + item_id).is_true()
	return _single(item_id)

func _single(item_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SourceItemId) == item_id:
			return node
	return null

func _all_for(item_id: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SourceItemId) == item_id:
			out.append(node)
	return out

func _all_hazards(item_id: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("magic_hazard"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SourceItemId) == item_id:
			out.append(node)
	return out

func test_catalog_projectile_assets_and_stats() -> void:
	# Runtime projectile sprites must be copied into resources/images (never loaded from vanilla-resource).
	for sprite_id in [20, 27, 45, 93, 94, 95, 114, 121, 122, 123, 124, 125, 126, 150, 181, 189, 206, 237, 238, 239, 253, 254, 265, 280, 355, 359, 482, 494, 496, 597, 660, 954]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing copied projectile sprite Projectile_%d.png" % sprite_id).is_true()
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	var space_gun = _cast(player, "SpaceGun", 20)
	assert_object(space_gun).is_not_null()
	if space_gun != null:
		assert_float(space_gun.Velocity.length()).is_equal_approx(56.25, 0.01)
		assert_int(space_gun.PierceRemaining).is_equal(3)
		assert_str(str(space_gun.SpriteName)).is_equal("Projectile_20")
		assert_float(space_gun.LifeSeconds).is_equal_approx(600.0 / 180.0, 0.01)
		assert_bool(space_gun.DieOnTerrain).is_true()
	assert_int(int(player.Mana)).override_failure_message("Space Gun mana cost 6").is_equal(494)
	await _clear_combat()

	var scythe = _cast(player, "DemonScythe", 35)
	assert_object(scythe).is_not_null()
	if scythe != null:
		assert_float(scythe.Velocity.length()).is_equal_approx(0.375, 0.01)
		assert_int(scythe.PierceRemaining).is_equal(5)
		assert_float(scythe.AccelerationPerTick).is_equal_approx(1.06, 0.01)
		var initial_speed := float(scythe.Velocity.length())
		for _i in range(45):
			await get_tree().physics_frame
		assert_bool(scythe.Velocity.length() > initial_speed * 1.5).override_failure_message(
			"Demon Scythe should accelerate after 30 ticks").is_true()
		assert_bool(float(scythe.SpinRadians) > 10.0).is_true()
	await _clear_combat()

	var dagger = _cast(player, "MagicDagger", 30)
	assert_object(dagger).is_not_null()
	if dagger != null:
		assert_float(dagger.Velocity.length()).is_equal_approx(22.5, 0.01)
		assert_int(dagger.PierceRemaining).is_equal(3)
		assert_bool(dagger.UsesLocalNPCImmunity).is_true()
		assert_float(dagger.LocalHitCooldownSeconds).is_equal_approx(20.0 / 60.0, 0.01)
	await _clear_combat()

	var storm = _cast(player, "CrystalStorm", 35)
	assert_object(storm).is_not_null()
	if storm != null:
		assert_float(storm.InitialScale).is_equal_approx(1.2, 0.01)
		assert_float(storm.CurrentScale).is_equal_approx(1.2, 0.01)
		assert_float(storm.ShrinkAfterTicks).is_equal_approx(130.0, 0.01)
		assert_float(storm.ShrinkPerTick).is_equal_approx(0.05, 0.01)
		assert_float(storm.AirDragPerTick).is_equal_approx(0.985, 0.01)
	await _clear_combat()

	var cursed = _cast(player, "CursedFlames", 55)
	assert_object(cursed).is_not_null()
	if cursed != null:
		assert_str(str(cursed.HitBuffId)).is_equal("CursedInferno")
		assert_float(cursed.HitBuffSeconds).is_equal_approx(7.0, 0.01)
		assert_int(cursed.MaxTerrainBounces).is_equal(5)
		assert_float(cursed.TerrainBounceDamping).is_equal_approx(1.0, 0.01)
		assert_float(cursed.GravityScale).is_greater(0.1)
	await _clear_combat()

	var trident = _cast(player, "UnholyTrident", 77)
	assert_object(trident).is_not_null()
	if trident != null:
		assert_float(trident.Velocity.length()).is_equal_approx(73.125, 0.01)
		assert_float(trident.LifeSeconds).is_equal_approx(1.0, 0.01)
		assert_float(trident.DecelerationPerTick).is_equal_approx(pow(0.98, 3.0), 0.001)
		assert_float(trident.KillSpeed).is_equal_approx(5.625, 0.01)
	await _clear_combat()

	var frost = _cast(player, "FrostStaff", 46)
	assert_object(frost).is_not_null()
	if frost != null:
		assert_str(str(frost.HitBuffId)).is_equal("Frostburn")
		assert_float(frost.HitBuffSeconds).is_equal_approx(7.0, 0.01)
		assert_int(frost.PierceRemaining).is_equal(2)
	await _clear_combat()

	var flower = _cast(player, "FlowerofFrost", 60)
	assert_object(flower).is_not_null()
	if flower != null:
		assert_str(str(flower.HitBuffId)).is_equal("Frostburn")
		assert_float(flower.HitBuffSeconds).is_equal_approx(8.0, 0.01)
		assert_int(flower.MaxTerrainBounces).is_equal(8)
	await _clear_combat()

	var poison = _cast(player, "PoisonStaff", 43)
	assert_object(poison).is_not_null()
	if poison != null:
		assert_str(str(poison.HitBuffId)).is_equal("Poisoned")
		assert_float(poison.HitBuffSeconds).is_equal_approx(30.0, 0.01)
		assert_float(poison.LifeSeconds).is_equal_approx(37.0 / 60.0, 0.01)
		assert_float(poison.LocalHitCooldownSeconds).is_equal_approx(10.0 / 60.0, 0.01)
		assert_int(poison.PierceRemaining).is_equal(3)
	await _clear_combat()

	var venom = _cast(player, "VenomStaff", 44)
	assert_object(venom).is_not_null()
	if venom != null:
		assert_str(str(venom.HitBuffId)).is_equal("Venom")
		assert_float(venom.HitBuffSeconds).is_equal_approx(30.0, 0.01)
		assert_float(venom.LifeSeconds).is_equal_approx(58.0 / 60.0, 0.01)
		assert_int(venom.PierceRemaining).is_equal(5)
	await _clear_combat()

	var shower = _cast(player, "GoldenShower", 30)
	assert_object(shower).is_not_null()
	if shower != null:
		assert_float(shower.Velocity.length()).is_equal_approx(56.25, 0.01)
		assert_int(shower.PierceRemaining).is_equal(5)
		assert_str(str(shower.HitBuffId)).is_equal("Ichor")
		assert_float(shower.HitBuffSeconds).is_equal_approx(10.0, 0.01)
		assert_float(shower.LifeSeconds).is_equal_approx(500.0 / 180.0, 0.01)
		assert_float(shower.GravityScale).is_greater(1.0)
	await _clear_combat()

	var inferno = _cast(player, "InfernoFork", 70)
	assert_object(inferno).is_not_null()
	if inferno != null:
		assert_str(str(inferno.HitBuffId)).is_equal("OnFire3")
		assert_bool(inferno.ExplodeOnDeath).is_true()
		assert_float(inferno.ExplosionRadius).is_equal_approx(2.34375, 0.01)
		assert_int(inferno.ExplosionDamage).override_failure_message("Inferno Fork explosion = (int)(70 * 0.75)").is_equal(52)
		assert_str(str(inferno.ExplosionBuffId)).is_equal("OnFire3")
	await _clear_combat()

	var spectre = _cast(player, "SpectreStaff", 65)
	assert_object(spectre).is_not_null()
	if spectre != null:
		assert_float(spectre.Velocity.length()).is_equal_approx(22.5, 0.01)
		assert_float(spectre.HomingRange).is_equal_approx(12.5, 0.01)
		assert_int(spectre.PierceRemaining).is_equal(3)
		assert_bool(spectre.UsesStaticNPCImmunity).is_true()
		assert_float(spectre.StaticHitCooldownSeconds).is_equal_approx(10.0 / 60.0, 0.01)
	await _clear_combat()

	var shard = _cast(player, "CrystalVileShard", 25)
	assert_object(shard).is_not_null()
	if shard != null:
		assert_str(str(shard.ChainKind)).is_equal("CrystalVileShard")
		assert_float(shard.Velocity.length()).is_equal_approx(60.0, 0.01)
		assert_int(shard.PierceRemaining).is_greater(1000000)
		assert_int(shard.ArmorPenetration).is_equal(10)
		assert_bool(shard.DieOnTerrain).is_false()
		assert_int(int(shard.RootTypeId)).is_equal(494)
		assert_int(int(shard.SegmentCount)).is_equal(1)
	await _clear_combat()

	var hex = _cast(player, "ShadowFlameHexDoll", 32)
	assert_object(hex).is_not_null()
	if hex != null:
		assert_str(str(hex.SpriteName)).is_equal("Projectile_496")
		assert_str(str(hex.HitBuffId)).is_equal("ShadowFlame")
		assert_float(hex.HitBuffSeconds).is_equal_approx(4.0, 0.01)
		assert_float(hex.HitBuffSecondsMax).is_equal_approx(8.0, 0.01)
		assert_float(hex.LifeSeconds).is_equal_approx(44.0 / 60.0, 0.01)
		assert_float(hex.CurveSpeedCap).is_equal_approx(30.0, 0.01)
		assert_bool(float(hex.CurveAccelerationMagnitude) > 0.0).is_true()
		var forward := -player.get_viewport().get_camera_3d().global_basis.z.normalized()
		var initial_lateral: Vector3 = hex.Velocity - forward * 16.875
		for _i in range(12):
			await get_tree().physics_frame
		var later_lateral: Vector3 = hex.Velocity - forward * 16.875
		assert_bool(later_lateral.length() > initial_lateral.length() + 0.05).override_failure_message(
			"Shadowflame Hex Doll should curve faster over time").is_true()
	await _clear_combat()

	var sky = _cast(player, "SkyFracture", 38)
	assert_object(sky).is_not_null()
	if sky != null:
		assert_float(sky.Velocity.length()).is_equal_approx(32.8125, 0.01)
		assert_int(sky.SpriteFrames).is_equal(14)
		assert_int(sky.SpriteColumns).is_equal(14)
		var player_center := player.global_position + Vector3.UP * 1.2
		var spawn_distance: float = sky.global_position.distance_to(player_center)
		assert_bool(spawn_distance >= 0.61 and spawn_distance <= 1.91).override_failure_message(
			"Sky Fracture spawn distance %.3f outside 20-60 px" % spawn_distance).is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_gem_staff_146_features() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()

	# Amethyst: homing toward nearest target within 500 px (15.625 units), speed -> 8 px/tick.
	var target = _spawn_dummy(world, cam.global_position + Vector3(7.0, 0.0, -12.0))
	await get_tree().physics_frame
	var amethyst = _cast(player, "AmethystStaff", 15)
	assert_object(amethyst).is_not_null()
	if amethyst != null:
		assert_float(amethyst.Velocity.length()).is_equal_approx(11.25, 0.01)
		assert_float(amethyst.HomingRange).is_equal_approx(15.625, 0.01)
		assert_float(amethyst.HomingSpeed).is_equal_approx(15.0, 0.01)
		assert_str(str(amethyst.SpriteName)).is_equal("Projectile_121")
		for _i in range(30):
			await get_tree().physics_frame
		assert_bool(amethyst.Velocity.x > 1.0).override_failure_message(
			"Amethyst Staff bolt should home toward side target (v=%s)" % str(amethyst.Velocity)).is_true()
	await _clear_combat()
	if target != null:
		target.queue_free()

	# Topaz: death explosion hits every enemy within 160 px (2.5 units radius) at 35% damage.
	var topaz = _cast(player, "TopazStaff", 16)
	assert_object(topaz).is_not_null()
	if topaz != null:
		assert_bool(topaz.ExplodeOnDeath).is_true()
		assert_float(topaz.ExplosionRadius).is_equal_approx(2.5, 0.01)
		assert_int(topaz.ExplosionDamage).is_equal(5) # (int)(16 * 0.35) = 5
	await _clear_combat()

	# Sapphire: two swirling bolts at 0.6x damage, 6 px amplitude, opposite phases.
	var sapphire_all = []
	player.Mana = 500
	assert_bool(player.CastCatalogMagicWeaponForTest("SapphireStaff", 18)).is_true()
	sapphire_all = _all_for("SapphireStaff")
	assert_int(sapphire_all.size()).is_equal(2)
	if sapphire_all.size() == 2:
		var phases := [float(sapphire_all[0].SwirlPhase), float(sapphire_all[1].SwirlPhase)]
		phases.sort()
		assert_float(phases[0]).is_equal_approx(0.0, 0.01)
		assert_float(phases[1]).is_equal_approx(PI, 0.01)
		for bolt in sapphire_all:
			assert_float(bolt.SwirlAmplitude).is_equal_approx(0.1875, 0.01)
			assert_float(bolt.SwirlPeriodTicks).is_equal_approx(20.0, 0.01)
			assert_int(bolt.Damage).is_equal(10) # (int)(18 * 0.6)
		var p0: Vector3 = sapphire_all[0].global_position
		var p1: Vector3 = sapphire_all[1].global_position
		for _i in range(5):
			await get_tree().physics_frame
		assert_bool(is_instance_valid(sapphire_all[0]) and is_instance_valid(sapphire_all[1])).is_true()
		if is_instance_valid(sapphire_all[0]) and is_instance_valid(sapphire_all[1]):
			var sep0: float = p0.distance_to(sapphire_all[0].global_position)
			var sep1: float = p1.distance_to(sapphire_all[1].global_position)
			assert_bool(sep0 > 0.05 and sep1 > 0.05).is_true()
			var lateral: Vector3 = (sapphire_all[0].global_position - sapphire_all[1].global_position)
			assert_bool(lateral.length() > 0.05).override_failure_message(
				"Sapphire twins should diverge in opposite phases").is_true()
	await _clear_combat()

	# Emerald: 5x initial speed, pierce 2, exponential x0.97/tick slow.
	var emerald = _cast(player, "EmeraldStaff", 19)
	assert_object(emerald).is_not_null()
	if emerald != null:
		assert_float(emerald.Velocity.length()).is_equal_approx(75.0, 0.01)
		assert_int(emerald.PierceRemaining).is_equal(2)
		assert_float(emerald.DecelerationPerTick).is_equal_approx(0.97, 0.01)
		for _i in range(10):
			await get_tree().physics_frame
		assert_bool(emerald.Velocity.length() < 75.0 * 0.8).override_failure_message(
			"Emerald Staff bolt should slow rapidly (v=%.2f)" % emerald.Velocity.length()).is_true()
	await _clear_combat()

	# Emerald Robe (PackGemStaffFeatures.RepeatsGem): matching robe adds +4 damage.
	player.ClearMainInventory()
	player.GiveItem("EmeraldRobe", 1)
	assert_bool(player.EquipArmorFromInventorySlot(0)).is_true()
	await _clear_combat()
	var emerald_robe_bolt = _cast(player, "EmeraldStaff", 8)
	assert_object(emerald_robe_bolt).is_not_null()
	if emerald_robe_bolt != null:
		assert_int(emerald_robe_bolt.Damage).override_failure_message(
			"Emerald Robe should add +4 damage to Emerald Staff (8 + 4)").is_equal(12)
	await _clear_combat()
	player.ClearEquippedGear()

	# Amber: pierce 3, 0.8 damage, 1.25x speed, bounces 2 times with 0.8 damping.
	var amber = _cast(player, "AmberStaff", 21)
	assert_object(amber).is_not_null()
	if amber != null:
		assert_float(amber.Velocity.length()).is_equal_approx(21.09375, 0.01)
		assert_int(amber.PierceRemaining).is_equal(3)
		assert_int(amber.MaxTerrainBounces).is_equal(2)
		assert_float(amber.TerrainBounceDamping).is_equal_approx(0.8, 0.01)
		assert_bool(amber.TerrainBounceConsumesPierce).is_true()
		assert_int(amber.Damage).is_equal(16) # (int)(21 * 0.8)
	await _clear_combat()

	# Ruby: 0.5x damage, 4 armor penetration, 12 px circular spawn offset.
	var ruby = _cast(player, "RubyStaff", 18)
	assert_object(ruby).is_not_null()
	if ruby != null:
		assert_int(ruby.Damage).is_equal(9)
		assert_int(ruby.ArmorPenetration).is_equal(4)
		var forward := -cam.global_basis.z.normalized()
		var muzzle := cam.global_position + forward * 0.85
		var offset: Vector3 = ruby.global_position - muzzle
		assert_float(offset.length()).is_equal_approx(0.375, 0.01)
		assert_float(offset.dot(forward)).is_equal_approx(0.0, 0.01)
	await _clear_combat()

	# Diamond: bigger hitbox +30 px (0.9375 units) over base 0.55 radius.
	var diamond = _cast(player, "DiamondStaff", 23)
	assert_object(diamond).is_not_null()
	if diamond != null:
		assert_float(diamond.CollisionRadius).is_equal_approx(1.4875, 0.01)
		assert_float(diamond.Velocity.length()).is_equal_approx(17.8125, 0.01)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_status_procs_and_explosion_runtime() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ground_pos := player.global_position
	await _stage(player)
	await _clear_combat()

	# Direct status application via MagicProjectile hit path (Frostburn).
	var dummy = _spawn_dummy(world, player.global_position + Vector3(0.0, 1.0, -4.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	if dummy != null:
		var frost_bolt = load("res://src/items/MagicProjectile.cs").new()
		frost_bolt.OwnerPlayer = player
		frost_bolt.Damage = 10
		frost_bolt.PierceRemaining = 2
		frost_bolt.LifeSeconds = 2.0
		frost_bolt.CollisionRadius = 1.5
		frost_bolt.Kind = 2
		frost_bolt.HitBuffId = "Frostburn"
		frost_bolt.HitBuffSeconds = 7.0
		frost_bolt.Velocity = Vector3.ZERO
		world.add_child(frost_bolt)
		frost_bolt.global_position = dummy.global_position
		for _i in range(3):
			await get_tree().physics_frame
		assert_bool(dummy.HasDebuff("Frostburn")).override_failure_message(
			"Frostburn debuff was not applied by MagicProjectile hit").is_true()
		if dummy.HasDebuff("Frostburn"):
			assert_bool(float(dummy.GetDebuffRemaining("Frostburn")) > 6.5).is_true()
		assert_str(str(frost_bolt.LastAppliedBuffId)).is_equal("Frostburn")
		frost_bolt.queue_free()
	await _clear_combat()

	# Topaz explosion AoE: both dummies within 2.5 units take damage; far dummy does not.
	var d1 = _spawn_dummy(world, player.global_position + Vector3(0.0, 1.0, -5.0))
	var d2 = _spawn_dummy(world, player.global_position + Vector3(1.6, 1.0, -5.0))
	var d3 = _spawn_dummy(world, player.global_position + Vector3(4.5, 1.0, -5.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	if d1 != null and d2 != null and d3 != null:
		var hp1 := int(d1.Health.CurrentHealth)
		var hp2 := int(d2.Health.CurrentHealth)
		var hp3 := int(d3.Health.CurrentHealth)
		var bomb = load("res://src/items/MagicProjectile.cs").new()
		bomb.OwnerPlayer = player
		bomb.Damage = 10
		bomb.LifeSeconds = 5.0
		bomb.Kind = 2
		bomb.ExplodeOnDeath = true
		bomb.ExplosionRadius = 2.5
		bomb.ExplosionDamage = 35
		bomb.ExplosionColor = Color(1.0, 0.7, 0.2)
		bomb.Velocity = Vector3.ZERO
		world.add_child(bomb)
		bomb.set_physics_process(false)
		bomb.global_position = d1.global_position
		bomb.FinishProjectile()
		assert_bool(bomb.HasExploded).is_true()
		assert_int(bomb.ExplosionsTriggered).is_equal(1)
		assert_int(bomb.ExplosionHits).is_equal(2)
		await get_tree().physics_frame
		assert_int(int(d1.Health.CurrentHealth)).override_failure_message(
			"Explosion should damage primary dummy").is_equal(hp1 - 35)
		assert_int(int(d2.Health.CurrentHealth)).override_failure_message(
			"Explosion should splash second dummy within radius").is_equal(hp2 - 35)
		assert_int(int(d3.Health.CurrentHealth)).override_failure_message(
			"Explosion must not hit dummy outside 2.5 units").is_equal(hp3)
	# Infinite-pierce explosion projectile must only explode once.
	await _clear_combat()

	# Amber/Cursed Flames terrain bounce runtime: downward projectile reflects and consumes pierce.
	var bouncer = load("res://src/items/MagicProjectile.cs").new()
	bouncer.OwnerPlayer = player
	bouncer.Damage = 1
	bouncer.PierceRemaining = 3
	bouncer.LifeSeconds = 6.0
	bouncer.CollisionRadius = 0.35
	bouncer.Kind = 2
	bouncer.BounceOnTerrain = true
	bouncer.DieOnTerrain = true
	bouncer.MaxTerrainBounces = 2
	bouncer.TerrainBounceDamping = 0.8
	bouncer.TerrainBounceConsumesPierce = true
	bouncer.Velocity = Vector3(0.0, -20.0, 0.0)
	world.add_child(bouncer)
	bouncer.global_position = ground_pos + Vector3(0.0, 3.0, 0.0)
	for _i in range(70):
		await get_tree().physics_frame
		if not is_instance_valid(bouncer) or bouncer.is_queued_for_deletion():
			break
	assert_bool(is_instance_valid(bouncer)).override_failure_message(
		"Bouncer should survive after valid bounces").is_true()
	if is_instance_valid(bouncer):
		assert_int(bouncer.TerrainBounceCount).override_failure_message(
			"Projectile should bounce off terrain").is_greater_equal(1)
		assert_int(bouncer.TerrainBounceCount).is_less_equal(2)
		assert_int(bouncer.PierceRemaining).is_less(3)
	await _clear_combat()
	# Leaf Blower: Projectile 206 5-frame leaf stream, 28.125 u/s, pierce 1, 6s lifetime.
	player.ClearMainInventory()
	player.GiveItem("LeafBlower", 1)
	assert_bool(player.SelectItemById("LeafBlower")).is_true()
	player.ResetUseCooldownForTest()
	player.Mana = 500
	player.UseSelectedItem()
	var leaf = _single("LeafBlower")
	assert_object(leaf).override_failure_message("Leaf Blower UseSelectedItem projectile").is_not_null()
	if leaf != null:
		assert_str(str(leaf.SpriteName)).is_equal("Projectile_206")
		assert_int(leaf.SpriteFrames).is_equal(5)
		assert_float(leaf.Velocity.length()).is_equal_approx(28.125, 0.01)
		assert_int(leaf.PierceRemaining).is_equal(1)
		assert_float(leaf.LifeSeconds).is_equal_approx(6.0, 0.01)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_catalog_weapons_dispatch_through_item_use() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	# UseTime from Item.cs SetDefaults; mana cost from Item.mana.
	var cases := {
		"SpaceGun": [6, 17],
		"DemonScythe": [14, 20],
		"MagicDagger": [6, 8],
		"CrystalStorm": [5, 7],
		"CursedFlames": [9, 15],
		"UnholyTrident": [19, 27],
		"FrostStaff": [12, 12],
		"AmethystStaff": [7, 37],
		"TopazStaff": [7, 36],
		"SapphireStaff": [8, 34],
		"EmeraldStaff": [8, 32],
		"AmberStaff": [9, 28],
		"RubyStaff": [9, 28],
		"DiamondStaff": [9, 26],
		"FlowerofFrost": [11, 12],
		"PoisonStaff": [22, 36],
		"GoldenShower": [7, 6],
		"InfernoFork": [18, 30],
		"SpectreStaff": [15, 24],
		"VenomStaff": [25, 30],
		"CrystalVileShard": [13, 33],
		"NettleBurst": [12, 25],
		"ShadowFlameHexDoll": [6, 7],
		"SkyFracture": [17, 4],
		"NimbusRod": [30, 22],
		"MagnetSphere": [14, 20],
		"ClingerStaff": [40, 24],
	}
	for item_id in cases:
		await _clear_combat()
		var expected_cost := int(cases[item_id][0])
		var expected_ticks := int(cases[item_id][1])
		assert_int(int(player.GetMagicManaCost(item_id))).override_failure_message(
			"%s GetMagicManaCost should be %d" % [item_id, expected_cost]).is_equal(expected_cost)
		player.ClearMainInventory()
		player.GiveItem(item_id, 1)
		assert_bool(player.SelectItemById(item_id)).override_failure_message(
			"Could not select " + item_id).is_true()
		player.ResetUseCooldownForTest()
		player.Mana = 500
		player.UseSelectedItem()
		assert_int(int(player.Mana)).override_failure_message(
			"%s UseSelectedItem should consume %d mana" % [item_id, expected_cost]).is_equal(500 - expected_cost)
		if item_id in ["NimbusRod", "MagnetSphere", "ClingerStaff"]:
			assert_int(_all_hazards(item_id).size()).override_failure_message(
				"%s UseSelectedItem should spawn one hazard" % item_id).is_equal(1)
		else:
			var expected_count := 2 if item_id == "SapphireStaff" else 1
			var spawned := _all_for(item_id)
			assert_int(spawned.size()).override_failure_message(
				"%s UseSelectedItem should spawn %d projectile(s)" % [item_id, expected_count]).is_equal(expected_count)
		assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
			"%s use cooldown should be %d ticks" % [item_id, expected_ticks]).is_equal_approx(
				expected_ticks / 60.0, 0.005)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_nimbus_clinger_and_magnet_sphere_hazards() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ground_pos := player.global_position
	await _stage(player)
	await _clear_combat()

	# Nimbus Rod: cloud travels to aim target, becomes stationary and drops 18.75 u/s piercing rain.
	player.Mana = 500
	assert_bool(player.CastCatalogMagicWeaponForTest("NimbusRod", 30)).is_true()
	assert_int(500 - int(player.Mana)).override_failure_message("Nimbus Rod mana 30").is_equal(30)
	var clouds := _all_hazards("NimbusRod")
	assert_int(clouds.size()).is_equal(1)
	if clouds.size() == 1:
		var cloud = clouds[0]
		cloud.TargetPosition = cloud.global_position + Vector3(0.0, 0.0, -2.0)
		cloud.HasTarget = true
		for _i in range(15):
			await get_tree().physics_frame
		assert_bool(cloud.IsStationary).override_failure_message(
			"Nimbus cloud should become stationary at target").is_true()
		for _i in range(25):
			await get_tree().physics_frame
		assert_int(int(cloud.RaindropsSpawned)).override_failure_message(
			"Nimbus cloud should drop rain every 9 ticks").is_greater_equal(2)
		var drops := _all_for("NimbusRodRain")
		assert_int(drops.size()).is_greater_equal(1)
		if drops.size() >= 1:
			var drop = drops[0]
			assert_float(drop.Velocity.y).is_equal_approx(-18.75, 0.01)
			assert_float(drop.Velocity.x).is_equal_approx(0.0, 0.01)
			assert_int(drop.PierceRemaining).is_equal(5)
			assert_bool(drop.UsesStaticNPCImmunity).is_true()
			assert_float(drop.LifeSeconds).is_equal_approx(2.5, 0.01)
			assert_bool(drop.DieOnTerrain).is_true()
	# Third cloud retires the oldest cloud (vanilla cap 2 per owner).
	for _i in range(2):
		player.Mana = 500
		player.ResetUseCooldownForTest()
		assert_bool(player.CastCatalogMagicWeaponForTest("NimbusRod", 30)).is_true()
		await get_tree().process_frame
	assert_int(_all_hazards("NimbusRod").size()).override_failure_message(
		"Nimbus Rod keeps at most two active rain clouds").is_equal(2)
	await _clear_combat()

	# Clinger Staff: 16x200 px stationary flame wall damages enemies on a 10-tick static cooldown.
	var dummy = _spawn_dummy(world, player.global_position + Vector3(0.0, 1.0, -4.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.Mana = 500
	assert_bool(player.CastCatalogMagicWeaponForTest("ClingerStaff", 43)).is_true()
	assert_int(500 - int(player.Mana)).override_failure_message("Clinger Staff mana 40").is_equal(40)
	var walls := _all_hazards("ClingerStaff")
	assert_int(walls.size()).is_equal(1)
	if walls.size() == 1 and dummy != null:
		var wall = walls[0]
		wall.global_position = dummy.global_position
		var hp_before := int(dummy.Health.CurrentHealth)
		for _i in range(4):
			await get_tree().physics_frame
		assert_int(int(wall.HitCount)).override_failure_message(
			"Clinger wall should hit overlapping dummy").is_greater_equal(1)
		var clinger_taken := hp_before - int(dummy.Health.CurrentHealth)
		assert_bool(clinger_taken >= 37 and clinger_taken <= 49).override_failure_message(
			"Clinger wall damage 43 ±15%% (DamageVar), got %d" % clinger_taken).is_true()
		# Same static key blocks immediate second hit; after 10 ticks cooldown it hits again.
		# WeaponHitImmunity uses wall-clock expiry, so wait real time (and at least 10 ticks).
		var cooldown_deadline := Time.get_ticks_msec() + 260
		while Time.get_ticks_msec() < cooldown_deadline:
			await get_tree().physics_frame
		assert_int(int(wall.HitCount)).is_greater_equal(2)
		# Newer Clinger Staff replaces older wall (one per owner).
		player.Mana = 500
		player.ResetUseCooldownForTest()
		assert_bool(player.CastCatalogMagicWeaponForTest("ClingerStaff", 43)).is_true()
		for _i in range(2):
			await get_tree().physics_frame
		assert_int(_all_hazards("ClingerStaff").size()).is_equal(1)
	await _clear_combat()
	if dummy != null:
		dummy.queue_free()
	await get_tree().physics_frame

	# Magnet Sphere: slow bouncing orb fires instant 255 bolt every 9 ticks at enemies within 300 px.
	var magnet_target = _spawn_dummy(world, player.global_position + Vector3(2.0, 1.0, -3.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.Mana = 500
	assert_bool(player.CastCatalogMagicWeaponForTest("MagnetSphere", 48)).is_true()
	assert_int(500 - int(player.Mana)).override_failure_message("Magnet Sphere mana 14").is_equal(14)
	var spheres := _all_hazards("MagnetSphere")
	assert_int(spheres.size()).is_equal(1)
	if spheres.size() == 1 and magnet_target != null:
		var sphere = spheres[0]
		assert_float(sphere.Velocity.length()).is_equal_approx(2.25, 0.01)
		sphere.Velocity = Vector3.ZERO
		sphere.global_position = magnet_target.global_position + Vector3(2.0, 0.5, 0.0)
		var target_hp := int(magnet_target.Health.CurrentHealth)
		for _i in range(14):
			await get_tree().physics_frame
		assert_int(int(sphere.LightningStrikes)).override_failure_message(
			"Magnet Sphere should fire lightning after 9 ticks").is_greater_equal(1)
		assert_int(target_hp - int(magnet_target.Health.CurrentHealth)).override_failure_message(
			"Magnet Sphere lightning should deal 48 ±15% damage").is_between(41, 55)
		# A second sphere shortens the older sphere's life to 30 ticks (expire soon).
		player.Mana = 500
		player.ResetUseCooldownForTest()
		assert_bool(player.CastCatalogMagicWeaponForTest("MagnetSphere", 48)).is_true()
		assert_bool(sphere.IsExpiring).override_failure_message(
			"Older Magnet Sphere should expire soon").is_true()
		# Bounce backstop: a sphere dropped onto terrain reflects its Y velocity.
		await _clear_combat()
		player.Mana = 500
		player.ResetUseCooldownForTest()
		assert_bool(player.CastCatalogMagicWeaponForTest("MagnetSphere", 48)).is_true()
		var bouncer = _all_hazards("MagnetSphere")[0]
		bouncer.global_position = ground_pos + Vector3(0.0, 2.0, 0.0)
		bouncer.Velocity = Vector3(0.0, -8.0, 0.0)
		for _i in range(45):
			await get_tree().physics_frame
			if int(bouncer.BounceCount) >= 1:
				break
		assert_int(int(bouncer.BounceCount)).override_failure_message(
			"Magnet Sphere should bounce off terrain").is_greater_equal(1)
		assert_bool(bouncer.Velocity.y > 0.0).is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_new_magic_weapon_debuff_dps() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	var dummy = _spawn_dummy(world, player.global_position + Vector3(0.0, 1.0, -4.0))
	await get_tree().physics_frame
	if dummy != null:
		var cases := {"Frostburn": 8, "OnFire3": 4, "ShadowFlame": 8}
		for debuff_id in cases:
			var before := int(dummy.Health.CurrentHealth)
			dummy.ClearEntityDebuffsForTest()
			dummy.ApplyEntityDebuff(debuff_id, 5.0)
			dummy.AdvanceDebuffsForTest(1.0)
			assert_int(int(dummy.Health.CurrentHealth)).override_failure_message(
				"%s should deal %d damage/sec" % [debuff_id, int(cases[debuff_id])]).is_equal(
					before - int(cases[debuff_id]))
		dummy.queue_free()
	await get_tree().physics_frame
	await Helper.dispose_world(self, world)

func test_legacy_magic_spec_projectile_upgrades() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	# Water Bolt: Player.cs already dispatched it as a generic bolt; MagicProjectile now
	# applies authentic Projectile 27 sprite/pierce/bounce/gravity/lifetime.
	player.ClearMainInventory()
	player.GiveItem("WaterBolt", 1)
	assert_bool(player.SelectItemById("WaterBolt")).is_true()
	player.ResetUseCooldownForTest()
	player.Mana = 500
	player.UseSelectedItem()
	var water = _single("WaterBolt")
	assert_object(water).override_failure_message("Water Bolt UseSelectedItem projectile").is_not_null()
	if water != null:
		assert_str(str(water.SpriteName)).is_equal("Projectile_27")
		assert_float(water.Velocity.length()).is_equal_approx(8.4375, 0.01)
		assert_int(water.PierceRemaining).is_equal(10)
		assert_int(water.MaxTerrainBounces).is_equal(5)
		assert_float(water.LifeSeconds).is_equal_approx(30.0, 0.01)
		assert_float(water.TerrainBounceDamping).is_equal_approx(1.0, 0.01)
		assert_float(water.GravityScale).is_greater(1.0)
		assert_bool(water.DieOnTerrain).is_true()
	await _clear_combat()
	# Bee Gun / Wasp Gun: Projectile 181/189 sprites, penetrating 3, static immunity,
	# 800 px homing; Wasp gets 10 armor penetration and higher speed. Vanilla fires
	# 1-3 (+bonus) bees for Bee Gun and 2-4 wasps for Wasp Gun per use.
	for spec in [["BeeGun", "Projectile_181", 4, 11.25, 1, 5], ["WaspGun", "Projectile_189", 4, 16.875, 2, 4]]:
		var item_id: String = str(spec[0])
		var sprite: String = str(spec[1])
		var frames: int = int(spec[2])
		var speed: float = float(spec[3])
		var min_count: int = int(spec[4])
		var max_count: int = int(spec[5])
		player.ClearMainInventory()
		player.GiveItem(item_id, 1)
		assert_bool(player.SelectItemById(item_id)).is_true()
		player.ResetUseCooldownForTest()
		player.Mana = 500
		player.UseSelectedItem()
		var bees := _all_for(item_id)
		assert_bool(bees.size() >= min_count and bees.size() <= max_count).override_failure_message(
			"%s spawned %d projectiles, expected %d..%d" % [item_id, bees.size(), min_count, max_count]).is_true()
		for bee in bees:
			assert_str(str(bee.SpriteName)).is_equal(sprite)
			assert_int(bee.SpriteFrames).is_equal(frames)
			assert_float(bee.Velocity.length()).is_equal_approx(speed, 0.01)
			assert_int(bee.PierceRemaining).is_equal(3)
			assert_float(bee.HomingRange).is_equal_approx(25.0, 0.01)
			assert_float(bee.HomingSpeed).is_equal_approx(speed, 0.01)
			assert_bool(bee.UsesStaticNPCImmunity).is_true()
			assert_float(bee.StaticHitCooldownSeconds).is_equal_approx(10.0 / 60.0, 0.01)
			assert_float(bee.LifeSeconds).is_equal_approx(10.0, 0.01)
			if item_id == "WaspGun":
				assert_int(bee.ArmorPenetration).is_equal(10)
		await _clear_combat()
	# Wand of Sparking: Projectile 954 sprite, 7 px/tick (13.125 u/s), penetrate 2.
	player.ClearMainInventory()
	player.GiveItem("WandOfSparking", 1)
	assert_bool(player.SelectItemById("WandOfSparking")).is_true()
	player.ResetUseCooldownForTest()
	player.Mana = 500
	player.UseSelectedItem()
	var spark = _single("WandOfSparking")
	assert_object(spark).override_failure_message("Wand of Sparking UseSelectedItem projectile").is_not_null()
	if spark != null:
		assert_str(str(spark.SpriteName)).is_equal("Projectile_954")
		assert_float(spark.Velocity.length()).is_equal_approx(13.125, 0.01)
		assert_int(spark.PierceRemaining).is_equal(2)
		assert_float(spark.LifeSeconds).is_equal_approx(60.0, 0.01)
	await _clear_combat()
	# Nettle Burst: aiStyle 4 chain root Projectile 150 (infinite pierce, 32 px/tick spacing).
	player.ClearMainInventory()
	player.GiveItem("NettleBurst", 1)
	assert_bool(player.SelectItemById("NettleBurst")).is_true()
	player.ResetUseCooldownForTest()
	player.Mana = 500
	player.UseSelectedItem()
	var nettle = _single("NettleBurst")
	assert_object(nettle).override_failure_message("Nettle Burst UseSelectedItem projectile").is_not_null()
	if nettle != null:
		assert_str(str(nettle.SpriteName)).is_equal("Projectile_150")
		assert_float(nettle.Velocity.length()).is_equal_approx(60.0, 0.01)
		assert_int(nettle.PierceRemaining).is_greater(1000000)
		assert_int(nettle.ArmorPenetration).is_equal(10)
		assert_bool(nettle.DieOnTerrain).is_false()
		assert_str(str(nettle.ChainKind)).is_equal("NettleBurst")
	await _clear_combat()
	# Razorblade Typhoon: infinite pierce, 1.667s, unlimited full-speed terrain bounce.
	player.ClearMainInventory()
	player.GiveItem("RazorbladeTyphoon", 1)
	assert_bool(player.SelectItemById("RazorbladeTyphoon")).is_true()
	player.ResetUseCooldownForTest()
	player.Mana = 500
	player.UseSelectedItem()
	var typhoon = _single("RazorbladeTyphoon")
	assert_object(typhoon).override_failure_message("Razorblade Typhoon UseSelectedItem projectile").is_not_null()
	if typhoon != null:
		assert_str(str(typhoon.SpriteName)).is_equal("Projectile_409")
		assert_int(typhoon.PierceRemaining).is_greater(1000000)
		assert_float(typhoon.LifeSeconds).is_equal_approx(300.0 / 180.0, 0.01)
		assert_bool(typhoon.BounceOnTerrain).is_true()
		assert_int(typhoon.MaxTerrainBounces).is_equal(-1)
		assert_float(typhoon.TerrainBounceDamping).is_equal_approx(1.0, 0.01)
	await _clear_combat()
	# Bubble Gun: Projectile 410, 15 px/tick (28.125 u/s), drag 0.96, 100 ticks life.
	player.ClearMainInventory()
	player.GiveItem("BubbleGun", 1)
	assert_bool(player.SelectItemById("BubbleGun")).is_true()
	player.ResetUseCooldownForTest()
	player.Mana = 500
	player.UseSelectedItem()
	var bubble = _single("BubbleGun")
	assert_object(bubble).override_failure_message("Bubble Gun UseSelectedItem projectile").is_not_null()
	if bubble != null:
		assert_str(str(bubble.SpriteName)).is_equal("Projectile_410")
		assert_float(bubble.Velocity.length()).is_equal_approx(28.125, 0.01)
		assert_float(bubble.AirDragPerTick).is_equal_approx(0.96, 0.01)
		assert_float(bubble.LifeSeconds).is_equal_approx(100.0 / 60.0, 0.01)
		assert_int(bubble.PierceRemaining).is_equal(1)
	await _clear_combat()
	# Tome of Infinite Wisdom: Projectile 712, 11 px/tick with extraUpdates 1 (41.25 u/s), 5s, pierce 1.
	player.ClearMainInventory()
	player.GiveItem("BookStaff", 1)
	assert_bool(player.SelectItemById("BookStaff")).is_true()
	player.ResetUseCooldownForTest()
	player.Mana = 500
	player.UseSelectedItem()
	var tome = _single("BookStaff")
	assert_object(tome).override_failure_message("Tome of Infinite Wisdom UseSelectedItem projectile").is_not_null()
	if tome != null:
		assert_str(str(tome.SpriteName)).is_equal("Projectile_712")
		assert_int(tome.SpriteFrames).is_equal(8)
		assert_float(tome.Velocity.length()).is_equal_approx(41.25, 0.01)
		assert_float(tome.LifeSeconds).is_equal_approx(5.0, 0.01)
		assert_int(tome.PierceRemaining).is_equal(1)
	await _clear_combat()
	await Helper.dispose_world(self, world)
