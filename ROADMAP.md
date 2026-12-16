# Godot Doctor roadmap

## Try the current release

[Project site](https://armunkaarmu-cmyk.github.io/godot-doctor/) · [Download 0.4.0](https://github.com/armunkaarmu-cmyk/godot-doctor/releases/tag/v0.4.0)

We are looking for feedback from Godot 4 developers. Run the editor plugin on a small project and try a path you know is valid. If the scanner misidentifies it, [share a minimal example](https://github.com/armunkaarmu-cmyk/godot-doctor/issues/new). Include your Godot version, the rule code and the result you expected. Keep private game files and identifying paths out of public reports.

## Shipped

- A Windows desktop app with four languages and searchable results.
- An independent Godot editor plugin with navigation from diagnostics.
- Checks for split GDScript loads in the Rust scanner and review hints for frame callbacks.
- RGBA8 texture estimates and a list of the largest readable textures in HTML and JSON.
- A reproducible preload example, visible severity labels and boundary tests for texture limits.
- Shared CLI and editor fixtures for split load calls, UID-backed paths and runtime hints.
- English and Ukrainian editor results, navigation with the keyboard, severity filters and free-text search.
- Versioned JSON reports with a rule catalog and a regression test against the editor scanner.

## Next 90 days

1. Explore safe UID resolution and parser support for more complex expressions.
2. Validate texture estimates against profiler observations on a reproducible demo scene.
3. Measure filter latency on large projects and add more editor translations.
4. Exercise the Godot integration fixture across more platforms and supported editor versions.

