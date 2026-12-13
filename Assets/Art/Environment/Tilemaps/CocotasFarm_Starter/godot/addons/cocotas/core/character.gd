@tool
class_name CocotasCharacter
extends CharacterBody2D
## A character from Cocotas Farm by Cocotas Lab (characters): the Farmer and the 4 NPCs (the Farmer's Wife, the
## Farmhand, the Mechanic and the Maid).
##
## The node sits at the character's FOOT (the middle between the boots, on the ground). Put the characters in a Node2D
## with y_sort_enabled on: Y Sort sorts by the node's position, so whoever is lower on screen goes in front.
## Two AnimatedSprite2D play the same animation, on the same frame: Body (the character with empty hands) and Piece (the
## tool or the item, always drawn over the body and already cut where the body passes in front of it). To swap the
## tool, swap only the Piece (the tool property does that). The collision is a 20 × 8 rectangle centered on the foot.
## The SpriteFrames come from the frames/ folder of the installed characters packs, found at runtime.
##
## Each NPC only has the animations of their role (has_animation()): the Farmer's Wife waters and harvests, the Farmhand
## tills, chops and pushes the plow, the Mechanic digs and carries the bucket and the feed, and the Maid carries the
## basket and milks (with the bucket in hand). What the character does not have does not play: use_tool() and carry()
## return false, and the idle stays in place.

## Emitted when the state or the direction changes.
signal state_changed(new_state: int, new_direction: int)
## Emitted on the impact frame of the action (when the tool hits): target is the point ahead of the foot
## (target_point()), in the parent node's space.
signal tool_used(tool: int, target: Vector2)
## Emitted when the action ends (one loop of the animation) and the character is idle again.
signal action_finished(tool: int)
## Emitted when go_to() reaches the point (or when the path gets stuck on a collision).
signal arrived

enum Character { FARMER, FARMER_WIFE, FARMHAND, MECHANIC, MAID }
enum State { IDLE, WALK, ACTION }
enum Direction { SOUTH, NORTH, WEST, EAST }
enum Tool { NONE, HOE, WATERING_CAN, BASKET, AXE, SICKLE, SHOVEL, PITCHFORK, PICKAXE, BUCKET, PLOW }
enum Item { NONE, BUCKET, CRATE, FEED, BASKET }

const _Assets := preload("assets.gd")

const CHARACTERS: Array[String] = ["farmer", "farmer_wife", "farmhand", "mechanic", "maid"]
const DIRECTIONS: Array[String] = ["south", "north", "west", "east"]
const VECTORS: Array[Vector2] = [Vector2.DOWN, Vector2.UP, Vector2.LEFT, Vector2.RIGHT]
## The animation of each tool (the sickle uses the chop motion, and the pitchfork the dig motion).
const ACTIONS: Array[String] = ["", "till", "watering", "harvest", "chop", "reap", "dig", "fork_hay", "mine", "fill"]
## The piece (the layer) of each tool and of each item.
const TOOL_PIECES: Array[String] = ["", "hoe", "watering_can", "basket", "axe", "sickle", "shovel", "pitchfork", "pickaxe", "bucket"]
const ITEMS: Array[String] = ["", "bucket", "crate", "feed", "basket"]
## The action that changes with the character: for the Maid, using the bucket is milking (tool 9 is the BUCKET).
const CHARACTER_ACTIONS := {"maid": {9: "milking"}}
## The piece (the layer) of each action.
const ACTION_PIECES := {"till": "hoe", "watering": "watering_can", "harvest": "basket", "chop": "axe", "reap": "sickle", "dig": "shovel", "fork_hay": "pitchfork", "mine": "pickaxe", "fill": "bucket", "milking": "bucket"}
## The piece layers: "<character>_<piece>", each one in frames/<character>_<piece>.tres (only the animations where the
## piece shows).
const LAYERS: Array[String] = ["farmer_hoe", "farmer_watering_can", "farmer_basket", "farmer_axe", "farmer_sickle", "farmer_shovel", "farmer_pitchfork", "farmer_pickaxe", "farmer_bucket", "farmer_crate", "farmer_plow", "farmer_wife_watering_can", "farmer_wife_basket", "farmhand_hoe", "farmhand_axe", "farmhand_plow", "mechanic_shovel", "mechanic_bucket", "mechanic_feed", "maid_basket", "maid_bucket"]
## The impact frame of each action: tool_used fires on it.
const IMPACT := {"till": 2, "watering": 2, "harvest": 2, "chop": 2, "reap": 2, "dig": 1, "fork_hay": 1, "mine": 2, "fill": 2, "milking": 2}
## The speed (px per second) at which the planted foot does not slide with the walk at 10 frames per second.
const STEP_SPEED := 48.0
const FOOT := Vector2(64, 114)

