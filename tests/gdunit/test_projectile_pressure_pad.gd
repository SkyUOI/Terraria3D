extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const MAGIC := preload("res://src/items/MagicProjectile.cs")
const GUN := preload("res://src/items/GunProjectile.cs")
const ARROW := preload("res://src/items/ArrowProjectile.cs")

# MINING-PROJECTILE-PRESSURE-PAD:
# Vanilla Collision.SwitchTiles tile 442 ProjectilePressurePad is triggered only when
# a projectile's AABB enters the oriented 16x10/10x16 strip (old outside, new inside).
# Player overlap and direct wire pulses must not trigger it.

func _state_path() -> String:
	return ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")

func _reset_state() -> void:
	var path := _state_path()
	if FileAccess.file_exists(path):
		DirAccess.remove_absolute(path)

func _spawn_world() -> Array:
	_reset_state()
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _clear_box(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _local_dir(world: Node, dir: Vector3) -> Vector3:
	return world.Terrain.to_global(dir) - world.Terrain.to_global(Vector3.ZERO)

func _world_pos(world: Node, local_pos: Vector3) -> Vector3:
	return world.Terrain.to_global(local_pos)

func _launch_magic(world: Node, from_local: Vector3, vel_local: Vector3,
		radius: float = 0.25) -> Node:
	var p = MAGIC.new()
	p.Velocity = _local_dir(world, vel_local)
	p.CollisionRadius = radius
	p.Damage = 0
	p.LifeSeconds = 1.0
	p.GravityScale = 0.0
	p.DieOnTerrain = false
	p.BounceOnTerrain = false
	p.OwnerPlayer = null
	world.add_child(p)
	p.global_position = _world_pos(world, from_local)
	return p

func _launch_arrow(world: Node, from_local: Vector3, vel_local: Vector3) -> Node:
	var a = ARROW.new()
	a.Velocity = _local_dir(world, vel_local)
	a.Gravity = 0.0
	a.Damage = 0
	a.OwnerPlayer = null
	world.add_child(a)
	a.global_position = _world_pos(world, from_local)
	return a

func _launch_gun(world: Node, from_local: Vector3, vel_local: Vector3) -> Node:
	var g = GUN.new()
	g.Velocity = _local_dir(world, vel_local)
	g.Damage = 0
	g.LifeSeconds = 1.0
	g.ExplosionRadius = 0.0
	g.OwnerPlayer = null
	world.add_child(g)
	g.global_position = _world_pos(world, from_local)
	return g

func _wait_physics_frames(count: int) -> void:
	for _i in range(count):
		await get_tree().physics_frame

func _setup_pad_and_lamp(world: Node, pad: Vector3i) -> Vector3i:
	var wiring = world.Wiring
	var lamp: Vector3i = pad + Vector3i.RIGHT * 2
	assert_bool(wiring.AddDeviceColored(pad, "ProjectilePressurePad", 0)).is_true()
	assert_bool(wiring.PlaceWireColor(pad + Vector3i.RIGHT, 0)).is_true()
	assert_bool(wiring.AddDeviceColored(lamp, "Lamp", 0)).is_true()
	return lamp

func test_pressure_pad_requires_projectile_entry_and_orientation() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var wiring = world.Wiring
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-10, 18, 6)
	_clear_box(tool, base, 16, -4, 8, 5)
	var pad: Vector3i = base + Vector3i(2, 1, 0)
	var lamp := _setup_pad_and_lamp(world, pad)
	assert_int(int(wiring.GetDeviceFrameXAt(pad))).is_equal(0)
	assert_bool(wiring.GetDeviceStateAt(lamp)).is_false()

	# Player overlap must not trigger tile 442 (unlike ordinary pressure plates).
	var saved_player_pos: Vector3 = player.global_position
	player.global_position = _world_pos(world, Vector3(pad) + Vector3(0.5, 0.5, 0.5))
	wiring.AdvanceMechanismsForTest(0.1)
	await get_tree().process_frame
	assert_int(int(wiring.ProjectilePressurePadPulses)).is_equal(0)
	assert_bool(wiring.GetDeviceStateAt(lamp)).is_false()
	player.global_position = saved_player_pos

	# Direct wire pulse hitting the pad must not toggle/set its State.
	wiring.TriggerAtColor(lamp, 0)
	await get_tree().process_frame
	assert_bool(wiring.GetDeviceStateAt(pad)).is_false()

	# FrameX 0 = lower strip: a trap-like unowned local projectile entering from above
	# toggles the lamp once and increments the pulse counter.
	var p1 = _launch_magic(world, Vector3(pad) + Vector3(0.5, 1.5, 0.5),
		Vector3(0.0, -10.0, 0.0))
	await _wait_physics_frames(18)
	assert_int(int(wiring.ProjectilePressurePadPulses)).override_failure_message(
		"MagicProjectile entering frame0 lower strip must pulse once").is_equal(1)
	assert_bool(wiring.GetDeviceStateAt(lamp)).is_true()
	if is_instance_valid(p1):
		p1.queue_free()
	await get_tree().process_frame
	wiring.AdvanceMechanismsForTest(0.05)
	assert_int(int(wiring.ProjectilePressurePadPulses)).is_equal(1)

	# Already inside the strip (inside -> inside) must not retrigger.
	var p2 = _launch_magic(world, Vector3(pad) + Vector3(0.5, 0.2, 0.5),
		Vector3(0.0, 0.5, 0.0))
	await _wait_physics_frames(5)
	assert_int(int(wiring.ProjectilePressurePadPulses)).is_equal(1)
	assert_bool(wiring.GetDeviceStateAt(lamp)).is_true()
	if is_instance_valid(p2):
		p2.queue_free()
	await get_tree().process_frame
	wiring.AdvanceMechanismsForTest(0.05)
	assert_int(int(wiring.ProjectilePressurePadPulses)).is_equal(1)

	# Rotate to FrameX 66 = right strip using the real hammer path with right support.
	tool.set_voxel(pad + Vector3i.RIGHT, int(world.GetBlockModel("Stone")))
	player.ClearMainInventory()
	player.GiveItem("WoodenHammer", 1)
	assert_bool(player.SelectItemById("WoodenHammer")).is_true()
	assert_bool(bool(player.HammerVoxelAt(pad))).is_true()
	assert_int(int(wiring.GetDeviceFrameXAt(pad))).is_equal(66)

	# x=0.05 vertical projectile misses the right strip (x .375..1).
	var p3 = _launch_magic(world, Vector3(pad) + Vector3(0.05, 1.5, 0.5),
		Vector3(0.0, -10.0, 0.0))
	await _wait_physics_frames(18)
	assert_int(int(wiring.ProjectilePressurePadPulses)).override_failure_message(
		"Frame66 right strip must ignore path at x=0.05").is_equal(1)
	assert_bool(wiring.GetDeviceStateAt(lamp)).is_true()
	if is_instance_valid(p3):
		p3.queue_free()
	await get_tree().process_frame

	# x=0.8 crosses the right strip and triggers.
	var p4 = _launch_magic(world, Vector3(pad) + Vector3(0.8, 1.5, 0.5),
		Vector3(0.0, -10.0, 0.0))
	await _wait_physics_frames(18)
	assert_int(int(wiring.ProjectilePressurePadPulses)).override_failure_message(
		"Frame66 right strip must trigger path at x=0.8").is_equal(2)
	assert_bool(wiring.GetDeviceStateAt(lamp)).is_false()
	if is_instance_valid(p4):
		p4.queue_free()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)

