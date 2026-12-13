@tool
extends "res://addons/bevelsmith_ui/screens/bevel_screen.gd"
## Options screen. Setting rows are built at runtime from BevelUI.settings, control rows from BevelUI.input.

const SettingRow := preload("res://addons/bevelsmith_ui/screens/setting_row.gd")

const BUILTIN_TABS: Array[String] = ["video", "audio", "gameplay"]

@export var show_video: bool = true:
	set(v):
		show_video = v
		_apply_tabs()
@export var show_audio: bool = true:
	set(v):
		show_audio = v
		_apply_tabs()
@export var show_controls: bool = true:
	set(v):
		show_controls = v
		_apply_tabs()
@export var show_gameplay: bool = true:
	set(v):
		show_gameplay = v
		_apply_tabs()

var _tab_rows: Dictionary = {}      # tab name -> VBoxContainer holding the rows
var _tab_ctl: Dictionary = {}       # tab name -> tab control (the ScrollContainer)
var _tab_entries: Dictionary = {}   # tab name -> Array of row entries
var _tab_keys: Dictionary = {}      # tab name -> Array of setting keys currently built
var _entries: Dictionary = {}       # setting key -> row entry
var _bind_buttons: Array = []       # [{action, gamepad, button}]
var _controls_ctl: Control = null
var _capturing: bool = false
var _rebuild_queued: bool = false
var _dirty: bool = false


func _ready() -> void:
	_set_titles()
	_apply_tabs()
	if Engine.is_editor_hint():
		return
	super._ready()
	_collect_builtin_tabs()
	_build_settings_rows()
	_build_control_rows()
	var tabs := _tabs()
	if tabs != null:
		tabs.tab_changed.connect(_on_tab_changed)
	var back := get_node_or_null("%Back") as Button
	if back != null:
		back.pressed.connect(close)
	var reset := get_node_or_null("%ResetBindings") as Button
	if reset != null:
		reset.pressed.connect(_on_reset_pressed)
	BevelUI.settings.setting_changed.connect(_on_setting_changed)
	BevelUI.input.bindings_changed.connect(_refresh_bindings)
	Input.joy_connection_changed.connect(_on_joy_changed)
	_apply_tabs()
	_update_wraps()
	_update_default_focus()


func _notification(what: int) -> void:
	# The language was switched (maybe by this very screen): the texts built in code are rebuilt in the new language.
	if what == NOTIFICATION_TRANSLATION_CHANGED and not Engine.is_editor_hint() and is_node_ready():
		_retranslate.call_deferred()


func _retranslate() -> void:
	if not is_inside_tree():
		return
	_set_titles()
	var tabs := _tabs()
	if tabs != null:
		for tab in _tab_ctl:
			if not BUILTIN_TABS.has(tab) and tab != "controls":
				tabs.set_tab_title(tabs.get_tab_idx_from_control(_tab_ctl[tab] as Control), tr(str(tab).capitalize()))
	for tab in BevelUI.settings.tabs():
		if tab != "controls":
			_build_tab(tab)
	_build_control_rows()
	_refresh_bindings()
	_update_wraps()
	_update_default_focus()


func _on_open(_opts: Dictionary) -> void:
	for key in _entries:
		SettingRow.set_control_value(_entries[key], BevelUI.settings.get_value(key))
	_rebuild_if_changed()
	_refresh_bindings()
	_apply_tabs()
	_update_wraps()
	_update_default_focus()


func _on_close() -> void:
	if _dirty:
		_dirty = false
		BevelUI.settings.save()


# ---------------------------------------------------------------- tabs

func _tabs() -> TabContainer:
	return get_node_or_null("%Tabs") as TabContainer


func _tab_control_of(node: Node) -> Control:
	var tabs := _tabs()
	if tabs == null or node == null:
		return null
	var n := node
	while n != null and n.get_parent() != tabs:
		n = n.get_parent()
	return n as Control


func _collect_builtin_tabs() -> void:
	for t in BUILTIN_TABS:
		var rows := get_node_or_null("%" + t.capitalize() + "Rows") as VBoxContainer
		if rows != null:
			_tab_rows[t] = rows
			_tab_ctl[t] = _tab_control_of(rows)
	_controls_ctl = _tab_control_of(get_node_or_null("%ControlRows"))


