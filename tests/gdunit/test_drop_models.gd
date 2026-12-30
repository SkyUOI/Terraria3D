class_name TestDropModels
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 ItemID.Sets.Deprecated + internal cursor/hidden IDs. Their .res art is
# retained for audits, but DropVisual must never register or spawn them as obtainable drops.
const UNAVAILABLE := [
	"ApplePieSlice", "BejeweledStaff", "BoringBow", "BossBagDarkMage", "BossBagOgre",
	"ColorOnlyDye", "CrimsonAltarIcon", "DemonAltarIcon", "Deprecated6143",
	"EtherianJavelin", "FirstFractal", "GoblinBomberCap", "GoblinMask",
	"KoboldDynamiteBackpack", "NebulaAxe", "NebulaChainsaw", "NebulaHammer",
	"OgreMask", "PhasicWarpEjector", "SharpBarb", "SkeletonBow", "SleepingIcon",
	"SolarFlareAxe", "SolarFlareChainsaw", "SolarFlareHammer", "StardustAxe",
	"StardustChainsaw", "StardustHammer", "TimerCrit", "VortexAxe",
	"VortexChainsaw", "VortexHammer",
]

# Legacy model-file stems whose canonical item IDs differ in spelling/case.
const ALIAS_MODEL_STEMS := [
	"BandofRegeneration", "BlandWhip", "CloudinaBottle", "WandofSparking",
]


func test_world_drop_mesh_and_pickup() -> void:
	var world := Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self, player)
	var count := 0
	for file in ResourceLoader.list_directory("res://src/items/models/"):
		if not file.ends_with(".res"):
			continue
		var id := file.get_basename()
		var drop = world.SpawnManager.SpawnDroppedItem(id, 1, player.global_position)
		if ALIAS_MODEL_STEMS.has(id):
			assert_object(drop).override_failure_message(id + " alias stem must not register a duplicate").is_null()
			continue
		if UNAVAILABLE.has(id):
			assert_object(drop).override_failure_message(id + " must stay unavailable").is_null()
			if id == "ColorOnlyDye":
				# Client visual path may still render the audit mesh by id without a registered item.
				world.Network.ClientSpawnDrop(42, id, 1, player.global_position)
				var client_mesh = world.get_node("NetDrop_42/DropVisual").mesh
				assert_bool(client_mesh is ArrayMesh).is_true()
				assert_str(client_mesh.resource_name).is_equal(id)
				world.Network.ClientRemoveDrop(42)
			continue
		assert_object(drop).override_failure_message(id).is_not_null()
		if not drop:
			continue
		var visual = drop.get_node("DropVisual")
		assert_str(visual.mesh.resource_name).is_equal(id)
		assert_bool(visual.mesh is ArrayMesh).override_failure_message(id).is_true()
		assert_bool(visual.mesh.get_meta("inventory_icon") is Texture2D).is_true()
		var size: Vector3 = visual.mesh.get_aabb().size * visual.scale
		assert_bool(size.length() > 0 and size[size.max_axis_index()] <= 0.451).is_true()
		drop.free()
		count += 1
	assert_int(count).is_greater_equal(3756)
	var other = world.SpawnManager.SpawnDroppedItem("WoodenSword", 1, player.global_position)
	assert_bool(other.get_node("DropVisual").mesh is ArrayMesh).is_true()
	other.free()
	var before := int(player.CountInventoryItem("Burger"))
	var stack = world.SpawnManager.SpawnDroppedItem("Burger", 3, player.global_position)
	stack.freeze = true
	assert_int(player.CountInventoryItem("Burger")).is_equal(before)
	await get_tree().create_timer(1.15).timeout
	assert_bool(is_instance_valid(stack)).is_false()
	assert_int(player.CountInventoryItem("Burger")).is_equal(before + 3)

	# ManaCloakStar (4143, ProjectileID.ManaCloakStar drop): instant +50 mana pickup,
	# never occupies inventory, no gravity, +300 px grab range and 5s lifetime.
	player.set_process(false)
	player.Enable = false
	player.ManaMax = 200
	player.Mana = 5
	# Spawn 8 wu away: beyond the base 1.5 pickup radius but inside 1.5 + 300px/32 (~10.875).
	var mana_star = world.SpawnManager.SpawnDroppedItem(
		"ManaCloakStar", 1, player.global_position + Vector3(8.0, 0.0, 0.0))
	assert_object(mana_star).is_not_null()
	mana_star.freeze = true
	assert_float(float(mana_star.gravity_scale)).is_equal(0.0)
	assert_float(float(mana_star.DespawnTime)).is_equal(5.0)
	await get_tree().create_timer(1.15).timeout
	assert_bool(is_instance_valid(mana_star)).is_false()
	assert_int(int(player.Mana)).is_equal(55)
	assert_int(int(player.CountInventoryItem("ManaCloakStar"))).is_equal(0)
	await Helper.dispose_world(self, world)
