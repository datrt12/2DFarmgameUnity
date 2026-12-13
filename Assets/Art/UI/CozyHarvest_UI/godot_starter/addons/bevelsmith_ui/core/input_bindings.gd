extends Node
## BevelUI.input: rebindable actions (keyboard + gamepad columns), saved through BevelUI.settings.
## See godot-ui/ARCHITECTURE.md for the contract.

signal bindings_changed
signal _resolved

const ADDON_DEFAULTS: Dictionary = {
	"ui_prev_tab": ["key:Q", "key:PageUp", "joy_button:9"],
	"ui_next_tab": ["key:E", "key:PageDown", "joy_button:10"],
	"hotbar_prev": ["mouse:4", "joy_button:9"],
	"hotbar_next": ["mouse:5", "joy_button:10"],
	"hotbar_use": ["key:Q", "joy_button:1"],
	"pause": ["key:Escape", "joy_button:6"],
}

const PAD_BUTTONS: Dictionary = {
	"xbox": ["A", "B", "X", "Y", "Back", "Guide", "Start", "LS", "RS", "LB", "RB", "Up", "Down", "Left", "Right"],
	"playstation": ["Cross", "Circle", "Square", "Triangle", "Share", "PS", "Options", "L3", "R3", "L1", "R1", "Up", "Down", "Left", "Right"],
	"nintendo": ["B", "A", "Y", "X", "Minus", "Home", "Plus", "LS", "RS", "L", "R", "Up", "Down", "Left", "Right"],
}
const PAD_TRIGGERS: Dictionary = {
	"xbox": ["LT", "RT"],
	"playstation": ["L2", "R2"],
	"nintendo": ["ZL", "ZR"],
}

var capturing: bool = false

var _ui: Node
var _last_pad: int = -1
var _cap_gamepad: bool = false
var _cap_id: int = 0
var _cap_event: InputEvent = null
var _swallow_release_until: int = 0
## Each rebindable action's events as the project had them before saved bindings were applied: what Reset goes back
## to for actions the config has no defaults for (actions a game already had in its Input Map).
var _initial: Dictionary = {}
## The same events themselves (copies): Reset puts these back exactly (modifiers, logical keys, devices and all).
var _initial_events: Dictionary = {}

## The pixel font's characters, the same list as FONT_CHARS in src/core/font (a test keeps them equal). Key names in
## other alphabets fall back to the physical key's English name.
const FONT_CHARS := "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ.,!?:-+/'() \"#$%&*;<=>@[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~ ¡¢£¤¥¦§¨©ª«¬®¯°±²³´µ¶·¸¹º»¼½¾¿ÀÁÂÃÄÅÆÇÈÉÊËÌÍÎÏÐÑÒÓÔÕÖ×ØÙÚÛÜÝÞßàáâãäåæçèéêëìíîïðñòóôõö÷øùúûüýþÿĀāĂăĄąĆćĈĉĊċČčĎďĐđĒēĔĕĖėĘęĚěĜĝĞğĠġĢģĤĥĦħĨĩĪīĬĭĮįİıĲĳĴĵĶķĸĹĺĻļĽľĿŀŁłŃńŅņŇňŊŋŌōŎŏŐőŒœŔŕŖŗŘřŚśŜŝŞşŠšŢţŤťŦŧŨũŪūŬŭŮůŰűŲųŴŵŶŷŸŹźŻżŽžſȘșȚțẞ –—‘’‚“”„•… ‹›€™←↑→↓"



func setup(ui: Node) -> void:
	_ui = ui
	process_mode = Node.PROCESS_MODE_ALWAYS
	var defaults: Dictionary = ui.config.default_bindings
	for action in defaults:
		_register(str(action), defaults[action])
	for action in ADDON_DEFAULTS:
		_register(action, ADDON_DEFAULTS[action])
	_add_pad_menu_buttons()
	for action in actions():
		var initial := PackedStringArray()
		var copies: Array = []
		for e in InputMap.action_get_events(action):
			copies.append(e.duplicate())
			var t := event_to_string(e)
			if t != "":
				initial.append(t)
		_initial[action] = initial
		_initial_events[action] = copies
	for action in actions():
		var saved: Variant = ui.settings.get_value("input/" + action, null)
		if typeof(saved) != TYPE_PACKED_STRING_ARRAY and typeof(saved) != TYPE_ARRAY:
			continue
		var events: Array = _parse_list(saved)
		if events.is_empty() and saved.size() > 0:
			continue
		_set_events(action, events)


