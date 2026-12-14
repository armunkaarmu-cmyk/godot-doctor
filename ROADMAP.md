# Roadmap

## Next milestones

1. Improve path resolution for UID-backed scenes and multiline GDScript calls. Use small regression fixtures to track false positives.
2. Make CI reports easier to review with rule filters and an option to limit console output.

## Good first contributions

- **Document exit codes with a runnable example.** Add a tiny project with one broken preload. Show how to reproduce GD001 and verify exit code 1 in a test.
- **Display severity as text in the HTML report.** Make error, warning and hint labels visible without relying on color or hover. Check narrow screens.
- **Test the texture-size boundary.** Cover an image exactly at the threshold and one pixel above it. Verify both normal and strict mode.

Please share minimal reproductions with your Godot version and expected result. Keep proprietary projects and private asset paths out of public issues.
