extends SceneTree

# Regression for the Moon Lord multi-part fight (vanilla 1.4.8.5 NPC 396 Head /
# 397 Hands / 398 Core / 400 True Eyes): Classic & Expert stats, combined boss bar
# health, core immunity until head+hands fall, downed part -> True Eye spawning,
# 600-tick death sequence, projectile patterns and loot drop.

var scene: Node
var player: CharacterBody3D
var failed := false
var frames_on_floor := 0
var finishing := false
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("setup")

func setup() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")

func _physics_process(_delta):
	if finishing or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finishing = true
			call_deferred("run_checks")
	elif Time.get_ticks_msec() - start_ms > 30000:
		fail("Timed out waiting for player settle.")
	return false

func check(ok: bool, message: String) -> void:
	if not ok:
		failed = true
		push_error("MOON_LORD_FAIL: " + message)

func fail(reason: String) -> void:
	push_error("MOON_LORD_FAIL: " + reason)
	quit(1)

func parts_of(kind: String) -> Array:
	var result := []
	for part in get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and part.PartKind == kind and not part.is_queued_for_deletion():
			result.append(part)
	return result

func dropped_count(item_id: String) -> int:
	var count := 0
	for d in get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and d.ItemId == item_id:
			count += 1
	return count

func dropped_total(item_id: String) -> int:
	var total := 0
	for d in get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and d.ItemId == item_id:
			total += int(d.Amount)
	return total

func free_boss_stuff() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "dropped_item"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await process_frame
	await physics_frame
	await physics_frame

