class_name TestMartianGear
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-20F Martian Madness drop weapons / tools and mounts (vanilla 1.4.6.2):
# - Xeno Staff (2749): Projectile 423 4-frame UFO minion (36 summon damage) firing Projectile 433.
# - Laser Machinegun (2795): 60 magic damage, 6 mana, two Projectile 440 bolts at 20 px/tick.
# - Charged Blaster Cannon (2882): 100 magic damage, 14 mana, 3-frame Projectile 459 orb.
# - Arc Surge (6173): 180 magic damage, 8 mana, instant Projectile 1122 lightning arc.
# - Influx Waver (2880): 100 melee damage, 20-tick use, Projectile 451 homing/teleport blade.
# - Laser Drill (2798): 230 pick power, 6-tick use, Projectile 445 beam; vanilla
#   tile 111 Adamantite Ore takes pickPower/4 (57 at 230) per hit, so two hits break it.
# - Electrosphere Launcher (2796): 40 + Rocket ammo damage, Projectile 442 -> spinning Projectile 443 orb.
# - Xenopopper (2797): 45 + Bullet damage, 4-5 Projectile 444 bubbles bursting into 12 px/tick bullets.
# - Anti-Gravity Hook (2800): Projectile 446 claw tip visuals and extended latch reach.
# - Cosmic Car Key (2769): Mount_UFO 8-frame infinite hover mount.
# - Brain Scrambler (2771): Mount_Scutlix 12-frame ground mount.

func _spawn_world() -> Array:
	var world := Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	player.set_physics_process(false)
	return [world, player]

