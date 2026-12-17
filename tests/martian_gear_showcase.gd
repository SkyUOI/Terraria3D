extends SceneTree

# Rendered Vulkan showcase for COM-20F Martian drop weapons / tools and mounts:
# 01: authentic localized item icons/names for all 11 Martian gear drops (vanilla 1.4.8.5).
# 02: Cosmic Car Key UFO mount (Mount_UFO 8-frame sheet) with Xeno Staff minion (Projectile_423),
#     Laser Machinegun (440), Charged Blaster Cannon (459), Influx Waver (451) and Arc Surge
#     lightning arcs fired at Martian-style pirate targets.
# 03: Brain Scrambler Scutlix mount (Mount_Scutlix 12-frame sheet) with Electrosphere Launcher
#     rocket (442) + spinning electrosphere (443), Xenopopper bubbles (444) and Laser Drill beam (445).
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var stage := Vector3.ZERO

const ICON_ITEMS := [
	["XenoStaff", 2749], ["CosmicCarKey", 2769], ["BrainScrambler", 2771],
	["LaserMachinegun", 2795], ["ElectrosphereLauncher", 2796], ["Xenopopper", 2797],
	["LaserDrill", 2798], ["AntiGravityHook", 2800], ["ChargedBlasterCannon", 2882],
	["InfluxWaver", 2880], ["ArcSurge", 6173],
]

const SHOT2_HOTBAR := [
	"CosmicCarKey", "XenoStaff", "LaserMachinegun", "ChargedBlasterCannon", "InfluxWaver",
	"ArcSurge", "AntiGravityHook", "ElectrosphereLauncher", "Xenopopper", "LaserDrill",
]

const SHOT3_HOTBAR := [
	"BrainScrambler", "ElectrosphereLauncher", "Xenopopper", "LaserDrill", "LaserMachinegun",
	"ChargedBlasterCannon", "InfluxWaver", "ArcSurge", "CosmicCarKey", "XenoStaff",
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

func _style_label(label: Label, size: int, color: Color = Color.WHITE) -> void:
	label.add_theme_font_size_override("font_size", size)
	label.add_theme_color_override("font_color", color)
	label.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.9))
	label.add_theme_constant_override("outline_size", 2)

func build_icon_panel() -> CanvasLayer:
	var layer := CanvasLayer.new()
	layer.layer = 20
	root.add_child(layer)
	var dim := ColorRect.new()
	dim.color = Color(0.025, 0.035, 0.06, 0.96)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(dim)
	var center := CenterContainer.new()
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(center)
	var panel := PanelContainer.new()
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.07, 0.09, 0.14, 0.98)
	style.border_color = Color(0.45, 0.86, 1.0, 0.95)
	style.set_border_width_all(3)
	style.set_corner_radius_all(6)
	style.content_margin_left = 26
	style.content_margin_right = 26
	style.content_margin_top = 18
	style.content_margin_bottom = 18
	panel.add_theme_stylebox_override("panel", style)
	center.add_child(panel)
	var columns := VBoxContainer.new()
	columns.add_theme_constant_override("separation", 12)
	panel.add_child(columns)

	var title_text := str(TranslationServer.translate("Game.Bestiary_Invasions.Martian"))
	var title := Label.new()
	title.text = title_text
	_style_label(title, 24, Color(0.68, 0.94, 1.0))
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	columns.add_child(title)

	var grid := GridContainer.new()
	grid.columns = 2
	grid.add_theme_constant_override("h_separation", 24)
	grid.add_theme_constant_override("v_separation", 10)
	columns.add_child(grid)
	for entry in ICON_ITEMS:
		var item_id := str(entry[0])
		var icon_number := int(entry[1])
		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 10)
		row.custom_minimum_size = Vector2(352, 52)
		var icon := TextureRect.new()
		icon.texture = load("res://resources/images/Item_%d.png" % icon_number)
		icon.custom_minimum_size = Vector2(46, 46)
		icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		icon.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
		row.add_child(icon)
		var label := Label.new()
		label.text = str(TranslationServer.translate("Items.ItemName." + item_id))
		_style_label(label, 17, Color(0.94, 0.97, 1.0))
		label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
		row.add_child(label)
		grid.add_child(row)

	var footer := Label.new()
	footer.text = str(TranslationServer.translate("Items.ItemTooltip.XenoStaff"))
	_style_label(footer, 14, Color(0.74, 0.84, 0.95))
	footer.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	columns.add_child(footer)
	return layer

