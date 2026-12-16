# Contributing

Describe the Godot version, command, expected result and actual diagnostic. Use a small synthetic scene that reproduces the behavior. Leave private game files out of issues.

For code changes, add a regression case in tests/checks.rs, run cargo fmt, cargo clippy --all-targets -- -D warnings and cargo test --locked. Preserve deterministic output and read-only scanning. Explain new diagnostic codes in the README.

### Compare the plugin and CLI

Set `GODOT_BIN` to the absolute path of a Godot 4.7 executable. Run `cargo test --locked --test checks editor_scanner_parity -- --ignored`. This optional test copies the plugin into a temporary project, checks issue locations and severity against the CLI on the same inputs, and tests the panel's filtering, language switch, navigation and cancellation. No personal project is needed. If you add a rule, also document its category and possible severities in the JSON rule catalog.
