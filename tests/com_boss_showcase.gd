extends SceneTree

# Rendered Vulkan showcase for COM-01: each boss uses authentic vanilla HD-2D sprite sheets
# and the vanilla boss health-bar head. Run via capture-game.sh at 1536x900, 1280x720, 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.45).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func clear_entities() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "dropped_item", "enemy"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await process_frame
	await physics_frame
	await physics_frame

func freeze_bosses() -> void:
	for b in get_nodes_in_group("boss"):
		if is_instance_valid(b):
			b.set_physics_process(false)
			b.velocity = Vector3.ZERO
	for m in get_nodes_in_group("boss_minion"):
		if is_instance_valid(m):
			m.set_physics_process(false)

func frame_target(center: Vector3, distance: float, height := 1.3) -> void:
	cam.global_position = center + Vector3(0.0, height, distance)
	cam.look_at(center + Vector3.UP * 0.1, Vector3.UP)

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
		push_error("COM showcase timed out waiting for player.")
		world.queue_free()
		quit(1)
		return
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()
	player.Health = 100000
	player.set_physics_process(false)
	scene.SetWorldDifficulty("Classic")

	cam = Camera3D.new()
	cam.fov = 55.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	await process_frame

	# 1. Brain of Cthulhu + 20 Creepers.
	await clear_entities()
	scene.SpawnManager.SpawnBossNearPlayer("BrainOfCthulhu")
	await physics_frame
	await physics_frame
	freeze_bosses()
	var brain = get_nodes_in_group("boss")[0]
	brain.global_position = player.global_position + Vector3(0.0, 2.5, -5.5)
	var minions := get_nodes_in_group("boss_minion")
	for i in minions.size():
		# Arrange the 20 vanilla Creepers in an orbital ring around the brain.
		var angle: float = i * TAU / maxf(1.0, float(minions.size()))
		minions[i].global_position = brain.global_position + Vector3(cos(angle) * 4.2, sin(angle * 2.0) * 1.1, sin(angle) * 3.0 + 0.4)
	frame_target(brain.global_position + Vector3(0, 0.0, 0.2), 10.5, 1.5)
	await shot("01_brain_of_cthulhu")

	# 2. Queen Bee.
	await clear_entities()
	scene.SpawnManager.SpawnBossNearPlayer("QueenBee")
	await physics_frame
	await physics_frame
	freeze_bosses()
	var queen = get_nodes_in_group("boss")[0]
	queen.global_position = player.global_position + Vector3(0.0, 2.8, -5.2)
	frame_target(queen.global_position, 6.8, 1.1)
	await shot("02_queen_bee")

	# 3. The Twins (Retinazer + Spazmatism).
	await clear_entities()
	scene.SpawnManager.SpawnBossNearPlayer("TheTwins")
	await physics_frame
	await physics_frame
	freeze_bosses()
	var twins := []
	for b in get_nodes_in_group("boss"):
		twins.append(b)
	if twins.size() >= 2:
		twins[0].global_position = player.global_position + Vector3(-2.4, 2.6, -5.2)
		twins[1].global_position = player.global_position + Vector3(2.4, 2.6, -5.2)
		var mid: Vector3 = (twins[0].global_position + twins[1].global_position) * 0.5
		frame_target(mid, 7.8, 1.2)
	await shot("03_the_twins")

	# 4. The Destroyer (head + 80 body segments + tail).
	await clear_entities()
	scene.SpawnManager.SpawnBossNearPlayer("TheDestroyer")
	await physics_frame
	await physics_frame
	var destroyer = get_nodes_in_group("boss")[0]
	destroyer.set_physics_process(false)
	destroyer.global_position = player.global_position + Vector3(0.0, 12.0, -8.0)
	destroyer.ResetDestroyerTrail()
	destroyer.set_physics_process(true)
	await physics_frame
	var destroyer_probe = scene.SpawnManager.SpawnDestroyerProbe(destroyer, destroyer.global_position + Vector3(3.0, 1.2, -0.8))
	freeze_bosses()
	if destroyer_probe != null:
		destroyer_probe.global_position = destroyer.global_position + Vector3(3.0, 1.2, -0.8)
	cam.global_position = destroyer.global_position + Vector3(10.0, 3.2, 8.0)
	cam.look_at(destroyer.global_position + Vector3(0.0, 0.0, -3.6), Vector3.UP)
	await shot("04_the_destroyer")

	# 5. Skeletron Prime.
	await clear_entities()
	scene.SpawnManager.SpawnBossNearPlayer("SkeletronPrime")
	await physics_frame
	await physics_frame
	var prime = get_nodes_in_group("boss")[0]
	prime.TeleportWithParts(player.global_position + Vector3(0.0, 3.0, -5.4))
	await physics_frame
	freeze_bosses()
	frame_target(prime.global_position, 8.2, 1.4)
	await shot("05_skeletron_prime")

	# 6. Plantera.
	await clear_entities()
	scene.SpawnManager.SpawnBossNearPlayer("Plantera")
	await physics_frame
	await physics_frame
	var plantera = get_nodes_in_group("boss")[0]
	plantera.TeleportWithParts(player.global_position + Vector3(0.0, 2.6, -5.4))
	plantera.Health.CurrentHealth = int(plantera.Health.MaxHealth * 0.45)
	await physics_frame
	await physics_frame
	freeze_bosses()
	frame_target(plantera.global_position, 10.8, 2.0)
	await shot("06_plantera")

	# 7. Golem (grounded).
	await clear_entities()
	scene.SpawnManager.SpawnBossNearPlayer("Golem")
	for _i in range(35):
		await physics_frame
	var golem = get_nodes_in_group("boss")[0]
	golem.set_physics_process(false)
	golem.TeleportWithParts(player.global_position + Vector3(0.0, 2.7, -5.4))
	for _i in range(10):
		await physics_frame
	freeze_bosses()
	for part in get_nodes_in_group("boss_part"):
		if not is_instance_valid(part):
			continue
		if part.PartKind == "GolemHead":
			part.global_position = golem.global_position + Vector3(0.0, 1.45, 0.32)
		elif part.PartKind == "GolemFistLeft":
			part.global_position = golem.global_position + Vector3(-2.3, 0.05, 0.0)
		elif part.PartKind == "GolemFistRight":
			part.global_position = golem.global_position + Vector3(2.3, 0.05, 0.0)
	frame_target(golem.global_position, 9.2, 1.5)
	await shot("07_golem")

	# 8. Lunatic Cultist.
	await clear_entities()
	scene.SpawnManager.SpawnBossNearPlayer("LunaticCultist")
	await physics_frame
	await physics_frame
	freeze_bosses()
	var cultist = get_nodes_in_group("boss")[0]
	var cultist_pos: Vector3 = player.global_position + Vector3(0.0, 2.6, -5.4)
	cultist.global_position = cultist_pos
	frame_target(cultist.global_position, 6.6, 1.0)
	await shot("08_lunatic_cultist")

	# 9. Lunatic Cultist clone ritual (three identical clones around the real boss).
	cultist.StartCultistCloneRitual()
	await process_frame
	var clone_nodes := []
	for m in get_nodes_in_group("boss_minion"):
		if is_instance_valid(m) and m.PartKind == "CultistClone":
			clone_nodes.append(m)
	cultist.global_position = cultist_pos
	cultist.set_physics_process(false)
	var clone_offsets := [Vector3(-3.8, 0.25, -0.5), Vector3(0.0, 0.0, -2.0), Vector3(3.8, 0.25, -0.5)]
	for i in clone_nodes.size():
		clone_nodes[i].global_position = cultist_pos + clone_offsets[i % clone_offsets.size()]
		clone_nodes[i].set_physics_process(false)
	frame_target(cultist_pos + Vector3(0.0, 0.0, -0.7), 9.4, 1.4)
	await shot("09_cultist_clones")
	cultist.EndCultistCloneRitual(false)
	await process_frame

	# 10. Phantasm Dragon summoned by a completed clone ritual.
	var dragon = scene.SpawnManager.SpawnCultistDragon(cultist, player.global_position + Vector3(0.0, 14.0, -6.0))
	await physics_frame
	await physics_frame
	freeze_bosses()
	if dragon != null:
		dragon.set_physics_process(false)
		cam.global_position = dragon.global_position + Vector3(6.5, 2.2, 8.5)
		cam.look_at(dragon.global_position + Vector3(0.0, 0.0, -2.5), Vector3.UP)
	await shot("10_cultist_dragon")

	print("COM-01 boss showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
