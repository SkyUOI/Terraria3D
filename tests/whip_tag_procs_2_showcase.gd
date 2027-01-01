extends SceneTree

# Rendered Vulkan showcase for WEAPON-WHIP-TAG-PROCS-2:
# 01: Durendal/SwordWhip 4678, Starcrash/MeteorWhip 5476, Constellation 5479
#     icons + authentic Projectile 1037 / 1039 sprites.
# 02: Durendal proc (tag 9 + 30 flat) with TrueExcalibur sparkle burst.
# 03: Starcrash proc Projectile 1037 meteor falling toward its tagged target.
# 04: Constellation proc: six colored Projectile 1039 stars along the whip arc.
# Run: bash scripts/capture-game.sh whip-tag-procs-2 tests/whip_tag_procs_2_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var showcase_root: Node3D
var cam: Camera3D
var icon_layer: CanvasLayer
var icon_rect: TextureRect

const FORWARD := Vector3.FORWARD
const RIGHT := Vector3.RIGHT
const UP := Vector3.UP

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	var size := DisplayServer.window_get_size()
	root.get_texture().get_image().save_png(
		output.path_join("%s_%dx%d.png" % [file_name, size.x, size.y]))

func add_billboard(texture: Texture2D, world_size: Vector2, pos: Vector3,
		emission: Color = Color(0, 0, 0)) -> MeshInstance3D:
	if texture == null:
		return null
	var mat := StandardMaterial3D.new()
	mat.albedo_texture = texture
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.texture_filter = BaseMaterial3D.TEXTURE_FILTER_NEAREST
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	mat.billboard_mode = BaseMaterial3D.BILLBOARD_FIXED_Y
	if emission.r + emission.g + emission.b > 0.0:
		mat.emission_enabled = true
		mat.emission = emission
		mat.emission_energy_multiplier = 1.5
	var quad := MeshInstance3D.new()
	var mesh := QuadMesh.new()
	mesh.size = world_size
	quad.mesh = mesh
	quad.material_override = mat
	quad.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	showcase_root.add_child(quad)
	quad.global_position = pos
	return quad

func add_image(image_name: String, max_size: float, pos: Vector3) -> void:
	var path := "res://resources/images/%s.png" % image_name
	if not ResourceLoader.exists(path):
		return
	var tex: Texture2D = load(path)
	if tex == null:
		return
	var icon_size := Vector2(tex.get_width(), tex.get_height())
	var scale := minf(max_size / maxf(1.0, icon_size.x), max_size / maxf(1.0, icon_size.y))
	add_billboard(tex, icon_size * scale, pos)

func add_backdrop(center: Vector3, size: Vector2, color: Color) -> void:
	var mat := StandardMaterial3D.new()
	mat.albedo_color = color
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	var quad := MeshInstance3D.new()
	quad.mesh = QuadMesh.new()
	(quad.mesh as QuadMesh).size = size
	quad.material_override = mat
	quad.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	showcase_root.add_child(quad)
	quad.global_transform = Transform3D(cam.global_basis, center)

func set_overlay_icon(icon_name: String) -> void:
	if icon_rect == null:
		return
	if icon_name.is_empty():
		icon_rect.texture = null
		return
	var path := "res://resources/images/%s.png" % icon_name
	icon_rect.texture = load(path) if ResourceLoader.exists(path) else null

func clear_stage() -> void:
	set_overlay_icon("")
	if showcase_root != null and is_instance_valid(showcase_root):
		showcase_root.queue_free()
	showcase_root = Node3D.new()
	showcase_root.name = "WhipTagProcs2ShowcaseRoot"
	world.add_child(showcase_root)

func clear_combat() -> void:
	for group_name in [
		"whip_meteor", "whip_constellation_star",
		"whip_tag_true_excalibur_proc",
		"whip_meteor_explosion_dust",
		"whip_constellation_spawn_dust",
		"whip_constellation_hit_dust",
		"whip_constellation_kill_dust",
		"whip_tag_fire_explosion", "whip_tag_petal",
		"whip_tag_possession_proc", "whip_tag_lightning_arc",
		"whip_tag_rainbow_proc", "whip_tag_dark_harvest_proc",
		"whip_tag_proc", "magic_projectile", "summon_minion",
		"player_sentry", "moon_event_enemy", "enemy", "dropped_item",
		"vanilla_dust",
	]:
		for node in get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame
	await physics_frame
	if player != null:
		player.ResetAccessoryTagStackForTest()
		player.ResetWhipTagProcsForTest()
		player.ClearWeaponHitImmunityForTest()
		player.WhipTagCritRollOverrideForTest = 50.0
		player.WhipTagTimeOffsetForTest = 0.0

