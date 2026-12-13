@tool
class_name CocotasCrop
extends Node2D
## A crop plant (Cocotas Farm by Cocotas Lab).
##
## Put the plant at the center of the ground cell (TileMapLayer.map_to_local). The frame (64 × 128) has its bottom
## edge on the bottom edge of the cell and the plant foot 14 px above it, in the middle. The sprite sits on the foot,
## 18 px below the center of the cell, and this node has y_sort_enabled on. Turn it on in the parent node too: that
## way the plant is sorted by its foot, and the plants (and the character) lower down are drawn in front of the ones
## above (ripe corn is tall).

## Emitted when the stage changes (by grow(), wilt() or the property).
signal stage_changed(new_stage: int)

enum Crop { CARROT, ONION, POTATO, LETTUCE, KALE, TOMATO, STRAWBERRY, CORN, PUMPKIN, WATERMELON, WHEAT }
enum Stage { SPROUT, GROWING, RIPE, WILTED }

## Names used by the animations in the SpriteFrames (crops.tres): "<crop>_<stage>".
const CROPS: Array[String] = ["carrot", "onion", "potato", "lettuce", "kale", "tomato", "strawberry", "corn", "pumpkin", "watermelon", "wheat"]
const STAGES: Array[String] = ["sprout", "growing", "ripe", "wilted"]

## The planted crop.
@export var crop: Crop = Crop.CARROT:
	set(value):
		crop = value
		_update()

## The growth stage. RIPE is the "ready to harvest" signal.
@export var stage: Stage = Stage.SPROUT:
	set(value):
		var changed := value != stage
		stage = value
		_update()
		if changed:
			stage_changed.emit(stage)

## 2-frame sway when the plant is ripe.
@export var sway := true:
	set(value):
		sway = value
		_update()


func _ready() -> void:
	_update()


## Name of the current animation in the SpriteFrames, for example "carrot_ripe".
func animation_name() -> String:
	return "%s_%s" % [CROPS[crop], STAGES[stage]]


## Moves one stage forward: sprout, growing, ripe. Stops at ripe and never leaves wilted.
func grow() -> void:
	if stage < Stage.RIPE:
		stage = (stage + 1) as Stage


## True only at the ripe stage.
func can_harvest() -> bool:
	return stage == Stage.RIPE


## Moves to the wilted stage (for example, when nobody watered it).
func wilt() -> void:
	stage = Stage.WILTED


func _update() -> void:
	var sprite := get_node_or_null("Sprite") as AnimatedSprite2D
	if sprite == null or sprite.sprite_frames == null:
		return
	var anim := StringName(animation_name())
	if not sprite.sprite_frames.has_animation(anim):
		push_warning("Animation not found in the SpriteFrames: %s" % anim)
		return
	sprite.animation = anim
	if stage == Stage.RIPE and sway:
		sprite.play(anim)
		# each plant starts at a different point of the sway (from its position), so the bed does not sway in unison
		var phase := fposmod(position.x / 173.0 + position.y / 97.0, 1.0) * 2.0
		sprite.frame = int(phase)
		sprite.frame_progress = phase - int(phase)
	else:
		sprite.stop()
		sprite.frame = 0
