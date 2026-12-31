extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# PERF-CHUNK-RENDER-OPT regression: cached surface lookups, O(1) torch invalidation,
# reused lighting queues, and bounded light-grid rebuild time under dense lighting.
func test_lighting_cache_revision_and_rebuild_perf():
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self,player)
	player.set_physics_process(false)
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(540)
	await get_tree().process_frame
	await get_tree().process_frame
	var lighting = world.Lighting
	assert_object(lighting).is_not_null()
	var h1: int = lighting.GetCachedSurfaceHeight(12, -7)
	var h2: int = lighting.GetCachedSurfaceHeight(12, -7)
	assert_int(h1).is_equal(h2)
	lighting.RebuildNow()
	assert_bool(lighting.CheckNeedsRebuildForTest()).is_false()

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var torches := []
	for x in range(-8, 8):
		for z in range(-8, 8):
			var cell := base + Vector3i(x * 2, 4 + ((x + z) & 1), z * 2)
			var torch = load("res://src/PlacedTorch.cs").new()
			torch.TorchStyle = 0
			torch.add_to_group("placed_torch")
			world.add_child(torch)
			torch.global_position = world.Terrain.to_global(Vector3(cell) + Vector3(0.5, 0.2, 0.5))
			torches.append(torch)
	assert_int(torches.size()).is_equal(256)
	lighting.RebuildNow()
	lighting.RebuildNow()
	for _i in 3:
		lighting.RebuildNow()
	var times := []
	for _i in 4:
		var t0 := Time.get_ticks_usec()
		lighting.RebuildNow()
		times.append((Time.get_ticks_usec() - t0) / 1000.0)
	var total := 0.0
	for t in times:
		total += t
	var avg_ms := total / times.size()
	print("PERF test_lighting_rebuild avg_ms=", snapped(avg_ms, 0.01), " last=", snapped(lighting.LastRebuildMs, 0.01), " checks=", lighting.NeedsRebuildChecks)
	# Shared CI/offscreen machines run many Godot workers concurrently; keep a
	# wide bound that still catches catastrophic rebuild regressions.
	assert_bool(avg_ms < 300.0).override_failure_message("Dense 256-torch light rebuild %.2fms exceeded 300ms" % avg_ms).is_true()

	# Unchanged checks are O(1); adding/toggling a torch invalidates via revision.
	var t_start := Time.get_ticks_usec()
	for _i in 200:
		assert_bool(lighting.CheckNeedsRebuildForTest()).is_false()
	var check_ms := (Time.get_ticks_usec() - t_start) / 1000.0
	assert_bool(check_ms < 20.0).override_failure_message("200 lighting checks took %.2fms" % check_ms).is_true()
	torches[0].SetLit(false)
	assert_bool(lighting.CheckNeedsRebuildForTest()).is_true()
	lighting.RebuildNow()
	assert_bool(lighting.CheckNeedsRebuildForTest()).is_false()

	for torch in torches:
		torch.queue_free()
	await get_tree().process_frame
	assert_bool(lighting.CheckNeedsRebuildForTest()).is_true()
	await Helper.dispose_world(self,world)
