# Godot Doctor 0.2.1

Choose Ukrainian, English, Spanish or German from the bottom-left menu in GodotDoctor.exe. Change languages without rescanning. The desktop app remembers your selection locally. Exported reports and the CLI remain in English.

Extract the Windows x64 ZIP and keep both executables together. Launch GodotDoctor.exe for the visual interface.

# Godot Doctor 0.2.0

Windows desktop edition

- Open GodotDoctor.exe from the extracted ZIP. Keep godot-doctor.exe alongside it.
- Pick a folder or drop project.godot, adjust the texture limit and run the scanner in the background.
- Switch between Ukrainian and English. Search findings, filter by severity and copy a selected result.
- Save complete HTML and JSON reports to new files. Exported diagnostics are in English.

The desktop app requires Windows x64 and .NET Framework 4.8. The Rust command-line tool remains available on other platforms from source.

# Godot Doctor 0.1.0

First public release of the offline Godot 4 project scanner.

- Check literal resource paths in GDScript, project settings and text scenes.
- Identify duplicate nodes and invalid resource IDs.
- Flag oversized or unreadable textures. Set a custom threshold with `--max-texture`.
- Search results in an offline HTML report or feed JSON into CI.
- Run optional `--unused` checks for assets that need manual review.

## Windows x64

Extract the ZIP, then drop a project folder onto Check.cmd. Alternatively, run `godot-doctor.exe --help`. For other platforms, follow the build instructions in the README.

## Known limitations

Dynamic resource paths and some UID references can escape detection. Verify any candidate for deletion in Godot first. The scanner does not modify game assets.
