extends SceneTree

# Rendered Vulkan showcase for COM-20B Pirate Invasion:
# 01: authentic vanilla item icons for Pirate Map, weapons, accessories, vanity,
#     golden furniture, Flying Dutchman Trophy/Relic and The Black Spot.
# 02: Pirate Invasion HUD ("Pirate Invasion" + Extra_11 + Cleared 67%) with Flying Dutchman
#     (NPC_491 hull + 4 NPC_492 cannon ports + Extra_40..45 flags/sails), Projectile_240
#     cannonballs, Pirate enemies 212/213/214/215/216/252 and their 82/180/240 shots.
# 03: Flying Dutchman close-up with cannonball volley, Pirate Captain 216 heavy cannonball,
#     Pirate's Curse 662 (translucent ghost), Parrot 252 and Dead Cells Barrel Launcher.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var events
var cam: Camera3D
var stage: Vector3

const ICON_ROWS := [
	[1315, 905, 855, 854, 2584, 3033, 672, 5460, 4471, 4792],
	[3359, 4940, 1277, 1278, 1279, 1280, 3263, 3264, 3265, 1704],
	[1705, 1710, 1716, 1720, 2379, 2389, 2405, 2843, 3885, 2663],
	[3910, 2238, 2133, 2137, 2143, 2147, 2151, 2155, 3904],
]

const HOTBAR_ITEMS := [
	"Cutlass", "CoinGun", "PirateStaff", "DeadCellsBarrelLauncher", "PirateMap",
	"LuckyCoin", "DiscountCard", "GoldRing", "PirateMinecart", "PirateShipMountItem",
]

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.45).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func build_icon_grid() -> CanvasLayer:
	var layer := CanvasLayer.new()
	layer.layer = 20
	var dim := ColorRect.new()
	dim.color = Color(0.03, 0.045, 0.075, 0.94)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(dim)
	var center := CenterContainer.new()
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(center)
	var panel := PanelContainer.new()
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.08, 0.11, 0.15, 0.97)
	style.border_color = Color(0.95, 0.78, 0.42, 0.95)
	style.set_border_width_all(3)
	style.set_corner_radius_all(6)
	style.content_margin_left = 20
	style.content_margin_right = 20
	style.content_margin_top = 16
	style.content_margin_bottom = 16
	panel.add_theme_stylebox_override("panel", style)
	center.add_child(panel)
	var rows := VBoxContainer.new()
	rows.add_theme_constant_override("separation", 8)
	panel.add_child(rows)
	for row_ids in ICON_ROWS:
		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 8)
		for vanilla_id in row_ids:
			var icon := TextureRect.new()
			icon.texture = load("res://resources/images/Item_%d.png" % int(vanilla_id))
			icon.custom_minimum_size = Vector2(58, 58)
			icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
			icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
			icon.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
			row.add_child(icon)
		rows.add_child(row)
	return layer

func setup_world() -> Vector3:
	if cam != null and is_instance_valid(cam):
		cam.queue_free()
	if world != null and is_instance_valid(world):
		world.queue_free()
		await create_timer(0.25).timeout
	var scene = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene)
	current_scene = scene
	world = scene
	events = scene.WorldEvents
	events.AutoWeatherEnabled = false
	events.set_process(false)
	player = scene.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.PlayerModel.visible = false
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	if events.IsBloodMoon:
		events.EndBloodMoon()
	events.SetRain(false)
	stage = player.global_position + Vector3(0.0, 18.0, -10.0)
	player.global_position = stage + Vector3(0.0, -2.5, 7.0)
	player.ClearMainInventory()
	for item_id in HOTBAR_ITEMS:
		player.GiveItem(item_id, 1)
	await process_frame
	cam = Camera3D.new()
	cam.fov = 58.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	return stage

func fit_camera_z(base_z: float) -> float:
	var viewport_size: Vector2 = root.size
	var aspect := viewport_size.x / maxf(viewport_size.y, 1.0)
	return base_z * maxf(1.0, 1.70 / aspect)

func freeze_group(group: String) -> void:
	for node in get_nodes_in_group(group):
		if is_instance_valid(node):
			node.set_physics_process(false)

