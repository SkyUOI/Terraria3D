class_name TestSpecialAmmoArrows
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Arrow ammo effects for generic bows:
# WoodenArrow 1, FlamingArrow 2, UnholyArrow 4, JestersArrow 5, HellfireArrow 41,
# HolyArrow 91 + HallowStar 92, CursedArrow 103, FrostburnArrow 172,
# ChlorophyteArrow 225, IchorArrow 278, VenomArrow 282, BoneArrow 474,
# MoonlordArrow 639 + MoonlordArrowTrail 640, ShimmerArrow 1006.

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
	for group_name in ["special_arrow_projectile", "special_ammo_projectile", "arrow_projectile",
			"special_gun_projectile", "special_ranged_projectile", "ranged_projectile",
			"dropped_item", "vanilla_dust", "confetti_dust", "moon_event_enemy", "enemy"]:
		for node in get_tree().get_nodes_in_group(group_name):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _clear_ammo(player: CharacterBody3D) -> void:
	for i in range(4):
		player.SetAmmoSlotForTest(i, "", 0, 0)

func _use_bow(player: CharacterBody3D, item_id: String, ammo_id: String,
		ammo_count: int = 50, use_ammo_slot: bool = false) -> void:
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem(item_id, 1)
	if use_ammo_slot:
		player.SetAmmoSlotForTest(0, ammo_id, ammo_count, 0)
	elif ammo_id != "":
		player.GiveItem(ammo_id, ammo_count)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()
	player.velocity = Vector3.ZERO
	player.Mana = 500

