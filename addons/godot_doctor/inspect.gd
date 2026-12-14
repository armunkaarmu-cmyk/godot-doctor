@tool
extends RefCounted

var call := RegEx.new()
var resource := RegEx.new()
var frame := RegEx.new()

func _init() -> void:
	call.compile("\\b(preload|load)\\s*\\(\\s*[\"']([^\"']+)[\"']\\s*\\)")
	resource.compile("^\\[ext_resource\\s+.*?path=\"(res://[^\"]+)\"")
	frame.compile("^func\\s+_(physics_)?process\\s*\\(")

func inspect(path: String) -> Array:
	var results := []
	var file := FileAccess.open(path, FileAccess.READ)
	if file == null:
		return [[path, 1, "IO", "Cannot read file"]]
	var gd := path.ends_with(".gd")
	var hot := false
	var line_number := 0
	var delimiter := ""
	while not file.eof_reached():
		var raw := file.get_line()
		line_number += 1
		var line := raw.strip_edges()
		if line.is_empty():
			continue
		if not delimiter.is_empty():
			if line.contains(delimiter):
				delimiter = ""
			continue
		if line.begins_with("#") or line.begins_with(";"):
			continue
		if gd:
			if raw == raw.lstrip(" \t"):
				hot = frame.search(line) != null
			for quote in ["\"\"\"", "'''"]:
				if line.count(quote) % 2 == 1:
					delimiter = quote
			if not delimiter.is_empty():
				continue
		var hits := call.search_all(line) if gd else resource.search_all(line)
		for hit in hits:
			var before := line.left(hit.get_start())
			if gd and (before.contains("#") or before.count("\"") % 2 or before.count("'") % 2):
				continue
			var target: String = hit.get_string(2 if gd else 1)
			if target.contains("://") and not target.begins_with("res://"):
				continue
			if not target.begins_with("res://"):
				if target.is_absolute_path():
					continue
				target = path.get_base_dir().path_join(target).simplify_path()
			if not FileAccess.file_exists(target):
				results.append([path, line_number, "GD001" if gd else "RES001", "Check path: " + target])
			if gd and hot and hit.get_string(1) == "load":
				results.append([path, line_number, "PERF001", "Consider caching this frame-loop load"])
	return results