func _group_nodes(group: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			out.append(node)
	return out

func _nodes_with_sprite(group: String, sprite_name: String) -> Array:
	var out: Array = []
	for node in _group_nodes(group):
		if "SpriteName" in node and str(node.SpriteName) == sprite_name:
			out.append(node)
	return out

func _clear_groups(groups: Array) -> void:
	for group in groups:
		for node in get_tree().get_nodes_in_group(str(group)):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _spawn_target(world: Node, position: Vector3) -> Node:
	var enemy = world.WorldEvents.SpawnPirateEnemyForTest(212, position)
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.global_position = position
		enemy.Health.MaxHealth = 5000
		enemy.Health.CurrentHealth = 5000
		enemy.Health.Defense = 0
	return enemy

func test_xeno_staff_laser_machinegun_and_charged_blaster_cannon() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _clear_groups(["summon_minion", "magic_projectile", "enemy"])

	# Xeno Staff (2749): 36 damage summon, Projectile_423 4-frame sheet, 36-tick cooldown.
	player.ClearMainInventory()
	player.GiveItem("XenoStaff", 1)
	assert_bool(player.SelectItemById("XenoStaff")).is_true()
	assert_int(int(player.SelectedItemBaseDamage)).is_equal(36)
	player.UseSelectedItem()
	await get_tree().process_frame
	var minions := _group_nodes("summon_minion")
	assert_int(minions.size()).override_failure_message("Xeno Staff did not spawn a minion").is_equal(1)
	assert_bool(float(player.UseCooldownRemaining) > 0.5).override_failure_message(
		"Xeno Staff should use vanilla 36-tick use time").is_true()
	if minions.size() == 1:
		var m = minions[0]
		assert_str(str(m.MinionKind)).is_equal("Xeno")
		assert_str(str(m.ActiveSpriteName)).is_equal("Projectile_423")
		assert_int(int(m.BaseDamage)).is_equal(36)
		var sprite = m.get_node_or_null("XenoMinionSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal("Projectile_423")
			assert_int(int(sprite.TotalFrames)).is_equal(4)
			assert_int(int(sprite.SheetRows)).is_equal(4)
			assert_bool(bool(sprite.AlwaysAnimate)).is_true()
		var enemy = _spawn_target(world, player.global_position + Vector3(1.5, 0.8, 1.5))
		assert_object(enemy).override_failure_message("Could not spawn Xeno Staff target").is_not_null()
		if enemy != null:
			var before: int = int(enemy.Health.CurrentHealth)
			var deadline := Engine.get_physics_frames() + 360
			while Engine.get_physics_frames() < deadline and int(enemy.Health.CurrentHealth) >= before:
				await get_tree().physics_frame
			assert_int(int(m.XenoShotCount)).override_failure_message(
				"Xeno Staff minion did not fire Projectile 433").is_greater_equal(1)
			assert_int(before - int(enemy.Health.CurrentHealth)).override_failure_message(
				"Xeno Staff laser should deal 36 ±15% (vanilla DamageVar) summon damage").is_between(31, 41)
			enemy.queue_free()
			await get_tree().process_frame
	await _clear_groups(["summon_minion", "magic_projectile", "enemy"])

	# Laser Machinegun (2795): 60 damage, 6 mana, two Projectile_440 bolts at shootSpeed 20.
	player.ClearMainInventory()
	player.GiveItem("LaserMachinegun", 1)
	assert_bool(player.SelectItemById("LaserMachinegun")).is_true()
	player.Mana = 200
	assert_int(int(player.SelectedItemBaseDamage)).is_equal(60)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_bool(absf(float(player.Mana) - 194.0) < 0.01).override_failure_message(
		"Laser Machinegun should consume 6 mana, left %.2f" % float(player.Mana)).is_true()
	assert_bool(float(player.UseCooldownRemaining) > 0.2).override_failure_message(
		"Laser Machinegun should respect vanilla 20-tick use time").is_true()
	var bolts := _nodes_with_sprite("magic_projectile", "Projectile_440")
	assert_int(bolts.size()).override_failure_message(
		"Laser Machinegun should fire two Projectile 440 bolts").is_equal(2)
	for bolt in bolts:
		assert_str(str(bolt.SpriteName)).is_equal("Projectile_440")
		assert_int(int(bolt.Damage)).is_equal(60)
		assert_bool(absf(bolt.Velocity.length() - 37.5) < 0.5).override_failure_message(
			"Laser Machinegun bolt speed should be 20 px/tick = 37.5 units/s").is_true()
		bolt.queue_free()
	await get_tree().process_frame

	# Charged Blaster Cannon (2882): 100 damage, 14 mana, 3-frame Projectile 459 orb.
	player.ClearMainInventory()
	player.GiveItem("ChargedBlasterCannon", 1)
	assert_bool(player.SelectItemById("ChargedBlasterCannon")).is_true()
	player.Mana = 200
	assert_int(int(player.SelectedItemBaseDamage)).is_equal(100)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_bool(absf(float(player.Mana) - 186.0) < 0.01).override_failure_message(
		"Charged Blaster Cannon should consume 14 mana").is_true()
	assert_bool(float(player.UseCooldownRemaining) > 0.15).override_failure_message(
		"Charged Blaster Cannon should respect vanilla 20-tick use time").is_true()
	var orbs := _nodes_with_sprite("magic_projectile", "Projectile_459")
	assert_int(orbs.size()).is_equal(1)
	if orbs.size() == 1:
		assert_str(str(orbs[0].SpriteName)).is_equal("Projectile_459")
		assert_int(int(orbs[0].SpriteFrames)).is_equal(3)
		assert_int(int(orbs[0].Damage)).is_equal(100)
		assert_bool(absf(orbs[0].Velocity.length() - 26.25) < 0.5).override_failure_message(
			"Charged Blaster Cannon speed should be 14 px/tick = 26.25 units/s").is_true()
	await Helper.dispose_world(self, world)

func test_arc_surge_influx_waver_and_laser_drill() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.global_position += Vector3(0.0, 25.0, 0.0)
	await get_tree().physics_frame
	var cam: Camera3D = get_tree().root.get_camera_3d()
	cam.rotation_degrees = Vector3.ZERO
	await get_tree().process_frame
	var forward: Vector3 = -cam.global_basis.z.normalized()
	await _clear_groups(["magic_projectile", "martian_gear_projectile", "enemy"])

	# Arc Surge (6173): 180 damage, 18 mana, instant lightning arc with visible segments.
	var target_point: Vector3 = cam.global_position + forward * 5.0
	var enemy = _spawn_target(world, target_point - Vector3.UP * 0.7)
	assert_object(enemy).is_not_null()
	if enemy != null:
		var before: int = int(enemy.Health.CurrentHealth)
		player.ClearMainInventory()
		player.GiveItem("ArcSurge", 1)
		assert_bool(player.SelectItemById("ArcSurge")).is_true()
		player.Mana = 200
		assert_int(int(player.SelectedItemBaseDamage)).is_equal(180)
		player.UseSelectedItem()
		await get_tree().process_frame
		assert_int(int(player.ArcSurgeCastCount)).is_equal(1)
		assert_bool(absf(float(player.Mana) - 182.0) < 0.01).override_failure_message(
			"Arc Surge should consume 18 mana").is_true()
		assert_bool(float(player.UseCooldownRemaining) > 0.05).override_failure_message(
			"Arc Surge should use vanilla 6-tick use time").is_true()
		var arcs := _group_nodes("arc_surge_lightning")
		assert_int(arcs.size()).is_greater_equal(1)
		if arcs.size() >= 1:
			assert_int(int(arcs[0].SegmentCount)).is_equal(8)
			assert_int(int(arcs[0].HitCount)).is_greater_equal(1)
		assert_int(before - int(enemy.Health.CurrentHealth)).override_failure_message(
			"Arc Surge should deal 180 ±15% (vanilla DamageVar) magic damage").is_between(153, 207)
		enemy.queue_free()
		await get_tree().process_frame
	await _clear_groups(["magic_projectile", "martian_gear_projectile", "enemy"])

	# Influx Waver (2880): 100 damage sword launches Projectile_451 teleporting blade.
	var blade_target: Vector3 = cam.global_position + forward * 5.2 - Vector3.UP * 0.7
	var enemy2 = _spawn_target(world, blade_target)
	assert_object(enemy2).is_not_null()
	if enemy2 != null:
		var before2: int = int(enemy2.Health.CurrentHealth)
		player.ClearMainInventory()
		player.GiveItem("InfluxWaver", 1)
		assert_bool(player.SelectItemById("InfluxWaver")).is_true()
		assert_int(int(player.SelectedItemBaseDamage)).is_equal(100)
		player.UseSelectedItem()
		await get_tree().process_frame
		assert_int(int(player.InfluxWaverCastCount)).is_equal(1)
		assert_bool(float(player.UseCooldownRemaining) > 0.3).override_failure_message(
			"Influx Waver should respect vanilla 20-tick use time").is_true()
		var blades := _group_nodes("influx_waver_blade")
		assert_int(blades.size()).is_greater_equal(1)
		if blades.size() >= 1:
			assert_str(str(blades[0].SpriteName)).is_equal("Projectile_451")
			assert_int(int(blades[0].Damage)).is_equal(100)
		var deadline := Engine.get_physics_frames() + 240
		while Engine.get_physics_frames() < deadline and int(enemy2.Health.CurrentHealth) >= before2:
			await get_tree().physics_frame
		assert_int(before2 - int(enemy2.Health.CurrentHealth)).override_failure_message(
			"Influx Waver projectile should deal 100 ±15% (vanilla DamageVar) melee damage").is_between(85, 115)
		assert_int(int(player.InfluxWaverCastCount)).is_equal(1)
		enemy2.queue_free()
		await get_tree().process_frame
	await _clear_groups(["magic_projectile", "martian_gear_projectile", "enemy"])

	# Laser Drill (2798): 230 pick power, 6-tick use, Projectile_445 beam. Vanilla
	# GetPickaxeDamage tile 111 uses pickPower / 4 (57 per hit), so two hits break ore.
	var aim_point: Vector3 = cam.global_position + forward * 2.5
	var terrain = world.Terrain
	var aim_local: Vector3 = terrain.to_local(aim_point)
	var cell := Vector3i(int(floor(aim_local.x)), int(floor(aim_local.y)), int(floor(aim_local.z)))
	var tool = terrain.get_voxel_tool()
	var ore_model: int = int(world.GetBlockModel("AdamantiteOre"))
	assert_int(ore_model).override_failure_message("Missing AdamantiteOre palette model").is_greater(0)
	tool.set_voxel(cell, ore_model)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var cell_world: Vector3 = terrain.to_global(Vector3(cell.x + 0.5, cell.y + 0.5, cell.z + 0.5))
	cam.look_at(cell_world, Vector3.UP)
	await get_tree().process_frame
	await get_tree().physics_frame
	player.ClearMainInventory()
	player.GiveItem("LaserDrill", 1)
	assert_bool(player.SelectItemById("LaserDrill")).is_true()
	assert_int(int(player.SelectedItemBaseDamage)).is_equal(35)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(player.LaserDrillBeamCount)).override_failure_message(
		"Laser Drill did not spawn its Projectile 445 beam").is_equal(1)
	assert_int(_group_nodes("laser_drill_beam").size()).is_equal(1)
	assert_int(int(world.GetVoxelModel(cell))).override_failure_message(
		"First Laser Drill hit (57/100 damage) must not break Adamantite Ore").is_equal(ore_model)
	assert_int(int(player.CountInventoryItem("AdamantiteOre"))).is_equal(0)
	assert_bool(float(player.UseCooldownRemaining) > 0.05).is_true()
	# Second 6-tick strike crosses 100 accumulated damage and breaks the ore.
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(world.GetVoxelModel(cell))).override_failure_message(
		"Second Laser Drill hit should break Adamantite Ore").is_equal(0)
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("AdamantiteOre"))).is_equal(1)
	await Helper.dispose_world(self, world)

