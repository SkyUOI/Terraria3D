extends SceneTree

# Rendered Vulkan showcase for COM-19B Pumpkin Moon / Frost Moon weapons:
# 01: vanilla item icons for all 14 moon-event weapons, 3 ammo types and Buff_311.
# 02: staged authentic projectiles: candy corn 311, jack-o'-lantern 312, stake 323,
#     homing snowman rocket 338, flame 85, homing bat 316 (4f), pine needle 336,
#     blizzard icicles 337 (5f) and Chain Gun tracer.
# 03: Horseman's Blade 997 + homing 321 pumpkin, Christmas Tree 907 + 335 shards,
#     North Pole 342 + 344 snowflakes, Raven minion + Dark Harvest 916 lightning and
#     Harvest Time buff icon (Buff_311) with ScytheWhip selected.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var pcam: Camera3D
var cam: Camera3D
var stage: Vector3

const ICON_ROWS := [
	[["Item", 1782], ["Item", 1784], ["Item", 1835], ["Item", 1801], ["Item", 1802], ["Item", 4680]],
	[["Item", 1826], ["Item", 1928], ["Item", 1930], ["Item", 1931], ["Item", 1946], ["Item", 1947]],
	[["Item", 1910], ["Item", 1929], ["Item", 1783], ["Item", 1785], ["Item", 1836], ["Buff", 311]],
]

func _initialize() -> void:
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

func build_icon_grid() -> CanvasLayer:
	var layer := CanvasLayer.new()
	layer.layer = 20
	var dim := ColorRect.new()
	dim.color = Color(0.04, 0.055, 0.09, 0.93)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(dim)
	var center := CenterContainer.new()
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(center)
	var panel := PanelContainer.new()
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.09, 0.12, 0.18, 0.97)
	style.border_color = Color(0.4, 0.82, 1.0, 0.95)
	style.set_border_width_all(3)
	style.set_corner_radius_all(6)
	style.content_margin_left = 22
	style.content_margin_right = 22
	style.content_margin_top = 18
	style.content_margin_bottom = 18
	panel.add_theme_stylebox_override("panel", style)
	center.add_child(panel)
	var rows := VBoxContainer.new()
	rows.add_theme_constant_override("separation", 10)
	panel.add_child(rows)
	for row_defs in ICON_ROWS:
		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 10)
		for def in row_defs:
			var icon := TextureRect.new()
			icon.texture = load("res://resources/images/%s_%d.png" % [str(def[0]), int(def[1])])
			icon.custom_minimum_size = Vector2(68, 68)
			icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
			icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
			icon.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
			row.add_child(icon)
		rows.add_child(row)
	return layer

func setup_world() -> void:
	var scene = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene)
	current_scene = scene
	world = scene
	scene.WorldEvents.AutoWeatherEnabled = false
	scene.WorldEvents.set_process(false)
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
	player.ManaMax = 200
	player.Mana = 200
	player.set_physics_process(false)
	player.PlayerModel.visible = false
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(1200.0)
	if scene.WorldEvents.IsBloodMoon:
		scene.WorldEvents.EndBloodMoon()
	scene.WorldEvents.SetRain(false)
	stage = player.global_position + Vector3(0.0, 18.0, -10.0)
	player.global_position = stage + Vector3(0.0, -2.5, 7.0)
	await process_frame
	pcam = root.get_camera_3d()

func fit_camera_z(base_z: float) -> float:
	var viewport_size: Vector2 = root.size
	var aspect := viewport_size.x / maxf(viewport_size.y, 1.0)
	return base_z * maxf(1.0, 1.70 / aspect)

func setup_camera() -> void:
	cam = Camera3D.new()
	cam.fov = 56.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.0, 3.3, fit_camera_z(-14.5))
	cam.look_at(stage + Vector3(0.0, 2.8, -2.0), Vector3.UP)
	await process_frame

func place_screen(node: Node3D, sx: float, sy: float, depth: float = 9.0) -> void:
	var center: Vector3 = cam.global_position - cam.global_basis.z * depth
	node.global_position = center + cam.global_basis.x * sx + cam.global_basis.y * sy

