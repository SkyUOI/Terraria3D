extends SceneTree

# Rendered acceptance showcase for the vanilla pot system (TileID.Pots = 28):
# 01 EnsurePots seeds pot furniture across the compressed world (cabins + caves).
# 02 Screenshots: a shallow cabin-band pot and a deep cave pot, framed by a
#    dedicated camera with a temporary lamp for the unlit underground air.
# 03 Any pickaxe strike shatters a pot like vanilla CheckPot: loot drops spawn,
#    BrokenPots records the site, and the node leaves the furniture set.

const POT_IDS := ["Pot", "PotSnow", "PotJungle", "PotCorrupt", "PotCrimson", "PotDesert"]

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var cam: Camera3D
var failed := false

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

func check(ok: bool, message: String) -> void:
	if not ok:
		failed = true
		push_error("POTS_FAIL: " + message)

func pots() -> Array:
	var result := []
	for node in get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and POT_IDS.has(str(node.FurnitureId)):
			result.append(node)
	return result

func drop_count() -> int:
	var container: Node = world.get_node_or_null("Entities")
	if container == null:
		return 0
	var count := 0
	for node in container.get_children():
		if is_instance_valid(node) and node.get("ItemId") != null:
			count += 1
	return count

func frame_pot(pot: Node) -> void:
	var anchor: Vector3i = pot.VoxelPos
	var center: Vector3 = world.Terrain.to_global(
		Vector3(anchor.x + 1.0, anchor.y + 1.0, anchor.z + 1.0))
	var lamp := OmniLight3D.new()
	lamp.omni_range = 10.0
	lamp.light_energy = 3.0
	lamp.position = world.Terrain.to_global(
		Vector3(anchor.x + 1.0, anchor.y + 3.0, anchor.z + 1.0))
	world.add_child(lamp)
	cam.global_position = world.Terrain.to_global(
		Vector3(anchor.x + 1.2, anchor.y + 2.6, anchor.z + 5.5))
	cam.look_at(center)
	for _i in range(30):
		await physics_frame

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	await physics_frame
	cam = Camera3D.new()
	cam.fov = 48.0
	cam.near = 0.05
	world.add_child(cam)

	var found := pots()
	check(found.size() > 0, "EnsurePots seeded no pot furniture into the world")
	if found.size() == 0:
		print("POTS_FAIL: no pots seeded")
		quit(1)
		return
	print("POTS_SEEDED: ", found.size())

	# Shallowest pot (cabin band) and one deep cave pot.
	var shallow: Node = null
	var deep: Node = null
	for pot in found:
		if shallow == null or pot.VoxelPos.y > shallow.VoxelPos.y:
			shallow = pot
		if pot.VoxelPos.y < -60 and (deep == null or pot.VoxelPos.y < deep.VoxelPos.y):
			deep = pot

	cam.make_current()
	await frame_pot(shallow)
	await shot("pots_cabin")
	print("POTS_CABIN_SHOT at ", shallow.VoxelPos, " id ", shallow.FurnitureId)
	if deep != null:
		await frame_pot(deep)
		await shot("pots_cave")
		print("POTS_CAVE_SHOT at ", deep.VoxelPos, " id ", deep.FurnitureId)

	# Vanilla CheckPot: any pickaxe strike shatters the pot and rolls loot.
	var target: Node = shallow
	var cell: Vector3i = target.VoxelPos
	var before := drop_count()
	player.ClearMainInventory()
	player.GiveItem("CopperPickaxe", 1)
	var shattered: bool = player.HitVoxelWithTool(cell, "CopperPickaxe")
	print("POTS_HIT: shattered=", shattered,
		" still_valid=", is_instance_valid(target),
		" pots_before=", pots().size())
	check(shattered, "pickaxe strike did not shatter the pot")
	for _i in range(6):
		await physics_frame
	check(not is_instance_valid(target) or target.is_queued_for_deletion(),
		"pot node survived the shattering strike")
	check(world.PotSiteBrokenForTest(cell), "BrokenPots is missing the shattered site")
	check(drop_count() > before, "no loot drops spawned from the shattered pot")
	print("POTS_DROPS: ", drop_count() - before)

	if failed:
		quit(1)
	else:
		print("POTS_SHOWCASE_PASSED")
		quit(0)