# Godot's own ui_accept and ui_cancel have no gamepad buttons (4.7 ships them with keys only), so A / Cross and
# B / Circle would do nothing in menus. Add them for this run when the project hasn't given those actions any pad
# button itself (nothing is saved to the project).
func _add_pad_menu_buttons() -> void:
	for pair in [[&"ui_accept", JOY_BUTTON_A], [&"ui_cancel", JOY_BUTTON_B]]:
		var action: StringName = pair[0]
		if not InputMap.has_action(action):
			continue
		var has_pad := false
		for e in InputMap.action_get_events(action):
			if e is InputEventJoypadButton:
				has_pad = true
		if has_pad:
			continue
		var ev := InputEventJoypadButton.new()
		ev.device = -1
		ev.button_index = pair[1]
		InputMap.action_add_event(action, ev)


# ---------------------------------------------------------------- public API

func actions() -> PackedStringArray:
	var out := PackedStringArray()
	for action in _ui.config.actions:
		if InputMap.has_action(action):
			out.append(action)
	return out


func action_label(action: StringName) -> String:
	var labels: Dictionary = _ui.config.action_labels
	var text := ""
	for k in labels:
		if str(k) == str(action):
			text = str(labels[k])
			break
	if text == "":
		text = str(action).replace("_", " ")
		text = text.substr(0, 1).to_upper() + text.substr(1)
	return text


func events(action: StringName, gamepad: bool) -> Array:
	var out: Array = []
	if not InputMap.has_action(action):
		return out
	for e in InputMap.action_get_events(action):
		if _is_pad(e) == gamepad and (gamepad or _is_keyboard(e)):
			out.append(e)
	return out


func binding_label(action: StringName, gamepad: bool) -> String:
	var list := events(action, gamepad)
	if list.is_empty():
		return "-"
	return event_label(list[0])


func event_label(event: InputEvent) -> String:
	if event is InputEventKey:
		var pk: int = event.physical_keycode
		if pk != 0:
			var lk: int = 0
			if DisplayServer.get_name() != "headless" and not OS.has_feature("web") and not OS.has_feature("mobile"):
				lk = DisplayServer.keyboard_get_label_from_physical(pk as Key)
			var text := OS.get_keycode_string((lk if lk != 0 else pk) as Key)
			if text == "" or not _font_safe(text):
				text = OS.get_keycode_string(pk as Key)
			return _translate_key(text) if text != "" else "-"
		var code: int = event.keycode if event.keycode != 0 else event.key_label
		var key_name := OS.get_keycode_string(code as Key) if code != 0 else ""
		return _translate_key(key_name) if key_name != "" and _font_safe(key_name) else "-"
	if event is InputEventMouseButton:
		match event.button_index:
			MOUSE_BUTTON_LEFT:
				return tr("Left click")
			MOUSE_BUTTON_RIGHT:
				return tr("Right click")
			MOUSE_BUTTON_MIDDLE:
				return tr("Middle click")
			MOUSE_BUTTON_WHEEL_UP:
				return tr("Wheel up")
			MOUSE_BUTTON_WHEEL_DOWN:
				return tr("Wheel down")
			MOUSE_BUTTON_WHEEL_LEFT:
				return tr("Wheel left")
			MOUSE_BUTTON_WHEEL_RIGHT:
				return tr("Wheel right")
			MOUSE_BUTTON_XBUTTON1:
				return tr("Mouse 4")
			MOUSE_BUTTON_XBUTTON2:
				return tr("Mouse 5")
		return tr("Mouse {number}").format({"number": event.button_index})
	if event is InputEventJoypadButton:
		var names: Array = PAD_BUTTONS[pad_type()]
		var i: int = event.button_index
		if i >= 0 and i < names.size():
			return _translate_dpad(names[i])
		return tr("Button {number}").format({"number": i})
	if event is InputEventJoypadMotion:
		var axis: int = event.axis
		var neg: bool = event.axis_value < 0.0
		match axis:
			JOY_AXIS_LEFT_X:
				return tr("Left stick ←") if neg else tr("Left stick →")
			JOY_AXIS_LEFT_Y:
				return tr("Left stick ↑") if neg else tr("Left stick ↓")
			JOY_AXIS_RIGHT_X:
				return tr("Right stick ←") if neg else tr("Right stick →")
			JOY_AXIS_RIGHT_Y:
				return tr("Right stick ↑") if neg else tr("Right stick ↓")
			JOY_AXIS_TRIGGER_LEFT:
				return PAD_TRIGGERS[pad_type()][0]
			JOY_AXIS_TRIGGER_RIGHT:
				return PAD_TRIGGERS[pad_type()][1]
		return tr("Axis {number}").format({"number": axis})
	return "-"