func freeze_nodes(group: String) -> void:
	for node in get_nodes_in_group(group):
		if is_instance_valid(node) and str(node.name) != "ElfMelterFlame":
			node.set_physics_process(false)

func collect_name(group: String, node_name: String) -> Array:
	var out: Array = []
	for node in get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.name) == node_name:
			out.append(node)
	return out

func collect_sprite(group: String, sprite_name: String) -> Array:
	var out: Array = []
	for node in get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == sprite_name:
			out.append(node)
	return out

func wait_for_sprite(group: String, sprite_name: String, max_frames: int = 120) -> Array:
	var deadline: int = Engine.get_physics_frames() + max_frames
	while Engine.get_physics_frames() < deadline:
		var found := collect_sprite(group, sprite_name)
		if found.size() > 0:
			return found
		await physics_frame
	return collect_sprite(group, sprite_name)

func give_weapon(item_id: String, ammo: Array = []) -> void:
	player.ClearMainInventory()
	for entry in ammo:
		player.GiveItem(str(entry[0]), int(entry[1]))
	player.GiveItem(item_id, 1)
	player.Mana = 200

func stage_ranged_magic_items() -> void:
	# Spawn each authentic weapon projectile without advancing physics, then freeze it.
	give_weapon("CandyCornRifle", [["CandyCorn", 5]])
	player.SelectItemById("CandyCornRifle")
	player.UseSelectedItem()
	freeze_nodes("ranged_projectile")

	give_weapon("JackOLanternLauncher", [["ExplosiveJackOLantern", 3]])
	player.SelectItemById("JackOLanternLauncher")
	player.UseSelectedItem()
	freeze_nodes("ranged_projectile")

	give_weapon("StakeLauncher", [["Stake", 2]])
	player.SelectItemById("StakeLauncher")
	player.UseSelectedItem()
	freeze_nodes("ranged_projectile")

	give_weapon("SnowmanCannon", [["RocketI", 2]])
	player.SelectItemById("SnowmanCannon")
	player.UseSelectedItem()
	freeze_nodes("ranged_projectile")

	give_weapon("BatScepter")
	player.SelectItemById("BatScepter")
	player.UseSelectedItem()
	freeze_nodes("magic_projectile")

	give_weapon("Razorpine")
	player.SelectItemById("Razorpine")
	player.UseSelectedItem()
	freeze_nodes("magic_projectile")

	give_weapon("BlizzardStaff")
	player.SelectItemById("BlizzardStaff")
	player.UseSelectedItem()
	freeze_nodes("magic_projectile")

	give_weapon("ChainGun", [["MusketBall", 3]])
	player.SelectItemById("ChainGun")
	player.UseSelectedItem()
	freeze_nodes("ranged_projectile")

	give_weapon("ElfMelter", [["Gel", 3]])
	player.SelectItemById("ElfMelter")
	player.UseSelectedItem()
	freeze_nodes("ranged_projectile")

