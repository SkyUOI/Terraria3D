extends SceneTree

# Headless diagnostic for pot seeding: loads the world and reports the
# [WorldPostProcess] pots seeding log. Run with an isolated XDG_DATA_HOME so
# repeated runs re-execute EnsurePots on a fresh world.

var world: Node

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	for _i in range(120):
		await physics_frame
	var count := 0
	var ids := {}
	for node in get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and ["Pot", "PotSnow", "PotJungle", "PotCorrupt", "PotCrimson", "PotDesert"].has(str(node.FurnitureId)):
			count += 1
			ids[str(node.FurnitureId)] = true
	print("DIAG pots_in_world=", count, " ids=", ids.keys())
	quit(0)
