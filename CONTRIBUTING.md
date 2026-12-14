# Contributing

Describe the Godot version, command, expected result and actual diagnostic. Use a small synthetic scene that reproduces the behavior. Leave private game files out of issues.

For code changes, add a regression case in tests/checks.rs, run cargo fmt, cargo clippy --all-targets -- -D warnings and cargo test --locked. Preserve deterministic output and read-only scanning. Explain new diagnostic codes in the README.