func stage_melee_dark_harvest() -> Array:
	# Place the player's hotbar for the shot.
	player.ClearMainInventory()
	for item_id in ["ScytheWhip", "TheHorsemansBlade", "ChristmasTreeSword", "NorthPole",
			"RavenStaff", "BatScepter", "Razorpine", "BlizzardStaff", "CandyCornRifle", "StakeLauncher"]:
		player.GiveItem(item_id, 1)
	player.SelectItemById("ScytheWhip")

	var forward: Vector3 = -pcam.global_basis.z.normalized()
	var target_pos: Vector3 = pcam.global_position + forward * 3.8
	var target = world.WorldEvents.SpawnMoonEventEnemyForTest(305, target_pos)
	if target != null:
		target.set_physics_process(false)
		target.global_position = target_pos
		target.Health.MaxHealth = 50000
		target.Health.CurrentHealth = 50000
	for _i in range(3):
		await physics_frame

	# Horseman's Blade 997 -> homing pumpkin 321 on hit.
	player.ClearMainInventory()
	player.GiveItem("TheHorsemansBlade", 1)
	player.SelectItemById("TheHorsemansBlade")
	player.UseSelectedItem()
	await wait_for_sprite("magic_projectile", "Projectile_321", 90)
	freeze_nodes("magic_projectile")

	# Christmas Tree Sword 907 -> periodic ornament shard 335.
	player.ClearMainInventory()
	player.GiveItem("ChristmasTreeSword", 1)
	player.SelectItemById("ChristmasTreeSword")
	player.UseSelectedItem()
	await wait_for_sprite("magic_projectile", "Projectile_335", 60)
	freeze_nodes("magic_projectile")

	# North Pole spear 342 -> snowflake burst 344 on hit.
	player.ClearMainInventory()
	player.GiveItem("NorthPole", 1)
	player.SelectItemById("NorthPole")
	player.UseSelectedItem()
	await wait_for_sprite("magic_projectile", "Projectile_344", 90)
	freeze_nodes("magic_projectile")

	# ScytheWhip tags the target and applies Harvest Time (Buff_311); Raven minion procs 916.
	player.ClearMainInventory()
	player.GiveItem("ScytheWhip", 1)
	player.SelectItemById("ScytheWhip")
	player.UseSelectedItem()
	await physics_frame
	player.ClearMainInventory()
	player.GiveItem("RavenStaff", 1)
	player.SelectItemById("RavenStaff")
	player.UseSelectedItem()
	await process_frame
	var raven: Node3D = null
	for minion in get_nodes_in_group("summon_minion"):
		if is_instance_valid(minion) and str(minion.MinionKind) == "Raven":
			raven = minion
			break
	if raven != null and target != null and is_instance_valid(target):
		raven.global_position = target.global_position + Vector3(0.4, 0.35, 0.0)
	await wait_for_sprite("magic_projectile", "Projectile_916", 60)
	freeze_nodes("magic_projectile")
	if raven != null:
		raven.set_physics_process(false)
	# Populate the matching hotbar; ScytheWhip stays selected for the buff label.
	player.ClearMainInventory()
	for item_id in ["ScytheWhip", "TheHorsemansBlade", "ChristmasTreeSword", "NorthPole",
			"RavenStaff", "BatScepter", "Razorpine", "BlizzardStaff", "CandyCornRifle", "StakeLauncher"]:
		player.GiveItem(item_id, 1)
	player.SelectItemById("ScytheWhip")
	await process_frame
	return [target]

