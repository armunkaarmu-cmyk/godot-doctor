extends SceneTree

const Inspector = preload("res://addons/godot_doctor/inspect.gd")

const ResultsPanel = preload("res://addons/godot_doctor/results.gd")
var activated: Array = []

func _init() -> void:
	_run.call_deferred()

func _check(condition: bool, message: String) -> bool:
	if not condition:
		printerr(message)
		quit(1)
	return condition

func _run() -> void:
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
	var panel := ResultsPanel.new()
	root.add_child(panel)
	panel.open_finding.connect(func(item): activated.append(item))
	panel._localize(0)
	panel._toggle()
	for tick in 100:
		if panel.pending.is_empty():
			break
		panel._process(0.0)
	if not _check(panel.pending.is_empty() and panel.findings.size() == 10, "scan or self-skip failed: " + str(panel.findings)):
		return
	var files := panel.scanned
	panel.query.text = "PERF001"
	panel.query.text_changed.emit(panel.query.text)
	if not _check(panel.rows.item_count == 3, "search by rule code"):
		return
	panel.query.text = "no such finding"
	panel.query.text_changed.emit(panel.query.text)
	if not _check(panel.rows.item_count == 0, "empty search failed"):
		return
	panel.query.text = "MiSSing#1"
	panel.query.text_changed.emit(panel.query.text)
	if not _check(panel.rows.item_count == 1, "case-insensitive path search"):
		return
	panel.query.text_submitted.emit(panel.query.text)
	if not _check(panel.rows.has_focus() and panel.rows.is_selected(0), "keyboard focus and initial selection"):
		return
	panel.language.item_selected.emit(1)
	if not _check(panel.rows.is_selected(0) and panel.rows.get_item_text(0).contains("Попередження"), "language change or selection lost"):
		return
	panel.rows.item_activated.emit(0)
	if not _check(activated.size() == 1 and activated[0][1] == 24 and activated[0][0] == "res://actor.gd", "filtered source navigation"):
		return
	var event := InputEventKey.new()
	event.pressed = true
	event.keycode = KEY_ESCAPE
	panel._input(event)
	if not _check(panel.rows.item_count == 10 and panel.query.text.is_empty(), "Escape filter reset"):
		return
	panel.severity.select(2)
	panel.severity.item_selected.emit(2)
	if not _check(panel.rows.item_count == 3 and panel.scanned == files, "severity filter without rescan"):
		return
	event.keycode = KEY_F
	event.command_or_control_autoremap = true
	panel._input(event)
	if not _check(panel.query.has_focus(), "search shortcut"):
		return
	panel._toggle()
	panel._toggle()
	if not _check(panel.cancelled and panel.pending.is_empty() and panel.findings.is_empty(), "restart/cancel state"):
		return
	panel.free()
	print("GODOT_DOCTOR_PLUGIN_OK")
	quit(0)
