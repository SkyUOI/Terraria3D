extends SceneTree

# Rendered Vulkan showcase for WEAPON-FLINT-LIGHTNING-MUSHROOM-CLAY:
# 01: item icons, buff icons and authentic projectile/minion sprites.
# 02: Flint charged held Projectile 1040, release slash Projectile 1043 and
#     ground spikes Projectile 1041.
# 03: Lightning Strike Projectile 1117 windup (left) and LightningStrikeWeapon
#     bolt strike with effect (right).
# 04: Mushroom Boi minion, leap explosion Projectile 1044 and Buff 355 icon.
# 05: Clay Bud minion in ai0==2 attack state next to a dummy with Buff 393 icon.
# Run: bash scripts/capture-game.sh flint-lightning-mushroom-clay \
#   tests/flint_lightning_mushroom_clay_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var showcase_root: Node3D
var cam: Camera3D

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

func clear_stage() -> void:
	if showcase_root != null and is_instance_valid(showcase_root):
		showcase_root.queue_free()
	showcase_root = Node3D.new()
	showcase_root.name = "FlintLightningMushroomClayShowcaseRoot"
	world.add_child(showcase_root)

func clear_combat() -> void:
	for group_name in [
		"deadcells_flint_held", "deadcells_flint_spike",
		"deadcells_flint_slash", "deadcells_flint_projectile",
		"lightning_strike_projectile", "lightning_strike_effect",
		"lightning_strike_dust", "deadcells_flint_dust",
		"deadcells_mushroom_explosion", "deadcells_mushroom_dust",
		"deadcells_mushroom_alert", "summon_minion",
		"moon_event_enemy", "enemy", "dropped_item",
		"magic_projectile", "vanilla_dust",
	]:
		for node in get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame
	await physics_frame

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

