@tool
extends EditorPlugin

const ResultsPanel = preload("results.gd")
var panel: ResultsPanel

func _enter_tree() -> void:
	panel = ResultsPanel.new()
	panel.open_finding.connect(_navigate)
	add_control_to_bottom_panel(panel, "Godot Doctor")

func _exit_tree() -> void:
	panel.set_process(false)
	remove_control_from_bottom_panel(panel)
	panel.queue_free()

func _navigate(item: Array) -> void:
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
