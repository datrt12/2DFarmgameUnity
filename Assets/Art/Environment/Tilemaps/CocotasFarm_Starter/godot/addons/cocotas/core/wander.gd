class_name CocotasWander
extends Node
## The simple wander of an NPC (optional): add this node as a child of a CocotasCharacter. It walks the points, one
## after the other, in a loop, and does the task of each point. With no points, it wanders at random inside the radius.
## Turn it off with enabled = false (the character stops where it is); turned on again, it restarts from the first point.

## Emitted when the task of a point is done (the index of the point and the task).
signal task_done(index: int, task: String)

## Turns the wander on and off.
@export var enabled := true:
	set(value):
		enabled = value
		if not is_inside_tree():
			return
		if value:
			_start()
		else:
			_stop()

## The points of the wander, relative to the position where the character starts (in its parent node's space).
@export var points: PackedVector2Array = PackedVector2Array()

## The task of each point, in the same order:
## "" (just the pause); "<tool>@<direction>" uses the tool facing the direction (e.g. "watering_can@south",
## "bucket@west", which is milking for the Maid); "take:<item>" picks up the item (bucket, crate, feed or basket);
## "drop" drops the item; "plow" takes the plow (walking, the character pushes it) and "hands" puts the tool away. The
## direction also works with the others ("drop@east").
@export var tasks: PackedStringArray = PackedStringArray()

## How many times the tool is used at each point.
@export var repeats := 2

## The pause at each point, after the task (seconds).
@export var pause := 1.0

## With no points: wanders at random inside this radius (px), around the starting position.
@export var radius := 96.0

## How many tasks the wander has done so far (the package test reads this).
var tasks_done := 0

var _character: CocotasCharacter
var _start_position := Vector2.ZERO
var _generation := 0
var _running := false


func _ready() -> void:
	_character = get_parent() as CocotasCharacter
	if _character == null:
		push_warning("CocotasWander: the parent node must be a CocotasCharacter")
		return
	_start_position = _character.position
	if enabled:
		_start.call_deferred()


func _start() -> void:
	if _character == null or _running:
		return
	_running = true
	_generation += 1
	_wander(_generation)


func _stop() -> void:
	_generation += 1
	_running = false
	if _character:
		_character.stop()


func _wander(g: int) -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = hash(String(_character.name))
	var i := 0
	while _generation == g and is_inside_tree():
		var target: Vector2
		var task := ""
		if points.is_empty():
			target = _start_position + Vector2(rng.randf_range(-radius, radius), rng.randf_range(-radius, radius))
		else:
			var k := i % points.size()
			target = _start_position + points[k]
			task = tasks[k] if k < tasks.size() else ""
		if _character.position.distance_to(target) > 1.0:
			_character.go_to(target)
			await _character.arrived
		if _generation != g:
			return
		await _do(task, g)
		if _generation != g:
			return
		tasks_done += 1
		task_done.emit(i % maxi(points.size(), 1), task)
		await get_tree().create_timer(pause).timeout
		i += 1


func _do(task: String, g: int) -> void:
	if task == "":
		return
	var parts := task.split("@")
	var what := parts[0]
	if parts.size() > 1:
		var d := CocotasCharacter.DIRECTIONS.find(parts[1])
		if d >= 0:
			_character.look(d as CocotasCharacter.Direction)
	if what.begins_with("take:"):
		var it := CocotasCharacter.ITEMS.find(what.substr(5))
		if it >= 0:
			_character.carry(it as CocotasCharacter.Item)
	elif what == "drop":
		_character.drop()
	elif what == "plow":
		_character.tool = CocotasCharacter.Tool.PLOW
	elif what == "hands":
		_character.tool = CocotasCharacter.Tool.NONE
	else:
		var t := CocotasCharacter.TOOL_PIECES.find(what)
		for k in repeats:
			if _generation != g or t <= 0 or not _character.use_tool(t):
				return
			await _character.action_finished
