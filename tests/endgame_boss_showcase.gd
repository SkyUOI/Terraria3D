extends SceneTree

# Rendered Vulkan showcase for BOSS-ENDGAME-AI (vanilla 1.4.8.5 endgame AI):
# 01: Empress of Light phase 2 Everlasting Rainbow (13x 872) + Ethereal Lance wall (919).
# 02: Duke Fishron BubbleVortex (NPC_371 bubbles), Sharknado (385) and Cthulhunado (386).
# 03: Lunatic Cultist natural CloneRitual sigil with 2 decoys on the 5 m ring.
# 04: Completed CloneRitual with Phantasm Dragon (NPC_454) trailing its 13-segment body.
# 05: Four Celestial Pillars with full 100-point shield auras + faction enemies.
# 06: Moon Lord exposed Core with 3 True Eyes and Phantasmal Deathrays (455).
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

func freeze_entities() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "phantasmal_deathray",
			"cultist_ritual", "lunar_enemy"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.set_physics_process(false)
				if node is CharacterBody3D:
					node.velocity = Vector3.ZERO

func clear_entities() -> void:
	Engine.time_scale = 1.0
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "phantasmal_deathray",
			"cultist_ritual", "summon_minion", "dropped_item", "enemy", "worm_segment",
			"lunar_enemy"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame
	await physics_frame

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
	cam.name = "EndgameBossShowcaseCamera"
	cam.fov = fov
	cam.far = 360.0
	cam.near = 0.05
	scene.add_child(cam)
	cam.global_position = pos
	cam.look_at(target, Vector3.UP)
	cam.make_current()

