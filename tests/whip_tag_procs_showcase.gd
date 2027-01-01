extends SceneTree

# Rendered Vulkan showcase for WEAPON-WHIP-TAG-PROCS:
# 01: six unique whip item icons (ScytheWhip/FireWhip/RainbowWhip/FlowerWhip/
#     EelWhip/MoonLordWhip) + authentic Projectile 916/918/1038/1045 frames.
# 02: Dark Harvest (ScytheWhip 4680) tag -> Projectile 916 EdgyLightning + burst.
# 03: Firecracker (FireWhip 4912) tag -> Projectile 918 FireExplosion + dummy.
# 04: Vulgar Display of Flower (FlowerWhip 5477) -> six Projectile 1038 petals.
# 05: Electric Eel (EelWhip 5478) chain lightning arcs across six dummies.
# 06: Possession (MoonLordWhip 5480) -> three Projectile 1045 SuperStarSlash orbs.
# Run: bash scripts/capture-game.sh whip-tag-procs tests/whip_tag_procs_showcase.gd 1280x720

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

func add_sheet_frame(sheet_name: String, frame_index: int, frame_w: int, frame_h: int,
		columns: int, rows: int, max_size: float, pos: Vector3) -> void:
	var path := "res://resources/images/%s.png" % sheet_name
	if not ResourceLoader.exists(path):
		return
	var tex: Texture2D = load(path)
	if tex == null:
		return
	var frame_count := columns * rows
	var idx := clampi(frame_index, 0, max(frame_count - 1, 0))
	var col := idx % columns
	var row := idx / columns
	# StandardMaterial3D ignores AtlasTexture regions in 3D; bake the frame.
	var img := tex.get_image()
	if img == null:
		return
	if img.is_compressed():
		img.decompress()
	var rect := Rect2i(col * frame_w, row * frame_h, frame_w, frame_h)
	if rect.end.x > img.get_width() or rect.end.y > img.get_height():
		return
	var frame_tex: Texture2D = ImageTexture.create_from_image(img.get_region(rect))
	var frame_size := Vector2(frame_w, frame_h)
	var scale := max_size / maxf(1.0, maxf(frame_size.x, frame_size.y))
	add_billboard(frame_tex, frame_size * scale, pos, Color(0.35, 0.35, 0.42))

func clear_stage() -> void:
	set_overlay_icon("")
	if showcase_root != null and is_instance_valid(showcase_root):
		showcase_root.queue_free()
	showcase_root = Node3D.new()
	showcase_root.name = "WhipTagProcsShowcaseRoot"
	world.add_child(showcase_root)

