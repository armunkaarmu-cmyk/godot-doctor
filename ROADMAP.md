# Roadmap

## Next 90 days

1. Improve path resolution for UID-backed scenes and multiline GDScript calls. Use small regression fixtures to track false positives.
2. Refine the Windows desktop interface based on feedback, especially keyboard navigation and large reports.
3. Estimate texture memory and flag optimization opportunities. Document the difference between estimates and runtime measurements.
4. Prototype a Godot editor plugin that runs the scanner and navigates to affected files.
5. Extend the existing JSON output with stable rule metadata and add automated GitHub Actions checks.

## Good first contributions

- **Document exit codes with a runnable example.** Add a tiny project with one broken preload. Show how to reproduce GD001 and verify exit code 1 in a test.
- **Display severity as text in the HTML report.** Make error, warning and hint labels visible without relying on color or hover. Check narrow screens.
- **Test the texture-size boundary.** Cover an image exactly at the threshold and one pixel above it. Verify both normal and strict mode.

Please share minimal reproductions with your Godot version and expected result. Keep proprietary projects and private asset paths out of public issues.
