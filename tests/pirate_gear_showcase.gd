extends SceneTree

# Rendered Vulkan showcase for COM-20D Pirate gear:
# 01: Coin Gun firing authentic Projectile_158/159/160/161 coin shots at a Pirate
#     Deckhand, with all three Pirate Staff minion variants (Projectile_393/394/395).
# 02: The Black Spot mount (Extra_166 10-frame Pirate Ship mount sheet) in third person.
# 03: Dead Cells Barrel Launcher Projectile_1023 mid-flight + frozen explosion burst
#     (bouncing barrel 1.33x damage) with Pirate Captain/Deckhand and three pirate minions.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var stage := Vector3.ZERO

const HOTBAR_ITEMS := [
	"CoinGun", "PirateStaff", "Cutlass", "DeadCellsBarrelLauncher", "PirateShipMountItem",
	"LuckyCoin", "DiscountCard", "GoldRing", "PirateMap",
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

func setup_world(minutes: float = 600.0, show_model: bool = false) -> void:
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
	ui = scene.get_node("MainGameUI")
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
	player.SetThirdPersonView(show_model)
	player.PlayerModel.visible = show_model
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(minutes)
	scene.WorldEvents.AutoWeatherEnabled = false
	scene.WorldEvents.set_process(false)
	scene.WorldEvents.SetRain(false)
	stage = player.global_position + Vector3(0.0, 18.0, -10.0)
	player.global_position = stage + Vector3(0.0, -2.5, 7.0)
	player.ClearMainInventory()
	for item_id in HOTBAR_ITEMS:
		player.GiveItem(str(item_id), 1)
	await process_frame
	cam = Camera3D.new()
	cam.fov = 58.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.0, 2.2, 11.5)
	cam.look_at(stage + Vector3(0.0, 0.9, 0.0), Vector3.UP)
	await process_frame

func fit_camera_z(base_z: float) -> float:
	var viewport_size: Vector2 = root.size
	var aspect := viewport_size.x / maxf(viewport_size.y, 1.0)
	return base_z * maxf(1.0, 1.70 / aspect)

func place_screen_norm(node: Node3D, nx: float, ny: float, depth: float) -> void:
	if node == null or not is_instance_valid(node):
		return
	var aspect: float = root.size.x / maxf(root.size.y, 1.0)
	var half_h: float = depth * tan(deg_to_rad(cam.fov * 0.5))
	var half_w: float = half_h * aspect
	var center: Vector3 = cam.global_position - cam.global_basis.z * depth
	node.global_position = center + cam.global_basis.x * (nx * half_w) + cam.global_basis.y * (ny * half_h)

func _newest_named(group: String, node_name: String, already: Array) -> Node:
	for node in get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.name) == node_name and not already.has(node):
			return node
	return null