func _set_titles() -> void:
	var tabs := _tabs()
	if tabs == null:
		return
	var titles := {
		"VideoRows": tr("Video"),
		"AudioRows": tr("Audio"),
		"ControlRows": tr("Controls"),
		"GameplayRows": tr("Gameplay"),
	}
	for n in titles:
		var ctl := _tab_control_of(get_node_or_null("%" + n))
		if ctl != null:
			var idx := tabs.get_tab_idx_from_control(ctl)
			if idx >= 0:
				tabs.set_tab_title(idx, titles[n])
	_set_label_text("Title", tr("Options"))


func _tab_wanted(ctl: Control) -> bool:
	var video := _tab_control_of(get_node_or_null("%VideoRows"))
	var audio := _tab_control_of(get_node_or_null("%AudioRows"))
	var controls := _tab_control_of(get_node_or_null("%ControlRows"))
	var gameplay := _tab_control_of(get_node_or_null("%GameplayRows"))
	var editor := Engine.is_editor_hint()
	if ctl == video:
		return show_video and (editor or (_tab_rows.has("video") and (_tab_rows["video"] as Control).get_child_count() > 0))
	if ctl == audio:
		return show_audio and (editor or (_tab_rows.has("audio") and (_tab_rows["audio"] as Control).get_child_count() > 0))
	if ctl == gameplay:
		return show_gameplay and (editor or (_tab_rows.has("gameplay") and (_tab_rows["gameplay"] as Control).get_child_count() > 0))
	if ctl == controls:
		return show_controls and (editor or not _bind_buttons.is_empty())
	if not editor:
		for t in _tab_ctl:
			if _tab_ctl[t] == ctl:
				return (_tab_rows[t] as Control).get_child_count() > 0
	return true


func _apply_tabs() -> void:
	if not is_node_ready():
		return
	var tabs := _tabs()
	if tabs == null:
		return
	var first_visible := -1
	for i in tabs.get_tab_count():
		var wanted := _tab_wanted(tabs.get_tab_control(i))
		tabs.set_tab_hidden(i, not wanted)
		if wanted and first_visible < 0:
			first_visible = i
	# current_tab is -1 until the TabContainer has picked one (e.g. while the screen is being built).
	if first_visible >= 0 and (tabs.current_tab < 0 or tabs.is_tab_hidden(tabs.current_tab)):
		tabs.current_tab = first_visible


func _on_tab_changed(_i: int) -> void:
	_update_wraps()
	_update_default_focus()


func _on_tab_switched(_index: int) -> void:
	_update_wraps()
	_update_default_focus()
	if not BevelUI.focus.using_mouse and default_focus != null:
		default_focus.grab_focus()


# ---------------------------------------------------------------- setting rows

func _rows_for(tab: String) -> VBoxContainer:
	if _tab_rows.has(tab):
		return _tab_rows[tab]
	var tabs := _tabs()
	if tabs == null:
		return null
	var sc := ScrollContainer.new()
	sc.name = tab.capitalize()
	sc.follow_focus = true
	sc.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	sc.process_mode = Node.PROCESS_MODE_ALWAYS
	var vb := VBoxContainer.new()
	vb.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	vb.add_theme_constant_override("separation", _row_separation())
	sc.add_child(vb)
	tabs.add_child(sc)
	tabs.set_tab_title(tabs.get_tab_idx_from_control(sc), tr(tab.capitalize()))
	_tab_rows[tab] = vb
	_tab_ctl[tab] = sc
	return vb


func _row_separation() -> int:
	for rows in _tab_rows.values():
		return (rows as Control).get_theme_constant("separation", "VBoxContainer")
	return int(BevelUI.px(4))


func _build_settings_rows() -> void:
	for tab in BevelUI.settings.tabs():
		if tab == "controls":
			continue
		_build_tab(tab)


