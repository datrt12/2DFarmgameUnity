extends Control

# Short messages stacked at the bottom centre of the screen. Never takes focus or mouse input.

const MAX_VISIBLE := 3
const FADE_IN := 0.15
const FADE_OUT := 0.3

var ui
var _box: VBoxContainer


func setup(ui_node: Node) -> void:
	ui = ui_node
	process_mode = Node.PROCESS_MODE_ALWAYS
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_box = VBoxContainer.new()
	_box.name = "Stack"
	_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_box.alignment = BoxContainer.ALIGNMENT_END
	_box.add_theme_constant_override("separation", int(ui.px(4)))
	_box.anchor_left = 0.5
	_box.anchor_right = 0.5
	_box.anchor_top = 1.0
	_box.anchor_bottom = 1.0
	_box.offset_left = 0.0
	_box.offset_right = 0.0
	_box.offset_top = 0.0
	_box.offset_bottom = -ui.px(8)
	_box.grow_horizontal = Control.GROW_DIRECTION_BOTH
	_box.grow_vertical = Control.GROW_DIRECTION_BEGIN
	add_child(_box)


func show_toast(text: String, seconds: float) -> void:
	if _box == null:
		return
	while _box.get_child_count() >= MAX_VISIBLE:
		var oldest := _box.get_child(0)
		_box.remove_child(oldest)
		oldest.queue_free()
	var panel := PanelContainer.new()
	panel.theme_type_variation = &"ToastPanel"
	panel.mouse_filter = Control.MOUSE_FILTER_IGNORE
	panel.focus_mode = Control.FOCUS_NONE
	panel.process_mode = Node.PROCESS_MODE_ALWAYS
	panel.size_flags_horizontal = Control.SIZE_SHRINK_CENTER
	var label := Label.new()
	label.text = text
	label.mouse_filter = Control.MOUSE_FILTER_IGNORE
	label.focus_mode = Control.FOCUS_NONE
	panel.add_child(label)
	panel.modulate.a = 0.0
	_box.add_child(panel)
	var tween := panel.create_tween()
	tween.set_pause_mode(Tween.TWEEN_PAUSE_PROCESS)
	tween.tween_property(panel, "modulate:a", 1.0, FADE_IN)
	tween.tween_interval(maxf(0.0, seconds))
	tween.tween_property(panel, "modulate:a", 0.0, FADE_OUT)
	tween.tween_callback(panel.queue_free)
