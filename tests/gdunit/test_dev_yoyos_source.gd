extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-DEV-YOYOS:
# Vanilla Player.TryGettingDevArmor grants developer sets from hardmode treasure bags:
# Red set (index 0) includes RedsYoyo 3287 (Projectile 550), Lazure set (index 8)
# includes ValkyrieYoyo 3288 (Projectile 551); both are damage 70 yoyos, useTime 25.

var world: Node
var player: CharacterBody3D

func _spawn_world() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = Helper.spawn_world(self)
	get_tree().current_scene = world
	player = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

func test_dev_yoyos_source_and_projectile_behavior() -> void:
	await _spawn_world()
	player.ClearMainInventory()
	assert_int(int(player.GrantDeveloperArmorSet(0))).override_failure_message(
		"Red developer set should grant 5 items").is_equal(5)
	assert_int(int(player.CountInventoryItem("RedsYoyo"))).override_failure_message(
		"Red's Throw granted by Red developer set").is_equal(1)
	player.ClearMainInventory()
	assert_int(int(player.GrantDeveloperArmorSet(8))).override_failure_message(
		"Lazure developer set should grant 4 items").is_equal(4)
	assert_int(int(player.CountInventoryItem("ValkyrieYoyo"))).override_failure_message(
		"Valkyrie Yoyo granted by Lazure developer set").is_equal(1)

	# Both are selectable weapons that fire their vanilla Projectiles 550 / 551.
	player.ClearMainInventory()
	player.GiveItem("RedsYoyo", 1)
	player.GiveItem("ValkyrieYoyo", 1)
	assert_bool(player.SelectItemById("RedsYoyo")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_object(player.ActiveYoyo).is_not_null()
	if player.ActiveYoyo != null:
		assert_str(player.ActiveYoyo.SpriteName).override_failure_message(
			"RedsYoyo fires Projectile_550").is_equal("Projectile_550")
		assert_str(player.ActiveYoyo.SourceItemId).is_equal("RedsYoyo")
		assert_bool(player.ActiveYoyo.IsFlail).is_false()
		assert_bool(player.ActiveYoyo.HoverWhileHeld).is_true()
		player.ActiveYoyo.queue_free()
		await get_tree().process_frame
	player.ResetUseCooldownForTest()
	assert_bool(player.SelectItemById("ValkyrieYoyo")).is_true()
	player.UseSelectedItem()
	assert_object(player.ActiveYoyo).is_not_null()
	if player.ActiveYoyo != null:
		assert_str(player.ActiveYoyo.SpriteName).override_failure_message(
			"ValkyrieYoyo fires Projectile_551").is_equal("Projectile_551")
		assert_str(player.ActiveYoyo.SourceItemId).is_equal("ValkyrieYoyo")
		assert_bool(player.ActiveYoyo.IsFlail).is_false()
		assert_bool(player.ActiveYoyo.HoverWhileHeld).is_true()

	await Helper.dispose_world(self, world)