func _build_tab(tab: String) -> void:
	var rows := _rows_for(tab)
	if rows == null:
		return
	var focused_key := ""
	for e in _tab_entries.get(tab, []):
		if (e["control"] as Control).has_focus():
			focused_key = e["key"]
		_entries.erase(e["key"])
	for c in rows.get_children():
		rows.remove_child(c)
		c.queue_free()
	var entries: Array = []
	var keys: Array = []
	for def in BevelUI.settings.definitions(tab):
		var entry: Dictionary = SettingRow.build(def, BevelUI.px(88))
		if entry.is_empty():
			continue
		_hook_entry(entry)
		rows.add_child(entry["row"])
		entries.append(entry)
		keys.append(entry["key"])
		_entries[entry["key"]] = entry
	_tab_entries[tab] = entries
	_tab_keys[tab] = keys
	if focused_key != "" and _entries.has(focused_key):
		(_entries[focused_key]["control"] as Control).grab_focus.call_deferred()


func _hook_entry(entry: Dictionary) -> void:
	var key: String = entry["key"]
	var control := entry["control"] as Control
	if control is CheckButton:
		(control as CheckButton).toggled.connect(func(on: bool) -> void: BevelUI.settings.set_value(key, on))
	elif control is HSlider:
		var s := control as HSlider
		s.value_changed.connect(func(v: float) -> void:
			var vl := entry["value_label"] as Label
			if vl != null:
				vl.text = SettingRow.format_number(v)
			_dirty = true
			BevelUI.settings.set_value(key, v, false))
		s.drag_ended.connect(func(_changed: bool) -> void: _save_if_dirty())
		s.focus_exited.connect(_save_if_dirty)
	elif control is OptionButton:
		(control as OptionButton).item_selected.connect(func(index: int) -> void:
			var opts: Array = (entry["def"] as Dictionary).get("options", [])
			if index >= 0 and index < opts.size():
				BevelUI.settings.set_value(key, opts[index]))


func _save_if_dirty() -> void:
	if _dirty:
		_dirty = false
		BevelUI.settings.save()


func _on_setting_changed(key: String, _value: Variant) -> void:
	if key.begins_with("input/"):
		return
	if _entries.has(key):
		SettingRow.set_control_value(_entries[key], BevelUI.settings.get_value(key))
	if not _rebuild_queued:
		_rebuild_queued = true
		_rebuild_if_changed.call_deferred()


func _rebuild_if_changed() -> void:
	_rebuild_queued = false
	if not is_inside_tree():
		return
	var changed := false
	var current_tabs: PackedStringArray = BevelUI.settings.tabs()
	for tab in current_tabs:
		if tab == "controls":
			continue
		var keys: Array = []
		for def in BevelUI.settings.definitions(tab):
			keys.append(str(def.get("key", "")))
		if not _tab_keys.has(tab) or _tab_keys[tab] != keys:
			_build_tab(tab)
			changed = true
	for tab in _tab_keys.keys():
		if not current_tabs.has(tab) and not (_tab_keys[tab] as Array).is_empty():
			_build_tab(tab)
			changed = true
	if changed:
		_apply_tabs()
		_update_wraps()
		_update_default_focus()


# ---------------------------------------------------------------- control rows

func _build_control_rows() -> void:
	var holder := get_node_or_null("%ControlRows") as VBoxContainer
	if holder == null:
		return
	# Called again when the language changes: start from an empty list.
	for old_row in holder.get_children():
		holder.remove_child(old_row)
		old_row.queue_free()
	_bind_buttons.clear()
	var sep := _row_separation()
	var header := get_node_or_null("%ControlsHeader") as Control
	if header != null:
		sep = header.get_theme_constant("separation", "HBoxContainer")
		var kids := header.get_children()
		for i in kids.size():
			var l := kids[i] as Label
			if l == null:
				continue
			if i == 0:
				l.custom_minimum_size.x = BevelUI.px(88)
				l.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
			else:
				l.size_flags_horizontal = Control.SIZE_EXPAND_FILL
				l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	for action in BevelUI.input.actions():
		var act := StringName(action)
		var row := HBoxContainer.new()
		row.process_mode = Node.PROCESS_MODE_ALWAYS
		row.add_theme_constant_override("separation", sep)
		row.add_child(SettingRow.make_label(tr(BevelUI.input.action_label(act)), BevelUI.px(88)))
		for gamepad in [false, true]:
			var b := Button.new()
			b.custom_minimum_size.x = BevelUI.px(64)
			b.size_flags_horizontal = Control.SIZE_EXPAND_FILL
			b.clip_text = true
			b.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
			b.text = BevelUI.input.binding_label(act, gamepad)
			b.pressed.connect(_on_bind_pressed.bind(act, gamepad, b))
			row.add_child(b)
			_bind_buttons.append({"action": act, "gamepad": gamepad, "button": b})
		holder.add_child(row)


