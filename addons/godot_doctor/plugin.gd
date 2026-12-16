@tool
extends EditorPlugin

const InspectorScript = preload("inspect.gd")
var inspector := InspectorScript.new()
var panel: VBoxContainer
var rows: ItemList
var status: Label
var action: Button
var pending: Array[String] = []
var scanned := 0

func _enter_tree() -> void:
	panel = VBoxContainer.new()
	panel.custom_minimum_size.y = 170
	var bar := HBoxContainer.new()
	panel.add_child(bar)
	action = Button.new()
	action.text = "Scan project"
	action.pressed.connect(_toggle)
	bar.add_child(action)
	status = Label.new()
	status.text = "Local checks on saved files. Double-click a result to open its source."
	bar.add_child(status)
	rows = ItemList.new()
	rows.size_flags_vertical = Control.SIZE_EXPAND_FILL
	rows.item_activated.connect(_navigate)
	panel.add_child(rows)
	add_control_to_bottom_panel(panel, "Godot Doctor")
	set_process(false)

func _exit_tree() -> void:
	set_process(false)
	pending.clear()
	remove_control_from_bottom_panel(panel)
	panel.queue_free()

func _toggle() -> void:
	if not pending.is_empty():
		pending.clear()
		set_process(false)
		action.text = "Scan project"
		status.text = "Cancelled"
		return
	scanned = 0
	rows.clear()
	pending.append("res://")
	action.text = "Cancel"
	set_process(true)

func _queue_directory(path: String) -> void:
	var dir := DirAccess.open(path)
	if dir == null:
		return
	for name in dir.get_directories():
		var child := path.path_join(name)
		if name.begins_with(".") or name in ["node_modules", "target"] or dir.is_link(name):
			continue
		if child == "res://addons/godot_doctor" or FileAccess.file_exists(child.path_join(".gdignore")) or FileAccess.file_exists(child.path_join("project.godot")):
			continue
		pending.append(child + "/")
	for name in dir.get_files():
		if name.get_extension() in ["gd", "tscn", "tres"] and not dir.is_link(name):
			pending.append(path.path_join(name))

func _process(_delta: float) -> void:
	var start := Time.get_ticks_usec()
	while not pending.is_empty() and Time.get_ticks_usec() - start < 6000:
		var path: String = pending.pop_back()
		if path.ends_with("/"):
			_queue_directory(path)
			continue
		scanned += 1
		for item in inspector.inspect(path):
			var detail := "Check path: " + str(item[3])
			if item[2] == "IO":
				detail = "Cannot read file"
			elif item[2] == "PERF001":
				detail = "Consider caching this frame-loop load"
			elif item[5]:
				detail += " (UID may still resolve)"
			var index := rows.add_item("%s    %s:%d    %s" % [item[2], path, item[1], detail])
			rows.set_item_metadata(index, item)
	status.text = "%d files   ·   %d findings" % [scanned, rows.item_count]
	if pending.is_empty():
		action.text = "Scan project"
		set_process(false)

func _navigate(index: int) -> void:
	var item: Array = rows.get_item_metadata(index)
	var path: String = item[0]
	if path.ends_with(".gd"):
		var script := load(path) as Script
		if script != null:
			EditorInterface.edit_script(script, item[1] - 1)
			EditorInterface.set_main_screen_editor("Script")
	elif path.ends_with(".tscn"):
		EditorInterface.open_scene_from_path(path)
	else:
		EditorInterface.get_file_system_dock().navigate_to_path(path)
