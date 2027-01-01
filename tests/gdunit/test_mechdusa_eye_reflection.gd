extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for BOSS-MECHDUSA-EYE-TRANSITION-PROJECTILE-REFLECTION:
# Vanilla NPC.cs aiStyle 30/31 sets reflectsProjectiles=true only while
# ai[0] is 1 or 2 (the 100+100 tick phase-transition spin) AND IsMechQueenUp.
# Projectile.cs ReflectProjectile converts friendly magic/gun/arrow projectiles
# into hostile projectiles: old sprite/color kept, speed preserved, damage
# divided by 2 twice (integer /4), penetrate=1, velocity redirected toward owner
# using normalize(random[-100..100] * oldSpeed + toOwner * oldSpeed * 20).

const MAGIC := preload("res://src/items/MagicProjectile.cs")
const GUN := preload("res://src/items/GunProjectile.cs")
const ARROW := preload("res://src/items/ArrowProjectile.cs")

var _magic_script = MAGIC
var _gun_script = GUN
var _arrow_script = ARROW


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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(180.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _find_boss(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.TypeId) == type_id and not bool(node.IsDead):
			return node
	return null


func _clear_combat() -> void:
	for group in ["boss", "boss_part", "boss_minion", "boss_projectile", "destroyer_segment",
			"magic_projectile", "ranged_projectile", "arrow_projectile", "vanilla_dust",
			"mechdusa_reflect_dust", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame


func _clear_projectiles_only() -> void:
	for group in ["boss_projectile", "magic_projectile", "ranged_projectile",
			"arrow_projectile", "vanilla_dust", "mechdusa_reflect_dust"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame


func _find_hazard(sprite_name: String) -> Node:
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.get("SpriteName")) == sprite_name:
			return node
	return null


func _spawn_magic(world: Node, owner: Node, pos: Vector3, damage: int, velocity: Vector3) -> Node:
	var p = _magic_script.new()
	p.name = "ReflectionTestMagic"
	p.OwnerPlayer = owner
	p.Damage = damage
	p.Velocity = velocity
	p.BoltColor = Color(0.45, 0.82, 1.0)
	p.Kind = 2 # Magic
	p.PierceRemaining = 1
	p.SpriteName = "Projectile_700"
	p.SpriteFrames = 4
	p.SpritePixelWorldSize = 0.03125
	p.SpriteFps = 12.0
	p.LifeSeconds = 2.5
	p.CollisionRadius = 0.55
	world.add_child(p)
	p.global_position = pos
	return p


func _spawn_gun(world: Node, owner: Node, pos: Vector3, damage: int, velocity: Vector3) -> Node:
	var p = _gun_script.new()
	p.name = "ReflectionTestGun"
	p.OwnerPlayer = owner
	p.Damage = damage
	p.Velocity = velocity
	p.Kind = 1 # Ranged
	p.PierceRemaining = 1
	p.BoltColor = Color(1.0, 0.86, 0.35)
	p.SpriteName = "Projectile_968"
	p.SpriteFrames = 24
	p.SpritePixelWorldSize = 0.03125
	p.SpriteFps = 30.0
	p.LifeSeconds = 1.75
	world.add_child(p)
	p.global_position = pos
	return p


func _spawn_arrow(world: Node, owner: Node, pos: Vector3, damage: int, velocity: Vector3) -> Node:
	var p = _arrow_script.new()
	p.name = "ReflectionTestArrow"
	p.OwnerPlayer = owner
	p.Damage = damage
	p.Velocity = velocity
	p.Knockback = 3.5
	p.Gravity = 12.0
	world.add_child(p)
	p.global_position = pos
	return p


func _wait_sources_removed(nodes: Array, max_frames: int = 20) -> bool:
	for _i in range(max_frames):
		var all_gone := true
		for node in nodes:
			if is_instance_valid(node):
				all_gone = false
				break
		if all_gone:
			return true
		await get_tree().process_frame
		await get_tree().physics_frame
	return false


func _wait_transition(boss: Node, property_name: String, max_frames: int = 140) -> bool:
	for _i in range(max_frames):
		await get_tree().physics_frame
		if bool(boss.get(property_name)):
			return true
	return false


func _assert_reflected_hazard(hazard: Node, player: Node, source_pos: Vector3,
		expected_damage: int, old_speed: float, expected_life: float,
		reflected_gravity: float = 0.0) -> void:
	assert_object(hazard).override_failure_message("Missing reflected hazard").is_not_null()
	if hazard == null:
		return
	assert_int(int(hazard.Damage)).override_failure_message(
		"Reflected damage must be integer /2 twice").is_equal(expected_damage)
	assert_object(hazard.TargetPlayer).override_failure_message(
		"Reflected hazard must target the projectile owner").is_same(player)
	assert_float(float(hazard.Radius)).is_between(0.2, 0.7)
	assert_float(float(hazard.LifeSeconds)).override_failure_message(
		"Reflected hazard must preserve source life").is_between(expected_life - 0.1, expected_life + 0.1)
	var speed := float(hazard.Velocity.length())
	# Reflection preserves speed at conversion time; vanilla gravity then accelerates
	# the hazard over the wait frames before this assertion runs.
	var speed_tolerance := 0.45 + absf(reflected_gravity) * 0.15
	assert_float(speed).override_failure_message(
		"Reflected speed must equal old speed %.3f (got %.3f)" % [old_speed, speed]
		).is_between(maxf(0.0, old_speed - speed_tolerance), old_speed + speed_tolerance)
	var owner_center: Vector3 = player.global_position + Vector3(0.0, 0.75, 0.0)
	var toward_owner: Vector3 = owner_center - hazard.global_position
	if toward_owner.length_squared() > 0.0001:
		var alignment: float = hazard.Velocity.normalized().dot(toward_owner.normalized())
		assert_float(alignment).override_failure_message(
			"Reflected velocity must redirect toward the owner (dot %.3f)" % alignment
			).is_greater(0.9)
	# The source sprite name is checked by caller; source center is near spawn point.
	assert_float(hazard.global_position.distance_to(source_pos)).is_less(2.0)


func test_mechdusa_eye_transition_reflection_and_phase2_no_reflect() -> void:
	Engine.time_scale = 1.0
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _clear_combat()

	world.SetSpecialSeedFlagsForTest(false, true, true)
	player.ClearMainInventory()
	player.GiveItem("MechdusaSummon", 1)
	player.SelectItemById("MechdusaSummon")
	player.UseSelectedItem()
	await get_tree().physics_frame
	await get_tree().physics_frame

	var prime: Node = _find_boss("SkeletronPrime")
	var rein: Node = _find_boss("Retinazer")
	var spaz: Node = _find_boss("Spazmatism")
	var destroyer: Node = _find_boss("TheDestroyer")
	assert_object(prime).is_not_null()
	assert_object(rein).is_not_null()
	assert_object(spaz).is_not_null()
	assert_object(destroyer).is_not_null()
	if prime == null or rein == null or spaz == null or destroyer == null:
		await _clear_combat()
		await Helper.dispose_world(self, world)
		return

	# Freeze every other participant so only the tested eye runs its transition and
	# no unrelated boss lasers/flames can pollute the hazard assertions.
	for boss in [prime, spaz, destroyer]:
		boss.set_physics_process(false)
	for part in get_tree().get_nodes_in_group("boss_part"):
		if is_instance_valid(part):
			part.set_physics_process(false)
	await get_tree().physics_frame
	assert_bool(bool(rein.MechdusaFormationActive)).is_true()
	assert_bool(bool(rein.ReflectsPlayerProjectiles)).override_failure_message(
		"Phase-1 Retinazer must not reflect before its transition").is_false()

	# Fall below 40% HP -> 100-tick spin-up state 1 + 100-tick spin-down state 2.
	rein.Health.CurrentHealth = int(float(rein.Health.MaxHealth) * 0.35)
	var entered := await _wait_transition(rein, "RetinazerInTransition", 10)
	assert_bool(entered).override_failure_message(
		"Retinazer must enter the phase-transition state below 40% HP").is_true()
	assert_bool(bool(rein.ReflectsPlayerProjectiles)).override_failure_message(
		"Mechdusa Retinazer transition must set reflectsProjectiles=true").is_true()
	assert_bool(bool(spaz.ReflectsPlayerProjectiles)).is_false()

	await _clear_projectiles_only()
	var spatial_missing_before := int(world.SoundManagerNode.SpatialMissingCount)
	var source_pos: Vector3 = rein.global_position
	var magic_velocity := Vector3(3.6, 4.2, -2.4)
	var gun_velocity := Vector3(-5.0, 3.0, 5.0)
	var arrow_velocity := Vector3(2.0, -6.0, 6.0)
	var magic_damage := 80
	var gun_damage := 120
	var arrow_damage := 36
	var magic_speed := magic_velocity.length()
	var gun_speed := gun_velocity.length()
	var arrow_speed := arrow_velocity.length()
	var magic = _spawn_magic(world, player, source_pos + Vector3(-0.2, 0.1, 0.0),
		magic_damage, magic_velocity)
	var gun = _spawn_gun(world, player, source_pos + Vector3(0.2, -0.1, 0.1),
		gun_damage, gun_velocity)
	var arrow = _spawn_arrow(world, player, source_pos + Vector3(0.0, 0.2, -0.1),
		arrow_damage, arrow_velocity)
	var sources_gone := await _wait_sources_removed([magic, gun, arrow], 20)
	assert_bool(sources_gone).override_failure_message(
		"Reflected source projectiles must be removed").is_true()
	assert_int(int(rein.ReflectedPlayerProjectiles)).override_failure_message(
		"Retinazer transition should reflect all three friendly projectile classes").is_equal(3)
	assert_str(str(world.SoundManagerNode.LastSpatialSound)).override_failure_message(
		"ReflectProjectile must play vanilla SoundID.Item150").is_equal("Item_150")
	assert_int(int(world.SoundManagerNode.SpatialMissingCount)).override_failure_message(
		"Item_150.wav must be baked into resources/sounds").is_equal(spatial_missing_before)

	var hmagic := _find_hazard("Projectile_700")
	var hgun := _find_hazard("Projectile_968")
	var harrow := _find_hazard("Projectile_1")
	_assert_reflected_hazard(hmagic, player, source_pos, magic_damage / 4, magic_speed, 2.5)
	_assert_reflected_hazard(hgun, player, source_pos, gun_damage / 4, gun_speed, 1.75)
	_assert_reflected_hazard(harrow, player, source_pos, arrow_damage / 4, arrow_speed, 6.0, 12.0)
	if hmagic != null:
		assert_str(str(hmagic.SpriteName)).is_equal("Projectile_700")
		assert_int(int(hmagic.SpriteFrames)).is_equal(4)
		assert_bool(bool(hmagic.BoltColor.is_equal_approx(Color(0.45, 0.82, 1.0)))).is_true()
		assert_float(float(hmagic.Radius)).is_equal_approx(0.55, 0.001)
	if hgun != null:
		assert_str(str(hgun.SpriteName)).is_equal("Projectile_968")
		assert_int(int(hgun.SpriteFrames)).is_equal(24)
		assert_bool(bool(hgun.BoltColor.is_equal_approx(Color(1.0, 0.86, 0.35)))).is_true()
	if harrow != null:
		assert_str(str(harrow.SpriteName)).is_equal("Projectile_1")
		assert_int(int(harrow.SpriteFrames)).is_equal(2)
		assert_float(float(harrow.ArcGravity)).override_failure_message(
			"Reflected arrow should keep its 12 gravity").is_equal_approx(12.0, 0.001)
	# Reflected dust telemetry uses vanilla DustID 31.
	var dust_ok := false
	for dust in get_tree().get_nodes_in_group("mechdusa_reflect_dust"):
		if not is_instance_valid(dust):
			continue
		if int(dust.DustId) == 31 and int(dust.PuffCount) == 3 and bool(dust.UsesVanillaAtlas):
			var puff := dust.get_child(0) as MeshInstance3D
			var mat := puff.material_override as StandardMaterial3D if puff != null else null
			var tex := mat.albedo_texture if mat != null else null
			# 3D StandardMaterial3D must receive a baked 8x8 Dust subframe, not the
			# whole 1000x120 atlas (which would show a noisy mosaic).
			if tex != null and tex.get_size() == Vector2(8, 8):
				dust_ok = true
			break
	assert_bool(dust_ok).override_failure_message(
		"ReflectProjectile must spawn 3 authentic 8x8 dust-31 particles").is_true()

	# Finish the 200-tick transition then verify phase-2 Retinazer no longer reflects.
	Engine.time_scale = 4.0
	var phase2 := await _wait_transition(rein, "RetinazerPhase2Active", 140)
	Engine.time_scale = 1.0
	assert_bool(phase2).override_failure_message(
		"Retinazer did not finish the 200-tick transition").is_true()
	assert_bool(bool(rein.ReflectsPlayerProjectiles)).override_failure_message(
		"Phase-2 Retinazer must clear reflectsProjectiles").is_false()
	rein.set_physics_process(false)
	await _clear_projectiles_only()
	var hp_before := int(rein.Health.CurrentHealth)
	var phase2_origin: Vector3 = rein.global_position + Vector3(-2.2, 0.0, 0.0)
	var phase2_shot_velocity := Vector3(12.0, 0.0, 0.0)
	var phase2_magic = _spawn_magic(world, player, phase2_origin, 50, phase2_shot_velocity)
	var phase2_gun = _spawn_gun(world, player, phase2_origin, 60, phase2_shot_velocity)
	var phase2_arrow = _spawn_arrow(world, player, phase2_origin, 40, phase2_shot_velocity)
	var phase2_gone := await _wait_sources_removed([phase2_magic, phase2_gun, phase2_arrow], 20)
	assert_bool(phase2_gone).is_true()
	assert_int(int(rein.ReflectedPlayerProjectiles)).override_failure_message(
		"Phase-2 eye must not increase reflected count").is_equal(3)
	assert_object(_find_hazard("Projectile_700")).override_failure_message(
		"Phase-2 eye must not spawn reflected Projectile_700").is_null()
	assert_object(_find_hazard("Projectile_968")).is_null()
	assert_object(_find_hazard("Projectile_1")).is_null()
	assert_int(int(rein.Health.CurrentHealth)).override_failure_message(
		"Non-reflected projectile must damage the phase-2 boss").is_less(hp_before)

	# Spazmatism uses the same IsMechQueenUp + ai[0] 1/2 rule.
	spaz.set_physics_process(true)
	spaz.Health.CurrentHealth = int(float(spaz.Health.MaxHealth) * 0.35)
	var spaz_entered := await _wait_transition(spaz, "SpazmatismInTransition", 10)
	assert_bool(spaz_entered).is_true()
	assert_bool(bool(spaz.ReflectsPlayerProjectiles)).override_failure_message(
		"Mechdusa Spazmatism transition must set reflectsProjectiles=true").is_true()
	await _clear_projectiles_only()
	var spaz_source_pos: Vector3 = spaz.global_position
	var spaz_magic = _spawn_magic(world, player, spaz_source_pos, 64, Vector3(4.0, 3.0, 0.0))
	var spaz_gone := await _wait_sources_removed([spaz_magic], 20)
	assert_bool(spaz_gone).is_true()
	assert_int(int(spaz.ReflectedPlayerProjectiles)).override_failure_message(
		"Spazmatism transition should reflect Projectile_700").is_equal(1)
	var hspaz := _find_hazard("Projectile_700")
	_assert_reflected_hazard(hspaz, player, spaz_source_pos, 16, 5.0, 2.5)
	spaz.set_physics_process(false)

	# Standalone Retinazer (no Mechdusa queen) must not reflect in its transition.
	world.SetSpecialSeedFlagsForTest(false, false, false)
	await _clear_combat()
	var pc: Vector3 = player.global_position + Vector3(0.0, 0.75, 0.0)
	var lone = world.SpawnManager.SpawnBossAt("Retinazer", pc + Vector3(0.0, 6.0, -4.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_object(lone).is_not_null()
	if lone != null:
		lone.Health.CurrentHealth = int(float(lone.Health.MaxHealth) * 0.35)
		var lone_entered := await _wait_transition(lone, "RetinazerInTransition", 10)
		assert_bool(lone_entered).is_true()
		assert_bool(bool(lone.MechdusaFormationActive)).override_failure_message(
			"Standalone Retinazer must not have IsMechQueenUp").is_false()
		assert_bool(bool(lone.ReflectsPlayerProjectiles)).override_failure_message(
			"Standalone Retinazer transition must not set reflectsProjectiles").is_false()
		lone.set_physics_process(false)
		await _clear_projectiles_only()
		var lone_hp_before := int(lone.Health.CurrentHealth)
		var lone_origin: Vector3 = lone.global_position + Vector3(-2.2, 0.0, 0.0)
		var lone_shot_velocity := Vector3(12.0, 0.0, 0.0)
		var lone_magic = _spawn_magic(world, player, lone_origin, 60, lone_shot_velocity)
		var lone_gun = _spawn_gun(world, player, lone_origin, 40, lone_shot_velocity)
		var lone_arrow = _spawn_arrow(world, player, lone_origin, 30, lone_shot_velocity)
		var lone_gone := await _wait_sources_removed([lone_magic, lone_gun, lone_arrow], 20)
		assert_bool(lone_gone).is_true()
		assert_int(int(lone.ReflectedPlayerProjectiles)).override_failure_message(
			"Standalone eye must not reflect any player projectile").is_equal(0)
		assert_object(_find_hazard("Projectile_700")).is_null()
		assert_object(_find_hazard("Projectile_968")).is_null()
		assert_object(_find_hazard("Projectile_1")).is_null()
		assert_int(int(lone.Health.CurrentHealth)).is_less(lone_hp_before)

	world.SetSpecialSeedFlagsForTest(false, false, false)
	await _clear_combat()
	await Helper.dispose_world(self, world)