func add_stage_light(pos: Vector3, color: Color, energy: float) -> void:
	var light := OmniLight3D.new()
	light.light_color = color
	light.light_energy = energy
	light.omni_range = 12.0
	light.shadow_enabled = false
	showcase_root.add_child(light)
	light.global_position = pos

func spawn_dummy(pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.set_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.DefensePenalty = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func freeze_group_dynamics(group_name: String) -> Array:
	var out: Array = []
	for node in get_nodes_in_group(str(group_name)):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			if node.has_method("set_process"):
				node.set_process(false)
			if node.has_method("set_physics_process"):
				node.set_physics_process(false)
			out.append(node)
	return out

func run() -> void:
	var scene = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene)
	current_scene = scene
	world = scene
	player = world.get_node("Player")
	var on_floor_frames := 0
	for _i in range(1500):
		await physics_frame
		if player.is_on_floor():
			on_floor_frames += 1
			if on_floor_frames >= 15:
				break
		else:
			on_floor_frames = 0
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
	player.Godmode = false
	player.set_physics_process(false)
	player.set_process(false)
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.ClearEquippedGear()
	player.ResetAccessoryTagStackForTest()
	player.ResetWhipTagProcsForTest()
	player.ResetUseCooldownForTest()
	player.ClearWeaponHitImmunityForTest()
	player.UseHeldOverrideForTest = false
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = FORWARD
	player.SetThirdPersonView(false)
	player.Mana = 500
	player.ManaMax = 500
	player.WhipTagCritRollOverrideForTest = 50.0
	player.WhipTagTimeOffsetForTest = 0.0
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	# Clear an open-air staging volume above the player so blank dummies,
	# billboards and projectiles are framed independently of local terrain.
	var base_cell := Vector3i((player.global_position / 0.5).floor())
	var stage_tool = world.Terrain.get_voxel_tool()
	for dx in range(-16, 17):
		for dz in range(-22, 8):
			for dy in range(1, 34):
				stage_tool.set_voxel(base_cell + Vector3i(dx, dy, dz), 0)
	await process_frame
	cam = Camera3D.new()
	cam.fov = 45.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	icon_layer = CanvasLayer.new()
	icon_layer.layer = 5
	root.add_child(icon_layer)
	icon_rect = TextureRect.new()
	icon_rect.anchor_left = 0.0
	icon_rect.anchor_top = 1.0
	icon_rect.anchor_right = 0.0
	icon_rect.anchor_bottom = 1.0
	icon_rect.offset_left = 28.0
	icon_rect.offset_top = -172.0
	icon_rect.offset_right = 172.0
	icon_rect.offset_bottom = -28.0
	icon_rect.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	icon_rect.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	icon_rect.mouse_filter = Control.MOUSE_FILTER_IGNORE
	icon_layer.add_child(icon_rect)
	await process_frame
	await physics_frame
	await physics_frame
	clear_stage()

	# 01: icons + authentic Projectile 1037/1039 sprites.
	player.visible = false
	cam.global_position = player.global_position + UP * 34.0
	cam.look_at(cam.global_position + FORWARD * 6.0, UP)
	await process_frame
	var fwd := -cam.global_basis.z.normalized()
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	var board := cam.global_position + fwd * 6.6
	add_stage_light(board - fwd * 1.2, Color(0.94, 0.95, 1.0), 3.4)
	add_backdrop(board + fwd * 0.08, Vector2(6.8, 3.1), Color(0.045, 0.055, 0.10, 0.94))
	var top_icons := ["Item_4678", "Item_5476", "Item_5479"]
	for i in range(top_icons.size()):
		var x := (float(i) - 1.0) * 1.15
		add_image(top_icons[i], 0.74, board + right * x + up * 0.78)
	add_image("Projectile_1037", 1.25, board + right * -0.85 - up * 0.62)
	add_image("Projectile_1039", 1.25, board + right * 0.85 - up * 0.62)
	await physics_frame
	await physics_frame
	await shot("01_icons_and_projectile_sprites")

	# 02: Durendal proc TrueExcalibur burst on target.
	clear_stage()
	await clear_combat()
	var origin2 := player.global_position + FORWARD * 4.4
	var target2 = spawn_dummy(origin2)
	player.ApplyWhipTagToTarget(target2, "SwordWhip")
	player.ApplyWhipTagMinionHitForTest(target2, 20, true)
	freeze_group_dynamics("whip_tag_true_excalibur_proc")
	cam.global_position = origin2 + FORWARD * 4.2 + UP * 1.65 + RIGHT * 1.0
	cam.look_at(origin2 + UP * 0.75, UP)
	await process_frame
	add_stage_light(origin2 + UP * 1.0, Color(1.0, 0.35, 0.55), 3.8)
	set_overlay_icon("Item_4678")
	print("Showcase Durendal: procs=%d" % int(player.SwordWhipProcs))
	await physics_frame
	await physics_frame
	await shot("02_durendal_trueexcalibur_proc")

	# 03: Starcrash Projectile 1037 meteor falling toward target.
	clear_stage()
	await clear_combat()
	var origin3 := player.global_position + FORWARD * 4.4
	var target3 = spawn_dummy(origin3)
	player.ApplyWhipTagToTarget(target3, "MeteorWhip")
	player.ApplyWhipTagMinionHitForTest(target3, 20, true)
	var meteors: Array = freeze_group_dynamics("whip_meteor")
	for meteor in meteors:
		meteor.VelocityPxPerUpdate = Vector3.ZERO
		meteor.StepTicksForTest(10)
		meteor.global_position = origin3 + RIGHT * 0.55 + UP * 2.55
	_freeze_maybe("whip_meteor_explosion_dust")
	cam.global_position = origin3 + FORWARD * 4.8 + UP * 2.15 + RIGHT * 0.55
	cam.look_at(origin3 + UP * 1.45, UP)
	await process_frame
	add_stage_light(origin3 + UP * 2.4, Color(1.0, 0.55, 0.2), 4.2)
	set_overlay_icon("Item_5476")
	print("Showcase Starcrash: procs=%d meteors=%d" % [
		int(player.MeteorWhipProcs), meteors.size()])
	await physics_frame
	await physics_frame
	await shot("03_starcrash_meteor_1037")

	# 04: Constellation six colored Projectile 1039 stars along whip arc.
	clear_stage()
	await clear_combat()
	var origin4 := player.global_position + FORWARD * 4.4
	var target4 = spawn_dummy(origin4)
	player.ApplyWhipTagToTarget(target4, "ConstellationWhip")
	player.ApplyWhipTagMinionHitForTest(target4, 20, true)
	player.TryTriggerConstellationWhipProc(target4, 130, 0.0)
	var stars: Array = freeze_group_dynamics("whip_constellation_star")
	var start4 := player.global_position + UP * 1.0
	var arc_dir := origin4 + UP * 0.7 - start4
	var side4 := Vector3.UP.cross(arc_dir.normalized()).normalized()
	for i in range(stars.size()):
		var star = stars[i]
		star.VelocityPxPerUpdate = Vector3.ZERO
		star.Ai1 = 0.02 + 0.15 * float(i)
		star.StepTicksForTest(10)
		var t := 0.12 + 0.72 * float(i) / maxf(1.0, float(stars.size() - 1))
		star.global_position = (start4 + arc_dir * t + UP * (sin(t * PI) * 0.75) +
			side4 * (sin(t * PI * 2.0) * 0.9))
	freeze_group_dynamics("whip_constellation_spawn_dust")
	cam.global_position = origin4 + FORWARD * 5.4 + UP * 2.2 + RIGHT * 1.2
	cam.look_at(origin4 + UP * 1.25, UP)
	await process_frame
	add_stage_light(origin4 + UP * 1.5, Color(0.65, 0.72, 1.0), 4.0)
	set_overlay_icon("Item_5479")
	print("Showcase Constellation: stars=%d trigger=%d" % [
		stars.size(), int(player.ConstellationTriggerCount)])
	await physics_frame
	await physics_frame
	await shot("04_constellation_1039_stars")
	print("Showcase complete")
	quit(0)

func _freeze_maybe(group_name: String) -> void:
	for node in get_nodes_in_group(str(group_name)):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			if node.has_method("set_process"):
				node.set_process(false)
			if node.has_method("set_physics_process"):
				node.set_physics_process(false)
