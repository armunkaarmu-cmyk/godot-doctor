# Godot Doctor editor plugin

Extract the plugin archive at the root of a Godot 4 project so that `addons/godot_doctor/plugin.cfg` is present. Enable **Godot Doctor** in Project Settings → Plugins. Open **Godot Doctor** at the bottom of the editor and press **Scan project**. **Cancel** stops between files and leaves the current results available.

## Find and open a result

- Filter by severity or type part of a filename, rule code or message. Search is case-insensitive. Switch the panel between English and Ukrainian without scanning again.
- With focus in the panel, **Ctrl+F** (**Cmd+F** on macOS) focuses search. **Enter** from search focuses the results. Use the arrow keys, then **Enter** or double-click a result to open the script or scene, or locate a resource in the filesystem. **Esc** clears active filters.
- Filters also apply to new rows while scanning. A new scan reads the latest saved files.

## What the panel checks

The plugin scans saved `.gd`, `.tscn` and `.tres` files in batches. It checks literal `extends`, `load` and `preload` paths (including a literal on the next non-comment line), external resource paths, and runtime loads in `_process` or `_physics_process`. The source line is the line of the literal. Optional runtime loads are warnings, and frame-loop hints are suggestions, not timings.

A `uid://` string is not a filesystem path. If an external resource has a missing fallback path and a UID, Godot may still resolve it. The plugin does not validate every UID, parse arbitrary expressions or inspect binary resources. Review findings in context. Scanning neither executes game scripts nor rewrites files. No internet access or external executable is required.

Tested with Godot 4.7.2. For the optional desktop app, texture estimates, full scene checks and report export, see [Godot Doctor on GitHub](https://github.com/armunkaarmu-cmyk/godot-doctor).

MIT license. See LICENSE in this directory.