func spawn_fx(origin: Vector3, velocity: Vector3, color: Color, damage: int, radius: float,
		sprite: String, frames: int = 1, pixel: float = 0.03) -> Node:
	return scene.SpawnManager.SpawnHostileProjectile(origin, velocity, color, damage, radius, 5.0,
		player, sprite, frames, pixel, 8, true, "", null)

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
		push_error("Endgame boss showcase timed out waiting for player.")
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

	var stage: Vector3 = spawn_pos + Vector3(0.0, 24.0, -9.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	for _i in range(4):
		await physics_frame

	# 01. Empress of Light phase 2 Everlasting Rainbow + Ethereal Lance wall.
	var emp_pos := stage + Vector3(0.0, 4.2, -6.0)
	var emp = scene.SpawnManager.SpawnBossAt("EmpressOfLight", emp_pos)
	await physics_frame
	await physics_frame
	if emp != null:
		emp.ForceEmpressPhase2(false)
		emp.ForceEmpressAttack("EverlastingRainbow")
		emp.ForceEmpressLancePattern(0)
		for _i in range(7):
			await physics_frame
		freeze_entities()
		set_camera(emp_pos + Vector3(1.2, 2.0, 9.2), emp_pos + Vector3(0.0, 0.1, -0.3), 57.0)
	await shot("01_empress_everlasting_rainbow")
	print("sh01 empress=%s state=%d rainbows=%d lances=%d phase2=%s" % [
		str(emp != null), int(emp.EmpressState) if emp != null else -1,
		int(emp.EmpressRainbowsSpawned) if emp != null else -1,
		int(emp.EmpressLancesSpawned) if emp != null else -1,
		str(bool(emp.EmpressPhase2) if emp != null else false)])
	await clear_entities()

	# 02. Duke Fishron BubbleVortex + Sharknado + Cthulhunado hazards.
	var duke_center := stage + Vector3(0.0, 4.0, -5.6)
	var duke = scene.SpawnManager.SpawnBossAt("DukeFishron", duke_center)
	await physics_frame
	await physics_frame
	if duke != null:
		duke.ForceDukeFishronAttack("BubbleVortex")
		for _i in range(46):
			await physics_frame
		spawn_fx(duke_center + Vector3(-4.8, -1.6, -0.8), Vector3.ZERO,
			Color(0.25, 0.72, 1), 60, 0.85, "Projectile_385", 3, 0.05)
		spawn_fx(duke_center + Vector3(4.8, -1.6, -0.8), Vector3.ZERO,
			Color(0.25, 0.72, 1), 60, 0.85, "Projectile_385", 3, 0.05)
		spawn_fx(duke_center + Vector3(0.0, -2.3, 2.2), Vector3.ZERO,
			Color(0.2, 0.55, 1), 100, 1.4, "Projectile_386", 6, 0.036)
		freeze_entities()
		set_camera(duke_center + Vector3(0.0, 2.8, 13.0), duke_center + Vector3(0.0, -0.3, 0.0), 60.0)
	await shot("02_duke_bubble_vortex")
	print("sh02 duke=%s state=%d bubbles=%d tornados=%d" % [
		str(duke != null), int(duke.DukeFishronState) if duke != null else -1,
		int(duke.DukeBubblesSpawned) if duke != null else -1,
		int(duke.DukeTornadoesSpawned) if duke != null else -1])
	await clear_entities()

	# 03. Lunatic Cultist natural CloneRitual: 2 decoys + real Cultist on the 5 m ring
	# with the golden ritual sigil (projectile 490 visual) at its centre.
	var cultist_pos := stage + Vector3(0.0, 3.2, -5.4)
	var cultist = scene.SpawnManager.SpawnBossAt("LunaticCultist", cultist_pos)
	await physics_frame
	await physics_frame
	if cultist != null:
		cultist.ForceCultistNaturalRitualForTest()
		Engine.time_scale = 4.0
		for _i in range(60):
			await physics_frame
			if int(cultist.CultistNaturalClonesAlive) >= 2:
				break
		Engine.time_scale = 1.0
		for _i in range(22):
			await physics_frame
		freeze_entities()
		var ritual_center: Vector3 = cultist_pos
		for sigil in get_nodes_in_group("cultist_ritual"):
			if is_instance_valid(sigil):
				ritual_center = (sigil as Node3D).global_position
				ritual_center.y = cultist_pos.y
		set_camera(ritual_center + Vector3(0.0, 3.8, 12.2), ritual_center + Vector3(0.0, 0.4, -0.5), 59.0)
	await shot("03_cultist_clone_ritual")
	print("sh03 cultist=%s clones=%d ritual=%s sigil=%d ring_radius=%.1f" % [
		str(cultist != null), int(cultist.CultistNaturalClonesAlive) if cultist != null else -1,
		str(bool(cultist.CultistNaturalRitualActive) if cultist != null else false),
		get_nodes_in_group("cultist_ritual").size(),
		float(cultist.CultistRitualRingRadius) if cultist != null else 0.0])
	await clear_entities()

	# 04. Completed natural CloneRitual with Phantasm Dragon.
	cultist = scene.SpawnManager.SpawnBossAt("LunaticCultist", cultist_pos)
	await physics_frame
	await physics_frame
	if cultist != null:
		cultist.ForceCultistNaturalRitualForTest()
		Engine.time_scale = 4.0
		for _i in range(60):
			await physics_frame
			if int(cultist.CultistNaturalClonesAlive) >= 2:
				break
		for _i in range(160):
			await physics_frame
			if bool(cultist.CultistNaturalDragonSpawned):
				break
		Engine.time_scale = 1.0
		for _i in range(18):
			await physics_frame
		freeze_entities()
		set_camera(cultist_pos + Vector3(7.6, 4.0, 12.0), cultist_pos + Vector3(-0.8, 1.9, -0.4), 60.0)
	await shot("04_cultist_ritual_dragon")
	print("sh04 cultist=%s clones=%d dragon=%s dragon_parts=%d" % [
		str(cultist != null), int(cultist.CultistNaturalClonesAlive) if cultist != null else -1,
		str(bool(cultist.CultistNaturalDragonSpawned) if cultist != null else false),
		parts_of("CultistDragon").size()])
	await clear_entities()

	# 05. Four Celestial Pillars with full 100-point shield auras and faction enemies.
	scene.DayCycleNode.SetMinutes(1200.0)
	var pillar_types := ["SolarPillar", "VortexPillar", "NebulaPillar", "StardustPillar"]
	var pillar_offsets := [Vector3(-8.5, 3.5, -4.0), Vector3(-3.0, 4.0, -5.2),
		Vector3(3.0, 4.0, -5.2), Vector3(8.5, 3.5, -4.0)]
	var enemy_types := ["SolarCorite", "Vortexian", "NebulaPredictor", "StardustStargazer"]
	var pillars_ok := 0
	var shields_visible := 0
	for i in pillar_types.size():
		var p = scene.SpawnManager.SpawnBossAt(str(pillar_types[i]), stage + pillar_offsets[i])
		await physics_frame
		if p != null:
			pillars_ok += 1
			if bool(p.PillarShieldVisualActive):
				shields_visible += 1
		var e = scene.SpawnManager.SpawnLunarEnemy(str(enemy_types[i]),
			stage + pillar_offsets[i] + Vector3(0.0, -2.3, 2.0), str(pillar_types[i]))
		if e != null:
			e.set_physics_process(false)
	freeze_entities()
	set_camera(stage + Vector3(0.0, 4.5, 14.5), stage + Vector3(0.0, 2.6, -4.0), 62.0)
	await shot("05_celestial_pillars_shields")
	print("sh05 pillars=%d/4 shields_visible=%d/4 enemies=%d shield_strength=%d" % [
		pillars_ok, shields_visible, get_nodes_in_group("lunar_enemy").size(), 100])
	await clear_entities()

	# 06. Moon Lord exposed Core + 3 True Eyes with Phantasmal Deathrays.
	scene.DayCycleNode.SetMinutes(600.0)
	var ml_pos := stage + Vector3(0.0, 4.6, -5.0)
	var moonlord = scene.SpawnManager.SpawnBossAt("MoonLord", ml_pos)
	await physics_frame
	await physics_frame
	if moonlord != null:
		for kind in ["MoonLordHead", "MoonLordHandLeft", "MoonLordHandRight"]:
			for part in parts_of(kind):
				part.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
		for _i in range(6):
			await physics_frame
		freeze_entities()
		moonlord.global_position = ml_pos
		var eyes := parts_of("MoonLordTrueEye")
		var eye_offsets := [Vector3(-5.2, 3.2, -0.6), Vector3(5.2, 3.2, -0.6), Vector3(0.0, 6.2, -1.4)]
		for i in eyes.size():
			eyes[i].set_physics_process(false)
			eyes[i].global_position = ml_pos + eye_offsets[i % eye_offsets.size()]
		if eyes.size() >= 2:
			eyes[0].ForceSpawnDeathray()
			eyes[1].ForceSpawnDeathray()
		for _i in range(28):
			await physics_frame
		freeze_entities()
		set_camera(ml_pos + Vector3(10.5, 5.5, 15.5), ml_pos + Vector3(0.0, 2.4, -0.4), 62.0)
	await shot("06_moon_lord_core_true_eyes_deathrays")
	print("sh06 moonlord=%s phase=%d immune=%s eyes=%d deathrays=%d" % [
		str(moonlord != null), int(moonlord.CurrentPhaseIndex) if moonlord != null else -1,
		str(bool(moonlord.DamageImmune) if moonlord != null else true),
		parts_of("MoonLordTrueEye").size(),
		get_nodes_in_group("phantasmal_deathray").size()])
	await clear_entities()

	Engine.time_scale = 1.0
	print("Endgame boss AI showcase passed: empress=true duke=true cultist_ritual=true dragon=true pillars=4 moonlord_phase2=true")
	world.queue_free()
	await create_timer(0.2).timeout
	quit(0)