func setup_world(hotbar: Array, show_model: bool = true) -> void:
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
	player.Mana = 500
	player.set_physics_process(false)
	player.SetThirdPersonView(show_model)
	player.PlayerModel.visible = show_model
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	scene.WorldEvents.AutoWeatherEnabled = false
	scene.WorldEvents.set_process(false)
	scene.WorldEvents.SetRain(false)
	stage = player.global_position + Vector3(0.0, 18.0, -10.0)
	player.global_position = stage
	player.ClearMainInventory()
	for item_id in hotbar:
		player.GiveItem(str(item_id), 1)
	player.GiveItem("RocketI", 10)
	player.GiveItem("MusketBall", 99)
	await process_frame
	cam = Camera3D.new()
	cam.fov = 58.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	var viewport_size: Vector2 = root.size
	var aspect := viewport_size.x / maxf(viewport_size.y, 1.0)
	var fit := maxf(1.0, 1.70 / aspect)
	cam.global_position = stage + Vector3(0.0, 2.2, 11.5 * fit)
	cam.look_at(stage + Vector3(0.0, 0.9, 0.0), Vector3.UP)
	await process_frame

func screen_point(nx: float, ny: float, depth: float) -> Vector3:
	var aspect: float = root.size.x / maxf(root.size.y, 1.0)
	var half_h: float = depth * tan(deg_to_rad(cam.fov * 0.5))
	var half_w: float = half_h * aspect
	var center: Vector3 = cam.global_position - cam.global_basis.z * depth
	return center + cam.global_basis.x * (nx * half_w) + cam.global_basis.y * (ny * half_h)

func place_screen_norm(node: Node3D, nx: float, ny: float, depth: float) -> void:
	if node == null or not is_instance_valid(node):
		return
	node.global_position = screen_point(nx, ny, depth)

func _new_nodes(group: String, before: Array) -> Array:
	var out: Array = []
	for node in get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and not before.has(node):
			out.append(node)
	return out

func _snapshot(group: String) -> Array:
	var out: Array = []
	for node in get_nodes_in_group(group):
		if is_instance_valid(node):
			out.append(node)
	return out