func _refresh_bindings() -> void:
	if not is_inside_tree():
		return
	for e in _bind_buttons:
		var b := e["button"] as Button
		if is_instance_valid(b):
			b.text = BevelUI.input.binding_label(e["action"], e["gamepad"])


func _on_joy_changed(_device: int, _connected: bool) -> void:
	_refresh_bindings()


func _on_bind_pressed(action: StringName, gamepad: bool, button: Button) -> void:
	if _capturing:
		return
	_capturing = true
	button.text = tr("Press button") if gamepad else tr("Press a key")
	var e: InputEvent = await BevelUI.input.capture(gamepad)
	_capturing = false
	if not is_inside_tree():
		return
	if e != null:
		var swapped: StringName = BevelUI.input.rebind(action, gamepad, e)
		if swapped != &"":
			BevelUI.toast(tr("Swapped with {action}").format({"action": tr(BevelUI.input.action_label(swapped))}))
	_refresh_bindings()
	if is_instance_valid(button) and button.is_inside_tree():
		button.grab_focus()


func _on_reset_pressed() -> void:
	var ok: bool = await BevelUI.confirm(tr("Reset all controls?"), "", tr("Reset"), tr("Cancel"), true)
	if ok and is_inside_tree():
		BevelUI.input.reset()
		_refresh_bindings()


# ---------------------------------------------------------------- focus

func focus_default() -> void:
	_update_default_focus()
	super.focus_default()


func _update_default_focus() -> void:
	var tabs := _tabs()
	if tabs == null:
		return
	var ctl := tabs.get_current_tab_control()
	var f: Control = null
	if ctl != null:
		f = _find_focusable(ctl)
	if f == null:
		f = get_node_or_null("%Back") as Control
	default_focus = f


func _update_wraps() -> void:
	if Engine.is_editor_hint():
		return
	var tabs := _tabs()
	if tabs == null:
		return
	var ctl := tabs.get_current_tab_control()
	var list: Array = []
	var pad_column: Array = []
	if ctl != null and ctl == _controls_ctl:
		for e in _bind_buttons:
			if e["gamepad"]:
				pad_column.append(e["button"])
			else:
				list.append(e["button"])
		var reset := get_node_or_null("%ResetBindings") as Control
		if reset != null:
			list.append(reset)
	else:
		for tab in _tab_ctl:
			if _tab_ctl[tab] == ctl:
				for e in _tab_entries.get(tab, []):
					list.append(e["control"])
	var back := get_node_or_null("%Back") as Control
	for c in _all_wrap_controls():
		c.focus_neighbor_top = NodePath()
		c.focus_neighbor_bottom = NodePath()
	if back != null:
		list.append(back)
	if list.size() < 2:
		return
	BevelUI.focus.wrap_vertical(list)
	if back != null:
		var prev := list[list.size() - 2] as Control
		back.focus_neighbor_top = back.get_path_to(prev)
		prev.focus_neighbor_bottom = prev.get_path_to(back)
		if not pad_column.is_empty():
			var first := pad_column[0] as Control
			first.focus_neighbor_top = first.get_path_to(back)


func _all_wrap_controls() -> Array:
	var out: Array = []
	for tab in _tab_entries:
		for e in _tab_entries[tab]:
			out.append(e["control"])
	for e in _bind_buttons:
		out.append(e["button"])
	var reset := get_node_or_null("%ResetBindings")
	if reset != null:
		out.append(reset)
	var back := get_node_or_null("%Back")
	if back != null:
		out.append(back)
	return out
