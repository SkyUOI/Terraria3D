extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Honey Balloon (1249) and Amber Horseshoe Balloon (3251):
# - Both set honeyCombItem (Player.UpdateEquips) -> Player.Hurt spawns 1-3 homing bees
#   and applies Honey buff 48 for 5s. They already grant jumpBoost from the prior batch.
# - BalloonHorseshoeHoney additionally grants noFallDmg + hasLuck_LuckyHorseshoe (+0.05);
#   HoneyBalloon has no noFallDmg/luck and no double jump option.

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
	player.Godmode = false
	player.IncomingDamageVarianceRollOverrideForTest = 0
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ClearDoubleJumpOptionsForTest()
	player.ResetDamageInvincibilityForTest()
	player.RetaliationBeeCountOverrideForTest = -1
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _equip(player: CharacterBody3D, item_id: String) -> void:
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ClearAllBuffsForTest()
	player.ClearDoubleJumpOptionsForTest()
	player.GiveItem(item_id, 1)
	assert_bool(player.EquipAccessory(item_id)).override_failure_message(
		"EquipAccessory failed for " + item_id).is_true()
	player.ClearMainInventory()
	player.RefreshDoubleJumpOptionsForTest()

func _clear_combat() -> void:
	for group_name in ["magic_projectile", "special_arrow_projectile", "enemy"]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func test_honey_balloon_and_amber_horseshoe_balloon_flags() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	_equip(player, "HoneyBalloon")
	assert_bool(bool(player.BootJumpBoostActive)).override_failure_message(
		"HoneyBalloon jumpBoost").is_true()
	assert_bool(bool(player.NoFallDamageActive)).is_false()
	assert_bool(bool(player.HasLuckyHorseshoeEffect)).is_false()
	assert_int(int(player.RemainingDoubleJumpOptionsForTest)).is_equal(0)

	_equip(player, "BalloonHorseshoeHoney")
	assert_bool(bool(player.BootJumpBoostActive)).override_failure_message(
		"BalloonHorseshoeHoney jumpBoost").is_true()
	assert_bool(bool(player.NoFallDamageActive)).override_failure_message(
		"BalloonHorseshoeHoney noFallDmg").is_true()
	assert_bool(bool(player.HasLuckyHorseshoeEffect)).override_failure_message(
		"BalloonHorseshoeHoney lucky horseshoe").is_true()
	assert_int(int(player.RemainingDoubleJumpOptionsForTest)).is_equal(0)

	await Helper.dispose_world(self, world)

func test_honey_balloons_damage_retaliation_bees_and_honey_buff() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	for item_id in ["HoneyBalloon", "BalloonHorseshoeHoney"]:
		await _clear_combat()
		_equip(player, str(item_id))
		player.RetaliationBeeCountOverrideForTest = 2
		player.Health = 1000000
		player.ResetDamageInvincibilityForTest()
		player.ClearAllBuffsForTest()
		var bees_before := int(player.RetaliationBeesSpawned)
		player.TakeDamage(20, Vector3.ZERO, 0.0, 0)
		assert_bool(player.HasBuff("Honey")).override_failure_message(
			str(item_id) + " must apply Honey buff on damage").is_true()
		assert_float(float(player.GetBuffRemainingTime("Honey"))).override_failure_message(
			str(item_id) + " Honey buff duration 5s").is_between(4.9, 5.0)
		assert_bool(player.HasBuff("Panic")).is_false()
		assert_int(int(player.RetaliationBeesSpawned) - bees_before).override_failure_message(
			str(item_id) + " must spawn 2 bees with override").is_equal(2)
		var bees := []
		for node in get_tree().get_nodes_in_group("magic_projectile"):
			if is_instance_valid(node) and str(node.SourceItemId) == "HoneyComb":
				bees.append(node)
		assert_int(bees.size()).override_failure_message(
			str(item_id) + " spawned HoneyComb bee nodes").is_equal(2)
		for bee in bees:
			assert_str(str(bee.SpriteName)).is_equal("Projectile_181")
			assert_bool(int(bee.Damage) >= 13).is_true()
			assert_int(int(bee.PierceRemaining)).is_equal(3)
			assert_float(float(bee.HomingRange)).is_greater(0.0)
		await _clear_combat()

	# Verify spawned bees actually home and damage a nearby target for both items.
	for item_id in ["HoneyBalloon", "BalloonHorseshoeHoney"]:
		await _clear_combat()
		_equip(player, str(item_id))
		player.RetaliationBeeCountOverrideForTest = 2
		player.Health = 1000000
		player.ResetDamageInvincibilityForTest()
		player.ClearAllBuffsForTest()
		var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(
			305, player.global_position + Vector3(3.5, 0.7, 0.0))
		assert_object(dummy).is_not_null()
		if dummy == null:
			continue
		dummy.set_physics_process(false)
		dummy.global_position = player.global_position + Vector3(3.5, 0.7, 0.0)
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.MaxHealth = 500000
		dummy.Health.CurrentHealth = 500000
		var hp_before := int(dummy.Health.CurrentHealth)
		await get_tree().process_frame
		await get_tree().physics_frame
		player.TakeDamage(20, Vector3.ZERO, 0.0, 0)
		var hit := false
		for _i in range(360):
			await get_tree().physics_frame
			if int(dummy.Health.CurrentHealth) < hp_before:
				hit = true
				break
		assert_bool(hit).override_failure_message(
			str(item_id) + " homing bees should hit and damage the dummy").is_true()
		await _clear_combat()

	player.RetaliationBeeCountOverrideForTest = -1
	await Helper.dispose_world(self, world)
