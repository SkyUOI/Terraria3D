extends SceneTree

# Rendered Vulkan showcase for BOSS-MECHDUSA-EYE-TRANSITION-PROJECTILE-REFLECTION:
# 01: Live Get Fixed Boi Mechdusa formation with Retinazer in its phase-transition
#     spin; three friendly player projectiles (magic Projectile_700, gun Projectile_968,
#     arrow Projectile_1) were reflected into hostile BossHazardProjectile instances
#     with the vanilla Item_150 sound + dust-31 burst.
# 02: Closer framing of the reflecting eye and the three redirected hostile hazards.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D

func _initialize() -> void:
	call_deferred("run")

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

func _find_hazard(sprite_name: String) -> Node:
	for node in get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.get("SpriteName")) == sprite_name:
			return node
	return null

func _spawn_magic(owner: Node, pos: Vector3, damage: int, velocity: Vector3) -> Node:
	var p = load("res://src/items/MagicProjectile.cs").new()
	p.name = "ShowcaseReflectMagic"
	p.OwnerPlayer = owner
	p.Damage = damage
	p.Velocity = velocity
	p.BoltColor = Color(0.42, 0.80, 1.0)
	p.Kind = 2 # Magic
	p.PierceRemaining = 1
	p.SpriteName = "Projectile_700"
	p.SpriteFrames = 4
	p.SpritePixelWorldSize = 0.03125
	p.SpriteFps = 12.0
	p.LifeSeconds = 4.0
	p.CollisionRadius = 0.55
	world.add_child(p)
	p.global_position = pos
	return p

func _spawn_gun(owner: Node, pos: Vector3, damage: int, velocity: Vector3) -> Node:
	var p = load("res://src/items/GunProjectile.cs").new()
	p.name = "ShowcaseReflectGun"
	p.OwnerPlayer = owner
	p.Damage = damage
	p.Velocity = velocity
	p.Kind = 1 # Ranged
	p.PierceRemaining = 1
	p.BoltColor = Color(1.0, 0.86, 0.35)
	p.SpriteName = "Projectile_968"
	p.SpriteFrames = 24
	p.SpritePixelWorldSize = 0.03125
	p.SpriteFps = 30.0
	p.LifeSeconds = 4.0
	world.add_child(p)
	p.global_position = pos
	return p

