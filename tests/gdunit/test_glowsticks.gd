extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 glowstick-family consumables:
# - Glowstick (282 / Projectile 50), Sticky Glowstick (286 / 53),
#   Spelunker Glowstick (3002 / 473), Bouncy Glowstick (3112 / 515),
#   Fairy Glowstick (4776 / 870, 4 frames + AI_170),
#   Rainbow Glowstick (5643 / 1089).
# All use useTime 15, shootSpeed 6, consumable, noMelee, holdStyle 1, Item_1.
# aiStyle 14 gravity +0.2 after 5 ticks (max fall 16), ground drag 0.97;
# normal bounce 0.2 (>1.5), sticky pins, bouncy/spelunker 0.5 (>1),
# rainbow 0.99 with min 1, fairy bounces once then floats in open space.
# Held lights: per-item color, rainbow Disco cycle, Spelunker sparkle helper.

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
	player.ResetGlowsticksForTest()
	player.SetSpelunkerRollOverrideForTest(-1)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(0.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _select(player: CharacterBody3D, item_id: String, count: int = 3) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, count)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()

func _glowstick_projectiles() -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("glowstick_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			out.append(node)
	return out

func _projectile_for(item_id: String) -> Node:
	for node in _glowstick_projectiles():
		if str(node.SourceItemId) == item_id:
			return node
	return null

func _clear_glowsticks() -> void:
	for node in _glowstick_projectiles():
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame

func _clear_sparkles() -> void:
	for node in get_tree().get_nodes_in_group("spelunker_glowstick_sparkle"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame

func _close(actual: float, expected: float, message: String, epsilon: float = 0.002) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func _close_color(actual: Color, expected: Color, message: String, epsilon: float = 0.015) -> void:
	_close(actual.r, expected.r, message + " R", epsilon)
	_close(actual.g, expected.g, message + " G", epsilon)
	_close(actual.b, expected.b, message + " B", epsilon)

func test_all_six_glowsticks_use_consume_lifetime_light_and_expiry() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.StopTrackedSounds()
	for sprite_id in [50, 53, 473, 515, 870, 1089]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing glowstick projectile sprite Projectile_%d.png" % sprite_id).is_true()

	var specs := [
		["Glowstick", 50, "Projectile_50", 1, 18000, Color(0.70, 1.00, 0.80)],
		["StickyGlowstick", 53, "Projectile_53", 1, 18000, Color(0.70, 0.80, 1.00)],
		["SpelunkerGlowstick", 473, "Projectile_473", 1, 7200, Color(1.00, 0.95, 0.55)],
		["BouncyGlowstick", 515, "Projectile_515", 1, 18000, Color(1.00, 0.60, 0.85)],
		["FairyGlowstick", 870, "Projectile_870", 4, 18000, Color(0.90, 0.35, 1.00)],
		["RainbowGlowstick", 1089, "Projectile_1089", 1, 18000, Color(1.00, 0.00, 0.00)],
	]
	var camera := get_tree().root.get_camera_3d()
	for raw in specs:
		var item_id := str(raw[0])
		var proj_type := int(raw[1])
		var sprite_name := str(raw[2])
		var frames := int(raw[3])
		var lifetime := int(raw[4])
		var expected_color: Color = raw[5]
		await _clear_glowsticks()
		_select(player, item_id, 3)
		player.ResetGlowsticksForTest()
		var forward := -camera.global_basis.z.normalized()
		var played_before := int(sm.PlayedCount)
		player.UseSelectedItem()
		var p = _projectile_for(item_id)
		assert_object(p).override_failure_message("No projectile for " + item_id).is_not_null()
		if p == null:
			continue
		p.set_physics_process(false)
		_close(float(player.GetUseCooldownForTest()), 15.0 / 60.0, item_id + " useTime 15 ticks")
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			item_id + " should consume exactly one per throw").is_equal(2)
		assert_int(int(player.GlowstickThrowsForTest)).is_equal(1)
		assert_int(int(sm.PlayedCount)).is_greater(played_before)
		assert_str(str(p.SourceItemId)).is_equal(item_id)
		assert_int(int(p.ProjectileType)).is_equal(proj_type)
		assert_str(str(p.SpriteName)).is_equal(sprite_name)
		assert_int(int(p.SpriteFrames)).is_equal(frames)
		assert_int(int(p.TicksLeft)).override_failure_message(
			item_id + " timeLeft").is_equal(lifetime)
		assert_int(int(p.AgeTicks)).is_equal(0)
		assert_bool(bool(p.LightVisible)).is_true()
		var light = p.find_child("GlowstickLight", true, false)
		assert_object(light).is_not_null()
		if light != null:
			assert_float(float(light.omni_range)).is_equal_approx(8.0, 0.001)
			assert_float(float(light.light_energy)).is_equal_approx(2.2, 0.001)
		_close(p.VelocityPxPerTick.length(), 6.0, item_id + " shootSpeed 6 px/tick")
		assert_bool(p.VelocityPxPerTick.normalized().dot(forward) > 0.99).override_failure_message(
			item_id + " should launch along camera forward").is_true()
		if proj_type != 1089:
			_close_color(p.CurrentLightColor, expected_color, item_id + " light color")
			assert_int(int(p.SpriteFrames)).is_equal(frames)
			p.AdvanceForTest(10)
			assert_int(int(p.TicksLeft)).is_equal(lifetime - 10)
			assert_int(int(p.AgeTicks)).is_equal(10)
			_close_color(p.CurrentLightColor, expected_color, item_id + " light color after 10 ticks")
		else:
			# Rainbow light starts at Main.DiscoR/G/B = 255/0/0 and advances the
			# exact 60 Hz DoUpdate_AnimateDiscoRGB cycle.
			_close_color(p.CurrentLightColor, Color(1, 0, 0), "Rainbow initial Disco light")
			_close_color(p.CurrentSpriteTint, Color(1, 0, 0), "Rainbow initial sprite tint")
			p.AdvanceForTest(15)
			assert_int(int(p.TicksLeft)).is_equal(lifetime - 15)
			assert_bool(p.CurrentLightColor.g > 0.35).override_failure_message(
				"Rainbow Disco light should advance green after 15 ticks").is_true()
			assert_bool(p.CurrentLightColor.r > 0.95).is_true()
			assert_bool(bool(p.IsRainbow)).is_true()
		assert_bool(bool(p.LightVisible)).is_true()
		# Lifetime expiry despawns the projectile and hides its light.
		p.SetTicksLeftForTest(2)
		p.AdvanceForTest(1)
		assert_bool(bool(p.Finished)).is_false()
		assert_bool(bool(p.LightVisible)).is_true()
		p.AdvanceForTest(1)
		assert_bool(bool(p.Finished)).override_failure_message(item_id + " should expire at timeLeft 0").is_true()
		assert_int(int(p.TicksLeft)).is_equal(0)
		assert_bool(bool(p.LightVisible)).is_false()
		player.set_process(false)
		await get_tree().process_frame
	await _clear_glowsticks()
	await Helper.dispose_world(self, world)

func test_ai14_bounce_sticky_fairy_rainbow_and_gravity_physics() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.set_process(false)
	var sky := player.global_position + Vector3(0.0, 80.0, 0.0)

	# Glowstick (50): gravity after 5 ticks, max fall 16, 0.97 horizontal drag at Y==0.
	var normal_stick = player.SpawnGlowstickForTest("Glowstick", sky, Vector3(6.0 * 1.875, 0.0, 0.0))
	assert_object(normal_stick).is_not_null()
	normal_stick.set_physics_process(false)
	normal_stick.AdvanceForTest(5)
	_close(normal_stick.VelocityPxPerTick.x, 6.0, "Glowstick no drag while Y==0 before tick 6")
	_close(normal_stick.VelocityPxPerTick.y, 0.0, "Glowstick no gravity in first 5 ticks")
	normal_stick.AdvanceForTest(5)
	_close(normal_stick.VelocityPxPerTick.x, 6.0 * 0.97, "Glowstick ground drag 0.97 on tick 6")
	_close(normal_stick.VelocityPxPerTick.y, -1.0, "Glowstick gravity +0.2 x5 from tick 6 to 10")
	assert_bool(float(normal_stick.SpinRadians) > 0.0).is_true()
	normal_stick.AdvanceForTest(100)
	_close(normal_stick.VelocityPxPerTick.y, -16.0, "Glowstick max fall 16 px/tick")
	# Restitution: 0.2 on X, 0.2 on Y only when downward speed > 1.5.
	normal_stick.SimulateTerrainContactForTest(Vector3.UP, Vector3(6.0, -2.0, 0.0))
	_close(normal_stick.VelocityPxPerTick.y, 0.4, "Glowstick floor bounce 0.2 (>1.5)")
	normal_stick.SimulateTerrainContactForTest(Vector3.UP, Vector3(6.0, -1.0, 0.0))
	_close(normal_stick.VelocityPxPerTick.y, 0.0, "Glowstick no floor bounce <=1.5")
	normal_stick.SimulateTerrainContactForTest(Vector3.RIGHT, Vector3(-4.0, 0.0, 0.0))
	_close(normal_stick.VelocityPxPerTick.x, 0.8, "Glowstick wall bounce 0.2")
	assert_int(int(normal_stick.TerrainContacts)).is_equal(3)

	# Sticky Glowstick (53): pins on contact and stays stuck.
	var sticky = player.SpawnGlowstickForTest("StickyGlowstick", sky + Vector3(1.5, 0.0, 0.0), Vector3.ZERO)
	sticky.set_physics_process(false)
	sticky.SimulateTerrainContactForTest(Vector3.UP, Vector3(5.0, -3.0, 0.0))
	assert_bool(bool(sticky.Stuck)).is_true()
	_close(sticky.VelocityPxPerTick.length(), 0.0, "Sticky Glowstick pins to terrain")
	var stuck_pos: Vector3 = sticky.global_position
	sticky.AdvanceForTest(30)
	assert_bool(bool(sticky.Stuck)).is_true()
	_close(sticky.VelocityPxPerTick.length(), 0.0, "Sticky Glowstick stays pinned")
	assert_float(sticky.global_position.distance_to(stuck_pos)).is_equal_approx(0.0, 0.001)
	assert_int(int(sticky.TicksLeft)).is_equal(18000 - 30)

	# Bouncy Glowstick (515): generic 0.5 restitution on both axes, Y threshold >1.
	var bouncy = player.SpawnGlowstickForTest("BouncyGlowstick", sky + Vector3(3.0, 0.0, 0.0), Vector3.ZERO)
	bouncy.set_physics_process(false)
	bouncy.SimulateTerrainContactForTest(Vector3.UP, Vector3(2.0, -2.0, 0.0))
	_close(bouncy.VelocityPxPerTick.y, 1.0, "Bouncy Glowstick floor bounce 0.5")
	bouncy.SimulateTerrainContactForTest(Vector3.UP, Vector3(2.0, -0.8, 0.0))
	_close(bouncy.VelocityPxPerTick.y, 0.0, "Bouncy Glowstick no bounce <=1")
	bouncy.SimulateTerrainContactForTest(Vector3.RIGHT, Vector3(-4.0, 0.0, 0.0))
	_close(bouncy.VelocityPxPerTick.x, 2.0, "Bouncy Glowstick wall bounce 0.5")

	# Spelunker Glowstick (473): generic 0.5 aiStyle14 bounce, 7200 tick lifetime.
	var spelunker = player.SpawnGlowstickForTest("SpelunkerGlowstick", sky + Vector3(4.5, 0.0, 0.0), Vector3.ZERO)
	spelunker.set_physics_process(false)
	spelunker.SimulateTerrainContactForTest(Vector3.UP, Vector3(2.0, -2.0, 0.0))
	_close(spelunker.VelocityPxPerTick.y, 1.0, "Spelunker Glowstick floor bounce 0.5")
	assert_int(int(spelunker.TicksLeft)).is_equal(7200)

	# Rainbow Glowstick (1089): 0.99 bounce with min 1 px/tick clamp.
	var rainbow = player.SpawnGlowstickForTest("RainbowGlowstick", sky + Vector3(6.0, 0.0, 0.0), Vector3.ZERO)
	rainbow.set_physics_process(false)
	rainbow.SimulateTerrainContactForTest(Vector3.UP, Vector3(0.0, -5.0, 0.0))
	_close(rainbow.VelocityPxPerTick.y, 4.95, "Rainbow floor bounce 0.99")
	rainbow.SimulateTerrainContactForTest(Vector3.UP, Vector3(0.0, -0.5, 0.0))
	_close(rainbow.VelocityPxPerTick.y, 1.0, "Rainbow floor min bounce 1 px/tick")
	rainbow.SimulateTerrainContactForTest(Vector3.RIGHT, Vector3(-4.0, 0.0, 0.0))
	_close(rainbow.VelocityPxPerTick.x, 3.96, "Rainbow wall bounce 0.99")
	rainbow.SimulateTerrainContactForTest(Vector3.RIGHT, Vector3(-0.4, 0.0, 0.0))
	_close(rainbow.VelocityPxPerTick.x, 1.0, "Rainbow wall min bounce 1 px/tick")

	# Fairy Glowstick (870): first contact reverses velocity, then AI_170 plays Item28,
	# zeroes horizontal velocity, animates 4 frames every 5 ticks, decays *0.95, hovers.
	var fairy = player.SpawnGlowstickForTest("FairyGlowstick", sky + Vector3(7.5, 0.0, 0.0), Vector3.ZERO)
	fairy.set_physics_process(false)
	_close_color(fairy.CurrentLightColor, Color(0.90, 0.35, 1.00), "Fairy light color")
	fairy.SimulateTerrainContactForTest(Vector3.UP, Vector3(2.0, -4.0, 0.0))
	_close(fairy.VelocityPxPerTick.x, -2.0, "Fairy first contact reverses X")
	_close(fairy.VelocityPxPerTick.y, 4.0, "Fairy first contact reverses Y")
	assert_int(int(fairy.FairyPhase)).is_equal(1)
	assert_int(int(fairy.Bounces)).is_equal(1)
	assert_bool(bool(fairy.FairySoundPlayed)).is_false()
	fairy.AdvanceForTest(1)
	assert_bool(bool(fairy.FairyHovering)).is_true()
	assert_bool(bool(fairy.FairySoundPlayed)).override_failure_message("Fairy should play Item_28 entering AI_170").is_true()
	assert_int(int(fairy.FairyPhase)).is_equal(2)
	_close(fairy.VelocityPxPerTick.x, 0.0, "Fairy AI_170 zeroes horizontal velocity")
	_close(fairy.VelocityPxPerTick.y, 4.0 * 0.95, "Fairy AI_170 decays velocity *0.95")
	assert_int(int(fairy.Frame)).is_equal(0)
	fairy.AdvanceForTest(4)
	assert_int(int(fairy.Frame)).override_failure_message("Fairy frame advances every 5 ticks").is_equal(1)
	assert_bool(bool(fairy.LightVisible)).is_true()
	fairy.AdvanceForTest(100)
	_close(fairy.VelocityPxPerTick.length(), 0.0, "Fairy settles to hover in open space")
	assert_bool(bool(fairy.LightVisible)).is_true()
	assert_int(int(fairy.TicksLeft)).is_equal(18000 - 105)

	await _clear_glowsticks()
	await Helper.dispose_world(self, world)

func test_spelunker_sparkles_and_held_glowstick_lights() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.set_process(false)
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var ore_model := int(world.GetBlockModel("IronOre"))

	# 1. Thrown Spelunker Glowstick checks every 10 ticks and spawns Dust-204-like sparkles
	#    on nearby spelunkable ore blocks within 30 tiles, capped at 48.
	var base := Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(8, 8, 8)
	var ore_offsets := [
		Vector3i(1, 0, 0), Vector3i(-1, 0, 0), Vector3i(0, 0, 1), Vector3i(0, 0, -1),
		Vector3i(1, 1, 0), Vector3i(-1, 1, 0), Vector3i(0, 1, 1), Vector3i(0, 1, -1),
		Vector3i(2, 0, 0), Vector3i(-2, 0, 0), Vector3i(0, 0, 2), Vector3i(0, 0, -2),
	]
	for off in ore_offsets:
		tool.set_voxel(base + off, ore_model)
	var center: Vector3 = terrain.to_global(Vector3(base.x + 0.5, base.y + 0.5, base.z + 0.5))
	player.SetSpelunkerRollOverrideForTest(0)
	await _clear_sparkles()
	var spelunker = player.SpawnGlowstickForTest("SpelunkerGlowstick", center, Vector3.ZERO)
	assert_object(spelunker).is_not_null()
	spelunker.set_physics_process(false)
	spelunker.SetTicksLeftForTest(7200)
	spelunker.AdvanceForTest(9)
	assert_int(int(spelunker.SpelunkerChecks)).is_equal(0)
	assert_int(int(spelunker.SpelunkerSparklesSpawned)).is_equal(0)
	spelunker.AdvanceForTest(1)
	assert_int(int(spelunker.SpelunkerChecks)).is_equal(1)
	assert_int(int(spelunker.SpelunkerSparklesSpawned)).override_failure_message(
		"Spelunker Glowstick should sparkle nearby ore every 10 ticks").is_greater(0)
	var sparkle_group := get_tree().get_nodes_in_group("spelunker_glowstick_sparkle")
	assert_int(sparkle_group.size()).is_greater(0)
	await _clear_sparkles()
	player.SetSpelunkerRollOverrideForTest(-1)

	# 2. Held glowstick colors (Player.cs 41593-41926) match the vanilla hand light colors.
	var held_cases := [
		["Glowstick", Color(0.70, 1.00, 0.80)],
		["StickyGlowstick", Color(0.70, 0.80, 1.00)],
		["SpelunkerGlowstick", Color(1.00, 0.95, 0.55)],
		["BouncyGlowstick", Color(1.00, 0.60, 0.85)],
		["FairyGlowstick", Color(0.90, 0.35, 1.00)],
	]
	for raw in held_cases:
		var item_id := str(raw[0])
		var expected: Color = raw[1]
		_select(player, item_id, 2)
		player.AdvanceHeldGlowstickForTest(0.0)
		assert_bool(bool(player.GlowstickHeldLightVisible)).override_failure_message(
			"Held " + item_id + " should emit hand light").is_true()
		_close_color(player.GlowstickHeldLightColor, expected, item_id + " held light")
	# Rainbow held light cycles DiscoRGB and is visible with full alpha.
	_select(player, "RainbowGlowstick", 2)
	player.AdvanceHeldGlowstickForTest(0.0)
	assert_bool(bool(player.GlowstickHeldLightVisible)).is_true()
	assert_float(player.GlowstickHeldLightColor.a).is_equal_approx(1.0, 0.001)
	# Non-glowstick clears the held glowstick light.
	_select(player, "DirtBlock", 2)
	player.AdvanceHeldGlowstickForTest(0.0)
	assert_bool(bool(player.GlowstickHeldLightVisible)).is_false()

	# 3. Held Spelunker Glowstick invokes SpelunkerProjectileHelper every 10 ticks.
	_select(player, "SpelunkerGlowstick", 2)
	player.ResetGlowsticksForTest()
	player.SetSpelunkerRollOverrideForTest(0)
	await _clear_sparkles()
	player.AdvanceHeldGlowstickForTest(11.0 / 60.0)
	assert_int(int(player.HeldSpelunkerSparklesForTest)).override_failure_message(
		"Held Spelunker Glowstick should spawn ore sparkles every 10 ticks").is_greater(0)
	assert_int(get_tree().get_nodes_in_group("spelunker_glowstick_sparkle").size()).is_greater(0)
	player.SetSpelunkerRollOverrideForTest(-1)
	await _clear_sparkles()
	await _clear_glowsticks()
	await Helper.dispose_world(self, world)

func test_glowstick_terrain_collision_interaction_on_platform() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.set_process(false)
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var stone := int(world.GetBlockModel("Stone"))
	var base := Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(0, 12, 0)
	for x in range(base.x - 4, base.x + 5):
		for z in range(base.z - 4, base.z + 5):
			for y in range(base.y + 1, base.y + 8):
				tool.set_voxel(Vector3i(x, y, z), 0)
			tool.set_voxel(Vector3i(x, base.y, z), stone)
	var top_world_y: float = terrain.to_global(Vector3(base.x + 0.5, base.y + 1.0, base.z + 0.5)).y
	var spawn_center: Vector3 = terrain.to_global(Vector3(base.x + 0.5, base.y + 1.6, base.z + 0.5))

	# Sticky Glowstick falls, hits the real voxel platform and pins there.
	var sticky = player.SpawnGlowstickForTest("StickyGlowstick",
		spawn_center + Vector3(-0.5, 0.0, 0.0), Vector3.ZERO)
	sticky.set_physics_process(false)
	assert_bool(bool(sticky.Stuck)).is_false()
	sticky.AdvanceForTest(30)
	assert_bool(bool(sticky.Stuck)).override_failure_message(
		"Sticky Glowstick should stick on real terrain contact").is_true()
	assert_int(int(sticky.TerrainContacts)).is_greater(0)
	assert_bool(sticky.global_position.y >= top_world_y - 0.05).is_true()
	var pinned_at: Vector3 = sticky.global_position
	sticky.AdvanceForTest(30)
	assert_float(sticky.global_position.distance_to(pinned_at)).is_equal_approx(0.0, 0.001)

	# Normal Glowstick rests on the platform; Rainbow Glowstick bounces repeatedly.
	var normal_stick = player.SpawnGlowstickForTest("Glowstick",
		spawn_center + Vector3(0.0, 0.0, 0.0), Vector3.ZERO)
	normal_stick.set_physics_process(false)
	normal_stick.AdvanceForTest(50)
	assert_int(int(normal_stick.TerrainContacts)).is_greater(0)
	assert_bool(normal_stick.global_position.y >= top_world_y - 0.05).is_true()
	var rainbow = player.SpawnGlowstickForTest("RainbowGlowstick",
		spawn_center + Vector3(0.5, 0.0, 0.0), Vector3.ZERO)
	rainbow.set_physics_process(false)
	rainbow.AdvanceForTest(60)
	assert_int(int(rainbow.TerrainContacts)).override_failure_message(
		"Rainbow Glowstick should keep bouncing").is_greater(2)
	assert_bool(rainbow.global_position.y >= top_world_y - 0.05).is_true()

	# Fairy Glowstick hits the platform, plays Item_28 and enters AI_170 hover.
	var fairy = player.SpawnGlowstickForTest("FairyGlowstick",
		spawn_center + Vector3(0.0, 0.0, 0.5), Vector3.ZERO)
	fairy.set_physics_process(false)
	fairy.AdvanceForTest(40)
	assert_int(int(fairy.TerrainContacts)).is_greater(0)
	assert_bool(bool(fairy.FairyHovering)).is_true()
	assert_bool(bool(fairy.FairySoundPlayed)).is_true()
	assert_int(int(fairy.FairyPhase)).is_equal(2)
	assert_bool(fairy.global_position.y >= top_world_y - 0.05).is_true()

	await _clear_glowsticks()
	await Helper.dispose_world(self, world)

func test_glowstick_and_held_lights_feed_tile_light_volume() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.set_process(false)
	var terrain = world.Terrain
	var lighting = world.Lighting
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	var spawn_local := Vector3(base.x + 0.5, base.y + 4.0, base.z + 0.5)
	var p = player.SpawnGlowstickForTest("Glowstick", terrain.to_global(spawn_local), Vector3.ZERO)
	assert_object(p).is_not_null()
	p.set_physics_process(false)
	lighting.RebuildNow()
	var stick_local: Vector3 = terrain.to_local(p.global_position)
	var stick_cell := Vector3i(stick_local.floor())
	var stick_light: Color = lighting.GetLocalLightAtCell(stick_cell)
	_close(stick_light.r, 0.70, "Glowstick tile light R", 0.03)
	_close(stick_light.g, 1.00, "Glowstick tile light G", 0.03)
	_close(stick_light.b, 0.80, "Glowstick tile light B", 0.03)
	# Moving the active glowing projectile invalidates the lighting grid.
	p.global_position += Vector3(1.0, 0.0, 0.0)
	assert_bool(bool(lighting.CheckNeedsRebuildForTest())).override_failure_message(
		"LightingSystem should rebuild when a glowstick projectile moves").is_true()

	# Held Spelunker Glowstick emits its warm hand color into the tile light volume.
	_select(player, "SpelunkerGlowstick", 2)
	player.AdvanceHeldGlowstickForTest(0.0)
	assert_bool(bool(player.GlowstickHeldLightVisible)).is_true()
	lighting.RebuildNow()
	var held_local: Vector3 = terrain.to_local(player.global_position) + Vector3(0.0, 1.0, 0.0)
	var held_cell := Vector3i(held_local.floor())
	var held_light: Color = lighting.GetLocalLightAtCell(held_cell)
	_close(held_light.r, 1.00, "Held Spelunker tile light R", 0.03)
	_close(held_light.g, 0.95, "Held Spelunker tile light G", 0.03)
	_close(held_light.b, 0.55, "Held Spelunker tile light B", 0.03)

	await _clear_glowsticks()
	await Helper.dispose_world(self, world)