func clear_combat() -> void:
	for group_name in [
		"whip_tag_fire_explosion", "whip_tag_petal", "whip_tag_possession_proc",
		"whip_tag_lightning_arc", "whip_tag_rainbow_proc", "whip_tag_proc",
		"whip_tag_dark_harvest_proc", "whip_petal_dust", "whip_firecracker_dust",
		"whip_moonlord_proc_dust", "magic_projectile", "summon_minion",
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

func set_overlay_icon(icon_name: String) -> void:
	if icon_rect == null:
		return
	if icon_name.is_empty():
		icon_rect.texture = null
		return
	var path := "res://resources/images/%s.png" % icon_name
	icon_rect.texture = load(path) if ResourceLoader.exists(path) else null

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
	# Clear an open-air staging volume above the player so the dummies, battle
	# effects and billboards are framed independently of surface terrain/trees.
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

	# 01: six unique whip icons + authentic projectile frames.
	player.visible = false
	cam.global_position = player.global_position + UP * 34.0
	cam.look_at(cam.global_position + FORWARD * 6.0, UP)
	await process_frame
	var fwd := -cam.global_basis.z.normalized()
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	var board := cam.global_position + fwd * 6.6
	add_stage_light(board - fwd * 1.2, Color(0.94, 0.95, 1.0), 3.4)
	add_backdrop(board + fwd * 0.08, Vector2(7.6, 3.5), Color(0.045, 0.055, 0.10, 0.94))
	var top_icons := ["Item_4680", "Item_4912", "Item_4914",
		"Item_5477", "Item_5478", "Item_5480"]
	for i in range(top_icons.size()):
		var x := (float(i) - 2.5) * 0.82
		add_image(top_icons[i], 0.68, board + right * x + up * 0.82)
	add_sheet_frame("Projectile_916", 0, 22, 22, 1, 6, 0.92, board + right * -2.42 - up * 0.68)
	add_image("Projectile_918", 2.05, board + right * -0.85 - up * 0.68)
	add_sheet_frame("Projectile_1038", 3, 18, 20, 1, 8, 0.92, board + right * 0.62 - up * 0.68)
	add_sheet_frame("Projectile_1045", 1, 18, 18, 1, 4, 0.92, board + right * 2.02 - up * 0.68)
	await physics_frame
	await physics_frame
	await shot("01_icons_and_projectile_frames")

	# 02: Dark Harvest (ScytheWhip) tag proc Projectile 916 + black lightning burst.
	clear_stage()
	await clear_combat()
	var origin := player.global_position + FORWARD * 4.4
	var target2 = spawn_dummy(origin)
	player.ApplyWhipTagToTarget(target2, "ScytheWhip")
	player.ApplyWhipTagMinionHitForTest(target2, 10, true)
	for lash in freeze_group_dynamics("magic_projectile"):
		if str(lash.SpriteName) == "Projectile_916":
			lash.global_position = origin + UP * 1.25
	freeze_group_dynamics("whip_tag_dark_harvest_proc")
	cam.global_position = origin + FORWARD * 4.2 + UP * 1.65 + RIGHT * 1.15
	cam.look_at(origin + UP * 0.75, UP)
	await process_frame
	add_stage_light(origin + UP * 1.0, Color(0.62, 0.35, 1.0), 4.0)
	set_overlay_icon("Item_4680")
	print("Showcase DarkHarvest: procs=%d lashes=%d" % [
		int(player.DarkHarvestProcs), get_nodes_in_group("magic_projectile").size()])
	await physics_frame
	await physics_frame
	await shot("02_dark_harvest_916_on_tagged_dummy")

	# 03: Firecracker tag proc Projectile 918 explosion + two dummies.
	clear_stage()
	await clear_combat()
	var origin3 := player.global_position + FORWARD * 4.4
	var target3 = spawn_dummy(origin3)
	var second3 = spawn_dummy(origin3 + RIGHT * 1.4)
	player.ApplyWhipTagToTarget(target3, "FireWhip")
	player.ApplyWhipTagMinionHitForTest(target3, 20, true)
	var explosions: Array = freeze_group_dynamics("whip_tag_fire_explosion")
	for expl in explosions:
		var sprite = expl.get_node_or_null("FirecrackerExplosionSprite")
		if sprite != null:
			sprite.set_process(false)
	freeze_group_dynamics("whip_firecracker_dust")
	cam.global_position = (origin3 + RIGHT * 0.7) + FORWARD * 4.4 + UP * 1.65 + RIGHT * 0.6
	cam.look_at(origin3 + RIGHT * 0.55 + UP * 0.7, UP)
	await process_frame
	add_stage_light(origin3 + UP * 0.8, Color(1.0, 0.5, 0.18), 4.2)
	set_overlay_icon("Item_4912")
	print("Showcase Firecracker: procs=%d explosions=%d" % [
		int(player.FirecrackerProcs), explosions.size()])
	await physics_frame
	await physics_frame
	await shot("03_firecracker_918_explosion")

	# 04: Vulgar Display of Flower -> six Projectile 1038 petals around target.
	clear_stage()
	await clear_combat()
	var origin4 := player.global_position + FORWARD * 4.4
	var target4 = spawn_dummy(origin4)
	player.WhipProcPetalCountOverrideForTest = 6
	player.WhipProcAngleOverrideForTest = 0.0
	player.ApplyWhipTagToTarget(target4, "FlowerWhip")
	player.ApplyWhipTagMinionHitForTest(target4, 20, true)
	var petals: Array = freeze_group_dynamics("whip_tag_petal")
	for i in range(petals.size()):
		var petal = petals[i]
		var angle := TAU * float(i) / maxf(1.0, float(petals.size())) + 0.20
		petal.global_position = origin4 + UP * 0.82 + Vector3(cos(angle) * 1.15, sin(angle) * 0.85, 0.0)
		var psprite = petal.get_node_or_null("FlowerWhipPetalSprite")
		if psprite != null:
			psprite.set_process(false)
			psprite.ShowFrame((i * 3 + 1) % 8)
	freeze_group_dynamics("whip_petal_dust")
	cam.global_position = origin4 + FORWARD * 4.3 + UP * 1.7 + RIGHT * 1.0
	cam.look_at(origin4 + UP * 0.75, UP)
	await process_frame
	add_stage_light(origin4 + UP * 0.9, Color(1.0, 0.58, 0.72), 3.8)
	set_overlay_icon("Item_5477")
	print("Showcase Flower: procs=%d petals=%d" % [
		int(player.FlowerProcs), petals.size()])
	await physics_frame
	await physics_frame
	await shot("04_flower_1038_petals")

	# 05: Electric Eel chain lightning arcs across six dummies.
	clear_stage()
	await clear_combat()
	var origin5 := player.global_position + FORWARD * 4.4
	var main5 = spawn_dummy(origin5)
	var offsets5 := [
		RIGHT * 1.45, RIGHT * -1.4, RIGHT * 2.65 + UP * 0.55,
		RIGHT * -2.55 + UP * 0.4, Vector3(0.0, 0.25, 1.55), Vector3(0.0, 0.15, -1.45),
	]
	for off in offsets5:
		spawn_dummy(origin5 + off)
	player.ApplyWhipTagToTarget(main5, "EelWhip")
	player.ApplyWhipTagMinionHitForTest(main5, 20, true)
	var arcs: Array = freeze_group_dynamics("whip_tag_lightning_arc")
	cam.global_position = origin5 + FORWARD * 5.2 + UP * 2.1 + RIGHT * 0.2
	cam.look_at(origin5 + UP * 0.95, UP)
	await process_frame
	add_stage_light(origin5 + UP * 1.1, Color(0.25, 0.68, 1.0), 4.4)
	set_overlay_icon("Item_5478")
	print("Showcase ElectricEel: chain=%d arcs=%d flat=%d" % [
		int(player.ElectricEelChainHits), arcs.size(), int(player.WhipProcLastAddedFlatDamage)])
	await physics_frame
	await physics_frame
	await shot("05_eel_chain_lightning_arcs")

	# 06: Possession -> three Projectile 1045 orbs orbiting the target.
	clear_stage()
	await clear_combat()
	var origin6 := player.global_position + FORWARD * 4.4
	var target6 = spawn_dummy(origin6)
	player.ApplyWhipTagToTarget(target6, "MoonLordWhip")
	player.ApplyWhipTagMinionHitForTest(target6, 20, true)
	var orb_positions := [
		origin6 + RIGHT * 0.95 + UP * 1.55,
		origin6 + RIGHT * 0.95 + UP * 0.55,
		origin6 + UP * 1.95,
	]
	# Spawn two extra 1045 chain orbs so all three Possession hits are visible.
	player.SpawnMoonLordWhipProc(target6, 20, 1)
	player.SpawnMoonLordWhipProc(target6, 20, 2)
	var orbs: Array = freeze_group_dynamics("whip_tag_possession_proc")
	for i in range(orbs.size()):
		var orb = orbs[i]
		orb.VelocityPxPerUpdate = Vector3.ZERO
		if i < orb_positions.size():
			orb.global_position = orb_positions[i]
		orb.StepTicksForTest(2)
		var osprite = orb.get_node_or_null("MoonLordWhipProcSprite")
		if osprite != null:
			osprite.set_process(false)
			osprite.ShowFrame(1 + (i % 2))
	freeze_group_dynamics("whip_moonlord_proc_dust")
	cam.global_position = origin6 + FORWARD * 4.5 + UP * 1.65
	cam.look_at(origin6 + UP * 0.98, UP)
	await process_frame
	add_stage_light(origin6 + UP * 1.35, Color(0.82, 0.55, 1.0), 4.0)
	set_overlay_icon("Item_5480")
	print("Showcase Possession: procs=%d orbs=%d" % [
		int(player.WhipPossessionProcs), orbs.size()])
	await physics_frame
	await physics_frame
	await shot("06_possession_1045_orbs")
	print("Showcase complete")
	quit(0)
