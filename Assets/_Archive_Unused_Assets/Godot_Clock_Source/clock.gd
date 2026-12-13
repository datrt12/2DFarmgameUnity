extends Node2D

var hour_rotation_degrees:int = 0
@onready var minute_clock: Timer = $Timer # Get the Timer node
@onready var minute_hand: Node2D = $minute_hand
# @onready var second_hand: Node2D = $second_hand #Uncomment if you want to use a second hand
@onready var hour_hand: Node2D = $hour_hand

# You can set this in the Inspector.
# 1.0 = 1 game-minute per second (fast)
# 60.0 = 1 game-hour per second (very fast)
@export var time_scale: int = 1

func _ready() -> void:
	minute_hand.rotation = 0
	hour_hand.rotation = 0
	# second_hand.rotation = 0 #Uncomment if you want to use a second hand

	minute_clock.timeout.connect(_on_timer_timeout)
	minute_clock.start()


func _on_timer_timeout() -> void:
	# This function runs every "tick" of the timer.
	# We will advance time based on the timer's wait_time and our scale.
	# Let's assume the Timer Wait Time is 1.0 second.

	# hour_rotation_degrees will now represent "game minutes"
	hour_rotation_degrees += time_scale

	# --- Hour Hand ---
	# A 12-hour clock (720 minutes). 360 degrees / 720 minutes = 0.5 deg/min
	var hour_rotation = hour_rotation_degrees * 0.5
	hour_hand.rotation = deg_to_rad(hour_rotation)

	# --- Minute Hand ---
	# 60 minutes. 360 degrees / 60 minutes = 6 deg/min
	var minute_rotation_degrees: int = hour_rotation_degrees * 6
	minute_hand.rotation = deg_to_rad(minute_rotation_degrees)

	# --- Second Hand ---
	# 60 seconds. 360 degrees / 60 seconds = 6 deg/sec
	# We can base this on the minute rotation for simplicity
	# var second_rotation_degrees: int = minute_rotation_degrees * 60 #Uncomment if you want to use a second hand
	# second_hand.rotation = deg_to_rad(second_rotation_degrees) #Uncomment if you want to use a second hand