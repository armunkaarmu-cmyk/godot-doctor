@tool
extends RefCounted

# One row: file, 1-based source line, rule id, detail (a path if applicable),
# severity, UID fallback. Do not consult or mutate the editor's UID cache.
var literal := RegEx.new()
var call := RegEx.new()
var resource := RegEx.new()
var uid := RegEx.new()
var frame := RegEx.new()

func _init() -> void:
	literal.compile("\"(?:\\\\.|[^\"\\\\])*\"|'(?:\\\\.|[^'\\\\])*'|#.*")
	call.compile("(?:\\b(preload|load)\\s*\\(\\s*|^\\s*(extends)\\s+)$")
	resource.compile("^\\[ext_resource\\s+(?:.*?\\s+)?path=\"(res://[^\"]+)\"")
	uid.compile("\\suid=\"uid://[^\"]+\"")
	frame.compile("^func\\s+_(physics_)?process\\s*\\(")

# Normalize only project-relative paths. Skip host-specific paths and do not
# follow a link out of the project just to test whether its target exists.
func _local_path(source: String, target: String) -> String:
	if target.contains("\\") or target.substr(1, 1) == ":":
		return ""
	if not target.begins_with("res://"):
		if target.is_absolute_path() or target.contains("://") or not target.contains("."):
			return ""
		target = source.get_base_dir().path_join(target)
	var parts: Array[String] = []
	for part in target.trim_prefix("res://").split("/", false):
		if part == "..":
			if parts.is_empty():
				return ""
			parts.pop_back()
		elif part != ".":
			parts.append(part)
	if parts.is_empty() or parts[0] == ".godot":
		return ""
	var directory := DirAccess.open("res://")
	if directory == null:
		return ""
	for i in parts.size():
		if directory.is_link(parts[i]):
			return ""
		if i + 1 < parts.size() and directory.change_dir(parts[i]) != OK:
			break
	return "res://" + "/".join(parts)

func _check_path(path: String, line: int, target: String, kind: String, hot: bool, has_uid := false) -> Array:
	var results := []
	if target.is_empty() or target.contains("%") or target.contains("{") or target.contains("*"):
		return results
	if hot and kind == "load":
		results.append([path, line, "PERF001", "", "info", false])
	target = _local_path(path, target)
	if target.is_empty() or FileAccess.file_exists(target):
		return results
	var code := "RES001" if kind == "resource" else "GD001"
	var level := "warning" if kind == "load" or has_uid else "error"
	results.append([path, line, code, target, level, has_uid])
	return results

func inspect(path: String) -> Array:
	var results := []
	var file := FileAccess.open(path, FileAccess.READ)
	if file == null:
		return [[path, 1, "IO", "", "error", false]]
	var gd := path.ends_with(".gd")
	var hot := false
	var line_number := 0
	var delimiter := ""
	var continuation := ""
	var pending: Array = []
	while not file.eof_reached():
		var raw := file.get_line()
		line_number += 1
		var line := raw.strip_edges().trim_prefix("\ufeff")
		if not delimiter.is_empty():
			if line.contains(delimiter):
				delimiter = ""
			continue
		if line.is_empty() or line.begins_with("#") or line.begins_with(";"):
			continue
		if not gd:
			var external := resource.search(line)
			if external != null:
				results.append_array(_check_path(path, line_number, external.get_string(1), "resource", false, uid.search(line) != null))
			continue
		if not pending.is_empty():
			# A later + or % means the first literal was only part of a path.
			if line.begins_with(")") or line.begins_with(","):
				results.append_array(pending)
			pending = []
		var previous := continuation
		continuation = ""
		if previous.is_empty() and raw == raw.lstrip(" \t"):
			hot = frame.search(line) != null
		var tokens := literal.search_all(line)
		if not tokens.is_empty() and tokens.back().get_string().begins_with("#"):
			line = line.left(tokens.pop_back().get_start()).strip_edges()
		for quote in ["\"\"\"", "'''"]:
			if line.count(quote) % 2 == 1:
				delimiter = quote
		if not delimiter.is_empty():
			continue
		var split := call.search(line)
		if split != null and line.ends_with("("):
			continuation = split.get_string()
		for token in tokens:
			var before := previous if token.get_start() == 0 else line.left(token.get_start())
			var matched := call.search(before)
			if matched == null:
				continue
			var kind := matched.get_string(1)
			if kind.is_empty():
				kind = "extends"
			var tail := line.substr(token.get_end()).strip_edges()
			if kind != "extends" and not tail.is_empty() and not (tail.begins_with(")") or tail.begins_with(",")):
				continue
			var quoted := token.get_string()
			var found := _check_path(path, line_number, quoted.substr(1, quoted.length() - 2), kind, hot)
			if kind != "extends" and tail.is_empty():
				pending = found
			else:
				results.append_array(found)
	return results