func clear_combat_groups() -> void:
	for group in ["enemy", "summon_minion", "ranged_projectile", "dead_cells_barrel", "dropped_item"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await process_frame
	await physics_frame

func place_hotbar_selected(item_id: String) -> void:
	player.SelectItemById(item_id)
	ui.RefreshAllHud()
	await process_frame

func run() -> void:
	# 01. Coin Gun (Projectile_158/159/160/161) + Pirate Staff minions (393/394/395).
	await setup_world(600.0, false)
	await clear_combat_groups()
	var coin_shots: Array = []
	var coin_values := [1, 100, 10000, 1000000]
	for value in coin_values:
		var before_shots: Array = get_nodes_in_group("ranged_projectile").duplicate()
		player.SetCoinPurseCopper(int(value))
		player.SelectItemById("CoinGun")
		player.UseSelectedItem()
		await process_frame
		for node in get_nodes_in_group("ranged_projectile"):
			if is_instance_valid(node) and not before_shots.has(node) and not coin_shots.has(node):
				coin_shots.append(node)
				node.set_physics_process(false)
	print("Coin shots staged: %d" % coin_shots.size())
	var coin_spots := [
		[-0.18, 0.24, 5.8], [0.02, 0.13, 5.6], [0.22, 0.05, 5.7], [0.40, -0.04, 5.5],
	]
	for i in range(coin_shots.size()):
		var spot = coin_spots[min(i, coin_spots.size() - 1)]
		place_screen_norm(coin_shots[i], float(spot[0]), float(spot[1]), float(spot[2]))

	var minions: Array = []
	player.SelectItemById("PirateStaff")
	for _i in range(3):
		player.UseSelectedItem()
		await process_frame
		for node in get_nodes_in_group("summon_minion"):
			if is_instance_valid(node) and not minions.has(node):
				minions.append(node)
				node.set_physics_process(false)
	var minion_spots := [
		[-0.68, -0.38, 7.2], [-0.42, -0.32, 6.8], [-0.14, -0.40, 7.5],
	]
	for i in range(minions.size()):
		var spot = minion_spots[min(i, minion_spots.size() - 1)]
		place_screen_norm(minions[i], float(spot[0]), float(spot[1]), float(spot[2]))

	var deckhand = world.WorldEvents.SpawnPirateEnemyForTest(212, stage + Vector3(4.0, 0.0, 0.0))
	if deckhand != null:
		deckhand.set_physics_process(false)
		place_screen_norm(deckhand, 0.64, -0.18, 7.3)
	place_hotbar_selected("CoinGun")
	cam.fov = 58.0
	cam.global_position = stage + Vector3(0.0, 2.2, 11.5)
	cam.look_at(stage + Vector3(0.0, 0.9, 0.0), Vector3.UP)
	# Re-place once more after final camera pose to keep the staging exact.
	for i in range(coin_shots.size()):
		var spot = coin_spots[min(i, coin_spots.size() - 1)]
		place_screen_norm(coin_shots[i], float(spot[0]), float(spot[1]), float(spot[2]))
	for i in range(minions.size()):
		var spot = minion_spots[min(i, minion_spots.size() - 1)]
		place_screen_norm(minions[i], float(spot[0]), float(spot[1]), float(spot[2]))
	if deckhand != null:
		place_screen_norm(deckhand, 0.64, -0.18, 7.3)
	await shot("01_coin_gun_and_pirate_minions")

	# 02. The Black Spot mount: vanilla Extra_166 10-frame Pirate Ship sheet, third person.
	await setup_world(600.0, true)
	await clear_combat_groups()
	player.global_position = stage
	player.SetThirdPersonView(true)
	player.PlayerModel.visible = true
	player.SelectItemById("PirateShipMountItem")
	player.UseSelectedItem()
	await physics_frame
	await physics_frame
	player.SelectItemById("PirateShipMountItem")
	ui.RefreshAllHud()
	cam.fov = 56.0
	cam.global_position = stage + Vector3(3.8, 1.45, 6.2)
	cam.look_at(stage + Vector3(0.0, 0.35, 0.0), Vector3.UP)
	# Keep the mount sprite billboard aligned while staging.
	var mount_sprite = player.SpecialEquip.get_node_or_null("PirateShipMount")
	for _i in range(12):
		await process_frame
		if mount_sprite != null:
			mount_sprite.visible = bool(player.SpecialEquip.PirateShipMountVisible)
	await shot("02_black_spot_mount")

	# 03. Dead Cells Barrel Launcher Projectile_1023 explosion with pirate minions/captain.
	await setup_world(600.0, false)
	await clear_combat_groups()
	player.SetCoinPurseCopper(0)
	var minions3: Array = []
	player.SelectItemById("PirateStaff")
	for _i in range(3):
		player.UseSelectedItem()
		await process_frame
		for node in get_nodes_in_group("summon_minion"):
			if is_instance_valid(node) and not minions3.has(node):
				minions3.append(node)
				node.set_physics_process(false)
	var minion3_spots := [
		[-0.70, -0.36, 7.0], [-0.44, -0.28, 7.4], [-0.18, -0.38, 6.8],
	]
	for i in range(minions3.size()):
		var spot = minion3_spots[min(i, minion3_spots.size() - 1)]
		place_screen_norm(minions3[i], float(spot[0]), float(spot[1]), float(spot[2]))

	var captain = world.WorldEvents.SpawnPirateEnemyForTest(216, stage + Vector3(2.0, 0.0, 0.0))
	var deckhand3 = world.WorldEvents.SpawnPirateEnemyForTest(212, stage + Vector3(4.0, 0.0, 0.0))
	if captain != null:
		captain.set_physics_process(false)
		place_screen_norm(captain, 0.24, -0.10, 7.6)
	if deckhand3 != null:
		deckhand3.set_physics_process(false)
		place_screen_norm(deckhand3, 0.62, -0.17, 7.2)

	# Mid-flight barrel and frozen bouncing-explosion barrel burst.
	player.SelectItemById("DeadCellsBarrelLauncher")
	player.UseSelectedItem()
	await process_frame
	var flying_barrel = _newest_named("dead_cells_barrel", "BarrelLauncherShot", [])
	if flying_barrel != null:
		flying_barrel.set_physics_process(false)
		place_screen_norm(flying_barrel, 0.05, 0.25, 4.8)

	var exploding = load("res://src/items/BarrelProjectile.cs").new()
	exploding.OwnerPlayer = player
	exploding.Damage = 100
	exploding.Knockback = 8.0
	world.add_child(exploding)
	exploding.global_position = stage + Vector3(1.0, 1.0, 0.0)
	exploding.Detonate()
	exploding.set_physics_process(false)
	place_screen_norm(exploding, 0.40, -0.05, 7.0)
	var burst = exploding.get_node_or_null("BarrelExplosionBurst")
	if burst != null:
		burst.scale = Vector3.ONE * 0.62
	place_hotbar_selected("DeadCellsBarrelLauncher")
	# Final camera pose and placements.
	cam.fov = 58.0
	cam.global_position = stage + Vector3(0.0, 2.2, 11.5)
	cam.look_at(stage + Vector3(0.0, 0.9, 0.0), Vector3.UP)
	for i in range(minions3.size()):
		var spot = minion3_spots[min(i, minion3_spots.size() - 1)]
		place_screen_norm(minions3[i], float(spot[0]), float(spot[1]), float(spot[2]))
	if captain != null:
		place_screen_norm(captain, 0.24, -0.10, 7.6)
	if deckhand3 != null:
		place_screen_norm(deckhand3, 0.62, -0.17, 7.2)
	if flying_barrel != null:
		place_screen_norm(flying_barrel, 0.05, 0.25, 4.8)
	place_screen_norm(exploding, 0.40, -0.05, 7.0)
	await shot("03_barrel_launcher_explosion")

	print("Pirate gear showcase complete.")
	if world != null and is_instance_valid(world):
		world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
