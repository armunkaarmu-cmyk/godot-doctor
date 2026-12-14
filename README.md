# Godot Doctor

Check a Godot 4 project for broken resource paths, malformed scene references and oversized textures before export. Runs locally without launching Godot or executing game scripts.

## Windows quick start

Extract the Windows ZIP. Drag the project folder or its `project.godot` onto **Check.cmd**. A searchable offline report opens in your browser. Reports stay in the tool's `reports` directory.

## Install from source

Use current stable Rust on Windows, macOS or Linux. Run `cargo install --path . --locked` in this repository. For a local build only, use `cargo build --release --locked` and look in `target/release`.

```sh
godot-doctor ./game
godot-doctor ./game --max-texture 2048 --html review.html --json review.json
godot-doctor ./game --unused --html assets.html
```

The default project is the current directory. Choose new report filenames for each run. The CLI refuses to overwrite existing files. It displays the first 40 findings. Reports contain all findings with relative paths and 1-based line numbers (0 means the whole file).

## Checks

| Code | What to inspect |
| --- | --- |
| RES001 | Missing main scene, autoload, icon or external resource path. UID-backed references may still resolve in Godot. |
| GD001 | Literal load, preload or extends path. Runtime loads can be optional. |
| SCN001–005 | Duplicate node paths, unnamed nodes, duplicate or undeclared resource IDs, missing scene roots. |
| TEX001 / TEX002 | A side exceeds 4096 px by default, or the image header cannot be read. |
| USE001 | Optional inventory of assets without a recognized static reference. Verify dynamic use manually. |

Checks are line-based. Binary scenes, complex expressions, generated paths, some escaped strings, UID-only links and native code can cause missed references or false positives. No syntax compilation or performance profiling is performed. Hidden directories, nested projects, symlinks, target, node_modules and folders with .gdignore are skipped. Never delete a file based solely on USE001.

## Continuous integration

With the CLI installed, add this step to the game workflow.

```yaml
- name: Check Godot resources
  run: godot-doctor . --strict --json diagnostics.json
```

Exit 0 means checks passed. Exit 1 indicates errors or warnings under `--strict`. Exit 2 indicates a usage or I/O failure. Hints never fail a build.

## Development

Run `cargo test --locked` to exercise generated fixtures. See [contributing](CONTRIBUTING.md) and [security](SECURITY.md). Planned work includes richer UID resolution and a parser for multiline GDScript expressions. MIT licensed.
