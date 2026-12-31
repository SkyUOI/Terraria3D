class_name TestPhantasmBow
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Phantasm (Item 3540):
# - Channeled held Projectile 630 (32x54 sprite), initial use spawns it without
#   consuming ammo; volleys of 4 arrows every 24/22/20/18 updates at
#   ai[0] thresholds 40/80/120; speed = 14 + item.shootSpeed 20 + ammo speed,
#   each * random 0.6..1.4, spawn offset ±15px per axis.
# - Arrow hit while phantasmTime active spawns 3 Projectile 631 echo arrows
#   (delays 0/15/30 updates, damage int(arrowDamage*0.3), KB 0), homing at
#   12 px/update, extraUpdates 1, timeLeft 1200; target loss sets ai[0]=-1,
#   tileCollide=true, alpha +=10/update until >255 or velocity zero.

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
	player.ClearSpecialAmmoStaticHitsForTest()
	player.ClearAllBuffsForTest()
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

func _clear_combat(clear_held: bool = true) -> void:
	var groups := [
		"special_arrow_projectile", "special_ammo_projectile", "phantom_arrow",
		"ranged_projectile", "arrow_projectile", "special_gun_projectile",
		"dropped_item", "vanilla_dust", "confetti_dust", "moon_event_enemy", "enemy",
	]
	if clear_held:
		groups.append("phantasm_held_projectile")
	groups.append("phantasm_echo_projectile")
	for group_name in groups:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _clear_ammo(player: CharacterBody3D) -> void:
	for i in range(4):
		player.SetAmmoSlotForTest(i, "", 0, 0)

func _use_weapon(player: CharacterBody3D, ammo_id: String = "WoodenArrow",
		ammo_count: int = 50) -> void:
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem("Phantasm", 1)
	if ammo_id != "":
		player.GiveItem(ammo_id, ammo_count)
	assert_bool(player.SelectItemById("Phantasm")).override_failure_message(
		"Could not select Phantasm").is_true()
	player.ResetUseCooldownForTest()
	player.velocity = Vector3.ZERO