func test_arrow_and_gun_projectiles_share_pressure_pad_hitbox() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var wiring = world.Wiring
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-10, 18, 6)
	_clear_box(tool, base, 16, -4, 8, 5)
	var pad_arrow: Vector3i = base + Vector3i(0, 1, 0)
	var lamp_arrow := _setup_pad_and_lamp(world, pad_arrow)
	var pad_gun: Vector3i = base + Vector3i(0, 1, 4)
	var lamp_gun := _setup_pad_and_lamp(world, pad_gun)

	var a = _launch_arrow(world, Vector3(pad_arrow) + Vector3(0.5, 1.5, 0.5),
		Vector3(0.4, -10.0, 0.0))
	await _wait_physics_frames(18)
	assert_int(int(wiring.ProjectilePressurePadPulses)).is_equal(1)
	assert_bool(wiring.GetDeviceStateAt(lamp_arrow)).is_true()
	if is_instance_valid(a):
		a.queue_free()
	await get_tree().process_frame

	var g = _launch_gun(world, Vector3(pad_gun) + Vector3(0.6, 1.5, 0.5),
		Vector3(0.0, -10.0, 0.0))
	await _wait_physics_frames(18)
	assert_int(int(wiring.ProjectilePressurePadPulses)).is_equal(2)
	assert_bool(wiring.GetDeviceStateAt(lamp_gun)).is_true()
	if is_instance_valid(g):
		g.queue_free()
	await get_tree().process_frame
	_reset_state()
	await Helper.dispose_world(self, world)