func _spawn_arrow(owner: Node, pos: Vector3, damage: int, velocity: Vector3) -> Node:
	var p = load("res://src/items/ArrowProjectile.cs").new()
	p.name = "ShowcaseReflectArrow"
	p.OwnerPlayer = owner
	p.Damage = damage
	p.Velocity = velocity
	p.Gravity = 12.0
	world.add_child(p)
	p.global_position = pos
	return p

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
		print("Mechdusa reflection showcase failed: missing summoned bosses")
		world.queue_free()
		await create_timer(0.3).timeout
		quit(1)
		return

	# Freeze all participants, stage a readable above-canopy formation, then resume
	# only Retinazer for its 200-tick phase-transition spin.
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
	var base: Vector3 = player.global_position + Vector3(0.0, 12.0, 0.0)
	prime.TeleportWithParts(base + Vector3(-5.8, 2.0, -4.2))
	spaz.TeleportWithParts(base + Vector3(5.6, 1.4, -4.0))
	rein.TeleportWithParts(base + Vector3(0.0, 0.8, 0.0))
	destroyer.global_position = base + Vector3(0.0, -4.0, -3.6)
	destroyer.ResetDestroyerTrail()
	await physics_frame
	destroyer.set_physics_process(false)
	var probes: Array = []
	for part in get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and not part.is_queued_for_deletion() \
				and str(part.PartKind) == "Probe":
			probes.append(part)
	for i in probes.size():
		probes[i].global_position = base + Vector3(-3.8 + i * 7.6, -2.6, -3.8)

	rein.set_physics_process(true)
	rein.Health.CurrentHealth = int(float(rein.Health.MaxHealth) * 0.35)
	for _i in range(12):
		await physics_frame
		if bool(rein.RetinazerInTransition):
			break
	var transition_ok: bool = bool(rein.RetinazerInTransition) \
		and bool(rein.ReflectsPlayerProjectiles)

	var rpos: Vector3 = rein.global_position
	var magic_velocity := Vector3(2.0, 1.0, -1.5)
	var gun_velocity := Vector3(-2.2, 0.8, -1.0)
	var arrow_velocity := Vector3(1.6, 1.6, -1.2)
	var magic = _spawn_magic(player, rpos + Vector3(-1.2, 0.9, 1.4), 80, magic_velocity)
	var gun = _spawn_gun(player, rpos + Vector3(1.2, 0.2, 1.4), 120, gun_velocity)
	var arrow = _spawn_arrow(player, rpos + Vector3(0.0, -1.1, 1.4), 36, arrow_velocity)
	var sources_freed := false
	var hazards_frozen := false
	for _i in range(20):
		await physics_frame
		if int(rein.ReflectedPlayerProjectiles) >= 3 and not hazards_frozen:
			# Freeze reflected hazards/dust immediately so a slow first Vulkan frame or
			# shader compile cannot age short-lived projectiles before screenshots.
			for node in get_nodes_in_group("boss_projectile"):
				if is_instance_valid(node):
					node.set_physics_process(false)
			for dust in get_nodes_in_group("mechdusa_reflect_dust"):
				if is_instance_valid(dust):
					dust.set_process(false)
			hazards_frozen = true
		if not is_instance_valid(magic) and not is_instance_valid(gun) \
				and not is_instance_valid(arrow) \
				and int(rein.ReflectedPlayerProjectiles) >= 3:
			sources_freed = true
			break
	await process_frame

	var hmagic := _find_hazard("Projectile_700")
	var hgun := _find_hazard("Projectile_968")
	var harrow := _find_hazard("Projectile_1")
	var dust_bursts := 0
	var dust_ok := false
	for dust in get_nodes_in_group("mechdusa_reflect_dust"):
		if is_instance_valid(dust):
			dust_bursts += 1
			dust.set_process(false)
			if int(dust.DustId) == 31 and int(dust.PuffCount) == 3:
				dust_ok = true
	rein.set_physics_process(false)

	var hazard_damages_ok: bool = hmagic != null and hgun != null and harrow != null \
		and int(hmagic.Damage) == 20 and int(hgun.Damage) == 30 and int(harrow.Damage) == 9
	var hazard_sprites_ok: bool = hmagic != null and str(hmagic.SpriteName) == "Projectile_700" \
		and int(hmagic.SpriteFrames) == 4 \
		and hgun != null and str(hgun.SpriteName) == "Projectile_968" \
		and int(hgun.SpriteFrames) == 24 \
		and harrow != null and str(harrow.SpriteName) == "Projectile_1" \
		and int(harrow.SpriteFrames) == 2 and absf(float(harrow.ArcGravity) - 12.0) < 0.01
	var hazard_speed_ok: bool = hmagic != null and hgun != null and harrow != null \
		and absf(float(hmagic.Velocity.length()) - magic_velocity.length()) < 0.3 \
		and absf(float(hgun.Velocity.length()) - gun_velocity.length()) < 0.3 \
		and absf(float(harrow.Velocity.length()) - arrow_velocity.length()) < 0.5
	var sound_ok: bool = str(world.SoundManagerNode.LastSpatialSound) == "Item_150"
	var reflected_ok: bool = transition_ok and sources_freed \
		and int(rein.ReflectedPlayerProjectiles) == 3 \
		and hazard_damages_ok and hazard_sprites_ok and hazard_speed_ok \
		and dust_ok and sound_ok

	# Bright staged lighting matches the other Mechdusa showcases (bosses remain frozen).
	world.DayCycleNode.SetMinutes(600.0)
	await process_frame
	await process_frame

	cam = Camera3D.new()
	cam.name = "MechdusaReflectionShowcaseCamera"
	cam.fov = 58.0
	cam.near = 0.05
	root.add_child(cam)
	cam.global_position = base + Vector3(1.0, 4.6, 11.2)
	cam.look_at(base + Vector3(0.0, -0.2, -1.2), Vector3.UP)
	cam.fov = 58.0
	cam.current = true
	for _i in range(4):
		await process_frame
	await shot("01_mechdusa_reflection_live")

	# Closer three-quarter view of Retinazer + the three redirected hostile hazards.
	cam.global_position = rpos + Vector3(1.3, 0.8, 5.4)
	cam.look_at(rpos + Vector3(0.0, 0.1, 0.7), Vector3.UP)
	cam.fov = 50.0
	for _i in range(3):
		await process_frame
	await shot("02_mechdusa_reflection_closeup")

	print("Mechdusa reflection showcase complete: ok=%s transition=%s freed=%s reflected=%d dust=%d/%s sound=%s damages=%s sprites=%s speed=%s hazards=[%s,%s,%s]" % [
		str(reflected_ok), str(transition_ok), str(sources_freed),
		int(rein.ReflectedPlayerProjectiles), dust_bursts, str(dust_ok), str(sound_ok),
		str(hazard_damages_ok), str(hazard_sprites_ok), str(hazard_speed_ok),
		str(hmagic), str(hgun), str(harrow)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if reflected_ok else 1)