func place_screen_norm(node: Node3D, nx: float, ny: float, depth: float) -> void:
	if node == null or not is_instance_valid(node):
		return
	var aspect: float = root.size.x / maxf(root.size.y, 1.0)
	var half_h: float = depth * tan(deg_to_rad(cam.fov * 0.5))
	var half_w: float = half_h * aspect
	var center: Vector3 = cam.global_position - cam.global_basis.z * depth
	node.global_position = center + cam.global_basis.x * (nx * half_w) + cam.global_basis.y * (ny * half_h)

func spawn_enemy(npc_id: int, pos: Vector3) -> Node3D:
	var enemy = events.SpawnPirateEnemyForTest(npc_id, pos)
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.global_position = pos
	return enemy

func collect_projectile(sprite_name: String) -> Array:
	var out: Array = []
	for node in get_nodes_in_group("pirate_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == sprite_name:
			out.append(node)
	return out

func prepare_pirate_event(points_killed: int) -> void:
	events.StartPirateInvasion()
	events.set_process(false)
	for _i in range(points_killed):
		events.NotifyPirateEnemyKilled(212)
	await process_frame

func run() -> void:
	# 1. Vanilla item icons grid (39 drops + Pirate Map).
	await setup_world()
	var grid := build_icon_grid()
	root.add_child(grid)
	await shot("01_pirate_items")
	grid.queue_free()
	await process_frame

	# 2. Pirate Invasion HUD + Flying Dutchman with cannons firing + pirate lineup.
	await setup_world()
	prepare_pirate_event(121)
	var ship = events.SpawnPirateShipForTest(stage + Vector3(-1.5, 4.8, -10.0))
	await physics_frame
	if ship != null:
		ship.set_physics_process(false)
		ship.ForcePirateShipAttack("Cannonball")
		await physics_frame
		ship.set_physics_process(false)
	freeze_group("pirate_ship_cannon")
	freeze_group("pirate_projectile")
	var deckhand = spawn_enemy(212, stage + Vector3(5.4, 0.9, 4.2))
	var corsair = spawn_enemy(213, stage + Vector3(3.7, 0.9, 4.0))
	var deadeye = spawn_enemy(214, stage + Vector3(1.9, 0.9, 4.8))
	var crossbower = spawn_enemy(215, stage + Vector3(0.1, 0.9, 4.4))
	var captain = spawn_enemy(216, stage + Vector3(-2.0, 0.9, 4.0))
	var parrot_a = spawn_enemy(252, stage + Vector3(4.9, 4.2, 2.2))
	var parrot_b = spawn_enemy(252, stage + Vector3(-3.8, 4.6, 2.0))
	var corsair_b = spawn_enemy(213, stage + Vector3(-4.2, 0.9, 4.2))
	player.SelectItemById("Cutlass")
	cam.fov = 58.0
	cam.global_position = stage + Vector3(0.0, 10.5, fit_camera_z(-29.5))
	cam.look_at(stage + Vector3(0.0, 8.6, -4.0), Vector3.UP)
	await process_frame
	place_screen_norm(deckhand, -0.74, -0.72, 15.0)
	place_screen_norm(corsair, -0.45, -0.70, 15.0)
	place_screen_norm(deadeye, -0.16, -0.71, 15.0)
	place_screen_norm(crossbower, 0.14, -0.70, 15.0)
	place_screen_norm(captain, 0.44, -0.72, 15.0)
	place_screen_norm(corsair_b, 0.74, -0.70, 15.0)
	place_screen_norm(parrot_a, -0.78, -0.30, 15.0)
	place_screen_norm(parrot_b, 0.76, -0.27, 15.0)
	var wide_cannonballs := collect_projectile("Projectile_240")
	var wide_x := [-0.52, -0.18, 0.18, 0.52]
	var wide_y := [-0.14, -0.27, -0.27, -0.14]
	for i in range(mini(wide_cannonballs.size(), wide_x.size())):
		place_screen_norm(wide_cannonballs[i], wide_x[i], wide_y[i], 19.0)
	if deadeye != null:
		deadeye.ForceAttackNowForTest()
	if crossbower != null:
		crossbower.ForceAttackNowForTest()
	if captain != null:
		captain.ForceHeavyAttackNowForTest()
	await physics_frame
	freeze_group("pirate_enemy")
	freeze_group("pirate_projectile")
	var bullet := collect_projectile("Projectile_180")
	if bullet.size() > 0:
		place_screen_norm(bullet[0], 0.03, -0.60, 15.0)
	var arrow := collect_projectile("Projectile_82")
	if arrow.size() > 0:
		place_screen_norm(arrow[0], 0.28, -0.58, 15.0)
	var all_balls := collect_projectile("Projectile_240")
	if all_balls.size() > 4:
		place_screen_norm(all_balls[4], 0.58, -0.58, 15.0)
	for _i in range(14):
		await process_frame
	await shot("02_pirate_invasion_dutchman")

	# 3. Close-up: Dutchman cannon volley, Captain & Pirate's Curse ghost, Parrot.
	await setup_world()
	prepare_pirate_event(121)
	var close_ship = events.SpawnPirateShipForTest(stage + Vector3(-1.0, 3.4, -8.0))
	await physics_frame
	if close_ship != null:
		close_ship.set_physics_process(false)
		close_ship.ForcePirateShipAttack("Cannonball")
		await physics_frame
		close_ship.set_physics_process(false)
	freeze_group("pirate_ship_cannon")
	freeze_group("pirate_projectile")
	var cap2 = spawn_enemy(216, stage + Vector3(-3.4, 0.9, 4.4))
	var deadeye2 = spawn_enemy(214, stage + Vector3(0.6, 0.9, 4.2))
	var cross2 = spawn_enemy(215, stage + Vector3(3.6, 0.9, 4.0))
	var ghost = spawn_enemy(662, stage + Vector3(4.7, 4.4, 0.8))
	var parrot = spawn_enemy(252, stage + Vector3(-5.2, 4.6, 0.6))
	var mate = spawn_enemy(212, stage + Vector3(-1.2, 0.9, 4.8))
	var corsair3 = spawn_enemy(213, stage + Vector3(4.4, 0.9, 4.6))
	player.SelectItemById("DeadCellsBarrelLauncher")
	cam.fov = 58.0
	cam.global_position = stage + Vector3(0.0, 5.6, fit_camera_z(-23.0))
	cam.look_at(stage + Vector3(0.0, 4.2, -1.5), Vector3.UP)
	await process_frame
	place_screen_norm(mate, -0.68, -0.58, 9.2)
	place_screen_norm(deadeye2, -0.36, -0.58, 9.2)
	place_screen_norm(cap2, -0.02, -0.60, 9.2)
	place_screen_norm(cross2, 0.32, -0.58, 9.2)
	place_screen_norm(corsair3, 0.66, -0.58, 9.2)
	place_screen_norm(ghost, 0.56, -0.02, 10.5)
	place_screen_norm(parrot, -0.64, 0.06, 10.5)
	var cannonballs := collect_projectile("Projectile_240")
	var fan_x := [-0.52, -0.18, 0.18, 0.52]
	var fan_y := [-0.10, -0.23, -0.23, -0.10]
	for i in range(mini(cannonballs.size(), fan_x.size())):
		place_screen_norm(cannonballs[i], fan_x[i], fan_y[i], 13.5)
	if cap2 != null:
		cap2.ForceAttackNowForTest()
		cap2.ForceHeavyAttackNowForTest()
	if deadeye2 != null:
		deadeye2.ForceAttackNowForTest()
	if cross2 != null:
		cross2.ForceAttackNowForTest()
	await physics_frame
	freeze_group("pirate_enemy")
	freeze_group("pirate_projectile")
	var bullet3 := collect_projectile("Projectile_180")
	if bullet3.size() > 0:
		place_screen_norm(bullet3[0], -0.22, -0.44, 9.2)
	var arrow3 := collect_projectile("Projectile_82")
	if arrow3.size() > 0:
		place_screen_norm(arrow3[0], 0.46, -0.43, 9.2)
	var heavy3 := collect_projectile("Projectile_240")
	if heavy3.size() > 4:
		place_screen_norm(heavy3[4], -0.18, -0.42, 9.2)
	for _i in range(14):
		await process_frame
	await shot("03_dutchman_cannons_captain_curse")

	print("Pirate Invasion showcase complete.")
	if world != null and is_instance_valid(world):
		world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
