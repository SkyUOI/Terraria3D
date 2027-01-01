class_name TestLunarFlare
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for Lunar Flare Book (COM-08):
# - Uses the vanilla 9 mana cost and fires 3 sky-falling Projectile_645 flares (7-frame sheet)
#   instead of the generic magic bolt.
# - Each flare explodes on landing with Magic AoE damage (100 base, defense applied) that hits
#   all enemies within the blast radius, then plays the projectile_645 burst and despawns.
# - Casting without enough mana spawns no flares.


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
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	return [world, player]


func _build_platform(world: Node, center_world: Vector3) -> Vector3:
	var terrain = world.Terrain
	var local = terrain.to_local(center_world)
	var center := Vector3i(int(floor(local.x)), int(floor(local.y)), int(floor(local.z)))
	var tool = terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	for dx in range(-2, 3):
		for dz in range(-2, 3):
			tool.set_voxel(Vector3i(center.x + dx, center.y, center.z + dz), stone)
	var top: Vector3 = terrain.to_global(Vector3(center.x + 0.5, center.y + 0.5, center.z + 0.5)) + Vector3.UP * 0.25
	return top


func test_lunar_flare_spawns_three_authentic_falling_flares_and_aoe_damages_enemies() -> void:
	Engine.time_scale = 3.0
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.global_position = player.global_position + Vector3(0.0, 26.0, -4.0)
	for _i in range(20):
		await get_tree().physics_frame
	var cam: Camera3D = get_tree().root.get_camera_3d()
	assert_object(cam).is_not_null()
	if cam == null:
		Engine.time_scale = 1.0
		await Helper.dispose_world(self, world)
		return
	assert_bool(ResourceLoader.exists("res://resources/images/Projectile_645.png")).is_true()

	# Stone platform below/in front of the camera.
	var top = _build_platform(world, cam.global_position + Vector3(0.0, -4.0, -5.0))
	for _i in range(12):
		await get_tree().physics_frame
	cam.look_at(top, Vector3.UP)
	await get_tree().process_frame

	var target_a = world.SpawnManager.SpawnLunarEnemy("VortexHornet", top, "VortexPillar")
	var target_b = world.SpawnManager.SpawnLunarEnemy("VortexHornet", top, "VortexPillar")
	assert_object(target_a).is_not_null()
	assert_object(target_b).is_not_null()
	if target_a == null or target_b == null:
		Engine.time_scale = 1.0
		await Helper.dispose_world(self, world)
		return
	for t in [target_a, target_b]:
		t.set_physics_process(false)
		t.global_position = top
		t.Health.MaxHealth = 5000
		t.Health.CurrentHealth = 5000
	var before_a: int = target_a.Health.CurrentHealth
	var before_b: int = target_b.Health.CurrentHealth

	player.ManaMax = 100
	player.Mana = 100
	assert_int(player.GetMagicManaCost("LunarFlareBook")).is_equal(9)
	player.ClearMainInventory()
	player.GiveItem("LunarFlareBook", 1)
	assert_bool(player.SelectItemById("LunarFlareBook")).override_failure_message("LunarFlareBook item missing").is_true()
	player.UseSelectedItem()
	assert_int(player.Mana).override_failure_message("Lunar Flare Book should consume 9 mana").is_equal(91)
	var flares := get_tree().get_nodes_in_group("lunar_flare_projectile")
	assert_int(flares.size()).override_failure_message("Lunar Flare Book should launch 3 falling flares").is_equal(3)
	var valid_sprites := 0
	for flare in flares:
		var sprite = flare.get_node_or_null("FlareSprite")
		if sprite != null and str(sprite.SpriteName) == "Projectile_645" and int(sprite.TotalFrames) == 7:
			valid_sprites += 1
		assert_int(int(flare.Damage)).override_failure_message("Lunar Flare magic damage should be 100 without crit gear").is_equal(100)
	assert_int(valid_sprites).override_failure_message("Each Lunar Flare should use the 7-frame Projectile_645 sprite").is_equal(3)

	var saw_explosion := false
	var saw_hit_count := false
	var deadline := Engine.get_physics_frames() + 200
	while Engine.get_physics_frames() < deadline:
		for flare in get_tree().get_nodes_in_group("lunar_flare_projectile"):
			if is_instance_valid(flare) and not flare.is_queued_for_deletion() and bool(flare.HasExploded):
				saw_explosion = true
				if int(flare.HitCount) > 0:
					saw_hit_count = true
		if target_a.Health.CurrentHealth < before_a and target_b.Health.CurrentHealth < before_b and saw_explosion:
			break
		await get_tree().physics_frame

	assert_bool(saw_explosion).override_failure_message("Lunar Flares did not explode after landing").is_true()
	assert_bool(saw_hit_count).override_failure_message("Lunar Flare explosion reported no hits").is_true()
	assert_int(target_a.Health.CurrentHealth).override_failure_message("Lunar Flare AoE missed primary target").is_less(before_a)
	assert_int(target_b.Health.CurrentHealth).override_failure_message("Lunar Flare AoE missed nearby second target").is_less(before_b)
	var dealt_a: int = before_a - int(target_a.Health.CurrentHealth)
	var dealt_b: int = before_b - int(target_b.Health.CurrentHealth)
	# 100 base magic damage rolls vanilla Main.DamageVar ±15% before defense (min 85),
	# then VortexHornet defense 20 * 0.5 = 10 -> 75..105 per flare burst.
	assert_int(dealt_a).override_failure_message("Lunar Flare damage too low: %d" % dealt_a).is_greater_equal(75)
	assert_int(dealt_b).override_failure_message("Lunar Flare AoE damage too low: %d" % dealt_b).is_greater_equal(75)

	var free_deadline := Engine.get_physics_frames() + 200
	while Engine.get_physics_frames() < free_deadline and get_tree().get_nodes_in_group("lunar_flare_projectile").size() > 0:
		await get_tree().physics_frame
	assert_int(get_tree().get_nodes_in_group("lunar_flare_projectile").size()).override_failure_message(
		"Lunar Flare projectiles did not despawn after their burst").is_equal(0)

	# Not enough mana -> no flares are launched and no mana is consumed.
	player.Mana = 0
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(get_tree().get_nodes_in_group("lunar_flare_projectile").size()).is_equal(0)
	assert_int(player.Mana).is_equal(0)

	Engine.time_scale = 1.0
	await Helper.dispose_world(self, world)
