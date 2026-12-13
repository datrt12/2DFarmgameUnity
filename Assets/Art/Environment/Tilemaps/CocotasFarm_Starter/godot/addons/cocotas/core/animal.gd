@tool
class_name CocotasAnimal
extends CharacterBody2D
## A farm animal from Cocotas Farm by Cocotas Lab (animals pack).
##
## The node sits at the animal's FOOT (the middle between the feet, on the ground; on the floating duck, the center of
## the waterline). Put the animals in a Node2D with y_sort_enabled on: Y Sort sorts by the node's position, so whoever
## is lower on screen goes in front. The sprite (AnimatedSprite2D) plays the animation <state>_<direction> (e.g.
## walk_south) from the SpriteFrames of the type (frames/ folder of the animals pack, found at runtime). The collision
## is a small rectangle centered on the foot. With wander on, the animal walks, eats and stops by itself near home (the
## position where it entered the scene).

## Emitted when the state or the direction changes.
signal state_changed(new_state: int, new_direction: int)
## Emitted when go_to() reaches the point (or when the path gets stuck on a collision).
signal arrived

enum Type { HEN_WHITE, HEN_SPECKLED, CHICK, ROOSTER, DUCK, PIG, PIG_MUDDY, SHEEP, SHEEP_SHORN, COW_SPOTTED, COW_BROWN, GOAT, HORSE }
enum State { IDLE, EAT, WALK }
enum Direction { SOUTH, NORTH, WEST, EAST }

const _Assets := preload("assets.gd")

## Names used in the animations and in the files.
const TYPES: Array[String] = ["hen_white", "hen_speckled", "chick", "rooster", "duck", "pig", "pig_muddy", "sheep", "sheep_shorn", "cow_spotted", "cow_brown", "goat", "horse"]
const STATES: Array[String] = ["idle", "eat", "walk"]
const DIRECTIONS: Array[String] = ["south", "north", "west", "east"]
## Path of the floating duck's SpriteFrames (idle and swim states) inside the animals pack.
const _WATER_FRAMES := "frames/duck_water.tres"
## Frame size of each type (64 for the small ones, 128 for the medium ones). The foot is 14 px above the bottom edge,
## in the middle.
const FRAME_SIZES: Array[int] = [64, 64, 64, 64, 64, 128, 128, 128, 128, 128, 128, 128, 128]
## Collision of each type: rectangle (width, height) centered on the foot.
const COLLISIONS: Array[Vector2] = [Vector2(16, 8), Vector2(16, 8), Vector2(10, 6), Vector2(18, 8), Vector2(18, 8), Vector2(32, 12), Vector2(32, 12), Vector2(34, 14), Vector2(30, 12), Vector2(48, 16), Vector2(48, 16), Vector2(30, 12), Vector2(52, 18)]

## The kind of animal.
@export var type: Type = Type.HEN_WHITE:
	set(value):
		type = value
		if not can_swim():
			in_water = false
		_update()

## What the animal is doing. On the water, EAT becomes IDLE and WALK plays the swim animation.
@export var state: State = State.IDLE:
	set(value):
		if in_water and value == State.EAT:
			value = State.IDLE
		var changed := value != state
		state = value
		_update()
		if changed:
			state_changed.emit(state, direction)

## Where the animal is facing.
@export var direction: Direction = Direction.SOUTH:
	set(value):
		var changed := value != direction
		direction = value
		_update()
		if changed:
			state_changed.emit(state, direction)

## Duck only: floating on the water (uses the duck_water sheet, with the waterline at the foot).
@export var in_water := false:
	set(value):
		in_water = value and can_swim()
		if in_water and state == State.EAT:
			state = State.IDLE
		_update()

@export_group("Wander")
## Turns on wandering by itself: walk to a point near home, eat, stop and look around.
@export var wander := false
## Wander radius: how far the animal goes from home (px).
@export var wander_radius := 96.0
## Walking speed (px per second). 36 matches the step of the small ones; for the medium ones, use about 48
## (suggested_speed()).
@export var speed := 36.0

## The center of the wandering: the position where the animal entered the scene (can be changed).
var home := Vector2.ZERO
var _target := Vector2.ZERO
var _going := false
var _timer := 0.0
var _stuck := 0.0
var _rng := RandomNumberGenerator.new()

static var _warned := {}


func _ready() -> void:
	home = position
	_rng.randomize()
	_timer = _rng.randf_range(0.2, 1.6)
	_update()


## The SpriteFrames of a type (frames/<type>.tres, e.g. frames/hen_white.tres), or null when the animals pack is not
## installed.
static func frames_of(kind: Type) -> SpriteFrames:
	return _Assets.find(CocotasAnimal, "frames/%s.tres" % TYPES[kind]) as SpriteFrames


## The SpriteFrames of the floating duck (frames/duck_water.tres), or null when the animals pack is not installed.
static func water_frames() -> SpriteFrames:
	return _Assets.find(CocotasAnimal, _WATER_FRAMES) as SpriteFrames


