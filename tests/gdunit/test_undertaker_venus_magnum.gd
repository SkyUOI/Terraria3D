class_name TestUndertakerVenusMagnum
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 basic bullet guns:
# - The Undertaker (Item 800): damage 19, knockback 2, useTime/Animation 20,
#   shootSpeed 6, Bullet ammo, Item_11, no autoReuse, Projectile 14.
# - Venus Magnum (Item 1255): damage 50, knockback 5.5, useTime/Animation 9,
#   shootSpeed 13.5, Bullet ammo, Item_41, autoReuse, Projectile 14.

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
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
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
	for group_name in ["special_ranged_projectile", "ranged_projectile", "dropped_item", "vanilla_dust"]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame


func _clear_ammo(player: CharacterBody3D) -> void:
	for i in range(4):
		player.SetAmmoSlotForTest(i, "", 0, 0)


func _use_weapon(player: CharacterBody3D, item_id: String, ammo_id: String, ammo_count: int = 50) -> void:
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem(item_id, 1)
	player.GiveItem(ammo_id, ammo_count)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()
	player.velocity = Vector3.ZERO


func _projectiles(item_id: String, projectile_id: int = -1) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("special_ranged_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if str(node.SourceItemId) != item_id:
			continue
		if projectile_id >= 0 and int(node.ProjectileId) != projectile_id:
			continue
		out.append(node)
	return out


func _is_base_or_crit(damage: int, base_damage: int) -> bool:
	return damage == base_damage or damage == base_damage * 2


func _close(actual: float, expected: float, message: String, eps: float = 0.01) -> void:
	assert_bool(absf(actual - expected) <= eps).override_failure_message(
		"%s: expected %.4f got %.4f" % [message, expected, actual]).is_true()


func test_undertaker_and_venus_magnum_vanilla_bullet_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := -cam.global_basis.z.normalized()
	await _clear_combat()
	# item: [damage incl MusketBall 7, knockback incl ammo 2, use ticks, speed world,
	#        autoReuse, ammo save?]
	var cases := {
		"TheUndertaker": [26, 4.0, 20, 37.5, false],
		"VenusMagnum": [57, 7.5, 9, 65.625, true],
	}
	for item_id in cases:
		await _clear_combat()
		var c = cases[item_id]
		await _use_weapon(player, item_id, "MusketBall", 50)
		player.UseSelectedItem()
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			item_id + " should not be consumed").is_equal(1)
		assert_int(int(player.CountInventoryItem("MusketBall"))).override_failure_message(
			item_id + " should consume exactly one MusketBall").is_equal(49)
		_close(float(player.GetUseCooldownForTest()), float(c[2]) / 60.0,
			item_id + " use cooldown " + str(c[2]) + " ticks", 0.006)
		var bullets := _projectiles(item_id, 14)
		assert_int(bullets.size()).override_failure_message(
			item_id + " should spawn one Projectile 14").is_equal(1)
		if bullets.size() == 1:
			var proj = bullets[0]
			assert_str(str(proj.SpriteName)).is_equal("Projectile_14")
			assert_bool(_is_base_or_crit(int(proj.Damage), int(c[0]))).override_failure_message(
				item_id + " damage expected %d, got %d" % [int(c[0]), int(proj.Damage)]).is_true()
			_close(float(proj.Knockback), float(c[1]), item_id + " knockback + MusketBall")
			assert_int(int(proj.ExtraUpdates)).is_equal(1)
			_close(float(proj.LifeSeconds), 5.0, item_id + " lifetime")
			assert_int(int(proj.PierceRemaining)).is_equal(1)
			_close(proj.Velocity.dot(forward), float(c[3]), item_id + " forward speed", 0.1)
			assert_bool(bool(proj.ExplodeOnDeath)).is_false()

		# AutoReuse flag matches vanilla item.autoReuse (TheUndertaker false, Venus true).
		player.ResetUseCooldownForTest()
		_clear_ammo(player)
		player.SetAmmoSlotForTest(0, "MusketBall", 10, 0)
		await _clear_combat()
		var auto_held := bool(player.ProcessHeldUseForTest())
		assert_bool(auto_held).override_failure_message(
			item_id + " held-use autoReuse=" + str(c[4])).is_equal(bool(c[4]))
		if bool(c[4]):
			assert_int(_projectiles(item_id, 14).size()).is_greater_equal(1)

	# Non-default bullet ammo (HighVelocityBullet 242) works through either gun unchanged
	# (no Sniper/Uzi forced conversion).
	await _clear_combat()
	await _use_weapon(player, "VenusMagnum", "HighVelocityBullet", 10)
	player.UseSelectedItem()
	var hv := _projectiles("VenusMagnum", 242)
	assert_int(hv.size()).override_failure_message(
		"Venus Magnum + HighVelocityBullet should spawn Projectile 242").is_equal(1)
	if hv.size() == 1:
		assert_str(str(hv[0].SpriteName)).is_equal("Projectile_242")
		_close(float(hv[0].Knockback), 5.5 + 4.0, "VenusMagnum + HighVelocityBullet knockback")

	# No bullet ammo -> no shot and no ammo consumed.
	await _clear_combat()
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem("TheUndertaker", 1)
	assert_bool(player.SelectItemById("TheUndertaker")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(_projectiles("TheUndertaker").size()).is_equal(0)
	_close(float(player.GetUseCooldownForTest()), 20.0 / 60.0, "empty TheUndertaker cooldown", 0.006)
	player.UseHeldOverrideForTest = false
	await _clear_combat()
	await Helper.dispose_world(self, world)


func test_undertaker_and_venus_magnum_scope_integration() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.GiveItem("RifleScope", 1)
	assert_bool(player.EquipAccessory("RifleScope")).is_true()
	for item_id in ["TheUndertaker", "VenusMagnum"]:
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_bool(player.SelectItemById(str(item_id))).is_true()
		assert_bool(player.ScopeActive).override_failure_message(
			str(item_id) + " should activate equipped scope accessory").is_true()
		_close(float(player.ScopePanFactor), 0.5, str(item_id) + " panFactor")
		_close(float(player.ScopeSpawnAreaDivisor), 2.0, str(item_id) + " spawn divisor")
	await Helper.dispose_world(self, world)