func clear_combat_groups() -> void:
	for group in ["enemy", "summon_minion", "magic_projectile", "ranged_projectile",
		"martian_gear_projectile", "influx_waver_blade", "arc_surge_lightning",
		"laser_drill_beam", "dropped_item"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await process_frame
	await physics_frame

func spawn_target(npc_id: int, position: Vector3) -> Node:
	var enemy = world.WorldEvents.SpawnPirateEnemyForTest(npc_id, position)
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.global_position = position
		enemy.Health.MaxHealth = 5000
		enemy.Health.CurrentHealth = 5000
		enemy.Health.Defense = 0
	return enemy

func select_item(item_id: String) -> void:
	player.SelectItemById(item_id)
	ui.RefreshAllHud()

func stage_ufo_shot() -> void:
	await setup_world(SHOT2_HOTBAR, true)
	await clear_combat_groups()
	player.global_position = screen_point(-0.30, -0.13, 6.0)
	select_item("CosmicCarKey")
	player.UseSelectedItem()
	await physics_frame
	await physics_frame

	var captain = spawn_target(216, stage + Vector3(2.0, 0.0, 0.0))
	place_screen_norm(captain, 0.56, -0.06, 7.4)
	var deckhand = spawn_target(212, stage + Vector3(3.4, 0.0, 0.0))
	place_screen_norm(deckhand, 0.34, -0.18, 7.0)

	# Xeno Staff UFO minion (Projectile_423).
	var before_minions := _snapshot("summon_minion")
	select_item("XenoStaff")
	player.UseSelectedItem()
	var minions := _new_nodes("summon_minion", before_minions)
	for minion in minions:
		minion.set_physics_process(false)
		place_screen_norm(minion, -0.64, 0.30, 7.6)

	# Laser Machinegun two Projectile_440 bolts.
	var before_magic := _snapshot("magic_projectile")
	select_item("LaserMachinegun")
	player.UseSelectedItem()
	var bolts := _new_nodes("magic_projectile", before_magic)
	var bolt_spots := [Vector3(-0.08, 0.18, 6.2), Vector3(0.04, 0.10, 5.9)]
	for i in range(bolts.size()):
		bolts[i].set_physics_process(false)
		var spot: Vector3 = bolt_spots[min(i, bolt_spots.size() - 1)]
		place_screen_norm(bolts[i], spot.x, spot.y, spot.z)

	# Charged Blaster Cannon Projectile_459 3-frame orb.
	before_magic = _snapshot("magic_projectile")
	select_item("ChargedBlasterCannon")
	player.UseSelectedItem()
	var orbs := _new_nodes("magic_projectile", before_magic)
	for orb in orbs:
		orb.set_physics_process(false)
		place_screen_norm(orb, 0.26, 0.04, 6.2)

	# Influx Waver Projectile_451 teleporting blade.
	var before_blades := _snapshot("influx_waver_blade")
	select_item("InfluxWaver")
	player.UseSelectedItem()
	var blades := _new_nodes("influx_waver_blade", before_blades)
	for blade in blades:
		blade.set_physics_process(false)
		place_screen_norm(blade, -0.05, -0.24, 6.4)

	# Arc Surge lightning arcs (Projectile 1122) from the player toward targets.
	select_item("ArcSurge")
	player.UseSelectedItem()
	for arc in get_nodes_in_group("arc_surge_lightning"):
		if is_instance_valid(arc):
			arc.LifeSeconds = 8.0

	select_item("CosmicCarKey")
	await process_frame
	await shot("02_ufo_mount_and_martian_weapons")

func stage_scutlix_shot() -> void:
	await setup_world(SHOT3_HOTBAR, true)
	await clear_combat_groups()
	player.global_position = screen_point(-0.30, -0.13, 6.0)
	select_item("BrainScrambler")
	player.UseSelectedItem()
	await physics_frame
	await physics_frame

	var captain = spawn_target(216, stage + Vector3(1.8, 0.0, 0.0))
	place_screen_norm(captain, 0.54, -0.08, 7.4)
	var deckhand = spawn_target(212, stage + Vector3(3.2, 0.0, 0.0))
	place_screen_norm(deckhand, 0.30, -0.19, 6.9)

	# Electrosphere Launcher: freeze Projectile_442 rocket and detonate a second shell into 443.
	var before_rockets := _snapshot("electrosphere_rocket")
	select_item("ElectrosphereLauncher")
	player.UseSelectedItem()
	var rockets := _new_nodes("electrosphere_rocket", before_rockets)
	if rockets.size() >= 1:
		rockets[0].set_physics_process(false)
		place_screen_norm(rockets[0], 0.12, 0.18, 6.4)
	before_rockets = _snapshot("electrosphere_rocket")
	player.UseSelectedItem()
	var rockets2 := _new_nodes("electrosphere_rocket", before_rockets)
	var orb_nodes := []
	if rockets2.size() >= 1:
		rockets2[0].DetonateAt(rockets2[0].global_position)
		await process_frame
		orb_nodes = _new_nodes("electrosphere_orb", [])
	for orb in orb_nodes:
		orb.set_physics_process(false)
		place_screen_norm(orb, 0.36, 0.0, 8.0)

	# Xenopopper Projectile_444 bubbles.
	var before_bubbles := _snapshot("xenopopper_bubble")
	select_item("Xenopopper")
	player.UseSelectedItem()
	var bubbles := _new_nodes("xenopopper_bubble", before_bubbles)
	var bubble_spots := [
		Vector3(0.40, 0.22, 6.6), Vector3(0.50, 0.12, 6.5),
		Vector3(0.32, 0.02, 6.3), Vector3(0.54, -0.02, 6.2), Vector3(0.44, -0.10, 6.1),
	]
	for i in range(bubbles.size()):
		bubbles[i].set_physics_process(false)
		var spot: Vector3 = bubble_spots[min(i, bubble_spots.size() - 1)]
		place_screen_norm(bubbles[i], spot.x, spot.y, spot.z)

	# Laser Drill Projectile_445 beam visual.
	var beam_start := player.global_position + Vector3.UP * 0.85 + cam.global_basis.x * 0.35
	var beam_end := screen_point(0.04, -0.34, 5.8)
	var beam_script = load("res://src/items/LaserDrillBeam.cs")
	var beam = beam_script.new()
	beam.StartPoint = beam_start
	beam.EndPoint = beam_end
	world.add_child(beam)
	beam.set_process(false)

	select_item("BrainScrambler")
	await process_frame
	await shot("03_scutlix_mount_and_martian_arsenal")

func run() -> void:
	var panel := build_icon_panel()
	await shot("01_martian_items")
	panel.queue_free()
	await process_frame
	await stage_ufo_shot()
	await stage_scutlix_shot()
	print("Martian gear showcase complete.")
	if world != null and is_instance_valid(world):
		world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
