extends SceneTree

# Rendered Vulkan showcase for BOSS-MECHDUSA-FORMATION-ROLL-TILT-AND-EYE-SPIN-VISUALS:
# 01: Live Get Fixed Boi Mechdusa formation staged with strong Prime velocity.X:
#     - Skeletron Prime rolls by vanilla AngleLerp(velocity.X/15*0.5, 0.75);
#     - Destroyer head is flipped mandibles-down (num30*0.75 + PI) and banks with it;
#     - Retinazer/Spazmatism and both linked Probes follow the rotated formation anchors.
# 02: Close framing of Prime's roll and the downward Destroyer head/body.
# 03: Retinazer mid phase-transition with vanilla rotation += ai[2] model roll visibly spun.

const PX := 0.03125

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D

func _initialize() -> void:
	call_deferred("run")

func _rot2(offset: Vector2, angle: float) -> Vector3:
	var r := offset.rotated(angle)
	return Vector3(r.x, -r.y, 0.0) * PX

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _find_boss(type_id: String) -> Node:
	for node in get_nodes_in_group("boss"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.TypeId) == type_id and not bool(node.IsDead):
			return node
	return null

func _set_camera(pos: Vector3, target: Vector3, fov: float) -> void:
	cam.global_position = pos
	cam.look_at(target, Vector3.UP)
	cam.fov = fov
	for _i in range(3):
		await process_frame

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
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
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(180.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(1.2).timeout
	await process_frame

	world.SetSpecialSeedFlagsForTest(false, true, true)
	player.ClearMainInventory()
	player.GiveItem("MechdusaSummon", 1)
	player.SelectItemById("MechdusaSummon")
	player.UseSelectedItem()
	await physics_frame
	await physics_frame

	var prime: Node = _find_boss("SkeletronPrime")
	var rein: Node = _find_boss("Retinazer")
	var spaz: Node = _find_boss("Spazmatism")
	var destroyer: Node = _find_boss("TheDestroyer")
	if prime == null or rein == null or spaz == null or destroyer == null:
		print("Mechdusa rotation showcase failed: missing summoned bosses")
		world.queue_free()
		await create_timer(0.3).timeout
		quit(1)
		return

	for node in get_nodes_in_group("boss"):
		if is_instance_valid(node):
			node.set_physics_process(false)
	for node in get_nodes_in_group("boss_part"):
		if is_instance_valid(node):
			node.set_physics_process(false)
	for node in get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node):
			node.queue_free()
	await process_frame

	# Drive Prime far to the left of the player so vanilla formation acceleration builds
	# a strong positive velocity.X -> ~10 degree Prime roll and Destroyer bank angle.
	var pc: Vector3 = player.global_position + Vector3(0.0, 0.75, 0.0)
	prime.global_position = pc + Vector3(-45.0, 3.0, -6.0)
	prime.set_physics_process(true)
	Engine.time_scale = 4.0
	for _i in range(45):
		await physics_frame
		if float(prime.SkeletronPrimeHeadVelocityPx.x) > 7.2 \
				and absf(float(prime.SkeletronPrimeFormationRoll)) > 0.23:
			break
	Engine.time_scale = 1.0
	prime.set_physics_process(false)
	await process_frame
	var prime_roll: float = float(prime.SkeletronPrimeFormationRoll)
	var angle: float = float(prime.MechdusaFormationAngleForTest)
	var destroyer_theta: float = float(destroyer.MechdusaDestroyerRotation)

	# Stage the live formation above the canopy with the preserved velocity-driven roll,
	# formation angle and Destroyer head rotation.
	var stage: Vector3 = player.global_position + Vector3(0.0, 12.0, 0.0)
	var prime_pos: Vector3 = stage + Vector3(-1.8, 1.2, 0.0)
	prime.TeleportWithParts(prime_pos)
	for part in get_nodes_in_group("boss_part"):
		if not is_instance_valid(part) or part.get("OwnerBoss") != prime:
			continue
		match str(part.PartKind):
			"PrimeCannon": part.global_position = prime_pos + Vector3(-3.2, 1.7, 0.1)
			"PrimeLaser": part.global_position = prime_pos + Vector3(3.2, 1.7, 0.1)
			"PrimeVice": part.global_position = prime_pos + Vector3(-2.5, -1.2, 0.2)
			"PrimeSaw": part.global_position = prime_pos + Vector3(2.5, -1.2, 0.2)
	var queen_center: Vector3 = prime.global_position + Vector3.UP * (14.0 * PX)
	var rein_pos: Vector3 = queen_center + _rot2(Vector2(-112.5, -187.5), angle)
	var spaz_pos: Vector3 = queen_center + _rot2(Vector2(112.5, -187.5), angle)
	var destroyer_pos: Vector3 = queen_center + _rot2(Vector2(0.0, 100.0), angle)
	rein.TeleportWithParts(rein_pos)
	spaz.TeleportWithParts(spaz_pos)
	destroyer.global_position = destroyer_pos
	destroyer.ResetDestroyerTrail()
	var probes: Array = []
	for part in get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and not part.is_queued_for_deletion() \
				and str(part.PartKind) == "Probe":
			probes.append(part)
	var destroyer_rot: float = angle * 0.75 + PI
	for probe in probes:
		var side: float = float(probe.FormationSide)
		probe.global_position = destroyer.global_position \
			+ _rot2(Vector2(26.0 * side, 0.0), destroyer_rot)
	# One live Destroyer physics tick regenerates the linked body trail from the staged head.
	destroyer.set_physics_process(true)
	await physics_frame
	destroyer.set_physics_process(false)
	await process_frame
	destroyer_pos = destroyer.global_position

	# Bright staged lighting matches the other Mechdusa showcases (bosses remain frozen).
	world.DayCycleNode.SetMinutes(600.0)
	await process_frame
	await process_frame

	cam = Camera3D.new()
	cam.name = "MechdusaRotationShowcaseCamera"
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

	var prime_model: Node3D = prime.get_node_or_null("Model/Model3D")
	var destroyer_model: Node3D = destroyer.get_node_or_null("Model/Model3D")
	var expected_forward := Vector3(sin(destroyer_theta), cos(destroyer_theta), 0.0)
	var prime_x: float = float(prime.SkeletronPrimeHeadVelocityPx.x)
	var roll_target: float = prime_x / 15.0 * 0.5
	var prime_ok: bool = prime_model != null and absf(prime_roll) > 0.23 \
		and absf(prime_roll - roll_target) < 0.03 \
		and absf(float(prime_model.rotation.z) - (-prime_roll)) < 0.015
	var destroyer_ok: bool = destroyer_model != null \
		and absf(destroyer_theta - PI) < 0.3 \
		and expected_forward.y < -0.95 \
		and destroyer_model.basis.y.normalized().dot(expected_forward) > 0.999
	var formation_ok: bool = bool(prime.MechdusaFormationActive) \
		and bool(rein.MechdusaFormationActive) and bool(spaz.MechdusaFormationActive) \
		and bool(destroyer.MechdusaFormationActive) and probes.size() == 2 \
		and int(destroyer.DestroyerHitboxCount) == 101

	# 01: Three-quarter wide formation view showing rotated anchors, Prime roll and
	# the mandibles-down Destroyer head with its trailing body chain.
	var center: Vector3 = (prime_pos + destroyer_pos) * 0.5 + Vector3(0.0, 1.8, -1.5)
	await _set_camera(stage + Vector3(7.0, 3.6, 14.5), center, 56.0)
	await shot("01_mechdusa_formation_bank_tilt")

	# 02: Side close-up separating rolled Skeletron Prime from the inverted Destroyer head.
	var close_mid: Vector3 = (prime_pos + destroyer_pos) * 0.5 + Vector3(0.0, 0.25, -0.6)
	await _set_camera(close_mid + Vector3(6.4, 1.2, 9.0), close_mid, 50.0)
	await shot("02_prime_roll_destroyer_flip_closeup")

	# 03: Retinazer mid transition, spinning around its facing axis (rotation += ai[2]).
	rein.Health.CurrentHealth = int(float(rein.Health.MaxHealth) * 0.35)
	rein.set_physics_process(true)
	for _i in range(12):
		await physics_frame
		if bool(rein.RetinazerInTransition):
			break
	for _i in range(80):
		if float(rein.RetinazerTransitionSpin) >= 2.2:
			break
		await physics_frame
	rein.set_physics_process(false)
	await process_frame
	await process_frame
	var rein_spin: float = float(rein.RetinazerTransitionSpin)
	var rein_model: Node3D = rein.get_node_or_null("Model/Model3D")
	var spin_ok: bool = bool(rein.RetinazerInTransition) and rein_spin >= 2.0 \
		and rein_model != null and absf(float(rein_model.rotation.z) - (-rein_spin)) < 0.02
	var rein_pos_now: Vector3 = rein.global_position
	await _set_camera(rein_pos_now + Vector3(1.5, 1.0, 7.6), rein_pos_now + Vector3(0.0, 0.0, 0.0), 50.0)
	await shot("03_retinazer_transition_spin")

	var ok: bool = prime_ok and destroyer_ok and formation_ok and spin_ok
	print("Mechdusa rotation showcase complete: ok=%s prime=%s destroyer=%s formation=%s spin=%s roll=%.4f target=%.4f angle=%.4f theta=%.4f rein_spin=%.4f probes=%d" % [
		str(ok), str(prime_ok), str(destroyer_ok), str(formation_ok), str(spin_ok),
		prime_roll, roll_target, angle, destroyer_theta, rein_spin, probes.size()])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