func run() -> void:
	# 1. Vanilla weapon/ammo/buff icons.
	await setup_world()
	var grid := build_icon_grid()
	root.add_child(grid)
	await shot("01_moon_weapon_items")
	grid.queue_free()
	await process_frame

	# 2. Ranged + magic projectiles in flight.
	await stage_ranged_magic_items()
	await setup_camera()
	var candy: Array = collect_name("ranged_projectile", "CandyCornRifleShot")
	var jack: Array = collect_name("ranged_projectile", "JackOLanternLauncherShot")
	var stake: Array = collect_name("ranged_projectile", "StakeLauncherShot")
	var snowman: Array = collect_name("ranged_projectile", "SnowmanCannonShot")
	var chain: Array = collect_name("ranged_projectile", "ChainGunShot")
	var flame: Array = collect_name("ranged_projectile", "ElfMelterFlame")
	var bat: Array = collect_name("magic_projectile", "BatScepterBat")
	var razor: Array = collect_name("magic_projectile", "RazorpineNeedle")
	var icicles: Array = collect_name("magic_projectile", "BlizzardStaffIcicle")
	if candy.size() > 0:
		candy[0].scale = Vector3(1.8, 1.8, 1.8)
		place_screen(candy[0], -4.4, 1.55, 9.0)
	if jack.size() > 0:
		jack[0].scale = Vector3(1.4, 1.4, 1.4)
		place_screen(jack[0], -2.7, 1.85, 9.1)
	if stake.size() > 0:
		stake[0].scale = Vector3(1.5, 1.5, 1.5)
		place_screen(stake[0], -0.9, 1.5, 9.0)
	if snowman.size() > 0:
		snowman[0].scale = Vector3(1.5, 1.5, 1.5)
		place_screen(snowman[0], 0.9, 1.8, 9.1)
	if bat.size() > 0:
		bat[0].scale = Vector3(1.6, 1.6, 1.6)
		place_screen(bat[0], 2.6, 1.6, 9.1)
	if razor.size() > 0:
		razor[0].scale = Vector3(1.5, 1.5, 1.5)
		place_screen(razor[0], 4.0, 1.4, 9.0)
	if chain.size() > 0:
		chain[0].scale = Vector3(1.4, 1.4, 1.4)
		place_screen(chain[0], -4.2, -1.2)
	if flame.size() > 0:
		var f = flame[0]
		f.LifeSeconds = 30.0
		f.Velocity = cam.global_basis.x * 0.0001
		f.set_physics_process(true)
		f.scale = Vector3(0.55, 0.55, 0.55)
		place_screen(f, -1.4, -0.9, 9.4)
	for i in range(icicles.size()):
		var x := 1.5 + float(i) * 0.75
		var y := -0.3 - float(i % 2) * 1.15
		icicles[i].scale = Vector3(1.4, 1.4, 1.4)
		place_screen(icicles[i], x, y, 9.1)
	player.ClearMainInventory()
	for item_id in ["BatScepter", "CandyCornRifle", "JackOLanternLauncher", "StakeLauncher",
			"SnowmanCannon", "ElfMelter", "Razorpine", "BlizzardStaff", "ChainGun", "RavenStaff"]:
		player.GiveItem(item_id, 1)
	player.SelectItemById("BatScepter")
	await shot("02_ranged_magic_projectiles")
	world.queue_free()
	await create_timer(0.3).timeout

	# 3. Melee specials + Raven minion + Dark Harvest buff.
	await setup_world()
	var target_holder: Array = await stage_melee_dark_harvest()
	var target = target_holder[0] if target_holder.size() > 0 else null
	# Kill the staging target now that all on-hit children exist.
	if target != null and is_instance_valid(target):
		target.queue_free()
	await process_frame
	await setup_camera()
	var blades: Array = collect_sprite("magic_projectile", "Projectile_997")
	var pumpkins: Array = collect_sprite("magic_projectile", "Projectile_321")
	var stars: Array = collect_sprite("magic_projectile", "Projectile_907")
	var shards: Array = collect_sprite("magic_projectile", "Projectile_335")
	var spears: Array = collect_sprite("magic_projectile", "Projectile_342")
	var flakes: Array = collect_sprite("magic_projectile", "Projectile_344")
	var lashes: Array = collect_sprite("magic_projectile", "Projectile_916")
	var ravens: Array = collect_name("summon_minion", "Minion_Raven_0")
	if blades.size() > 0:
		blades[0].scale = Vector3(1.5, 1.5, 1.5)
		place_screen(blades[0], -4.1, 1.1, 9.2)
	for i in range(mini(pumpkins.size(), 2)):
		pumpkins[i].scale = Vector3(1.5, 1.5, 1.5)
		place_screen(pumpkins[i], -2.7 + float(i) * 1.25, 1.9 - float(i) * 1.2, 9.1)
	if stars.size() > 0:
		stars[0].scale = Vector3(1.7, 1.7, 1.7)
		place_screen(stars[0], -0.5, 1.7, 9.0)
	for i in range(mini(shards.size(), 3)):
		shards[i].scale = Vector3(1.6, 1.6, 1.6)
		place_screen(shards[i], 0.8 + float(i) * 0.9, 2.25 - float(i) * 1.25, 9.0)
	if spears.size() > 0:
		spears[0].scale = Vector3(1.1, 1.1, 1.1)
		place_screen(spears[0], 2.3, 0.5, 9.2)
	for i in range(mini(flakes.size(), 3)):
		flakes[i].scale = Vector3(1.5, 1.5, 1.5)
		place_screen(flakes[i], 3.35 + float(i) * 0.75, 1.55 - float(i) * 1.05, 9.0)
	if lashes.size() > 0:
		lashes[0].scale = Vector3(1.7, 1.7, 1.7)
		place_screen(lashes[0], 4.4, 2.1, 9.0)
	if ravens.size() > 0:
		var raven = ravens[0]
		raven.set_physics_process(false)
		raven.scale = Vector3(1.75, 1.75, 1.75)
		place_screen(raven, 4.4, -0.7, 9.1)
	await shot("03_melee_dark_harvest")
	world.queue_free()
	await create_timer(0.3).timeout
	print("Moon event weapons showcase complete.")
	quit(0)