## Which character: the Farmer or one of the 4 NPCs.
@export var character: Character = Character.FARMER:
	set(value):
		character = value
		_update()

## Where the character faces.
@export var direction: Direction = Direction.SOUTH:
	set(value):
		var changed := value != direction
		direction = value
		_update()
		if changed:
			state_changed.emit(state, direction)

## The tool in hand: use_tool() plays its action, with the piece over the body. The PLOW has no action: with it in hand,
## idle and walk become pushing the plow, and every new cell ahead of the foot comes out in tool_used.
@export var tool: Tool = Tool.NONE:
	set(value):
		tool = value
		_update()

## The carried item (NONE = free hands): the bucket, the crate and the feed in the arms, the basket in hand. With an
## item, idle and walk become carrying.
@export var item: Item = Item.NONE:
	set(value):
		item = value
		_update()

## Shows the hand piece (the layer). Off, only the body, with the hands in the action pose.
@export var show_piece := true:
	set(value):
		show_piece = value
		_update()

## Repeats the tool action forever (useful in the editor, to see the tool in hand, and for background characters).
@export var loop_action := false:
	set(value):
		loop_action = value
		if value and _has_action(tool):
			state = State.ACTION
			_action = tool_action(tool)
		elif not value and state == State.ACTION:
			state = State.IDLE
		_update()

## Walking speed (px per second). The animation follows: the planted foot does not slide at any speed.
@export var speed := 48.0
## Distance ahead of the foot where the tool hits (target_point()).
@export var reach := 40.0
## The size of a ground cell (px): pushing the plow, every new cell ahead of the foot comes out in tool_used.
@export var cell_size := 64.0

@export_group("Test control")
## Turns on the keyboard control: arrows or WASD walk, Space or E use the tool, 1 to 9 pick the tool, 0 takes the
## plow, C picks up or drops the crate, B the bucket, R the feed and T the basket. Turn it off in your game.
@export var keyboard_control := false

var state: State = State.IDLE
var _action := ""
var _going := false
var _target := Vector2.ZERO
var _stuck := 0.0
var _plowed_cell := Vector2i(1 << 30, 1 << 30)

static var _warned := {}


func _ready() -> void:
	var body := get_node_or_null("Body") as AnimatedSprite2D
	if body and not Engine.is_editor_hint():
		body.frame_changed.connect(_on_frame_changed)
		body.animation_looped.connect(_on_loop_finished)
	_update()


## The body SpriteFrames of a character (frames/<character>_body.tres, with the <animation>_<direction> animations), or
## null when no installed pack has it.
static func body_frames(which: Character) -> SpriteFrames:
	return _Assets.find(CocotasCharacter, "frames/%s_body.tres" % CHARACTERS[which]) as SpriteFrames


## The SpriteFrames of a piece layer ("<character>_<piece>", e.g. "farmer_hoe"), or null when the character has no such
## layer or no installed pack has it.
static func layer_frames(layer: String) -> SpriteFrames:
	if not layer in LAYERS:
		return null
	return _Assets.find(CocotasCharacter, "frames/%s.tres" % layer) as SpriteFrames


## Name of the animation playing: <animation>_<direction> (e.g. walk_south, watering_east, carry_crate_walk_north).
func animation_name() -> String:
	var d: String = DIRECTIONS[direction]
	if state == State.ACTION and _action != "":
		return "%s_%s" % [_action, d]
	if item != Item.NONE and has_animation("carry_" + ITEMS[item]):
		return ("carry_%s_walk_%s" if state == State.WALK else "carry_%s_%s") % [ITEMS[item], d]
	if tool == Tool.PLOW and has_animation("push_plow"):
		return ("push_plow_walk_%s" if state == State.WALK else "push_plow_%s") % d
	return ("walk_%s" if state == State.WALK else "idle_%s") % d


## The piece shown in the current animation ("" if none).
func piece_name() -> String:
	if state == State.ACTION and _action != "":
		return ACTION_PIECES.get(_action, "")
	if item != Item.NONE and has_animation("carry_" + ITEMS[item]):
		return ITEMS[item]
	if tool == Tool.PLOW and has_animation("push_plow"):
		return "plow"
	return ""


## Does the character have this animation (without the direction: "watering", "carry_feed", "push_plow")? False when
## the character's frames are not installed.
func has_animation(base: String) -> bool:
	if base == "":
		return false
	var sf := body_frames(character)
	return sf != null and sf.has_animation(StringName(base + "_south"))