# The English name of a keyboard key (from OS.get_keycode_string) in the player's language. Letters, digits and F1-F12
# stay as they are. Every name is a literal tr() so the translation tools find it.
func _translate_key(key_name: String) -> String:
	match key_name:
		"Space":
			return tr("Space")
		"Enter":
			return tr("Enter")
		"Escape":
			return tr("Escape")
		"Tab":
			return tr("Tab")
		"Backspace":
			return tr("Backspace")
		"Delete":
			return tr("Delete")
		"Insert":
			return tr("Insert")
		"Home":
			return tr("Home")
		"End":
			return tr("End")
		"PageUp":
			return tr("Page Up")
		"PageDown":
			return tr("Page Down")
		"Shift":
			return tr("Shift")
		"Ctrl":
			return tr("Ctrl")
		"Alt":
			return tr("Alt")
		"CapsLock":
			return tr("Caps Lock")
	return _translate_dpad(key_name)


# Up, Down, Left and Right are the arrow keys and the buttons of the gamepad cross.
func _translate_dpad(button_name: String) -> String:
	match button_name:
		"Up":
			return tr("Up")
		"Down":
			return tr("Down")
		"Left":
			return tr("Left")
		"Right":
			return tr("Right")
	return button_name


func pad_type() -> String:
	var pads := Input.get_connected_joypads()
	var device := -1
	if _last_pad >= 0 and pads.has(_last_pad):
		device = _last_pad
	elif not pads.is_empty():
		device = pads[0]
	if device < 0:
		return "xbox"
	return pad_type_from_name(Input.get_joy_name(device))


static func pad_type_from_name(joy_name: String) -> String:
	var lower := joy_name.to_lower()
	var words := PackedStringArray()
	var current := ""
	for i in lower.length():
		var c := lower[i]
		if (c >= "a" and c <= "z") or (c >= "0" and c <= "9"):
			current += c
		else:
			if current != "":
				words.append(current)
			current = ""
	if current != "":
		words.append(current)
	for w in words:
		if w == "ps" or w == "sony" or (w.length() == 3 and w.begins_with("ps") and w[2] >= "0" and w[2] <= "9"):
			return "playstation"
	for key in ["playstation", "dualshock", "dualsense"]:
		if lower.contains(key):
			return "playstation"
	for key in ["nintendo", "switch", "joy-con", "joycon", "pro controller"]:
		if lower.contains(key):
			return "nintendo"
	return "xbox"


func rebind(action: StringName, gamepad: bool, event: InputEvent) -> StringName:
	if not actions().has(str(action)) or event == null:
		return &""
	# The new binding is the plain key (a player holding Shift while pressing J means J).
	var text := event_to_string(event, false)
	if text == "":
		return &""
	var new_event := string_to_event(text)
	if new_event == null or _is_pad(new_event) != gamepad:
		return &""
	var old := events(action, gamepad)
	var previous: InputEvent = old[0] if not old.is_empty() else null
	var swapped: StringName = &""
	for other in actions():
		if other == str(action):
			continue
		var column := events(other, gamepad)
		var kept: Array = []
		var lost := false
		for e in column:
			if event_to_string(e) == text:
				lost = true
			else:
				kept.append(e)
		if not lost:
			continue
		if swapped == &"":
			swapped = StringName(other)
			if previous != null:
				var prev_text := event_to_string(previous)
				var present := false
				for e in kept:
					if event_to_string(e) == prev_text:
						present = true
				var prev_event := string_to_event(prev_text) if prev_text != "" and prev_text != text else null
				if not present and prev_event != null:
					kept.append(prev_event)
		_set_column(StringName(other), gamepad, kept)
	_set_column(action, gamepad, [new_event])
	_save_all()
	bindings_changed.emit()
	return swapped


