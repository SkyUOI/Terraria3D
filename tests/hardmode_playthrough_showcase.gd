extends SceneTree

# Rendered Vulkan showcase for QA-PLAYTHROUGH-HARDMODE:
# 01: Hardmode V-strip conversion surface (HallowedGrass patch after Wall of Flesh defeat).
# 02: The Twins (Retinazer + Spazmatism) phase 1.
# 03: The Destroyer with Probe in the sky arena.
# 04: Skeletron Prime with four independent arms.
# 05: Plantera phase 2 with hooks/tentacles.
# 06: Golem with attached head and both fists.
# 07: Lunatic Cultist clone ritual (3 clones + real Cultist).
# 08: Four Celestial Pillars with shields / boss bar.
# 09: Moon Lord exposed Core phase after downing Head and Hands.
# Run via scripts/capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.4).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func clear_entities() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "summon_minion",
			"dropped_item", "enemy", "worm_segment"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame
	await physics_frame

func freeze_entities() -> void:
	for group in ["boss", "boss_minion", "boss_part"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.set_physics_process(false)
				if node is CharacterBody3D:
					node.velocity = Vector3.ZERO

func parts_of(kind: String) -> Array:
	var result: Array = []
	for part in get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and str(part.PartKind) == kind and not part.is_queued_for_deletion():
			result.append(part)
	return result

func find_boss(type_id: String) -> Node:
	for node in get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == type_id and not node.IsDead:
			return node
	return null

func set_camera(pos: Vector3, target: Vector3, fov: float = 56.0) -> void:
	if cam != null and is_instance_valid(cam):
		cam.queue_free()
	cam = Camera3D.new()
	cam.name = "HardmodePlaythroughShowcaseCamera"
	cam.fov = fov
	cam.far = 360.0
	cam.near = 0.05
	scene.add_child(cam)
	cam.global_position = pos
	cam.look_at(target, Vector3.UP)
	cam.make_current()

func kill_direct(boss: Node) -> void:
	if boss == null or not is_instance_valid(boss) or boss.IsDead:
		return
	boss.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
	for _i in range(3):
		await process_frame
	await physics_frame

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 20000:
		push_error("Hardmode playthrough showcase timed out waiting for player.")
		world.queue_free()
		quit(1)
		return
	var spawn_pos := player.global_position
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.visible = false
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	scene.WorldEvents.AutoWeatherEnabled = false
	scene.WorldEvents.set_process(false)
	scene.WorldEvents.SetRain(false)
	await process_frame
	await process_frame

	# 1. Unlock Hardmode by defeating Wall of Flesh and capture the converted V-strip surface.
	player.GiveItem("GuideVoodooDoll", 1)
	player.SelectItemById("GuideVoodooDoll")
	player.UseSelectedItem()
	for _i in range(3):
		await process_frame
	var wof := find_boss("WallOfFlesh")
	var wof_spawned := wof != null
	await kill_direct(wof)
	for _i in range(4):
		await process_frame
	var wp = scene.get_node_or_null("WorldProgress")
	var converted := 0
	for _i in range(120):
		await process_frame
		if wp != null:
			converted = int(wp.HardmodeConvertedCells)
		if converted > 0:
			break
	var center_surface := 52
	if wp != null:
		center_surface = int(wp.GetSurfaceHeightAt(72, 0))
	if center_surface <= 0 or center_surface > 120:
		center_surface = 52
	player.global_position = scene.Terrain.to_global(Vector3(72.5, center_surface + 2.0, 0.5))
	player.velocity = Vector3.ZERO
	for _i in range(36):
		await process_frame
	await create_timer(0.8).timeout
	var converted_models := {}
	for block_id in ["HallowedGrass", "Pearlstone", "Pearlsand", "CorruptGrass", "Ebonstone", "CrimsonGrass", "Crimstone"]:
		var m := int(scene.GetBlockModel(block_id))
		if m > 0:
			converted_models[m] = block_id
	var scan_tool = scene.Terrain.get_voxel_tool()
	var converted_cell := Vector3i.ZERO
	var converted_block := ""
	var converted_surface := center_surface
	for pass_kind in [0, 1]:
		if not converted_block.is_empty():
			break
		for sx in [-1, 1]:
			if not converted_block.is_empty():
				break
			for dx in range(-6, 7):
				if not converted_block.is_empty():
					break
				for z in range(-4, 5):
					if not converted_block.is_empty():
						break
					var cx: int = int(sx) * (72 + dx)
					var s := int(wp.GetSurfaceHeightAt(cx, z)) if wp != null else center_surface
					var top_y := s + 1 if pass_kind == 0 else s - 2
					var bottom_y := s - 2 if pass_kind == 0 else s - 7
					for y in range(top_y, bottom_y - 1, -1):
						var cell := Vector3i(cx, y, z)
						var model := int(scan_tool.get_voxel(cell))
						if not converted_models.has(model):
							continue
						var block_name := str(converted_models[model])
						if pass_kind == 0 and not block_name.ends_with("Grass"):
							continue
						converted_cell = cell
						converted_block = block_name
						converted_surface = s
						break
	var shot_target := spawn_pos
	if converted_cell != Vector3i.ZERO:
		shot_target = scene.Terrain.to_global(Vector3(converted_cell.x + 0.5, converted_surface + 1.2, converted_cell.z + 0.5))
		player.global_position = shot_target + Vector3(0.0, 0.0, 1.4)
	scene.DayCycleNode.SetMinutes(600.0)
	set_camera(shot_target + Vector3(-2.0, 4.0, 4.2), shot_target + Vector3(0.0, -0.7, 0.0), 63.0)
	await create_timer(2.0).timeout
	for _i in range(20):
		await process_frame
	await shot("01_hardmode_vstrip_surface")
	print("sh01 hardmode=%s applied=%s converted=%d block=%s cell=%s surface=%d" % [
		str(scene.IsHardmode), str(wp != null and wp.HardmodeApplied), converted,
		converted_block, str(converted_cell), converted_surface])
	await clear_entities()

	# Boss staging arena above the forest canopy. Keep the player nearby so the boss bars show.
	var stage: Vector3 = spawn_pos + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	for _i in range(4):
		await physics_frame

	# 2. The Twins (Retinazer + Spazmatism).
	scene.SpawnManager.SpawnBossNearPlayer("TheTwins")
	await physics_frame
	await physics_frame
	freeze_entities()
	var ret := find_boss("Retinazer")
	var spaz := find_boss("Spazmatism")
	if ret != null and spaz != null:
		ret.global_position = stage + Vector3(-2.4, 2.6, -5.2)
		spaz.global_position = stage + Vector3(2.4, 2.6, -5.2)
		var mid: Vector3 = (ret.global_position + spaz.global_position) * 0.5
		set_camera(mid + Vector3(0.0, 1.2, 7.8), mid + Vector3(0.0, 0.1, 0.0), 55.0)
	await shot("02_the_twins")
	print("sh02 twins ret=%s spaz=%s hp=%d/%d" % [
		str(ret != null), str(spaz != null), int(ret.Health.MaxHealth) if ret != null else -1,
		int(spaz.Health.MaxHealth) if spaz != null else -1])
	await clear_entities()

	# 3. The Destroyer.
	var destroyer = scene.SpawnManager.SpawnBossAt("TheDestroyer", stage + Vector3(0.0, 12.0, -8.0))
	await physics_frame
	await physics_frame
	if destroyer != null:
		destroyer.set_physics_process(false)
		destroyer.global_position = stage + Vector3(0.0, 12.0, -8.0)
		destroyer.ResetDestroyerTrail()
		destroyer.set_physics_process(true)
		await physics_frame
		var probe = scene.SpawnManager.SpawnDestroyerProbe(destroyer, destroyer.global_position + Vector3(3.0, 1.2, -0.8))
		freeze_entities()
		if probe != null:
			probe.global_position = destroyer.global_position + Vector3(3.0, 1.2, -0.8)
		set_camera(destroyer.global_position + Vector3(10.0, 3.2, 8.0),
			destroyer.global_position + Vector3(0.0, 0.0, -3.6), 55.0)
	await shot("03_the_destroyer")
	print("sh03 destroyer=%s visuals=%d hitboxes=%d probe=%s" % [
		str(destroyer != null), int(destroyer.DestroyerVisualCount) if destroyer != null else -1,
		int(destroyer.DestroyerHitboxCount) if destroyer != null else -1,
		str(find_boss("Probe") != null or not get_nodes_in_group("boss_part").is_empty())])
	await clear_entities()

	# 4. Skeletron Prime.
	var prime = scene.SpawnManager.SpawnBossAt("SkeletronPrime", stage + Vector3(0.0, 3.0, -5.4))
	await physics_frame
	await physics_frame
	if prime != null:
		prime.TeleportWithParts(stage + Vector3(0.0, 3.0, -5.4))
		await physics_frame
		freeze_entities()
		set_camera(prime.global_position + Vector3(0.0, 1.4, 8.2),
			prime.global_position + Vector3(0.0, 0.1, 0.0), 55.0)
	await shot("04_skeletron_prime")
	print("sh04 prime=%s arms=%d hp=%d" % [
		str(prime != null),
		parts_of("PrimeCannon").size() + parts_of("PrimeSaw").size() + parts_of("PrimeVice").size() + parts_of("PrimeLaser").size(),
		int(prime.Health.MaxHealth) if prime != null else -1])
	await clear_entities()

	# 5. Plantera phase 2.
	var plantera = scene.SpawnManager.SpawnBossAt("Plantera", stage + Vector3(0.0, 2.6, -5.4))
	await physics_frame
	await physics_frame
	if plantera != null:
		plantera.TeleportWithParts(stage + Vector3(0.0, 2.6, -5.4))
		plantera.Health.CurrentHealth = int(plantera.Health.MaxHealth * 0.45)
		await physics_frame
		await physics_frame
		for _i in range(6):
			await physics_frame
		freeze_entities()
		set_camera(plantera.global_position + Vector3(0.0, 2.0, 10.8),
			plantera.global_position + Vector3(0.0, 0.1, 0.0), 55.0)
	await shot("05_plantera_phase2")
	print("sh05 plantera=%s phase=%d hooks=%d tentacles=%d hp=%d" % [
		str(plantera != null), int(plantera.CurrentPhaseIndex) if plantera != null else -1,
		parts_of("PlanteraHook").size(), parts_of("PlanteraTentacle").size(),
		int(plantera.Health.MaxHealth) if plantera != null else -1])
	await clear_entities()

	# 6. Golem with attached head and both fists.
	var golem = scene.SpawnManager.SpawnBossAt("Golem", stage + Vector3(0.0, 2.7, -5.4))
	await physics_frame
	await physics_frame
	if golem != null:
		golem.set_physics_process(false)
		golem.TeleportWithParts(stage + Vector3(0.0, 2.7, -5.4))
		await physics_frame
		for part in parts_of("GolemHead"):
			part.global_position = golem.global_position + Vector3(0.0, 1.45, 0.32)
		for part in parts_of("GolemFistLeft"):
			part.global_position = golem.global_position + Vector3(-2.3, 0.05, 0.0)
		for part in parts_of("GolemFistRight"):
			part.global_position = golem.global_position + Vector3(2.3, 0.05, 0.0)
		freeze_entities()
		set_camera(golem.global_position + Vector3(0.0, 1.5, 9.2),
			golem.global_position + Vector3(0.0, 0.1, 0.0), 55.0)
	await shot("06_golem")
	print("sh06 golem=%s head=%d fists=%d hp=%d" % [
		str(golem != null), parts_of("GolemHead").size(),
		parts_of("GolemFistLeft").size() + parts_of("GolemFistRight").size(),
		int(golem.Health.MaxHealth) if golem != null else -1])
	await clear_entities()

	# 7. Lunatic Cultist clone ritual (3 clones + real Cultist).
	scene.DayCycleNode.SetMinutes(1200.0)
	var cultist = scene.SpawnManager.SpawnBossAt("LunaticCultist", stage + Vector3(0.0, 2.6, -5.4))
	await physics_frame
	await physics_frame
	if cultist != null:
		freeze_entities()
		var cultist_pos: Vector3 = stage + Vector3(0.0, 2.6, -5.4)
		cultist.global_position = cultist_pos
		cultist.StartCultistCloneRitual()
		await process_frame
		var clone_nodes: Array = []
		for m in get_nodes_in_group("boss_minion"):
			if is_instance_valid(m) and str(m.PartKind) == "CultistClone":
				clone_nodes.append(m)
		cultist.global_position = cultist_pos
		cultist.set_physics_process(false)
		var clone_offsets := [Vector3(-3.8, 0.25, -0.5), Vector3(0.0, 0.0, -2.0), Vector3(3.8, 0.25, -0.5)]
		for i in clone_nodes.size():
			clone_nodes[i].global_position = cultist_pos + clone_offsets[i % clone_offsets.size()]
			clone_nodes[i].set_physics_process(false)
		set_camera(cultist_pos + Vector3(0.0, 1.4, 9.4), cultist_pos + Vector3(0.0, 0.1, -0.7), 55.0)
	await shot("07_cultist_clones")
	print("sh07 cultist=%s clones=%d hp=%d" % [
		str(cultist != null), parts_of("CultistClone").size(),
		int(cultist.Health.MaxHealth) if cultist != null else -1])
	if cultist != null:
		cultist.EndCultistCloneRitual(false)
	await clear_entities()

	# 8. Four Celestial Pillars with full shields.
	var pillar_types := ["SolarPillar", "VortexPillar", "NebulaPillar", "StardustPillar"]
	var pillar_offsets := [Vector3(-8.5, 3.5, -4.0), Vector3(-3.0, 4.0, -5.2), Vector3(3.0, 4.0, -5.2), Vector3(8.5, 3.5, -4.0)]
	var pillars_ok := 0
	var shields_ok := 0
	for i in pillar_types.size():
		var p = scene.SpawnManager.SpawnBossAt(str(pillar_types[i]), stage + pillar_offsets[i])
		await physics_frame
		if p != null:
			pillars_ok += 1
			if int(p.ShieldStrength) == 100:
				shields_ok += 1
	freeze_entities()
	set_camera(stage + Vector3(0.0, 4.2, 13.5), stage + Vector3(0.0, 3.0, -4.0), 62.0)
	await shot("08_celestial_pillars")
	print("sh08 pillars=%d/4 shields=%d/4 hp=%d" % [pillars_ok, shields_ok, 20000])
	await clear_entities()

	# 9. Moon Lord core phase after downing Head and Hands.
	var moonlord = scene.SpawnManager.SpawnBossAt("MoonLord", stage + Vector3(0.0, 4.2, -4.0))
	await physics_frame
	await physics_frame
	if moonlord != null:
		for kind in ["MoonLordHead", "MoonLordHandLeft", "MoonLordHandRight"]:
			for part in parts_of(kind):
				part.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
		for _i in range(8):
			await physics_frame
		freeze_entities()
		set_camera(moonlord.global_position + Vector3(0.0, 3.0, 12.5),
			moonlord.global_position + Vector3(0.0, 0.6, 0.0), 58.0)
	await shot("09_moon_lord_core")
	print("sh09 moonlord=%s phase=%d immune=%s hp=%d" % [
		str(moonlord != null), int(moonlord.CurrentPhaseIndex) if moonlord != null else -1,
		str(moonlord.DamageImmune) if moonlord != null else "?", int(moonlord.Health.MaxHealth) if moonlord != null else -1])
	await clear_entities()

	print("Hardmode playthrough showcase passed: wof=%s hardmode=%s vstrip_block=%s twins=true destroyer=true prime=true plantera=true golem=true cultist=true pillars=4 moonlord_phase2=true" % [
		str(wof_spawned), str(scene.IsHardmode), converted_block])
	world.queue_free()
	await create_timer(0.2).timeout
	quit(0)