## The action of a tool for this character (for the Maid, the bucket is milking); "" if the tool has no action.
func tool_action(which: int) -> String:
	var own: Dictionary = CHARACTER_ACTIONS.get(CHARACTERS[character], {})
	if own.has(which):
		return own[which]
	return ACTIONS[which] if which > 0 and which < ACTIONS.size() else ""


## Can the character use the tool (has its action; with the plow, the pushing)?
func can_use(which: int) -> bool:
	if which == Tool.PLOW:
		return has_animation("push_plow")
	return _has_action(which)


## Can the character carry the item (has its carrying animation)?
func can_carry(which: int) -> bool:
	if which < 0 or which >= ITEMS.size():
		return false
	return which == Item.NONE or has_animation("carry_" + ITEMS[which])


func _has_action(which: int) -> bool:
	return has_animation(tool_action(which))


## The point ahead of the foot, where the tool hits (in the parent node's space, the same as position).
func target_point() -> Vector2:
	return position + VECTORS[direction] * reach


## The direction of a vector (the larger axis wins): to the right is EAST, down is SOUTH.
static func direction_of(v: Vector2) -> Direction:
	if absf(v.x) > absf(v.y):
		return Direction.EAST if v.x > 0.0 else Direction.WEST
	return Direction.SOUTH if v.y >= 0.0 else Direction.NORTH


## Turns to the direction (without changing the state).
func look(new_direction: Direction) -> void:
	direction = new_direction


## Turns toward a point (in the parent node's space).
func look_toward(point: Vector2) -> void:
	if point != position:
		direction = direction_of(point - position)


## Stops (cancels go_to() and the action).
func stop() -> void:
	_going = false
	velocity = Vector2.ZERO
	_set_state(State.IDLE)


## Plays the walk in the direction, without moving the node (for when your game moves the character).
func walk(new_direction: Direction) -> void:
	_going = false
	direction = new_direction
	_set_state(State.WALK)


## Walks to the point (in the parent node's space) and emits arrived.
func go_to(point: Vector2) -> void:
	if state == State.ACTION:
		return
	_target = point
	_going = true
	_stuck = 0.0
	look_toward(point)
	_set_state(State.WALK)


## Uses the tool (the one in the property, or the one passed): plays the action once, emits tool_used on the impact
## frame and action_finished at the end, and goes back to idle. Returns false if the hands are busy (carrying), if there
## is no tool or if the character does not have its action.
func use_tool(which: int = -1) -> bool:
	if which >= 0:
		tool = which as Tool
	if tool == Tool.PLOW or not _has_action(tool) or item != Item.NONE or state == State.ACTION:
		return false
	_going = false
	velocity = Vector2.ZERO
	_action = tool_action(tool)
	_set_state(State.ACTION)
	return true


## Picks up an item (the full bucket, the crate or the feed in the arms; the basket in hand). During an action, or if
## the character does not have the carrying animation of the item, it does not pick it up (returns false).
func carry(which: Item) -> bool:
	if state == State.ACTION or not can_carry(which):
		return false
	item = which
	return true


## Drops the item (the hands are free again).
func drop() -> void:
	item = Item.NONE


func _set_state(new_state: State) -> void:
	var changed := new_state != state
	state = new_state
	if new_state != State.ACTION and not loop_action:
		_action = ""
	_update()
	if changed:
		state_changed.emit(state, direction)


func _on_frame_changed() -> void:
	var body := $Body as AnimatedSprite2D
	var piece := $Piece as AnimatedSprite2D
	if piece.visible:
		piece.frame = body.frame
	if state == State.ACTION and _action != "" and body.frame == int(IMPACT.get(_action, 2)):
		tool_used.emit(tool, target_point())


func _on_loop_finished() -> void:
	if state == State.ACTION and not loop_action:
		var t := tool
		stop()
		action_finished.emit(t)


func _unhandled_input(event: InputEvent) -> void:
	if not keyboard_control or Engine.is_editor_hint():
		return
	var k := event as InputEventKey
	if k == null or not k.pressed or k.echo:
		return
	match k.physical_keycode:
		KEY_SPACE, KEY_E:
			use_tool()
		KEY_C:
			if item == Item.CRATE:
				drop()
			else:
				carry(Item.CRATE)
		KEY_B:
			if item == Item.BUCKET:
				drop()
			else:
				carry(Item.BUCKET)
		KEY_R:
			if item == Item.FEED:
				drop()
			else:
				carry(Item.FEED)
		KEY_T:
			if item == Item.BASKET:
				drop()
			else:
				carry(Item.BASKET)
		KEY_0:
			if state != State.ACTION:
				tool = Tool.PLOW
		_:
			var n := k.physical_keycode - KEY_0
			if n >= 1 and n <= 9 and state != State.ACTION:
				tool = n as Tool