func reset(action: StringName = &"") -> void:
	var targets := PackedStringArray()
	if action == &"":
		targets = actions()
	elif actions().has(str(action)):
		targets.append(str(action))
	for a in targets:
		# Back to how the game starts: the project's own Input Map (for actions the addon added, that is the config's
		# defaults). A game that already had these actions keeps its own keys, not the kit's preset ones.
		var start: Array = _initial_events.get(a, [])
		if not start.is_empty():
			var copies: Array = []
			for e in start:
				copies.append((e as InputEvent).duplicate())
			_set_events(a, copies)
		else:
			_set_events(a, _parse_list(_default_list(a)))
	_save_all()
	bindings_changed.emit()


# Coroutine: await it. Returns the captured event (device -1) or null if cancelled / timed out.
func capture(gamepad: bool, timeout: float = 5.0) -> InputEvent:
	if capturing:
		return null
	capturing = true
	_cap_gamepad = gamepad
	_cap_event = null
	_cap_id += 1
	if timeout > 0.0:
		var timer := get_tree().create_timer(timeout, true)
		timer.timeout.connect(_on_capture_timeout.bind(_cap_id))
	await _resolved
	return _cap_event


## `with_modifiers`: keep Shift/Ctrl/Alt/Meta held with the key ("key:Shift+Space"). A key the game binds by its
## Latin letter rather than its position (a logical keycode) is written "keycode:<Name>" so it survives a save.
static func event_to_string(event: InputEvent, with_modifiers: bool = true) -> String:
	if event is InputEventKey:
		var prefix := "key:"
		var code: int = event.physical_keycode
		if code == 0:
			code = event.keycode
			prefix = "keycode:"
		if code == 0:
			return ""
		if with_modifiers and not _is_modifier_key(code):
			code |= int(event.get_modifiers_mask())
		return prefix + OS.get_keycode_string(code as Key)
	if event is InputEventMouseButton:
		return "mouse:%d" % event.button_index
	if event is InputEventJoypadButton:
		return "joy_button:%d" % event.button_index
	if event is InputEventJoypadMotion:
		if event.axis_value == 0.0:
			return ""
		return "joy_axis:%d:%d" % [event.axis, 1 if event.axis_value > 0.0 else -1]
	return ""


static func _is_modifier_key(code: int) -> bool:
	return code == KEY_SHIFT or code == KEY_CTRL or code == KEY_ALT or code == KEY_META


static func string_to_event(text: String) -> InputEvent:
	var parts := text.strip_edges().split(":")
	if parts.size() < 2:
		return null
	match parts[0]:
		"key", "keycode":
			if parts.size() != 2:
				return null
			var full: int = OS.find_keycode_from_string(parts[1])
			var code: int = full & int(KEY_CODE_MASK)
			if code == KEY_NONE:
				return null
			var key := InputEventKey.new()
			if parts[0] == "key":
				key.physical_keycode = code as Key
			else:
				key.keycode = code as Key
			key.shift_pressed = (full & KEY_MASK_SHIFT) != 0
			key.ctrl_pressed = (full & KEY_MASK_CTRL) != 0
			key.alt_pressed = (full & KEY_MASK_ALT) != 0
			key.meta_pressed = (full & KEY_MASK_META) != 0
			key.device = -1
			return key
		"mouse":
			if parts.size() != 2 or not parts[1].is_valid_int():
				return null
			var index := parts[1].to_int()
			if index < 1 or index > 20:
				return null
			var mouse := InputEventMouseButton.new()
			mouse.button_index = index as MouseButton
			mouse.device = -1
			return mouse
		"joy_button":
			if parts.size() != 2 or not parts[1].is_valid_int():
				return null
			var button := parts[1].to_int()
			if button < 0 or button >= JOY_BUTTON_MAX:
				return null
			var pad := InputEventJoypadButton.new()
			pad.button_index = button as JoyButton
			pad.device = -1
			return pad
		"joy_axis":
			if parts.size() != 3 or not parts[1].is_valid_int() or not parts[2].is_valid_int():
				return null
			var axis := parts[1].to_int()
			var sign_value := parts[2].to_int()
			if axis < 0 or axis >= JOY_AXIS_MAX or (sign_value != 1 and sign_value != -1):
				return null
			var motion := InputEventJoypadMotion.new()
			motion.axis = axis as JoyAxis
			motion.axis_value = float(sign_value)
			motion.device = -1
			return motion
	return null


# ---------------------------------------------------------------- capture

