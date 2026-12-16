extends SceneTree

const Inspector = preload("res://addons/godot_doctor/inspect.gd")

func _init() -> void:
	var report = JSON.parse_string(FileAccess.get_file_as_string("res://result.json"))
	var expected := []
	for issue in report.issues:
		expected.append([issue.file, int(issue.line), issue.code, issue.severity])
	var inspector := Inspector.new()
	var actual := []
	for path in ["actor.gd", "probe.tscn"]:
		for row in inspector.inspect("res://" + path):
			actual.append([path, row[1], row[2], row[4]])
	if actual != expected or actual.size() != 10:
		printerr("Mismatch. Rust: ", expected, " Plugin: ", actual)
		quit(1)
		return
	print("GODOT_DOCTOR_PLUGIN_OK")
	quit(0)