func _physics_process(delta: float) -> void:
	if Engine.is_editor_hint():
		return
	_plow_while_pushing()
	if keyboard_control and not _going:
		var v := Vector2(
			float(Input.is_physical_key_pressed(KEY_RIGHT) or Input.is_physical_key_pressed(KEY_D))
			- float(Input.is_physical_key_pressed(KEY_LEFT) or Input.is_physical_key_pressed(KEY_A)),
			float(Input.is_physical_key_pressed(KEY_DOWN) or Input.is_physical_key_pressed(KEY_S))
			- float(Input.is_physical_key_pressed(KEY_UP) or Input.is_physical_key_pressed(KEY_W)))
		if state == State.ACTION:
			return
		if v != Vector2.ZERO:
			velocity = v.normalized() * speed
			var new_direction := direction_of(v)
			if new_direction != direction:
				direction = new_direction
			if state != State.WALK:
				_set_state(State.WALK)
			move_and_slide()
		elif state == State.WALK:
			stop()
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
		var new_direction := direction_of(velocity)
		if new_direction != direction:
			direction = new_direction
		var before := position
		move_and_slide()
		if position.distance_to(before) < step * 0.25:
			_stuck += delta
			if _stuck > 0.4:
				_arrive()
		else:
			_stuck = 0.0


## Pushing the plow and walking: every new cell ahead of the foot comes out in tool_used(PLOW, target).
func _plow_while_pushing() -> void:
	if tool != Tool.PLOW or not can_use(tool) or piece_name() != "plow" or state != State.WALK:
		_plowed_cell = Vector2i(1 << 30, 1 << 30)
		return
	var target := target_point()
	var cell := Vector2i(floori(target.x / cell_size), floori(target.y / cell_size))
	if cell != _plowed_cell:
		_plowed_cell = cell
		tool_used.emit(tool, target)


func _arrive() -> void:
	_going = false
	velocity = Vector2.ZERO
	_set_state(State.IDLE)
	arrived.emit()


func _update() -> void:
	var body := get_node_or_null("Body") as AnimatedSprite2D
	var piece := get_node_or_null("Piece") as AnimatedSprite2D
	if body == null or piece == null:
		return
	if loop_action and _has_action(tool) and item == Item.NONE:
		state = State.ACTION
		_action = tool_action(tool)
	elif state == State.ACTION and not has_animation(_action):
		# switched to a character that does not have this action: back to idle
		state = State.IDLE
		_action = ""
	body.centered = false
	body.position = Vector2.ZERO
	body.offset = -FOOT
	piece.centered = false
	piece.position = Vector2.ZERO
	piece.offset = -FOOT
	var sf := body_frames(character)
	if sf == null:
		# the pack with this character is not installed: the sprites stay as they are
		_warn_missing("frames/%s_body.tres" % CHARACTERS[character])
		piece.visible = false
		return
	var anim := StringName(animation_name())
	if not sf.has_animation(anim):
		_warn_missing("animation %s in frames/%s_body.tres" % [anim, CHARACTERS[character]])
		piece.visible = false
		return
	var before := String(body.animation)
	var same := body.sprite_frames == sf and before.substr(0, before.rfind("_")) == String(anim).substr(0, String(anim).rfind("_"))
	var frame := body.frame
	var progress := body.frame_progress
	if body.sprite_frames != sf:
		body.sprite_frames = sf
	if body.animation != anim or not body.is_playing():
		body.play(anim)
		if same and state != State.ACTION:
			# only the direction changed: keep the same point of the cycle (the step does not restart)
			body.set_frame_and_progress(frame, progress)
	body.speed_scale = (speed / STEP_SPEED) if state == State.WALK else 1.0
	var piece_now := piece_name()
	var layer := "%s_%s" % [CHARACTERS[character], piece_now]
	var shown := show_piece and piece_now != "" and layer in LAYERS
	var lf: SpriteFrames = layer_frames(layer) if shown else null
	if shown and lf == null:
		_warn_missing("frames/%s.tres" % layer)
	shown = lf != null
	piece.visible = shown
	if shown:
		if piece.sprite_frames != lf:
			piece.sprite_frames = lf
		if piece.sprite_frames.has_animation(anim):
			piece.animation = anim
			piece.stop()
			piece.frame = body.frame
		else:
			piece.visible = false


static func _warn_missing(what: String) -> void:
	if _warned.has(what):
		return
	_warned[what] = true
	push_warning("CocotasCharacter: %s not found in addons/cocotas/farm/; install the Cocotas Farm pack with this character" % what)
