@tool
extends VBoxContainer

signal open_finding(item: Array)

const InspectorScript = preload("inspect.gd")
const LEVELS := ["", "error", "warning", "info"]
const LABELS := [
	["All", "Errors", "Warnings", "Hints"],
	["Усі", "Помилки", "Попередження", "Підказки"],
]
const BADGES := [
	["", "Error", "Warning", "Hint"],
	["", "Помилка", "Попередження", "Підказка"],
]

var inspector := InspectorScript.new()
var rows := ItemList.new()
var status := Label.new()
var action := Button.new()
var query := LineEdit.new()
var severity := OptionButton.new()
var language := OptionButton.new()
var pending: Array[String] = []
var findings: Array[Array] = []
var scanned := 0
var cancelled := false
var uk := false

func _ready() -> void:
	custom_minimum_size.y = 190
	var bar := HBoxContainer.new()
	add_child(bar)
	bar.add_child(action)
	action.pressed.connect(_toggle)
	bar.add_child(query)
	query.clear_button_enabled = true
	query.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	query.text_changed.connect(_search_changed)
	query.text_submitted.connect(_focus_results)
	bar.add_child(severity)
	for label in LABELS[0]:
		severity.add_item(label)
	severity.item_selected.connect(_level_changed)
	bar.add_child(language)
	language.add_item("English")
	language.add_item("Українська")
	language.item_selected.connect(_localize)
	add_child(status)
	status.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	add_child(rows)
	rows.size_flags_vertical = Control.SIZE_EXPAND_FILL
	rows.item_activated.connect(_activate)
	set_process(false)
	_localize(1 if TranslationServer.get_locale().begins_with("uk") else 0)

func _localize(index: int) -> void:
	language.select(index)
	uk = index == 1
	for i in LEVELS.size():
		severity.set_item_text(i, LABELS[index][i])
	severity.tooltip_text = "Рівень" if uk else "Severity"
	query.placeholder_text = "Пошук за шляхом, кодом або текстом" if uk else "Search path, code or text"
	query.tooltip_text = "Ctrl+F: пошук. Enter: результати. Esc: скинути фільтри." if uk else "Ctrl+F: search. Enter: results. Esc: reset filters."
	rows.tooltip_text = "Відкрити: Enter або подвійне клацання" if uk else "Press Enter or double-click to open a result"
	_refresh()

func _update_status() -> void:
	if pending.is_empty():
		action.text = "Сканувати проєкт" if uk else "Scan project"
	else:
		action.text = "Скасувати" if uk else "Cancel"
	if cancelled:
		status.text = "Скасовано. " if uk else "Cancelled. "
	else:
		status.text = ""
	if not cancelled and scanned == 0 and pending.is_empty():
		status.text = "Локальна перевірка збережених файлів." if uk else "Local checks on saved files."
		return
	var summary := "Файлів: %d   ·   Результатів: %d із %d" if uk else "%d files   ·   %d of %d findings"
	status.text += summary % [scanned, rows.item_count, findings.size()]

func _description(item: Array) -> String:
	match item[2]:
		"IO":
			return "Не вдалося прочитати файл" if uk else "Cannot read file"
		"PERF001":
			return "Перевірте кешування завантаження в циклі кадру" if uk else "Consider caching this frame-loop load"
	var message := ("Перевірте шлях: " if uk else "Check path: ") + str(item[3])
	if item[5]:
		message += " (UID може бути чинним)" if uk else " (UID may still resolve)"
	return message

func _append_visible(item: Array) -> void:
	if severity.selected > 0 and LEVELS[severity.selected] != item[4]:
		return
	var badge: String = BADGES[int(uk)][LEVELS.find(item[4])]
	var text := "%s  %s    %s:%d    %s" % [badge, item[2], item[0], item[1], _description(item)]
	var term := query.text.strip_edges()
	if not term.is_empty() and text.findn(term) == -1:
		return
	var index := rows.add_item(text)
	rows.set_item_metadata(index, item)

func _search_changed(_text: String) -> void:
	_refresh()

func _level_changed(_level: int) -> void:
	_refresh()

func _refresh() -> void:
	var selected := rows.get_selected_items()
	var active = rows.get_item_metadata(selected[0]) if not selected.is_empty() else null
	rows.clear()
	for item in findings:
		var start := rows.item_count
		_append_visible(item)
		if rows.item_count > start and is_same(item, active):
			rows.select(start)
	_update_status()

func _focus_results(_text: String) -> void:
	if rows.item_count > 0:
		rows.grab_focus()
		if rows.get_selected_items().is_empty():
			rows.select(0)
		rows.ensure_current_is_visible()

func _activate(index: int) -> void:
	open_finding.emit(rows.get_item_metadata(index))

func _input(event: InputEvent) -> void:
	# Never intercept shortcuts in a script editor or a hidden bottom panel.
	if not is_visible_in_tree() or not event is InputEventKey or not event.pressed or event.echo:
		return
	var focus := get_viewport().gui_get_focus_owner()
	if focus == null or not is_ancestor_of(focus):
		return
	if event.keycode == KEY_F and event.is_command_or_control_pressed():
		query.grab_focus()
		query.select_all()
	elif event.keycode == KEY_ESCAPE and (not query.text.is_empty() or severity.selected > 0):
		query.text = ""
		severity.select(0)
		_refresh()
	else:
		return
	get_viewport().set_input_as_handled()

func _toggle() -> void:
	if not pending.is_empty():
		pending.clear()
		set_process(false)
		cancelled = true
	else:
		scanned = 0
		cancelled = false
		findings.clear()
		rows.clear()
		pending.append("res://")
		set_process(true)
	_update_status()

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
			findings.append(item)
			_append_visible(item)
	_update_status()
	if pending.is_empty():
		set_process(false)
