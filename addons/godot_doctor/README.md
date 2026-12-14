# Godot Doctor editor plugin

Copy the godot_doctor directory into your project's addons directory. Enable **Godot Doctor** in Project Settings → Plugins. Open **Godot Doctor** at the bottom of the editor and press **Scan project**. Press Cancel to stop between files. Double-click a row to open the source script or scene, or locate a resource.

The plugin scans saved .gd, .tscn and .tres files in small batches. It checks single-line literal load and preload paths, external resource paths and load calls inside _process and _physics_process. No external executable, network or account is required. Tested with Godot 4.7.2.

Treat findings as review suggestions. UID resolution, generated paths and multiline expressions can produce different results in Godot. Check the paths before editing. The plugin does not rewrite files. For texture estimates, full scene checks, multilingual desktop diagnostics and HTML export, see https://github.com/armunkaarmu-cmyk/godot-doctor

MIT license. See LICENSE in this directory.