func test_electrosphere_launcher_xenopopper_and_antigravity_hook() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Anti-Gravity Hook (2800): selected use latches with Projectile_446 claw tip sprite.
	var cam: Camera3D = get_tree().root.get_camera_3d()
	var saved_rotation: Vector3 = cam.rotation_degrees
	cam.rotation_degrees = Vector3(-85.0, 0.0, 0.0)
	await get_tree().physics_frame
	player.ClearMainInventory()
	player.GiveItem("AntiGravityHook", 1)
	assert_bool(player.SelectItemById("AntiGravityHook")).is_true()
	player.UseSelectedItem()
	await get_tree().physics_frame
	assert_bool(bool(player.SpecialEquip.IsGrappling)).override_failure_message(
		"Anti-Gravity Hook did not latch onto terrain").is_true()
	assert_str(str(player.SpecialEquip.ActiveHookKind)).is_equal("AntiGravity")
	assert_bool(bool(player.SpecialEquip.AntiGravityHookActive)).is_true()
	assert_bool(bool(player.SpecialEquip.AntiGravityHookTipVisible)).is_true()
	assert_str(str(player.SpecialEquip.AntiGravityHookTipSpriteName)).is_equal("Projectile_446")
	var hook_tip = player.SpecialEquip.get_node_or_null("AntiGravityHookTipSprite")
	assert_object(hook_tip).is_not_null()
	if hook_tip != null:
		assert_str(str(hook_tip.SpriteName)).is_equal("Projectile_446")
	player.SpecialEquip.ReleaseHook()
	assert_bool(bool(player.SpecialEquip.IsGrappling)).is_false()
	assert_bool(bool(player.SpecialEquip.AntiGravityHookTipVisible)).is_false()
	cam.rotation_degrees = saved_rotation

	player.global_position += Vector3(0.0, 25.0, 0.0)
	await get_tree().physics_frame
	cam.rotation_degrees = Vector3.ZERO
	await get_tree().process_frame
	var forward: Vector3 = -cam.global_basis.z.normalized()
	await _clear_groups(["martian_gear_projectile", "ranged_projectile", "enemy"])

	# Electrosphere Launcher (2796): consumes Rocket ammo, Projectile_442 rocket -> Projectile_443 orb.
	player.ClearMainInventory()
	player.GiveItem("RocketI", 5)
	player.GiveItem("ElectrosphereLauncher", 1)
	assert_bool(player.SelectItemById("ElectrosphereLauncher")).is_true()
	assert_int(int(player.SelectedItemBaseDamage)).is_equal(40)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("RocketI"))).override_failure_message(
		"Electrosphere Launcher should consume one Rocket").is_equal(4)
	assert_int(int(player.ElectrosphereShotCount)).is_equal(1)
	assert_bool(float(player.UseCooldownRemaining) > 0.15).is_true()
	var rockets := _group_nodes("electrosphere_rocket")
	assert_int(rockets.size()).is_equal(1)
	if rockets.size() == 1:
		var rocket = rockets[0]
		assert_str(str(rocket.SpriteName)).is_equal("Projectile_442")
		assert_int(int(rocket.Damage)).override_failure_message(
			"Electrosphere Launcher damage should include Rocket I ammo damage (40 + 40)").is_equal(80)
		assert_bool(absf(rocket.Velocity.length() - 22.5) < 0.5).override_failure_message(
			"Electrosphere rocket speed should be 12 px/tick = 22.5 units/s").is_true()
		var det_pos: Vector3 = cam.global_position + forward * 4.0
		var orb_enemy = _spawn_target(world, det_pos - Vector3.UP * 0.7)
		assert_object(orb_enemy).is_not_null()
		if orb_enemy != null:
			var before: int = int(orb_enemy.Health.CurrentHealth)
			rocket.DetonateAt(det_pos)
			var orb_deadline := Engine.get_physics_frames() + 30
			while Engine.get_physics_frames() < orb_deadline and int(orb_enemy.Health.CurrentHealth) >= before:
				await get_tree().physics_frame
			var orbs := _group_nodes("electrosphere_orb")
			assert_int(orbs.size()).override_failure_message(
				"Projectile 442 detonation should spawn a Projectile 443 orb").is_equal(1)
			if orbs.size() == 1:
				assert_str(str(orbs[0].SpriteName)).is_equal("Projectile_443")
				assert_int(int(orbs[0].SpriteFrames)).is_equal(4)
				assert_int(int(orbs[0].Damage)).is_equal(80)
				assert_int(int(orbs[0].HitCount)).is_greater_equal(1)
			assert_int(before - int(orb_enemy.Health.CurrentHealth)).override_failure_message(
				"Electrosphere orb should deal the launcher's 80 ±15% ranged damage").is_between(68, 92)
			orb_enemy.queue_free()
			await get_tree().process_frame
	await _clear_groups(["martian_gear_projectile", "ranged_projectile", "enemy"])

	# Xenopopper (2797): consumes Bullet, 4-5 Projectile_444 bubbles burst into aimed bullets.
	player.ClearMainInventory()
	player.GiveItem("MusketBall", 10)
	player.GiveItem("Xenopopper", 1)
	assert_bool(player.SelectItemById("Xenopopper")).is_true()
	assert_int(int(player.SelectedItemBaseDamage)).is_equal(45)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("MusketBall"))).override_failure_message(
		"Xenopopper should consume one Bullet ammo").is_equal(9)
	assert_int(int(player.XenopopperVolleyCount)).is_equal(1)
	assert_bool(float(player.UseCooldownRemaining) > 0.3).is_true()
	var bubbles := _group_nodes("xenopopper_bubble")
	assert_int(bubbles.size()).override_failure_message(
		"Xenopopper should spawn 4 or 5 Projectile 444 bubbles").is_between(4, 5)
	for bubble in bubbles:
		assert_str(str(bubble.SpriteName)).is_equal("Projectile_444")
		assert_int(int(bubble.Damage)).override_failure_message(
			"Xenopopper bubble damage should include Musket Ball ammo damage (45 + 7)").is_equal(52)
	var expected_bullets: int = bubbles.size()
	var deadline := Engine.get_physics_frames() + 150
	while Engine.get_physics_frames() < deadline and _group_nodes("ranged_projectile").size() < expected_bullets:
		await get_tree().physics_frame
	var bullets := _group_nodes("ranged_projectile")
	assert_int(bullets.size()).override_failure_message(
		"Xenopopper bubbles did not burst into bullets (got %d, expected %d)" % [
			bullets.size(), expected_bullets]).is_equal(expected_bullets)
	for bullet in bullets:
		assert_int(int(bullet.Damage)).is_equal(52)
		assert_int(int(bullet.ProjectileId)).is_equal(14)
		var bullet_speed := float(bullet.Velocity.length())
		assert_bool(absf(bullet_speed - 60.0) < 0.5).override_failure_message(
			"Xenopopper bubbles should burst into Projectile 14 at 16 px/update (extraUpdates 1 -> 60 world/s), got %.3f" % bullet_speed).is_true()
	assert_int(_group_nodes("xenopopper_bubble").size()).is_equal(0)
	await Helper.dispose_world(self, world)

