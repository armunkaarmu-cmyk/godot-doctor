# Godot Doctor

[Project site](https://armunkaarmu-cmyk.github.io/godot-doctor/) · [Downloads](https://github.com/armunkaarmu-cmyk/godot-doctor/releases/latest) · [Report a finding](https://github.com/armunkaarmu-cmyk/godot-doctor/issues/new)

Check a Godot 4 project for broken resource paths, malformed scene references and oversized textures before export. Runs locally without launching Godot or executing game scripts.

## Godot editor plugin

Extract the plugin ZIP at your project root. Enable **Godot Doctor** in Project Settings → Plugins, open its bottom panel and click **Scan project**. Search by path, message or rule code, filter by severity, and press Enter on a result to navigate. The panel supports English and Ukrainian. The standalone GDScript plugin checks literal paths and frame-loop loads in saved files. Tested in Godot 4.7.2. [Plugin guide](addons/godot_doctor/README.md).

## Windows quick start

Extract the [Windows x64 ZIP](https://github.com/armunkaarmu-cmyk/godot-doctor/releases/latest) and open **GodotDoctor.exe**. Keep **godot-doctor.exe** next to it. Choose a project folder or drop its project.godot into the window. Set the texture limit and click **Run scan**. Select a severity card to filter, search by path or message, and export the complete report with HTML or JSON. The bottom-left menu switches between Ukrainian, English, Spanish and German without a new scan. The app saves your choice in %LOCALAPPDATA%\GodotDoctor\language.txt.

![Desktop diagnostics on a synthetic example](desktop/preview.png)

The Windows desktop app uses WPF on .NET Framework 4.8. It calls the Rust CLI locally and clears its temporary reports on normal exit. Choose a new filename when saving. For a browser report, drop a project folder onto **Check.cmd**.

## Install from source

Use current stable Rust on Windows, macOS or Linux. Run `cargo install --path . --locked` in this repository. For a local build only, use `cargo build --release --locked` and look in `target/release`.

On Windows x64 run `desktop\build.cmd` from the repository root to build both executables in `target\release`. To run the desktop smoke test, build with `desktop\build.cmd smoke` and run `target\release\Smoke.exe path-to-project target\preview.png`. This checks the CLI bridge, search and filters, then renders the window offscreen with a sample path. Use synthetic inputs for any screenshot you share.

```sh
godot-doctor ./game
godot-doctor ./game --max-texture 2048 --html review.html --json review.json
godot-doctor ./game --unused --html assets.html
```

The default project is the current directory. Choose new report filenames for each run. The CLI refuses to overwrite existing files. It displays the first 40 findings. Reports contain all findings with relative paths and 1-based line numbers (0 means the whole file).

## Reproduce a missing preload

Run `cargo run --locked -- examples/broken` from this checkout. The example deliberately references a missing scene. Expect `error GD001 main.gd:2` and exit status 1. Inspect the status with `$LASTEXITCODE` in PowerShell or `echo $?` in a POSIX shell.

## Checks

| Code | What to inspect |
| --- | --- |
| RES001 | Missing main scene, autoload, icon or external resource path. UID-backed references may still resolve in Godot. |
| GD001 | Literal load, preload or extends path. Runtime loads can be optional. |
| SCN001–005 | Duplicate node paths, unnamed nodes, duplicate or undeclared resource IDs, missing scene roots. |
| TEX001 / TEX002 | A side exceeds 4096 px by default, or the image header cannot be read. |
| PERF001 | Review literal load calls in _process or _physics_process. A guarded load may already be cached. |
| USE001 | Optional inventory of assets without a recognized static reference. Verify dynamic use manually. |

Both scanners recognize literal `extends` paths and `load` / `preload` calls split after `(`. Blank lines and comments before the literal are allowed. A `uid://` reference alone is not a missing file path. A missing `ext_resource` fallback path with a UID is a warning, not proof of a broken link; confirm it in Godot. Literal `load` calls in frame callbacks can still be reviewed even if the UID resolves.

**JSON for integrations.** `schema_version: 1` identifies the report format. The `rules` object is keyed by diagnostic code, with `title`, `category`, possible `severities`, and `opt_in` for an optional check. Existing numeric totals and `issues` entries are unchanged: use the individual issue’s `severity`, not a fixed severity per rule.

The JSON and HTML reports rank the ten largest readable texture sources. Estimated RGBA8 bytes equal width × height × 4, without mipmaps, compression or residency information. This is a comparison of potential base sizes. Actual GPU usage and frame time require profiling.

Checks are line-based. Binary scenes, complex expressions, generated paths, some escaped strings, UID-only links and native code can cause missed references or false positives. No syntax compilation or performance profiling is performed. Hidden directories, nested projects, symlinks, target, node_modules and folders with .gdignore are skipped. Never delete a file based solely on USE001.

## Continuous integration

With the CLI installed, add this step to the game workflow.

```yaml
- name: Check Godot resources
  run: godot-doctor . --strict --json diagnostics.json
```

Exit 0 means checks passed. Exit 1 indicates errors or warnings under `--strict`. Exit 2 indicates a usage or I/O failure. Hints never fail a build.

## Development

Run `cargo test --locked` to exercise generated fixtures. See [contributing](CONTRIBUTING.md) and [security](SECURITY.md). To compare the plugin and CLI on the same synthetic project, set `GODOT_BIN` to the absolute path of Godot 4.7 and run `cargo test --locked --test checks editor_scanner_parity -- --ignored`. MIT licensed.