func _input(event: InputEvent) -> void:
	if (event is InputEventJoypadButton and event.pressed and event.device >= 0) \
			or (event is InputEventJoypadMotion and absf(event.axis_value) >= 0.5 and event.device >= 0):
		_last_pad = event.device
	if not capturing:
		if _swallow_release_until > 0:
			if Time.get_ticks_msec() > _swallow_release_until:
				_swallow_release_until = 0
			elif _is_release(event):
				get_viewport().set_input_as_handled()
		return
	get_viewport().set_input_as_handled()
	if event.is_echo():
		return
	if event is InputEventKey:
		if not event.pressed:
			return
		var code: int = event.physical_keycode if event.physical_keycode != 0 else event.keycode
		if code == 0:
			return
		if code == KEY_ESCAPE or _cap_gamepad:
			_finish(null)
		else:
			_finish(event)
	elif event is InputEventMouseButton:
		if not event.pressed:
			return
		if event.button_index == MOUSE_BUTTON_LEFT:
			_finish(null)
		elif not _cap_gamepad:
			_finish(event)
	elif event is InputEventJoypadButton:
		if not event.pressed:
			return
		_finish(event if _cap_gamepad else null)
	elif event is InputEventJoypadMotion:
		if absf(event.axis_value) < 0.5:
			return
		_finish(event if _cap_gamepad else null)


func _on_capture_timeout(id: int) -> void:
	if capturing and id == _cap_id:
		_finish(null)


func _finish(event: InputEvent) -> void:
	if not capturing:
		return
	capturing = false
	_cap_event = null
	if event != null:
		_cap_event = string_to_event(event_to_string(event))
	_swallow_release_until = Time.get_ticks_msec() + 250
	_resolved.emit()


func _is_release(event: InputEvent) -> bool:
	if event is InputEventKey or event is InputEventMouseButton or event is InputEventJoypadButton:
		return not event.pressed
	return false


# ---------------------------------------------------------------- internals

func _is_pad(event: InputEvent) -> bool:
	return event is InputEventJoypadButton or event is InputEventJoypadMotion


func _is_keyboard(event: InputEvent) -> bool:
	return event is InputEventKey or event is InputEventMouseButton


func _register(action: String, list: Variant) -> void:
	if InputMap.has_action(action):
		return
	InputMap.add_action(action)
	for e in _parse_list(list):
		InputMap.action_add_event(action, e)


func _parse_list(list: Variant) -> Array:
	var out: Array = []
	for s in list:
		var e := string_to_event(str(s))
		if e != null:
			out.append(e)
	return out


## True when the kit's pixel font can draw every character of `text` (used for key names and save titles).
func font_safe(text: String) -> bool:
	return _font_safe(text)


func _font_safe(text: String) -> bool:
	for i in text.length():
		if not FONT_CHARS.contains(text[i]):
			return false
	return true


func _default_list(action: String) -> Variant:
	var defaults: Dictionary = _ui.config.default_bindings
	for k in defaults:
		if str(k) == action:
			return defaults[k]
	if ADDON_DEFAULTS.has(action):
		return ADDON_DEFAULTS[action]
	return PackedStringArray()


func _set_events(action: String, list: Array) -> void:
	InputMap.action_erase_events(action)
	for e in list:
		InputMap.action_add_event(action, e)


# Replaces the events of one column, keeping the other column (and unsupported events) as they are.
func _set_column(action: StringName, gamepad: bool, column: Array) -> void:
	var keyboard: Array = []
	var pad: Array = []
	var extra: Array = []
	for e in InputMap.action_get_events(action):
		if _is_pad(e):
			pad.append(e)
		elif _is_keyboard(e):
			keyboard.append(e)
		else:
			extra.append(e)
	if gamepad:
		pad = column
	else:
		keyboard = column
	_set_events(str(action), keyboard + pad + extra)


# Saves the actions the player changed; an action back to how the game starts has its saved entry removed (null
# erases it), so the game's own Input Map stays in charge of everything the player didn't touch.
func _save_all() -> void:
	var settings: Node = _ui.settings
	for a in actions():
		var list := PackedStringArray()
		for e in InputMap.action_get_events(a):
			var text := event_to_string(e)
			if text != "":
				list.append(text)
		var start: PackedStringArray = _initial.get(a, PackedStringArray())
		var unchanged := list.size() == start.size()
		if unchanged:
			for s in list:
				if not start.has(s):
					unchanged = false
					break
		var value: Variant = list
		if unchanged:
			value = null
		settings.set_value("input/" + a, value, false)
	settings.save()
