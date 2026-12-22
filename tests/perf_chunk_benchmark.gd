extends SceneTree

# PERF-CHUNK-RENDER-OPT benchmark: 9-chunk view world + 1024 dense torches.
# Reports light-grid rebuild cost, per-frame lighting invalidation check cost, and frame loop time.
var world
var player
var lighting

func _initialize():
	call_deferred("run")

func fail(reason: String) -> bool:
	push_error("PERF_FAIL: " + reason)
	quit(1)
	return true

func run():
	world = load("res://src/main.tscn").instantiate()
	world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	for i in 900:
		await physics_frame
		if player.is_on_floor():
			break
	player.set_physics_process(false)
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(540)
	await process_frame
	await process_frame
	lighting = world.Lighting
	if lighting == null:
		return fail("LightingSystem missing")

	# Surface query cache benchmark (covers Main._Process and SeedSunlight repeated lookups).
	var surface_cache_t0 := Time.get_ticks_usec()
	for i in 2000:
		lighting.GetCachedSurfaceHeight(i % 64 - 32, (i / 64) % 64 - 32)
	var surface_cache_ms := (Time.get_ticks_usec() - surface_cache_t0) / 1000.0

	# Dense 32x32 torch grid = 1024 light emitters inside the local 64x48x64 grid.
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var torches := []
	for x in range(-16, 16):
		for z in range(-16, 16):
			var cell := base + Vector3i(x, 4 + ((x + z) & 1), z)
			var torch = load("res://src/PlacedTorch.cs").new()
			torch.TorchStyle = 0
			torch.add_to_group("placed_torch")
			world.add_child(torch)
			torch.global_position = world.Terrain.to_global(Vector3(cell) + Vector3(0.5, 0.2, 0.5))
			torches.append(torch)
	for i in 4:
		lighting.RebuildNow()
	var times := []
	for i in 8:
		var t0 := Time.get_ticks_usec()
		lighting.RebuildNow()
		times.append((Time.get_ticks_usec() - t0) / 1000.0)
	var sorted_times := times.duplicate()
	sorted_times.sort()
	var total := 0.0
	for t in times:
		total += t
	var avg_rebuild_ms: float = total / times.size()
	var median_rebuild_ms: float = sorted_times[4]
	if median_rebuild_ms > 45.0:
		return fail("Lighting rebuild too slow: %.2f ms (median)" % median_rebuild_ms)

	# Torch revision should make unchanged lighting checks O(1) even with 1024 torches.
	var t1 := Time.get_ticks_usec()
	for i in 100:
		lighting._Process(0.13)
	var check_total_ms := (Time.get_ticks_usec() - t1) / 1000.0
	var per_check_us: float = check_total_ms * 1000.0 / 100.0
	if per_check_us > 20.0:
		return fail("Lighting invalidation check too slow: %.1f us" % per_check_us)

	# One second frame loop for process/memory sanity (sorted torches, no chunks streaming).
	var f0 := Time.get_ticks_usec()
	var frames := 0
	var deadline := Time.get_ticks_msec() + 1300
	while Time.get_ticks_msec() < deadline:
		await process_frame
		frames += 1
	var elapsed_ms := (Time.get_ticks_usec() - f0) / 1000.0
	print("PERF_CHUNK_BENCHMARK torches=%d rebuild_avg_ms=%.2f rebuild_median_ms=%.2f check100_ms=%.3f check_us=%.1f surface2000_ms=%.2f frames=%d avg_frame_ms=%.3f" % [
		torches.size(), avg_rebuild_ms, median_rebuild_ms, check_total_ms, per_check_us,
		surface_cache_ms, frames, elapsed_ms / maxf(1.0, frames)])

	for t in torches:
		t.queue_free()
	world.queue_free()
	await create_timer(0.2).timeout
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame
	if get_nodes_in_group("placed_torch").size() != 0:
		return fail("Torch nodes leaked after world teardown")
	print("PERF_CHUNK_BENCHMARK passed")
	quit()