## True only for the duck (the only one that floats).
func can_swim() -> bool:
	return type == Type.DUCK


## Frame size of this type (64 or 128).
func frame_size() -> int:
	return FRAME_SIZES[type]


## The speed that matches the step of this type (px per second): 36 for the small ones and 48 for the medium ones.
func suggested_speed() -> float:
	return 36.0 if FRAME_SIZES[type] == 64 else 48.0


## Name of the playing animation: <state>_<direction> (on the water, idle_ or swim_).
func animation_name() -> String:
	var s: String = STATES[state]
	if in_water:
		s = "swim" if state == State.WALK else "idle"
	return "%s_%s" % [s, DIRECTIONS[direction]]


## The direction of a vector (the larger axis wins): to the right is EAST, down is SOUTH.
static func direction_of(v: Vector2) -> Direction:
	if absf(v.x) > absf(v.y):
		return Direction.EAST if v.x > 0.0 else Direction.WEST
	return Direction.SOUTH if v.y >= 0.0 else Direction.NORTH


## Turns to the direction (without changing the state).
func look(new_direction: Direction) -> void:
	direction = new_direction


## Turns toward a point (in the parent's space, the same as position).
func look_toward(point: Vector2) -> void:
	if point != position:
		direction = direction_of(point - position)


## Stops (and cancels go_to()).
func stop() -> void:
	_going = false
	velocity = Vector2.ZERO
	state = State.IDLE


## Eats (pecking or grazing) until the state changes. On the water, it stays idle.
func eat() -> void:
	_going = false
	velocity = Vector2.ZERO
	state = State.EAT


## Plays the walk in the direction, without moving the node (for when your game moves the animal).
func walk(new_direction: Direction) -> void:
	_going = false
	direction = new_direction
	state = State.WALK


## Walks to the point (in the parent's space) and emits arrived. Faces where it is walking.
func go_to(point: Vector2) -> void:
	_target = point
	_going = true
	_stuck = 0.0
	look_toward(point)
	state = State.WALK


func _physics_process(delta: float) -> void:
	if Engine.is_editor_hint():
		return
	if _going:
		var left := _target - position
		var step := speed * delta
		if left.length() <= step:
			velocity = left / delta
			move_and_slide()
			_arrive()
			return
		velocity = left.normalized() * speed
		var facing := direction_of(velocity)
		if facing != direction:
			direction = facing
		var before := position
		move_and_slide()
		if position.distance_to(before) < step * 0.25:
			_stuck += delta
			if _stuck > 0.4:
				_arrive()
		else:
			_stuck = 0.0
	elif wander:
		_timer -= delta
		if _timer <= 0.0:
			_next_step()


func _arrive() -> void:
	_going = false
	velocity = Vector2.ZERO
	state = State.IDLE
	_timer = _rng.randf_range(0.8, 2.4)
	arrived.emit()


func _next_step() -> void:
	var r := _rng.randf()
	if r < 0.5:
		var point := home + Vector2.from_angle(_rng.randf() * TAU) * _rng.randf_range(0.3, 1.0) * wander_radius
		go_to(point)
	elif r < 0.75 and not in_water:
		eat()
		_timer = _rng.randf_range(1.2, 2.8)
	else:
		stop()
		if _rng.randf() < 0.5:
			look(_rng.randi_range(0, 3) as Direction)
		_timer = _rng.randf_range(0.8, 2.4)


func _update() -> void:
	var spr := get_node_or_null("Sprite") as AnimatedSprite2D
	if spr == null:
		return
	var sf: SpriteFrames = water_frames() if in_water else frames_of(type)
	var anim := StringName(animation_name())
	if sf == null:
		_warn_missing(_WATER_FRAMES if in_water else "frames/%s.tres" % TYPES[type])
	else:
		var same_state := spr.sprite_frames == sf and String(spr.animation).get_slice("_", 0) == String(anim).get_slice("_", 0)
		var frame := spr.frame
		var progress := spr.frame_progress
		if spr.sprite_frames != sf:
			spr.sprite_frames = sf
		if spr.animation != anim or not spr.is_playing():
			spr.play(anim)
			if same_state:
				# only the direction changed: keep the same point of the cycle (the step does not restart)
				spr.set_frame_and_progress(frame, progress)
	var t := float(FRAME_SIZES[type])
	spr.centered = false
	spr.position = Vector2.ZERO
	spr.offset = Vector2(-t / 2.0, 14.0 - t)
	var shape := get_node_or_null("Collision") as CollisionShape2D
	if shape:
		var r := RectangleShape2D.new()
		r.size = COLLISIONS[type]
		shape.shape = r
		shape.position = Vector2.ZERO


static func _warn_missing(path: String) -> void:
	if _warned.has(path):
		return
	_warned[path] = true
	push_warning("CocotasAnimal: %s not found in addons/cocotas/farm/; install the Cocotas Farm animals pack" % path)