func test_cosmic_car_key_ufo_and_brain_scrambler_scutlix_mounts() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearMainInventory()
	player.GiveItem("CosmicCarKey", 1)
	assert_bool(player.SelectItemById("CosmicCarKey")).is_true()
	player.UseSelectedItem()
	await get_tree().physics_frame
	assert_int(player.CountInventoryItem("CosmicCarKey")).override_failure_message(
		"Cosmic Car Key is not consumed").is_equal(1)
	assert_bool(bool(player.SpecialEquip.IsMounted)).override_failure_message(
		"Cosmic Car Key should mount the UFO").is_true()
	assert_str(str(player.SpecialEquip.ActiveMountKind)).is_equal("UFO")
	assert_bool(bool(player.SpecialEquip.IsUfoMount)).is_true()
	assert_bool(bool(player.SpecialEquip.IsFlyingMount)).is_true()
	assert_bool(bool(player.SpecialEquip.IsScutlixMount)).is_false()
	assert_bool(bool(player.SpecialEquip.UfoMountVisible)).override_failure_message(
		"UFO mount sprite should be visible while mounted").is_true()
	assert_str(str(player.SpecialEquip.UfoMountSpriteName)).is_equal("Mount_UFO")
	assert_int(int(player.SpecialEquip.UfoMountFrameCount)).is_equal(8)
	var ufo = player.SpecialEquip.get_node_or_null("UfoMount")
	assert_object(ufo).is_not_null()
	if ufo != null:
		assert_str(str(ufo.SpriteName)).is_equal("Mount_UFO")
		assert_int(int(ufo.TotalFrames)).is_equal(8)
		assert_int(int(ufo.SheetRows)).is_equal(8)
		assert_bool(bool(ufo.AlwaysAnimate)).is_true()
		assert_object(ufo.get_node_or_null("UfoMountLight")).is_not_null()
	assert_bool(player.ToggleMount()).is_false()
	assert_bool(bool(player.SpecialEquip.IsMounted)).is_false()
	assert_bool(bool(player.SpecialEquip.IsFlyingMount)).is_false()
	assert_bool(bool(player.SpecialEquip.UfoMountVisible)).is_false()

	player.ClearMainInventory()
	player.GiveItem("BrainScrambler", 1)
	assert_bool(player.SelectItemById("BrainScrambler")).is_true()
	player.UseSelectedItem()
	await get_tree().physics_frame
	assert_int(player.CountInventoryItem("BrainScrambler")).override_failure_message(
		"Brain Scrambler is not consumed").is_equal(1)
	assert_bool(bool(player.SpecialEquip.IsMounted)).override_failure_message(
		"Brain Scrambler should mount the Scutlix").is_true()
	assert_str(str(player.SpecialEquip.ActiveMountKind)).is_equal("Scutlix")
	assert_bool(bool(player.SpecialEquip.IsScutlixMount)).is_true()
	assert_bool(bool(player.SpecialEquip.IsFlyingMount)).is_false()
	assert_bool(bool(player.SpecialEquip.ScutlixMountVisible)).override_failure_message(
		"Scutlix mount sprite should be visible while mounted").is_true()
	assert_str(str(player.SpecialEquip.ScutlixMountSpriteName)).is_equal("Mount_Scutlix")
	assert_int(int(player.SpecialEquip.ScutlixMountFrameCount)).is_equal(12)
	var scutlix = player.SpecialEquip.get_node_or_null("ScutlixMount")
	assert_object(scutlix).is_not_null()
	if scutlix != null:
		assert_str(str(scutlix.SpriteName)).is_equal("Mount_Scutlix")
		assert_int(int(scutlix.TotalFrames)).is_equal(12)
		assert_int(int(scutlix.SheetRows)).is_equal(12)
		assert_bool(bool(scutlix.AlwaysAnimate)).is_true()
	assert_bool(player.ToggleMount()).is_false()
	assert_bool(bool(player.SpecialEquip.IsMounted)).is_false()
	assert_bool(bool(player.SpecialEquip.ScutlixMountVisible)).is_false()
	await Helper.dispose_world(self, world)