func run_checks() -> void:
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
		npc.global_position = player.global_position + Vector3(180, 0, 0)
	player.Health = 100000
	player.set_physics_process(false)
	scene.SetWorldDifficulty("Classic")
	await process_frame

	var ml = scene.SpawnManager.SpawnBossNearPlayer("MoonLord")
	check(ml != null, "Moon Lord summon failed")
	await physics_frame
	await physics_frame
	await process_frame
	if ml == null:
		await finish()
		return

	# 1. Vanilla 1.4.8.5 Classic core stats and multi-part spawn structure.
	check(ml.Health.MaxHealth == 50000, "Classic Moon Lord Core HP should be 50000, got %d" % ml.Health.MaxHealth)
	check(ml.Health.Defense == 70, "Core defense should be 70, got %d" % ml.Health.Defense)
	check(ml.ContactDamage == 0, "Core contact damage should be 0, got %d" % ml.ContactDamage)
	check(ml.DamageImmune, "Core should start invulnerable while Head and Hands live")
	check(ml.CurrentPhaseIndex == 0, "Core should start in phase 1")
	check(not ml.HideBossHealthBar, "Core boss bar should be visible during phase 1")

	var head := parts_of("MoonLordHead")
	var hand_l := parts_of("MoonLordHandLeft")
	var hand_r := parts_of("MoonLordHandRight")
	check(head.size() == 1, "Expected 1 Moon Lord Head, found %d" % head.size())
	check(hand_l.size() == 1, "Expected 1 left Hand, found %d" % hand_l.size())
	check(hand_r.size() == 1, "Expected 1 right Hand, found %d" % hand_r.size())
	check(parts_of("MoonLordTrueEye").is_empty(), "True Eyes should not exist before a part is downed")
	if head.size() != 1 or hand_l.size() != 1 or hand_r.size() != 1:
		await finish()
		return
	var hd = head[0]
	var hl = hand_l[0]
	var hr = hand_r[0]
	check(hd.Health.MaxHealth == 45000 and hd.Health.Defense == 50 and hd.ContactDamage == 0,
		"Head stats should be 45000 HP / 50 def / 0 damage")
	check(hl.Health.MaxHealth == 25000 and hl.Health.Defense == 40 and hl.ContactDamage == 0,
		"Left hand stats should be 25000 HP / 40 def / 0 damage")
	check(hr.Health.MaxHealth == 25000 and hr.Health.Defense == 40 and hr.ContactDamage == 0,
		"Right hand stats should be 25000 HP / 40 def / 0 damage")
	check(ml.DisplayHealthMax == 145000 and ml.DisplayHealthCurrent == 145000,
		"Combined boss bar should start at 145000/145000, got %d/%d" % [ml.DisplayHealthCurrent, ml.DisplayHealthMax])

	# 2. Core ignores damage until Head + both Hands are down.
	var core_hp: int = ml.Health.CurrentHealth
	ml.TakeDamage(5000, Vector3.ZERO, 0.0, 0)
	await process_frame
	check(ml.Health.CurrentHealth == core_hp, "Core took damage before Head and Hands fell")

	# 2b. Observe Head and Hand attack cycles while all parts are alive:
	# Hand spinning/redirected spheres (30/40), Head bolts (30), and 0-damage Moon Leech (456).
	var seen_alive := {}
	var seen_sprite_names := {}
	var saw_leech_sprite := false
	var alive_deadline := Time.get_ticks_msec() + 7000
	while Time.get_ticks_msec() < alive_deadline:
		for proj in get_nodes_in_group("boss_projectile"):
			if is_instance_valid(proj):
				seen_alive[int(proj.Damage)] = true
				var sname: String = str(proj.SpriteName)
				if sname != "":
					seen_sprite_names[sname] = true
				if proj.get_node_or_null("LeechSprite") != null:
					saw_leech_sprite = true
		var all_fired: bool = int(hd.ProjectilesFired) > 0 and int(hl.ProjectilesFired) > 0 and int(hr.ProjectilesFired) > 0
		if seen_alive.has(30) and seen_alive.has(40) and seen_alive.has(0) and all_fired:
			break
		await create_timer(0.05).timeout
	check(seen_alive.has(30), "Head/Hand Phantasmal Bolt/Sphere (30 damage) pattern not observed")
	check(seen_alive.has(40), "Hand Phantasmal Sphere (40 damage) pattern not observed: %s" % str(seen_alive.keys()))
	check(seen_alive.has(0), "Head Moon Leech Clot (0 damage projectile 456) pattern not observed: %s" % str(seen_alive.keys()))
	check(seen_sprite_names.has("Projectile_452"), "Phantasmal Eye (452) sprite projectile not observed")
	check(seen_sprite_names.has("Projectile_454"), "Phantasmal Sphere (454) sprite projectile not observed")
	check(seen_sprite_names.has("Projectile_462"), "Phantasmal Bolt (462) sprite projectile not observed")
	check(saw_leech_sprite, "Moon Leech Clot authentic Projectile_456 visual not observed")
	check(int(hd.ProjectilesFired) > 0, "Head did not fire any projectiles")
	check(int(hl.ProjectilesFired) > 0 and int(hr.ProjectilesFired) > 0, "Hands did not fire any projectiles")

	# 3. Head lethal hit -> restored full HP, invulnerable, one True Eye spawned (once).
	hd.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
	await process_frame
	await physics_frame
	check(hd.IsDown, "Head did not enter vanilla downed state at 0 HP")
	check(hd.Health.CurrentHealth == hd.Health.MaxHealth, "Downed Head should restore full life")
	check(hd.DamageImmune, "Downed Head should be invulnerable")
	check(parts_of("MoonLordTrueEye").size() == 1, "Head down should spawn 1 True Eye")
	check(ml.DisplayHealthCurrent == 100000, "Boss bar should drop to 100000 after Head is down, got %d" % ml.DisplayHealthCurrent)
	hd.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
	await process_frame
	check(parts_of("MoonLordTrueEye").size() == 1, "Downed Head spawned an extra True Eye on later hits")

	# 4. One Hand down: still immune, second True Eye, bar drops to 75000.
	hl.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
	await process_frame
	await physics_frame
	check(hl.IsDown and hl.Health.CurrentHealth == hl.Health.MaxHealth, "Left hand downed state invalid")
	check(parts_of("MoonLordTrueEye").size() == 2, "Left hand down should spawn a second True Eye")
	check(ml.DisplayHealthCurrent == 75000, "Boss bar should drop to 75000, got %d" % ml.DisplayHealthCurrent)
	check(ml.CurrentPhaseIndex == 0 and ml.DamageImmune, "Core should stay immune with the right hand alive")

	# 5. Last Hand down: core becomes vulnerable, phase 2, third True Eye, bar 50000.
	hr.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
	await process_frame
	await physics_frame
	check(hr.IsDown and hr.Health.CurrentHealth == hr.Health.MaxHealth, "Right hand downed state invalid")
	var eyes := parts_of("MoonLordTrueEye")
	check(eyes.size() == 3, "Expected 3 True Eyes after all parts down, got %d" % eyes.size())
	check(not ml.DamageImmune, "Core stayed immune after Head and both Hands fell")
	check(ml.CurrentPhaseIndex == 1, "Core should enter phase 2 when exposed, got %d" % ml.CurrentPhaseIndex)
	check(ml.DisplayHealthCurrent == 50000, "Exposed core bar should be 50000, got %d" % ml.DisplayHealthCurrent)

	for eye in eyes:
		check(eye.Health.MaxHealth == 100 and eye.Health.Defense == 0 and eye.ContactDamage == 60,
			"True Eye stats should be 100 HP / 0 def / 60 contact damage")
		check(eye.DamageImmune, "True Eye should be invulnerable")
		var eye_hp: int = eye.Health.CurrentHealth
		eye.TakeDamage(99999, Vector3.ZERO, 0.0, 0)
		await process_frame
		check(eye.Health.CurrentHealth == eye_hp, "True Eye took damage")

	# 6. Core can now be damaged; observe True Eye attack cycles (35/40 damage).
	var exposed_hp: int = ml.Health.CurrentHealth
	ml.TakeDamage(500, Vector3.ZERO, 0.0, 0)
	await process_frame
	check(ml.Health.CurrentHealth < exposed_hp, "Exposed core did not take damage")

	var seen_eye := {}
	var eye_deadline := Time.get_ticks_msec() + 6000
	while Time.get_ticks_msec() < eye_deadline:
		for proj in get_nodes_in_group("boss_projectile"):
			if is_instance_valid(proj):
				seen_eye[int(proj.Damage)] = true
		var eye_fired_now := false
		for eye in eyes:
			if is_instance_valid(eye) and int(eye.ProjectilesFired) > 0:
				eye_fired_now = true
		if seen_eye.has(35) and seen_eye.has(40) and eye_fired_now:
			break
		await create_timer(0.05).timeout
	check(seen_eye.has(35), "True Eye Phantasmal Eye/Bolt (35 damage) pattern not observed: %s" % str(seen_eye.keys()))
	check(seen_eye.has(40), "True Eye Phantasmal Sphere (40 damage) pattern not observed: %s" % str(seen_eye.keys()))
	var eye_fired := false
	for eye in eyes:
		if is_instance_valid(eye) and int(eye.ProjectilesFired) > 0:
			eye_fired = true
	check(eye_fired, "True Eyes did not fire any projectiles")

	# 7. Lethal core damage starts the vanilla 600-tick death sequence.
	# Wait out the 40-tick damage invincibility window opened by the 500 damage probe above.
	await create_timer(0.75).timeout
	ml.TakeDamage(5000000, Vector3.ZERO, 0.0, 0)
	await process_frame
	await physics_frame
	check(ml.MoonLordDeathStarted, "Core lethal damage did not start the death sequence")
	check(ml.HideBossHealthBar, "Boss bar should hide during the Moon Lord death sequence")
	check(ml.Health.CurrentHealth == ml.Health.MaxHealth, "Death sequence should restore full life before finale")
	check(ml.DamageImmune, "Core should be invulnerable during the 600-tick death sequence")

	await create_timer(1.25).timeout
	await process_frame
	await physics_frame
	check(parts_of("MoonLordTrueEye").is_empty(), "True Eyes were not dismissed 60 ticks into the death sequence")
	check(get_nodes_in_group("boss_projectile").is_empty(), "Moon Lord projectiles were not cleared after 60 ticks")

	await create_timer(9.05).timeout
	await process_frame
	await physics_frame
	await process_frame
	check(not is_instance_valid(ml), "Moon Lord core should be removed after 600 ticks (10 s)")
	check(dropped_count("PortalGun") == 1, "Moon Lord Portal Gun drop missing after death sequence")
	var ore := dropped_total("LunarOre")
	check(ore >= 70 and ore <= 90, "Moon Lord Luminite drop should be 70-90, got %d" % ore)
	var weapons := []
	for wid in ["Meowmere", "Terrarian", "StarWrath", "SDMG", "Celeb2", "LastPrism", "LunarFlareBook", "RainbowCrystalStaff", "MoonlordTurretStaff", "MoonLordWhip"]:
		if dropped_count(wid) > 0:
			weapons.append(wid)
	check(weapons.size() == 2 and weapons[0] != weapons[1], "Moon Lord should drop 2 distinct weapons, got %s" % str(weapons))
	check(scene.IsBossDefeated("MoonLord"), "Moon Lord defeat was not persisted")

	# 8. Expert scaling for Core, Head, Hands and combined boss bar total.
	await free_boss_stuff()
	scene.SetWorldDifficulty("Expert")
	var expert = scene.SpawnManager.SpawnBossNearPlayer("MoonLord")
	await physics_frame
	await physics_frame
	await process_frame
	check(expert != null, "Expert Moon Lord summon failed")
	if expert != null:
		check(expert.Health.MaxHealth == 75000, "Expert core HP should be 75000, got %d" % expert.Health.MaxHealth)
		check(expert.DisplayHealthMax == 217500, "Expert combined max HP should be 217500, got %d" % expert.DisplayHealthMax)
		var expert_head := parts_of("MoonLordHead")
		var expert_hands := parts_of("MoonLordHandLeft") + parts_of("MoonLordHandRight")
		check(expert_head.size() == 1 and expert_head[0].Health.MaxHealth == 67500,
			"Expert Head HP should be 67500")
		check(expert_hands.size() == 2 and expert_hands[0].Health.MaxHealth == 37500 and expert_hands[1].Health.MaxHealth == 37500,
			"Expert Hand HP should be 37500 each")

	await free_boss_stuff()
	await finish()

func finish() -> void:
	if not failed:
		print("Moon Lord multi-part stats, True Eyes, patterns and death sequence passed!")
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(1 if failed else 0)