func _held_nodes() -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("phantasm_held_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and not bool(node.Finished):
			out.append(node)
	return out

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

func _echoes() -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("phantasm_echo_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and not bool(node.Finished):
			out.append(node)
	return out

func _forward(cam: Camera3D) -> Vector3:
	return -cam.global_basis.z.normalized()

func _right(cam: Camera3D) -> Vector3:
	return cam.global_basis.x.normalized()

func _up(cam: Camera3D) -> Vector3:
	return cam.global_basis.y.normalized()

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn Phantasm test dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _has_delay(delays: Array, wanted: int) -> bool:
	for d in delays:
		if int(d) == wanted:
			return true
	return false

func test_phantasm_sprites_and_no_ammo_behavior() -> void:
	for sprite_id in [630, 631]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing Phantasm projectile sprite Projectile_%d.png" % sprite_id).is_true()
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	await _use_weapon(player, "", 0)
	var uses_before := int(player.PhantasmChannelUses)
	player.UseSelectedItem()
	assert_float(float(player.UseCooldownRemaining)).override_failure_message(
		"Phantasm useTime 12 ticks").is_equal_approx(12.0 / 60.0, 0.005)
	assert_int(_held_nodes().size()).override_failure_message(
		"Phantasm without Arrow ammo must not spawn Projectile 630").is_equal(0)
	assert_int(int(player.PhantasmChannelUses)).is_equal(uses_before)
	assert_int(_arrows().size()).is_equal(0)
	# Non-arrow ammo (MusketBall) also cannot fire Phantasm.
	await _use_weapon(player, "MusketBall", 50)
	player.UseSelectedItem()
	assert_int(_held_nodes().size()).is_equal(0)
	assert_int(int(player.CountInventoryItem("MusketBall"))).is_equal(50)
	assert_float(float(player.UseCooldownRemaining)).is_equal_approx(12.0 / 60.0, 0.005)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_phantasm_initial_use_held_630_and_first_volley() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var right := _right(cam)
	var up := _up(cam)
	await _clear_combat()
	await _use_weapon(player, "WoodenArrow", 50)
	var uses_before := int(player.PhantasmChannelUses)
	var volleys_before := int(player.PhantasmVolleysFired)
	var arrows_before := int(player.PhantasmArrowsFired)
	player.UseSelectedItem()
	assert_float(float(player.UseCooldownRemaining)).is_equal_approx(12.0 / 60.0, 0.005)
	assert_int(int(player.PhantasmChannelUses)).override_failure_message(
		"Initial Phantasm use should spawn held Projectile 630").is_equal(uses_before + 1)
	assert_int(int(player.CountInventoryItem("WoodenArrow"))).override_failure_message(
		"gunProj initial Phantasm use must not consume ammo").is_equal(50)
	var held := _held_nodes()
	assert_int(held.size()).override_failure_message(
		"Phantasm initial use should spawn one held Projectile 630").is_equal(1)
	if held.size() == 1:
		assert_str(str(held[0].SourceItemId)).is_equal("Phantasm")
		assert_int(int(held[0].Ai0)).is_equal(0)
		var sprite = held[0].get_node_or_null("PhantasmHeldSprite")
		assert_object(sprite).override_failure_message(
			"Held Projectile 630 should build its authentic sprite").is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal("Projectile_630")
	assert_int(_arrows().size()).is_equal(0)
	# First held update (ai[0]=1, ai[1]<=0) immediately fires 4 arrows.
	for _i in range(2):
		await get_tree().physics_frame
	var arrows := _arrows(1)
	assert_int(arrows.size()).override_failure_message(
		"Projectile 630 first volley should spawn 4 WoodenArrow projectiles").is_equal(4)
	assert_int(int(player.PhantasmVolleysFired)).is_equal(volleys_before + 1)
	assert_int(int(player.PhantasmArrowsFired)).is_equal(arrows_before + 4)
	assert_int(int(player.PhantasmTime)).override_failure_message(
		"Held Projectile 630 should mark player.phantasmTime active each tick").is_greater(0)
	var left := int(player.CountInventoryItem("WoodenArrow"))
	assert_bool(left == 49 or left == 50).override_failure_message(
		"2/3 weapon ammo save should leave 49 or 50 arrows, got %d" % left).is_true()
	var origin := cam.global_position + forward * 0.8
	var min_speed := (14.0 + 20.0 + 3.0) * 0.6 * 1.875
	var max_speed := (14.0 + 20.0 + 3.0) * 1.4 * 1.875
	for a in arrows:
		assert_int(int(a.ProjectileId)).is_equal(1)
		assert_str(str(a.SpriteName)).is_equal("Projectile_1")
		assert_int(int(a.Damage)).override_failure_message(
			"Phantasm + WoodenArrow damage should be 50+5=55").is_equal(55)
		assert_float(float(a.Knockback)).override_failure_message(
			"Phantasm + WoodenArrow KB 2+2=4").is_equal_approx(4.0, 0.02)
		assert_int(int(a.ExtraUpdates)).is_equal(0)
		assert_int(int(a.PierceRemaining)).is_equal(1)
		assert_int(int(a.CritChance)).is_equal(0)
		var speed: float = float(a.Velocity.length())
		assert_float(speed).override_failure_message(
			"Phantasm arrow speed %.3f outside 0.6..1.4 x 37 px/update" % speed).is_between(min_speed - 0.05, max_speed + 0.05)
		assert_float(a.Velocity.normalized().dot(forward)).override_failure_message(
			"Phantasm volley arrows aim along the aim direction").is_greater(0.999)
		var offset_right: float = float((a.global_position - origin).dot(right))
		var offset_up: float = float((a.global_position - origin).dot(up))
		assert_float(offset_right).override_failure_message(
			"Phantasm spawn lateral offset within ±15px = ±0.469u, got %.3f" % offset_right).is_between(-0.52, 0.52)
		assert_float(offset_up).override_failure_message(
			"Phantasm spawn vertical offset within ±15px = ±0.469u, got %.3f" % offset_up).is_between(-0.52, 0.52)
	# Endless Quiver is never consumed and still fires Projectile 1.
	await _clear_combat()
	await _use_weapon(player, "EndlessQuiver", 1)
	player.UseSelectedItem()
	for _i in range(2):
		await get_tree().physics_frame
	assert_int(int(player.CountInventoryItem("EndlessQuiver"))).is_equal(1)
	assert_int(_arrows(1).size()).override_failure_message(
		"Phantasm + EndlessQuiver should fire 4 arrows").is_equal(4)
	# Ammo slots take priority over main inventory.
	await _clear_combat()
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem("Phantasm", 1)
	player.GiveItem("WoodenArrow", 5)
	player.SetAmmoSlotForTest(0, "HolyArrow", 5, 0)
	assert_bool(player.SelectItemById("Phantasm")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	for _i in range(2):
		await get_tree().physics_frame
	assert_int(_arrows(91).size()).override_failure_message(
		"Phantasm should draw HolyArrow from ammo slot first").is_equal(4)
	var slot_left := int(player.GetSpecialRangedAmmoSlotAmountForTest(0))
	assert_bool(slot_left == 4 or slot_left == 5).is_true()
	assert_int(int(player.CountInventoryItem("WoodenArrow"))).is_equal(5)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_phantasm_arrow_stats_ammo_effects_archery_and_prefix() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	# VenomArrow (Projectile 282, damage 19, KB 4.2, shootSpeed 4.3, extraUpdates 1).
	await _clear_combat()
	await _use_weapon(player, "VenomArrow", 50)
	player.UseSelectedItem()
	for _i in range(2):
		await get_tree().physics_frame
	var arrows := _arrows(282)
	assert_int(arrows.size()).is_equal(4)
	if arrows.size() == 4:
		var base_speed := (14.0 + 20.0 + 4.3) * 1.875 * 2.0 # extraUpdates 1 -> MaxUpdates 2
		for a in arrows:
			assert_str(str(a.SpriteName)).is_equal("Projectile_282")
			assert_int(int(a.Damage)).override_failure_message(
				"Phantasm + VenomArrow damage 50+19=69").is_equal(69)
			assert_float(float(a.Knockback)).is_equal_approx(6.2, 0.02)
			assert_int(int(a.ExtraUpdates)).is_equal(1)
			assert_float(float(a.GravityPxPerUpdateSquared)).is_equal_approx(0.1, 0.0005)
			assert_int(int(a.GravityDelayUpdates)).is_equal(15)
			var speed: float = float(a.Velocity.length())
			assert_float(speed).override_failure_message(
				"Phantasm + VenomArrow speed %.3f outside 0.6..1.4 x %.3f" % [speed, base_speed]).is_between(base_speed * 0.6 - 0.05, base_speed * 1.4 + 0.05)
	# Archery: +10% arrow damage, but speed stays unmultiplied because base 37 >= 20.
	await _clear_combat()
	player.ApplyBuff("Archery", 60.0)
	await _use_weapon(player, "WoodenArrow", 50)
	player.UseSelectedItem()
	for _i in range(2):
		await get_tree().physics_frame
	var archery_arrows := _arrows(1)
	assert_int(archery_arrows.size()).is_equal(4)
	if archery_arrows.size() == 4:
		for a in archery_arrows:
			assert_int(int(a.Damage)).override_failure_message(
				"Archery multiplies Phantasm arrow damage: floor(55*1.1)=60").is_equal(60)
			var speed: float = float(a.Velocity.length())
			assert_float(speed).override_failure_message(
				"Archery must not speed up Phantasm volleys because speed >= 20").is_between(37.0 * 0.6 * 1.875 - 0.05, 37.0 * 1.4 * 1.875 + 0.05)
	player.ClearAllBuffsForTest()
	# Unreal prefix: useTime x0.9, damage x1.15 (round 57.5 -> 58), KB x1.15, shootSpeed x1.1, crit +5.
	await _clear_combat()
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItemWithPrefixForTest("Phantasm", 1, 82)
	player.GiveItem("WoodenArrow", 50)
	assert_bool(player.SelectItemById("Phantasm")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_float(float(player.UseCooldownRemaining)).override_failure_message(
		"Unreal prefix Phantasm use cooldown 12*0.9/60").is_equal_approx(12.0 * 0.9 / 60.0, 0.005)
	for _i in range(2):
		await get_tree().physics_frame
	var unreal_arrows := _arrows(1)
	assert_int(unreal_arrows.size()).is_equal(4)
	if unreal_arrows.size() == 4:
		var base_speed := (14.0 + 20.0 * 1.1 + 3.0) * 1.875
		for a in unreal_arrows:
			assert_int(int(a.Damage)).override_failure_message(
				"Unreal Phantasm damage 58+5=63").is_equal(63)
			assert_float(float(a.Knockback)).override_failure_message(
				"Unreal Phantasm KB 2*1.15+2=4.3").is_equal_approx(4.3, 0.02)
			assert_int(int(a.CritChance)).override_failure_message(
				"Unreal prefix adds +5 crit").is_greater_equal(5)
			var speed: float = float(a.Velocity.length())
			assert_float(speed).is_between(base_speed * 0.6 - 0.05, base_speed * 1.4 + 0.05)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_phantasm_volley_cadence_lease_and_release() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	await _use_weapon(player, "WoodenArrow", 300)
	player.UseSelectedItem()
	var initial_held := _held_nodes()
	assert_int(initial_held.size()).is_equal(1)
	var held_ref = initial_held[0] if initial_held.size() == 1 else null
	var fire_frames: Array = []
	var last_volleys := 0
	for frame in range(1, 191):
		if frame % 12 == 0:
			player.ResetUseCooldownForTest()
			player.UseSelectedItem()
			var now_held := _held_nodes()
			assert_int(now_held.size()).override_failure_message(
				"Phantasm held Projectile 630 should stay a single channel through refresh at frame %d" % frame).is_equal(1)
			if held_ref != null and now_held.size() == 1:
				assert_object(now_held[0]).is_same(held_ref)
		await get_tree().physics_frame
		if held_ref != null and is_instance_valid(held_ref):
			var v := int(held_ref.VolleysFired)
			if v > last_volleys:
				fire_frames.append(frame)
				last_volleys = v
	assert_int(fire_frames.size()).override_failure_message(
		"Phantasm should fire 10 volleys in 190 ticks, got frames %s" % str(fire_frames)).is_equal(10)
	if fire_frames.size() >= 9:
		var expected_diffs := [24, 24, 22, 22, 20, 20, 18, 18]
		for i in range(expected_diffs.size()):
			var diff := int(fire_frames[i + 1]) - int(fire_frames[i])
			assert_int(diff).override_failure_message(
				"Phantasm volley gap %d expected %d (frames %s)" % [i, int(expected_diffs[i]), str(fire_frames)]).is_equal(int(expected_diffs[i]))
	assert_int(int(player.PhantasmArrowsFired)).override_failure_message(
		"Each Phantasm volley spawns 4 arrows").is_greater_equal(40)
	assert_int(int(player.PhantasmTime)).is_greater(0)
	# Release: stop refreshing; lease expires and volleys stop.
	var volleys_at_release := int(player.PhantasmVolleysFired)
	for _i in range(20):
		await get_tree().physics_frame
	assert_int(_held_nodes().size()).override_failure_message(
		"Phantasm held Projectile 630 should expire after channel release").is_equal(0)
	assert_int(int(player.PhantasmVolleysFired)).override_failure_message(
		"Released Phantasm must stop firing volleys").is_equal(volleys_at_release)
	assert_int(int(player.PhantasmTime)).override_failure_message(
		"phantasmTime should expire 2 ticks after held 630 stops updating").is_equal(0)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_phantasm_arrow_hit_spawns_three_homing_echoes() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	await _use_weapon(player, "WoodenArrow", 50)
	player.UseSelectedItem()
	# Let held 630 become active and fire its first volley, then remove those
	# arrows so one controlled arrow triggers exactly three echoes.
	for _i in range(2):
		await get_tree().physics_frame
	for node in _arrows():
		node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	var dummy = _spawn_dummy(world, cam.global_position + forward * 4.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	var echoes_before := int(player.PhantasmEchoesSpawned)
	var hits_before := int(player.PhantasmEchoHits)
	# Spawn a single 55-damage arrow just in front of the dummy; it reaches the
	# dummy while held 630 keeps phantasmTime active.
	var arrow = player.SpawnSpecialArrowProjectileForShowcase(
		1, dummy.global_position + Vector3.UP * 0.7 - forward * 1.0,
		forward * 20.0, 55)
	assert_object(arrow).is_not_null()
	var hit_frame := false
	for _i in range(40):
		await get_tree().physics_frame
		if int(dummy.Health.CurrentHealth) < hp_before:
			hit_frame = true
			break
	assert_bool(hit_frame).override_failure_message(
		"Controlled arrow should hit the Phantasm dummy").is_true()
	var echoes := _echoes()
	assert_int(echoes.size()).override_failure_message(
		"Arrow hit during phantasmTime must spawn 3 Projectile 631 echoes, got %d" % echoes.size()).is_equal(3)
	assert_int(int(player.PhantasmEchoesSpawned)).is_equal(echoes_before + 3)
	# Stop additional held volleys while echoes fly.
	for h in _held_nodes():
		h.queue_free()
	var delays: Array = []
	if echoes.size() == 3:
		for e in echoes:
			delays.append(int(e.InitialDelayUpdates))
			assert_int(int(e.ProjectileId)).is_equal(631)
			assert_str(str(e.SpriteName)).is_equal("Projectile_631")
			assert_int(int(e.Damage)).override_failure_message(
				"Echo damage should be int(55*0.3)=16").is_equal(16)
			assert_float(float(e.Knockback)).is_equal_approx(0.0, 0.001)
			assert_int(int(e.ExtraUpdates)).is_equal(1)
			assert_int(int(e.TimeLeftUpdates)).is_equal(1200)
			assert_bool(bool(e.IgnoreWater)).is_true()
			assert_bool(bool(e.TileCollide)).is_false()
			assert_float(e.LifeSeconds).is_equal_approx(10.0, 0.01)
			assert_object(e.Target).is_same(dummy)
			assert_float(e.global_position.distance_to(player.global_position)).override_failure_message(
				"Echo should spawn inside the player's box").is_less_equal(1.0)
		assert_bool(_has_delay(delays, 0) and _has_delay(delays, 15) and _has_delay(delays, 30)).override_failure_message(
			"Echo delays must be 0/15/30 updates, got %s" % str(delays)).is_true()
		var hp_after_arrow := int(dummy.Health.CurrentHealth)
		var all_hit := false
		for _i in range(90):
			await get_tree().physics_frame
			if int(player.PhantasmEchoHits) >= hits_before + 3:
				all_hit = true
				break
		assert_bool(all_hit).override_failure_message(
			"All three echoes should home onto and damage the dummy; hits=%d" % (int(player.PhantasmEchoHits) - hits_before)).is_true()
		assert_int(int(dummy.Health.CurrentHealth)).override_failure_message(
			"Three 16-damage echoes should reduce dummy HP").is_less(hp_after_arrow - 10)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_phantasm_echo_delay_target_loss_and_special_ammo_proc() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	# Delay 15 keeps velocity zero and position frozen for 15 substeps (7.5 ticks).
	await _clear_combat()
	var far_dummy = _spawn_dummy(world, cam.global_position + forward * 20.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	var spawn_echo_pos := cam.global_position + forward * 2.0
	var delayed = player.SpawnPhantasmEchoForTest(far_dummy, spawn_echo_pos, 15, 16)
	assert_object(delayed).is_not_null()
	for _i in range(1):
		await get_tree().physics_frame
	var frozen_pos: Vector3 = delayed.global_position
	var frozen_start: Vector3 = delayed.Velocity
	assert_float(frozen_start.length()).override_failure_message(
		"Delay updates set velocity to zero").is_equal_approx(0.0, 0.001)
	for _i in range(6):
		await get_tree().physics_frame
		if is_instance_valid(delayed):
			assert_float(delayed.global_position.distance_to(frozen_pos)).override_failure_message(
				"Delay echo should stay frozen during its 15 update delay").is_less(0.01)
	if is_instance_valid(delayed):
		assert_int(int(delayed.DelayUpdatesRemaining)).override_failure_message(
			"After 7 ticks the delay=15 echo should have 1 substep left").is_equal(1)
	for _i in range(3):
		await get_tree().physics_frame
	if is_instance_valid(delayed):
		assert_float(delayed.global_position.distance_to(frozen_pos)).override_failure_message(
			"Delay echo should begin homing after 15 updates").is_greater(0.1)
		assert_float(float(delayed.Alpha)).is_less(255.0)
		delayed.queue_free()
	if is_instance_valid(far_dummy):
		far_dummy.queue_free()
	await get_tree().process_frame
	# Target loss: ai[0] becomes -1, tileCollide turns on, alpha fades +10/update.
	await _clear_combat()
	var lost_target = _spawn_dummy(world, cam.global_position + forward * 15.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	var echo = player.SpawnPhantasmEchoForTest(lost_target, cam.global_position + forward * 1.5, 0, 16)
	assert_object(echo).is_not_null()
	for _i in range(8):
		await get_tree().physics_frame
	if is_instance_valid(echo):
		assert_bool(bool(echo.TargetLost)).is_false()
		assert_int(int(echo.Ai0)).is_equal(0)
		var alpha_before_loss := int(echo.Alpha)
		var pos_before_loss: Vector3 = echo.global_position
		assert_int(alpha_before_loss).is_less(255)
		lost_target.queue_free()
		await get_tree().process_frame
		await get_tree().physics_frame
		await get_tree().physics_frame
		if is_instance_valid(echo) and not bool(echo.Finished):
			assert_bool(bool(echo.TargetLost)).override_failure_message(
				"Lost target should mark TargetLost").is_true()
			assert_int(int(echo.Ai0)).override_failure_message(
				"Lost target should set ai[0] = -1").is_equal(-1)
			assert_bool(bool(echo.TileCollide)).override_failure_message(
				"Lost target enables tile collision").is_true()
			assert_int(int(echo.Alpha)).override_failure_message(
				"Lost target fades alpha +10/update").is_greater(alpha_before_loss)
			assert_float(echo.global_position.distance_to(pos_before_loss)).is_greater(0.05)
			var faded_out := false
			for _i in range(40):
				await get_tree().physics_frame
				if not is_instance_valid(echo) or bool(echo.Finished):
					faded_out = true
					break
			assert_bool(faded_out).override_failure_message(
				"Lost-target echo should fade out and finish").is_true()
	# Special arrow effects are preserved on Phantasm volleys: VenomArrow applies
	# Venom 10s + PotentAcid 2s and deals 69 damage.
	await _clear_combat()
	if is_instance_valid(lost_target):
		lost_target.queue_free()
	await get_tree().process_frame
	var dummy = _spawn_dummy(world, cam.global_position + forward * 2.2 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	await _use_weapon(player, "VenomArrow", 50)
	player.UseSelectedItem()
	var hit := false
	for _i in range(60):
		await get_tree().physics_frame
		if bool(dummy.HasDebuff("Venom")):
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"Phantasm + VenomArrow should apply Venom on hit").is_true()
	if hit:
		assert_bool(bool(dummy.HasDebuff("PotentAcid"))).override_failure_message(
			"Phantasm + VenomArrow should apply PotentAcid").is_true()
		assert_float(float(dummy.GetDebuffRemaining("Venom"))).is_between(8.0, 10.05)
		assert_float(float(dummy.GetDebuffRemaining("PotentAcid"))).is_between(1.0, 2.05)
	await _clear_combat()
	await Helper.dispose_world(self, world)