func select_item(item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	player.SelectItemById(item_id)
	player.ResetUseCooldownForTest()

func frame_player(forward_dist: float, height: float, side: float, look_up: float, look_forward: float) -> void:
	cam.global_position = player.global_position + FORWARD * forward_dist + UP * height + RIGHT * side
	cam.look_at(player.global_position + UP * look_up + FORWARD * look_forward, UP)
	await process_frame

func _first_group(group_name: String) -> Node:
	for node in get_nodes_in_group(group_name):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			if node.get("Finished") != null and bool(node.get("Finished")):
				continue
			return node
	return null

func run() -> void:
	var scene = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene)
	current_scene = scene
	world = scene
	player = world.get_node("Player")
	for _i in range(600):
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
	player.Godmode = false
	player.set_physics_process(false)
	player.set_process(false)
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.ClearEquippedGear()
	player.ResetFlintLightningDeadCellsForTest()
	player.ResetUseCooldownForTest()
	player.ClearWeaponHitImmunityForTest()
	player.UseHeldOverrideForTest = false
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = FORWARD
	player.SetThirdPersonView(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await process_frame
	cam = Camera3D.new()
	cam.fov = 45.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	await process_frame
	await physics_frame
	await physics_frame
	clear_stage()

	# 01: icons, buff icons and authentic projectile/minion sheets (sky backdrop).
	player.visible = false
	cam.global_position = player.global_position + UP * 34.0
	cam.look_at(cam.global_position + FORWARD * 6.0, UP)
	await process_frame
	var fwd := -cam.global_basis.z.normalized()
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	var board := cam.global_position + fwd * 6.4
	add_stage_light(board - fwd * 1.2, Color(0.94, 0.95, 1.0), 3.4)
	var top_icons := ["Item_5462", "Item_6155", "Item_5456", "Item_6161",
		"Buff_355", "Buff_393", "Buff_399"]
	for i in range(top_icons.size()):
		var x := (float(i) - 3.0) * 0.73
		add_image(top_icons[i], 0.66, board + right * x + up * 0.85)
	var bottom_sprites := ["Projectile_1040", "Projectile_1043", "Projectile_1041",
		"Projectile_1117", "Projectile_1022", "Projectile_1118"]
	for i in range(bottom_sprites.size()):
		var x := (float(i) - 2.5) * 0.86
		add_image(bottom_sprites[i], 0.8, board + right * x - up * 0.62)
	await physics_frame
	await physics_frame
	await shot("01_icons_and_authentic_sprites")

	# 02: Flint charged held + release slash 1043 + ground spikes 1041.
	clear_stage()
	player.visible = false
	await frame_player(6.0, 2.9, 1.5, 1.0, 0.8)
	add_stage_light(player.global_position + FORWARD * 1.2 + UP * 1.0,
		Color(1.0, 0.58, 0.22), 3.2)
	await clear_combat()
	select_item("DeadCellsFlint")
	player.UseHeldOverrideForTest = true
	player.UseSelectedItem()
	var held = player.ActiveDeadCellsFlintHeldForTest()
	if held != null:
		held.set_physics_process(false)
		held.ChargeDustRollOverrideForTest = 0
		held.StepTicksForTest(30)
		player.UseHeldOverrideForTest = false
		held.StepTicksForTest(1)
		var slash = _first_group("deadcells_flint_slash")
		if slash != null:
			slash.set_physics_process(false)
			slash.StepTicksForTest(3)
		for sp in get_nodes_in_group("deadcells_flint_spike"):
			if is_instance_valid(sp) and not sp.is_queued_for_deletion():
				sp.set_physics_process(false)
				sp.StepTicksForTest(9)
		print("Showcase Flint: held=%s slashes=%s spikes=%s release_sound=%s" % [
			str(held != null), str(player.DeadCellsFlintSlashesSpawnedForTest),
			str(player.DeadCellsFlintSpikesSpawnedForTest),
			str(player.DeadCellsFlintReleaseSoundsForTest)])
	add_image("Item_5462", 0.65, player.global_position + FORWARD * 0.2 + right * -1.6 + UP * 1.9)
	await physics_frame
	await physics_frame
	await shot("02_flint_charge_slash_and_ground_spikes")

	# 03: Lightning Strike windup (left) and bolt strike effect (right).
	clear_stage()
	player.visible = false
	await frame_player(7.6, 3.4, 0.0, 2.5, 0.9)
	add_stage_light(player.global_position + FORWARD * 2.6 + UP * 1.4,
		Color(0.35, 0.58, 1.0), 4.2)
	await clear_combat()
	var d_left = spawn_dummy(player.global_position + FORWARD * 2.7 + RIGHT * -1.5 + UP * 0.2)
	var d_right = spawn_dummy(player.global_position + FORWARD * 2.7 + RIGHT * 1.5 + UP * 0.2)
	player.LightningStrikeSpawnPointOverrideEnabledForTest = true
	player.LightningSeedOverrideForTest = 424242
	select_item("LightningStrike")
	player.Mana = 500
	player.LightningStrikeSpawnPointOverrideForTest = d_left.global_position + UP * 0.6
	player.UseSelectedItem()
	var windup = player.ActiveLightningStrikeForTest()
	if windup != null:
		windup.set_physics_process(false)
		windup.StepTicksForTest(12)
	select_item("LightningStrike")
	player.Mana = 500
	player.LightningSeedOverrideForTest = 91234
	player.LightningStrikeSpawnPointOverrideForTest = d_right.global_position + UP * 0.6
	player.UseSelectedItem()
	var striker = null
	for node in get_nodes_in_group("lightning_strike_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node != windup:
			striker = node
			break
	if striker != null:
		striker.set_physics_process(false)
		striker.BuffDurationRollOverrideForTest = 6
		striker.StepTicksForTest(30)
	var effect = _first_group("lightning_strike_effect")
	if effect != null:
		effect.set_process(false)
		effect.LifeSeconds = 0.08
	print("Showcase Lightning: cast=%s windup=%s bolt_points=%s hits=%s effect=%s" % [
		str(player.LightningStrikeCastsForTest), str(windup != null),
		str(striker.BoltPointCount) if striker != null else "0",
		str(striker.HitsRegistered) if striker != null else "0",
		str(effect != null)])
	add_image("Item_6155", 0.65, player.global_position + FORWARD * 0.2 + right * -1.7 + UP * 2.0)
	await physics_frame
	await physics_frame
	await shot("03_lightning_strike_windup_and_bolt")

	# 04: Mushroom Boi leap explosion Projectile 1044 + Buff 355.
	clear_stage()
	player.visible = false
	await clear_combat()
	select_item("DeadCellsMushroomBoiSummonItem")
	player.UseSelectedItem()
	var mushroom = player.FindActiveMinionByKindForTest("MushroomBoi")
	if mushroom != null:
		mushroom.set_physics_process(false)
		mushroom.DeadCellsExplosionSoundGuaranteedForTest = true
		mushroom.StepTicksForTest(80)
		var high_dummy = spawn_dummy(mushroom.global_position + Vector3(1.4, 5.0, 0.0))
		for _i in range(90):
			mushroom.StepTicksForTest(1)
			if int(mushroom.DeadCellsExplosionCount) >= 1:
				break
		var expl = _first_group("deadcells_mushroom_explosion")
		if expl != null:
			expl.set_physics_process(false)
			expl.set_process(false)
			expl.SetVisualAgeForTest(0.085)
		var leaper_pos: Vector3 = mushroom.global_position
		var expl_pos: Vector3 = expl.global_position if expl != null else leaper_pos
		var focus: Vector3 = (expl_pos + leaper_pos) * 0.5
		cam.global_position = focus + FORWARD * 7.4 + UP * 2.6 + RIGHT * 1.8
		cam.look_at(focus, UP)
		await process_frame
		add_stage_light(expl_pos + FORWARD * 0.4, Color(1.0, 0.45, 0.3), 4.0)
		var fwd4: Vector3 = -cam.global_basis.z.normalized()
		var right4: Vector3 = cam.global_basis.x.normalized()
		var up4: Vector3 = cam.global_basis.y.normalized()
		var icon_pos = cam.global_position + fwd4 * 4.2 - right4 * 2.0 + up4 * 1.15
		add_image("Item_5456", 0.62, icon_pos)
		add_image("Buff_355", 0.52, icon_pos - up4 * 0.82)
		print("Showcase Mushroom: leap=%s explode=%s ai2=%.1f explosions=%s" % [
			str(mushroom.DeadCellsLeapCount), str(mushroom.DeadCellsExplosionCount),
			float(mushroom.DeadCellsAi2), str(expl != null)])
	await physics_frame
	await physics_frame
	await shot("04_mushroom_boi_leap_explosion")

	# 05: Clay Bud minion attack state ai0==2 + Buff 393.
	clear_stage()
	player.visible = false
	add_stage_light(player.global_position + FORWARD * 0.8 + UP * 1.0,
		Color(0.85, 0.78, 1.0), 3.0)
	await clear_combat()
	select_item("ClayPotMinion")
	player.UseSelectedItem()
	var clay = player.FindActiveMinionByKindForTest("ClayPot")
	if clay != null:
		clay.set_physics_process(false)
		clay.StepTicksForTest(80)
		var clay_dummy = spawn_dummy(clay.global_position + Vector3(1.0, 0.0, 0.0))
		for _i in range(90):
			clay.StepTicksForTest(1)
			if bool(clay.DeadCellsSpecialHitboxActive):
				break
		var clay_pos: Vector3 = clay.global_position
		var midpoint: Vector3 = clay_pos + UP * 0.45
		cam.global_position = midpoint + FORWARD * 3.2 + UP * 1.15 + RIGHT * 1.15
		cam.look_at(midpoint, UP)
		await process_frame
		add_stage_light(midpoint + FORWARD * 0.6 + UP * 0.6, Color(0.85, 0.78, 1.0), 3.0)
		var fwd5: Vector3 = -cam.global_basis.z.normalized()
		var right5: Vector3 = cam.global_basis.x.normalized()
		var up5: Vector3 = cam.global_basis.y.normalized()
		var icon_pos = cam.global_position + fwd5 * 3.6 - right5 * 1.8 + up5 * 1.0
		add_image("Item_6161", 0.65, icon_pos)
		add_image("Buff_393", 0.55, icon_pos - up5 * 0.85)
		print("Showcase ClayPot: ai0=%d frame=%d hits=%d dummy_hp=%d" % [
			int(clay.DeadCellsAi0), int(clay.DeadCellsFrame), int(clay.HitsDealt),
			int(clay_dummy.Health.CurrentHealth) if clay_dummy != null else -1])
	await physics_frame
	await physics_frame
	await shot("05_clay_bud_attack_state")
	print("Showcase complete")
	quit(0)
