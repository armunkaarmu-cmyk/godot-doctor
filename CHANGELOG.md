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