func _arrows(projectile_id: int = -1) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("special_arrow_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if bool(node.Finished):
			continue
		if projectile_id >= 0 and int(node.ProjectileId) != projectile_id:
			continue
		out.append(node)
	return out

func _arrow_group_count() -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("arrow_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			total += 1
	return total

func _forward(cam: Camera3D) -> Vector3:
	return -cam.global_basis.z.normalized()

func _right(cam: Camera3D) -> Vector3:
	return cam.global_basis.x.normalized()

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn arrow test dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
	return dummy

func _spawn_wall(world: Node, cam: Camera3D, forward: Vector3, distance: float) -> StaticBody3D:
	var wall := StaticBody3D.new()
	wall.name = "SpecialArrowTestWall"
	var shape_node := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = Vector3(8.0, 8.0, 0.5)
	shape_node.shape = box
	wall.add_child(shape_node)
	world.add_child(wall)
	wall.global_position = cam.global_position + forward * distance
	wall.look_at(cam.global_position, Vector3.UP)
	await get_tree().physics_frame
	await get_tree().physics_frame
	return wall

func _fire_and_wait_damage(player: CharacterBody3D, dummy: Node, ammo_id: String,
		frames: int = 120) -> bool:
	var before := int(dummy.Health.CurrentHealth)
	await _use_bow(player, "WoodenBow", ammo_id, 50)
	player.UseSelectedItem()
	for _i in range(frames):
		await get_tree().physics_frame
		if int(dummy.Health.CurrentHealth) < before:
			return true
	return false

func _is_base_or_crit(damage: int, base_damage: int) -> bool:
	return damage == base_damage or damage == base_damage * 2

func test_special_arrow_sprites_exist() -> void:
	for sprite_id in [1, 2, 4, 5, 41, 91, 92, 103, 172, 225, 278, 282, 474, 639, 640, 1006]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing special arrow projectile sprite Projectile_%d.png" % sprite_id).is_true()

func test_arrow_ammo_maps_to_vanilla_projectile_and_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	# [ammo item, projectile id, damage (WoodenBow 4 + ammo), pierce, extraUpdates,
	#  life seconds, gravity px/update^2, gravity delay, gravity threshold]
	var cases := [
		["WoodenArrow", 1, 9, 1, 0, 20.0, 0.1, 15, -1],
		["FlamingArrow", 2, 11, 1, 0, 20.0, 0.1, 15, -1],
		["UnholyArrow", 4, 16, 5, 0, 20.0, 0.1, 15, -1],
		["JestersArrow", 5, 14, -1, 1, 1.0, 0.0, -1, -1],
		["HellfireArrow", 41, 17, -1, 0, 60.0, 0.1, 15, -1],
		["HolyArrow", 91, 17, 1, 0, 20.0, 0.07, 20, -1],
		["CursedArrow", 103, 21, 1, 0, 20.0, 0.1, 15, -1],
		["FrostburnArrow", 172, 13, 1, 0, 20.0, 0.085, 17, -1],
		["ChlorophyteArrow", 225, 20, 1, 1, 10.0, 0.1, 15, -1],
		["IchorArrow", 278, 20, 1, 1, 10.0, 0.1, 15, -1],
		["VenomArrow", 282, 23, 1, 1, 10.0, 0.1, 15, -1],
		["BoneArrow", 474, 12, 2, 0, 20.0, 0.1, 15, -1],
		["EndlessQuiver", 1, 9, 1, 0, 20.0, 0.1, 15, -1],
		["MoonlordArrow", 639, 19, 4, 1, 0.75, 0.1, -1, 76],
		["ShimmerArrow", 1006, 16, 1, 0, 20.0, -0.1, 15, -1],
	]
	for c in cases:
		await _clear_combat()
		var ammo_id := str(c[0])
		var endless := ammo_id == "EndlessQuiver"
		await _use_bow(player, "WoodenBow", ammo_id, 1 if endless else 50)
		player.UseSelectedItem()
		var left := int(player.CountInventoryItem(ammo_id))
		if endless:
			assert_int(left).override_failure_message("Endless Quiver must not be consumed").is_equal(1)
		else:
			assert_int(left).override_failure_message("%s should consume one arrow" % ammo_id).is_equal(49)
		var arrows := _arrows(int(c[1]))
		assert_int(arrows.size()).override_failure_message(
			"WoodenBow + %s should spawn Projectile %d" % [ammo_id, int(c[1])]).is_equal(1)
		if arrows.size() != 1:
			continue
		var a = arrows[0]
		assert_bool(_is_base_or_crit(int(a.Damage), int(c[2]))).override_failure_message(
			"WoodenBow + %s damage expected %d, got %d" % [ammo_id, int(c[2]), int(a.Damage)]).is_true()
		assert_int(int(a.ExtraUpdates)).override_failure_message(
			"WoodenBow + %s extraUpdates" % ammo_id).is_equal(int(c[4]))
		assert_int(int(a.PierceRemaining)).override_failure_message(
			"WoodenBow + %s starting pierce" % ammo_id).is_equal(int(c[3]))
		assert_float(float(a.LifeSeconds)).override_failure_message(
			"WoodenBow + %s lifetime" % ammo_id).is_equal_approx(float(c[5]), 0.02)
		assert_float(float(a.GravityPxPerUpdateSquared)).override_failure_message(
			"WoodenBow + %s arrow gravity" % ammo_id).is_equal_approx(float(c[6]), 0.0005)
		assert_int(int(a.GravityDelayUpdates)).override_failure_message(
			"WoodenBow + %s gravity delay" % ammo_id).is_equal(int(c[7]))
		assert_int(int(a.GravityRemainingUpdatesThreshold)).override_failure_message(
			"WoodenBow + %s gravity threshold" % ammo_id).is_equal(int(c[8]))
		assert_str(str(a.SpriteName)).override_failure_message(
			"WoodenBow + %s sprite" % ammo_id).is_equal("Projectile_%d" % int(c[1]))
		assert_bool(get_tree().get_nodes_in_group("arrow_projectile").has(a)).override_failure_message(
			"%s should be in arrow_projectile group" % ammo_id).is_true()
		var forward_speed := float(a.Velocity.dot(forward))
		assert_float(forward_speed).override_failure_message(
			"WoodenBow + %s forward speed" % ammo_id).is_greater(15.0)
		if ammo_id == "WoodenArrow":
			# Vanilla WoodenBow shootSpeed 6.1 + WoodenArrow 3 = 9.1 px/tick
			# (Projectile 1 extraUpdates 0 -> 9.1 * 1.875 = 17.0625 world/s).
			assert_float(forward_speed).override_failure_message(
				"WoodenBow + WoodenArrow speed should be 17.0625 world/s, got %.4f" % forward_speed).is_equal_approx(17.0625, 0.05)
	# Ammo slots take priority over main inventory arrows.
	await _clear_combat()
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem("WoodenBow", 1)
	player.GiveItem("WoodenArrow", 5)
	player.SetAmmoSlotForTest(0, "ChlorophyteArrow", 5, 0)
	assert_bool(player.SelectItemById("WoodenBow")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	var slot_arrows := _arrows(225)
	assert_int(slot_arrows.size()).override_failure_message(
		"Ammo slot ChlorophyteArrow should fire Projectile 225 before main inventory").is_equal(1)
	assert_int(int(player.GetSpecialRangedAmmoSlotAmountForTest(0))).is_equal(4)
	assert_int(int(player.CountInventoryItem("WoodenArrow"))).override_failure_message(
		"Main-inventory WoodenArrow should stay untouched").is_equal(5)
	# No arrow ammo: bow fires nothing.
	await _clear_combat()
	await _use_bow(player, "WoodenBow", "", 0)
	player.UseSelectedItem()
	assert_int(_arrow_group_count()).override_failure_message(
		"WoodenBow must require arrow ammo").is_equal(0)
	# Tsunami/Eventide/DD2 bows keep their dedicated paths.
	await _clear_combat()
	player.ClearMainInventory()
	player.GiveItem("Tsunami", 1)
	player.GiveItem("WoodenArrow", 3)
	assert_bool(player.SelectItemById("Tsunami")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(_arrow_group_count()).override_failure_message(
		"Tsunami should still fire 5 arrows via its dedicated path").is_equal(5)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_delayed_arrow_gravity_and_shimmer_reverse_gravity() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	# Move high above terrain so gravity tests have vertical clearance.
	player.global_position = player.global_position + Vector3.UP * 50.0
	for _i in range(4):
		await get_tree().physics_frame
	var cam := get_tree().root.get_camera_3d()
	var forward := _forward(cam)
	# WoodenArrow: no gravity before 15 updates, then downward +0.1 px/update^2.
	await _clear_combat()
	await _use_bow(player, "WoodenBow", "WoodenArrow", 20)
	player.UseSelectedItem()
	var arrows := _arrows(1)
	assert_int(arrows.size()).is_equal(1)
	if arrows.size() == 1:
		var arrow = arrows[0]
		var initial_vy := float(arrow.Velocity.y)
		assert_float(arrow.Velocity.dot(forward)).is_equal_approx(17.0625, 0.05)
		for _i in range(8):
			await get_tree().physics_frame
		if is_instance_valid(arrow) and not bool(arrow.Finished):
			assert_float(float(arrow.Velocity.y)).override_failure_message(
				"WoodenArrow should not gain gravity before update 15").is_equal_approx(initial_vy, 0.01)
			assert_bool(bool(arrow.GravityActiveForTest)).is_false()
		for _i in range(20):
			await get_tree().physics_frame
			if not is_instance_valid(arrow) or bool(arrow.Finished):
				break
		if is_instance_valid(arrow) and not bool(arrow.Finished):
			assert_bool(bool(arrow.GravityActiveForTest)).override_failure_message(
				"WoodenArrow gravity should activate after 15 updates").is_true()
			assert_float(float(arrow.Velocity.y)).override_failure_message(
				"WoodenArrow should accelerate downward after 15 updates").is_less(initial_vy - 0.05)
	# ShimmerArrow: negative gravity after 15 updates arcs upward.
	await _clear_combat()
	await _use_bow(player, "WoodenBow", "ShimmerArrow", 20)
	player.UseSelectedItem()
	var shimmer := _arrows(1006)
	assert_int(shimmer.size()).is_equal(1)
	if shimmer.size() == 1:
		var arrow = shimmer[0]
		var initial_vy := float(arrow.Velocity.y)
		for _i in range(28):
			await get_tree().physics_frame
			if not is_instance_valid(arrow) or bool(arrow.Finished):
				break
		if is_instance_valid(arrow) and not bool(arrow.Finished):
			assert_float(float(arrow.Velocity.y)).override_failure_message(
				"ShimmerArrow should arc upward with negative gravity after 15 updates").is_greater(initial_vy + 0.05)
	# JestersArrow has no gravity branch (flag3=false); velocity.y stays constant.
	await _clear_combat()
	await _use_bow(player, "WoodenBow", "JestersArrow", 20)
	player.UseSelectedItem()
	var jester := _arrows(5)
	assert_int(jester.size()).is_equal(1)
	if jester.size() == 1:
		var arrow = jester[0]
		var initial_vy := float(arrow.Velocity.y)
		for _i in range(24):
			await get_tree().physics_frame
			if not is_instance_valid(arrow) or bool(arrow.Finished):
				break
		if is_instance_valid(arrow) and not bool(arrow.Finished):
			assert_float(float(arrow.Velocity.y)).override_failure_message(
				"JestersArrow never gains arrow gravity").is_equal_approx(initial_vy, 0.005)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_arrow_debuff_durations() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var cases := [
		["CursedArrow", "CursedInferno", 7.0],
		["IchorArrow", "Ichor", 10.0],
		["VenomArrow", "Venom", 10.0],
		["VenomArrow", "PotentAcid", 2.0],
	]
	var venom_checked := false
	for c in cases:
		if str(c[0]) == "VenomArrow":
			if venom_checked:
				continue
			venom_checked = true
		await _clear_combat()
		var dummy = _spawn_dummy(world, cam.global_position + forward * 2.0 - Vector3.UP * 0.7)
		await get_tree().physics_frame
		await get_tree().physics_frame
		var ok := await _fire_and_wait_damage(player, dummy, str(c[0]))
		assert_bool(ok).override_failure_message("%s should hit dummy" % str(c[0])).is_true()
		var buff_id := str(c[1])
		assert_bool(bool(dummy.HasDebuff(buff_id))).override_failure_message(
			"%s should apply %s" % [str(c[0]), buff_id]).is_true()
		assert_float(float(dummy.GetDebuffRemaining(buff_id))).override_failure_message(
			"%s %s duration" % [str(c[0]), buff_id]).is_equal_approx(float(c[2]), 0.1)
		if dummy != null and is_instance_valid(dummy):
			dummy.queue_free()
	# FlamingArrow 1/3 OnFire 180 ticks and FrostburnArrow 1/3 Frostburn 180 ticks.
	for chance_case in [["FlamingArrow", "OnFire"], ["FrostburnArrow", "Frostburn"]]:
		await _clear_combat()
		var dummy = _spawn_dummy(world, cam.global_position + forward * 2.0 - Vector3.UP * 0.7)
		await get_tree().physics_frame
		await get_tree().physics_frame
		var ammo_id := str(chance_case[0])
		var buff_id := str(chance_case[1])
		await _use_bow(player, "WoodenBow", ammo_id, 200)
		var applied := false
		for _shot in range(24):
			player.ResetUseCooldownForTest()
			player.UseSelectedItem()
			for _i in range(8):
				await get_tree().physics_frame
			if bool(dummy.HasDebuff(buff_id)):
				applied = true
				break
		assert_bool(applied).override_failure_message(
			"%s 1/3 chance should apply %s within 24 shots" % [ammo_id, buff_id]).is_true()
		if applied:
			var remaining := float(dummy.GetDebuffRemaining(buff_id))
			assert_float(remaining).override_failure_message(
				"%s %s should be 180 ticks (3s), got %.2fs" % [ammo_id, buff_id, remaining]).is_between(1.5, 3.05)
		if dummy != null and is_instance_valid(dummy):
			dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_piercing_arrows_and_bone_arrow_pierce_two() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	# BoneArrow (penetrate 2) hits two lined-up dummies and expires.
	await _clear_combat()
	var b1 = _spawn_dummy(world, cam.global_position + forward * 1.7 - Vector3.UP * 0.7)
	var b2 = _spawn_dummy(world, cam.global_position + forward * 3.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var b1_hp := int(b1.Health.CurrentHealth)
	var b2_hp := int(b2.Health.CurrentHealth)
	await _use_bow(player, "WoodenBow", "BoneArrow", 20)
	player.UseSelectedItem()
	var bone := _arrows(474)
	assert_int(bone.size()).is_equal(1)
	var hit_two := false
	for _i in range(90):
		await get_tree().physics_frame
		if int(b1.Health.CurrentHealth) < b1_hp and int(b2.Health.CurrentHealth) < b2_hp:
			hit_two = true
			break
	assert_bool(hit_two).override_failure_message(
		"Bone Arrow penetrate 2 should hit both lined-up dummies").is_true()
	# UnholyArrow (penetrate 5) hits five lined-up dummies.
	await _clear_combat()
	var dummies: Array = []
	var hp_before: Array = []
	for i in range(5):
		var dummy = _spawn_dummy(world, cam.global_position + forward * (1.5 + i * 0.55) - Vector3.UP * 0.7)
		dummies.append(dummy)
		hp_before.append(int(dummy.Health.CurrentHealth))
	await get_tree().physics_frame
	await get_tree().physics_frame
	await _use_bow(player, "WoodenBow", "UnholyArrow", 20)
	player.UseSelectedItem()
	var all_hit := false
	for _i in range(90):
		await get_tree().physics_frame
		var count := 0
		for i in range(dummies.size()):
			if int(dummies[i].Health.CurrentHealth) < int(hp_before[i]):
				count += 1
		if count >= 5:
			all_hit = true
			break
	assert_bool(all_hit).override_failure_message(
		"Unholy Arrow penetrate 5 should hit all five lined-up dummies").is_true()
	# JestersArrow penetrate -1 keeps flying and never decrements pierce.
	await _clear_combat()
	var j1 = _spawn_dummy(world, cam.global_position + forward * 1.6 - Vector3.UP * 0.7)
	var j2 = _spawn_dummy(world, cam.global_position + forward * 2.7 - Vector3.UP * 0.7)
	var j3 = _spawn_dummy(world, cam.global_position + forward * 3.8 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var js_hp := [int(j1.Health.CurrentHealth), int(j2.Health.CurrentHealth), int(j3.Health.CurrentHealth)]
	await _use_bow(player, "WoodenBow", "JestersArrow", 20)
	player.UseSelectedItem()
	var jester := _arrows(5)
	var jester_all := false
	var jester_pierce := 999
	for _i in range(90):
		await get_tree().physics_frame
		if int(j1.Health.CurrentHealth) < int(js_hp[0]) and int(j2.Health.CurrentHealth) < int(js_hp[1]) \
				and int(j3.Health.CurrentHealth) < int(js_hp[2]):
			jester_all = true
			if jester.size() == 1 and is_instance_valid(jester[0]):
				jester_pierce = int(jester[0].PierceRemaining)
			break
	assert_bool(jester_all).override_failure_message(
		"Jester's Arrow penetrate -1 should hit all three dummies").is_true()
	assert_int(jester_pierce).override_failure_message(
		"Jester's Arrow infinite pierce must stay -1").is_equal(-1)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_hellfire_arrow_explodes_64px_on_impact() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var right := _right(cam)
	await _clear_combat()
	var wall = await _spawn_wall(world, cam, forward, 2.5)
	var center := cam.global_position + forward * 2.5 - Vector3.UP * 0.7
	var dummy_a = _spawn_dummy(world, center + right * 1.1)
	var dummy_b = _spawn_dummy(world, center - right * 1.1)
	var dummy_far = _spawn_dummy(world, center + right * 3.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_a := int(dummy_a.Health.CurrentHealth)
	var hp_b := int(dummy_b.Health.CurrentHealth)
	var hp_far := int(dummy_far.Health.CurrentHealth)
	await _use_bow(player, "WoodenBow", "HellfireArrow", 20)
	player.UseSelectedItem()
	var arrows := _arrows(41)
	assert_int(arrows.size()).is_equal(1)
	var exploded := false
	if arrows.size() == 1:
		var arrow = arrows[0]
		assert_float(float(arrow.ExplosionRadius)).override_failure_message(
			"Hellfire Arrow 64x64 px blast = 32px * 0.03125 = 1.0 world radius").is_equal_approx(1.0, 0.001)
		for _i in range(90):
			await get_tree().physics_frame
			if is_instance_valid(arrow) and bool(arrow.HasExploded):
				exploded = true
				assert_int(int(arrow.ExplosionHitCount)).override_failure_message(
					"Hellfire Arrow explosion should hit both nearby dummies").is_equal(2)
				break
	assert_bool(exploded).override_failure_message(
		"Hellfire Arrow should expand and explode on wall impact").is_true()
	assert_int(int(dummy_a.Health.CurrentHealth)).is_less(hp_a)
	assert_int(int(dummy_b.Health.CurrentHealth)).is_less(hp_b)
	assert_int(int(dummy_far.Health.CurrentHealth)).override_failure_message(
		"Hellfire Arrow 1.0 radius should not hit dummy 3.0 away").is_equal(hp_far)
	if wall != null and is_instance_valid(wall):
		wall.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_holy_arrow_spawns_hallow_star_and_followup_star() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	var dummy = _spawn_dummy(world, cam.global_position + forward * 2.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	await _use_bow(player, "WoodenBow", "HolyArrow", 20)
	player.UseSelectedItem()
	var holy := _arrows(91)
	assert_int(holy.size()).is_equal(1)
	var saw_marked_star := false
	var saw_followup_star := false
	var first_star_damage := -1
	var first_star_was_high := false
	var first_star_marker := -1
	var followup_marker := -1
	var spawned_holy_damage := 0
	if holy.size() == 1:
		spawned_holy_damage = int(holy[0].Damage)
	for _i in range(240):
		await get_tree().physics_frame
		for node in _arrows(92):
			var marker := int(node.Ai0Marker)
			if marker == 1 and not saw_marked_star:
				saw_marked_star = true
				first_star_damage = int(node.Damage)
				first_star_marker = marker
				first_star_was_high = node.global_position.y > cam.global_position.y + 8.0
			elif marker == 0 and not saw_followup_star:
				saw_followup_star = true
				followup_marker = marker
		if saw_marked_star and saw_followup_star:
			break
	assert_bool(saw_marked_star).override_failure_message(
		"Holy Arrow hit should spawn marked HallowStar Projectile 92 from the sky").is_true()
	assert_int(first_star_marker).is_equal(1)
	assert_bool(first_star_was_high).override_failure_message(
		"HallowStar should spawn 600-900 px above the impact").is_true()
	var expected_star_damage := maxi(1, int(spawned_holy_damage / 3))
	assert_int(first_star_damage).override_failure_message(
		"HallowStar spawned by Holy Arrow deals damage/3 (int), expected %d, got %d" % [
			expected_star_damage, first_star_damage]).is_equal(expected_star_damage)
	assert_bool(saw_followup_star).override_failure_message(
		"Marked HallowStar death should spawn one follow-up unmarked HallowStar").is_true()
	assert_int(followup_marker).is_equal(0)
	assert_int(int(dummy.Health.CurrentHealth)).is_less(hp_before)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_chlorophyte_arrow_bounces_retargets_and_decays_damage() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var right := _right(cam)
	await _clear_combat()
	var wall = await _spawn_wall(world, cam, forward, 2.5)
	var dummy = _spawn_dummy(world, cam.global_position + forward * 2.0 + right * 4.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	await _use_bow(player, "WoodenBow", "ChlorophyteArrow", 20)
	player.UseSelectedItem()
	var arrows := _arrows(225)
	assert_int(arrows.size()).is_equal(1)
	var initial_damage := 0
	if arrows.size() == 1:
		initial_damage = int(arrows[0].Damage)
		assert_int(int(arrows[0].MaxTerrainBounces)).is_equal(3)
		assert_int(int(arrows[0].ExtraUpdates)).is_equal(1)
	var saw_bounce := false
	var bounce_damage := -1
	var bounce_retargets := -1
	var bounce_count := -1
	var velocity_toward_dummy := 0.0
	for _i in range(90):
		await get_tree().physics_frame
		if arrows.size() == 1 and is_instance_valid(arrows[0]) and not bool(arrows[0].Finished):
			if int(arrows[0].BounceCount) >= 1 and not saw_bounce:
				saw_bounce = true
				bounce_damage = int(arrows[0].Damage)
				bounce_retargets = int(arrows[0].RetargetCount)
				bounce_count = int(arrows[0].BounceCount)
				var to_dummy: Vector3 = (dummy.global_position + Vector3.UP * 0.7 - arrows[0].global_position).normalized()
				velocity_toward_dummy = arrows[0].Velocity.normalized().dot(to_dummy)
		elif saw_bounce:
			break
	assert_bool(saw_bounce).override_failure_message(
		"Chlorophyte Arrow should bounce off a wall").is_true()
	assert_int(bounce_count).is_equal(1)
	assert_int(bounce_retargets).override_failure_message(
		"Chlorophyte Arrow bounce should retarget nearest enemy").is_equal(1)
	var expected_damage := int(initial_damage * 0.66)
	assert_int(bounce_damage).override_failure_message(
		"Chlorophyte Arrow first bounce damage x0.66: expected %d got %d" % [
			expected_damage, bounce_damage]).is_equal(expected_damage)
	assert_float(velocity_toward_dummy).override_failure_message(
		"Chlorophyte Arrow should steer toward nearest dummy after bounce").is_greater(0.85)
	var hit := false
	for _i in range(120):
		await get_tree().physics_frame
		if int(dummy.Health.CurrentHealth) < hp_before:
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"Chlorophyte Arrow should hit retargeted dummy after bounce").is_true()
	if wall != null and is_instance_valid(wall):
		wall.queue_free()
	# 4th terrain hit kills the arrow (3 bounces max).
	await _clear_combat()
	var front = await _spawn_wall(world, cam, forward, 2.5)
	var back = await _spawn_wall(world, cam, -forward, 2.5)
	await _use_bow(player, "WoodenBow", "ChlorophyteArrow", 20)
	player.UseSelectedItem()
	var bounce_arrows := _arrows(225)
	var max_bounces := 0
	var died_after_bounces := false
	if bounce_arrows.size() == 1:
		for _i in range(120):
			await get_tree().physics_frame
			if is_instance_valid(bounce_arrows[0]):
				if bool(bounce_arrows[0].Finished):
					died_after_bounces = true
					break
				max_bounces = maxi(max_bounces, int(bounce_arrows[0].BounceCount))
			else:
				died_after_bounces = true
				break
	assert_bool(died_after_bounces).override_failure_message(
		"Chlorophyte Arrow should die on its 4th terrain collision").is_true()
	assert_int(max_bounces).override_failure_message(
		"Chlorophyte Arrow should perform 3 terrain bounces before dying").is_equal(3)
	if front != null and is_instance_valid(front):
		front.queue_free()
	if back != null and is_instance_valid(back):
		back.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_moonlord_arrow_damage_decay_and_delayed_echo() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	var wall = await _spawn_wall(world, cam, forward, 4.0)
	var dummy_a = _spawn_dummy(world, cam.global_position + forward * 1.5 - Vector3.UP * 0.7)
	var dummy_b = _spawn_dummy(world, cam.global_position + forward * 3.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	await _use_bow(player, "WoodenBow", "MoonlordArrow", 20)
	player.UseSelectedItem()
	var arrows := _arrows(639)
	assert_int(arrows.size()).is_equal(1)
	var initial_damage := 0
	var initial_velocity := Vector3.ZERO
	var spawn_pos := Vector3.ZERO
	if arrows.size() == 1:
		initial_damage = int(arrows[0].Damage)
		initial_velocity = arrows[0].Velocity
		spawn_pos = arrows[0].global_position
		assert_int(int(arrows[0].PierceRemaining)).is_equal(4)
		assert_int(int(arrows[0].ExtraUpdates)).is_equal(1)
		assert_float(float(arrows[0].HitDamageDecay)).is_equal_approx(0.96, 0.001)
		assert_int(int(arrows[0].GravityRemainingUpdatesThreshold)).is_equal(76)
	var saw_decay_after_hit := false
	var damage_after_one_hit := -1
	for _i in range(60):
		await get_tree().physics_frame
		if arrows.size() == 1 and is_instance_valid(arrows[0]) and not bool(arrows[0].Finished):
			if int(arrows[0].HitCount) >= 1 and not saw_decay_after_hit:
				saw_decay_after_hit = true
				damage_after_one_hit = int(arrows[0].Damage)
				break
	assert_bool(saw_decay_after_hit).override_failure_message(
		"Moonlord Arrow should hit the first dummy").is_true()
	assert_int(damage_after_one_hit).override_failure_message(
		"Moonlord Arrow damage should decay x0.96 per hit: %d -> %d, got %d" % [
			initial_damage, int(initial_damage * 0.96), damage_after_one_hit]).is_equal(
				int(initial_damage * 0.96))
	var echo: Node = null
	for _i in range(60):
		await get_tree().physics_frame
		var echoes := _arrows(640)
		if echoes.size() >= 1:
			echo = echoes[0]
			break
	assert_object(echo).override_failure_message(
		"Moonlord Arrow death should spawn Projectile 640 MoonlordArrowTrail echo").is_not_null()
	if echo != null:
		assert_float(float(echo.LifeSeconds)).is_equal_approx(90.0 / 180.0, 0.005)
		assert_int(int(echo.PierceRemaining)).is_equal(4)
		assert_int(int(echo.ExtraUpdates)).is_equal(2)
		assert_float(float(echo.HitDamageDecay)).is_equal_approx(0.96, 0.001)
		assert_int(int(echo.EchoRemainingDelayUpdates)).override_failure_message(
			"Moonlord echo should wait remaining timeLeft+1 updates before moving").is_greater(1)
		assert_float(echo.global_position.distance_to(spawn_pos)).override_failure_message(
			"Moonlord echo should spawn at the original arrow launch position").is_less(0.4)
		assert_float(echo.Velocity.normalized().dot(initial_velocity.normalized())).override_failure_message(
			"Moonlord echo should inherit the original launch velocity direction").is_greater(0.99)
		var delay_before := int(echo.EchoRemainingDelayUpdates)
		for _i in range(10):
			await get_tree().physics_frame
		if is_instance_valid(echo):
			assert_int(int(echo.EchoRemainingDelayUpdates)).is_less(delay_before)
	if wall != null and is_instance_valid(wall):
		wall.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)
