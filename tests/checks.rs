use serde_json::Value;
use std::{fs, path::PathBuf, process::Command};
struct Project(PathBuf);
impl Project {
    fn new(name: &str) -> Self {
        let dir =
            std::env::temp_dir().join(format!("godot-doctor-{}-{}", std::process::id(), name));
        fs::create_dir(&dir).unwrap();
        let p = Self(dir);
        p.put("project.godot", "config_version=5");
        p
    }
    fn put(&self, path: &str, body: &str) {
        fs::write(self.0.join(path), body).unwrap()
    }
    fn run(&self, args: &[&str], code: i32) -> Value {
        let out = Command::new(env!("CARGO_BIN_EXE_godot-doctor"))
            .current_dir(&self.0)
            .args(args)
            .args(["--json", "result.json"])
            .output()
            .unwrap();
        assert_eq!(out.status.code(), Some(code), "{out:?}");
        if code == 2 {
            return Value::Null;
        }
        serde_json::from_slice(&fs::read(self.0.join("result.json")).unwrap()).unwrap()
    }
}
impl Drop for Project {
    fn drop(&mut self) {
        fs::remove_dir_all(&self.0).unwrap()
    }
}
#[test]
fn broken_preload_example() {
    let out = Command::new(env!("CARGO_BIN_EXE_godot-doctor"))
        .arg("examples/broken")
        .output()
        .unwrap();
    assert_eq!(out.status.code(), Some(1));
    assert!(
        String::from_utf8(out.stdout)
            .unwrap()
            .contains("error GD001 main.gd:2")
    );
}
#[test]
fn gdscript() {
    let p = Project::new("gd");
    p.put(
        "main.gd",
        r#"# preload("res://ignored.tres")
var x = preload("res://missing.tres")
var y = load("res://items/" + id)
var z = load('missing.png')"#,
    );
    let r = p.run(&[], 1);
    assert_eq!(r["errors"], 1);
    assert_eq!(r["warnings"], 1);
    assert_eq!(r["issues"][0]["line"], 2);
}
#[test]
fn scene() {
    let p = Project::new("scene");
    p.put(
        "main.tscn",
        r#"[gd_scene format=3]
[ext_resource path="res://absent.gd" id="1"]
[node name="Main" type="Node"]
script = ExtResource("2")
[node name="A" parent="."]
[node name="A" parent="."]"#,
    );
    let r = p.run(&[], 1);
    assert_eq!(r["errors"], 3);
}
#[test]
fn ignores_and_uids() {
    let p = Project::new("uid");
    fs::create_dir(p.0.join("other")).unwrap();
    p.put("other/.gdignore", "");
    p.put("other/bad.tscn", "");
    p.put("music.ogg", "");
    p.put("music.ogg.import", "[remap]\nuid=\"uid://abc\"");
    p.put("unused.svg", "");
    p.put("main.gd", "var x = load(\"uid://abc\")");
    let r = p.run(&["--unused"], 0);
    assert_eq!(r["info"], 1);
    assert_eq!(r["issues"][0]["file"], "unused.svg");
}
#[test]
fn texture() {
    let p = Project::new("size");
    fs::write(
        p.0.join("big.png"),
        b"\x89PNG\r\n\x1a\n\0\0\0\rIHDR\0\0\x20\0\0\0\x01\0\x08\x02\0\0\0\0\0\0\0",
    )
    .unwrap();
    let r = p.run(&["--strict"], 1);
    assert_eq!(r["issues"][0]["code"], "TEX001");
}
#[test]
fn protect_output() {
    let p = Project::new("protect");
    p.run(&["--html", "project.godot"], 2);
    assert_eq!(
        fs::read_to_string(p.0.join("project.godot")).unwrap(),
        "config_version=5"
    );
}
#[test]
fn escape_html() {
    let p = Project::new("html");
    p.put("main.gd", r#"var a=preload("res://</script>fake.tres")"#);
    p.run(&["--html", "report.html"], 1);
    let html = fs::read_to_string(p.0.join("report.html")).unwrap();
    assert!(!html.contains("</script>fake"));
    assert!(html.contains("\\u003c/script>fake"));
}
#[test]
fn valid_scene() {
    let p = Project::new("good");
    p.put(
        "project.godot",
        "[application]\nrun/main_scene=\"res://main.tscn\"",
    );
    p.put(
        "main.tscn",
        "[gd_scene format=3]\n[node name=\"Root\" type=\"Node\"]",
    );
    assert_eq!(p.run(&[], 0)["errors"], 0);
}
#[test]
fn texture_limit_is_inclusive() {
    for strict in [false, true] {
        let p = Project::new(if strict {
            "strict-boundary"
        } else {
            "boundary"
        });
        for width in [128u32, 129] {
            let mut bytes = b"\x89PNG\r\n\x1a\n\0\0\0\rIHDR".to_vec();
            bytes.extend(width.to_be_bytes());
            bytes.extend(64u32.to_be_bytes());
            bytes.extend([8, 2, 0, 0, 0, 0, 0, 0, 0]);
            fs::write(p.0.join(format!("{width}.png")), bytes).unwrap();
        }
        let mut args = vec!["--max-texture", "128"];
        if strict {
            args.push("--strict");
        }
        let report = p.run(&args, i32::from(strict));
        assert_eq!(report["warnings"], 1);
        assert_eq!(report["rgba8_bytes"], (128 + 129) * 64 * 4);
        assert_eq!(report["largest_textures"][0]["file"], "129.png");
        assert_eq!(report["issues"][0]["file"], "129.png");
        assert_eq!(report["issues"][0]["code"], "TEX001");
    }
}
#[test]
fn multiline_frame_load() {
    let p = Project::new("frame");
    p.put("ok.tres", "[gd_resource format=3]");
    p.put(
        "actor.gd",
        r#"extends Node
func _physics_process(delta):
    var a = load(
        "res://ok.tres"
    )
    var b = preload(
        "res://missing.tres"
    )
func _ready():
    load("res://ok.tres")
"#,
    );
    let r = p.run(&[], 1);
    assert_eq!(r["info"], 1);
    assert_eq!(r["errors"], 1);
    assert_eq!(r["issues"][0]["code"], "PERF001");
    assert_eq!(r["issues"][1]["line"], 7);
}

fn parity_project(name: &str) -> Project {
    let p = Project::new(name);
    p.put("music.ogg", "");
    p.put("music.ogg.import", "[remap]\nuid=\"uid://music\"");
    p.put("known.tres", "[gd_resource type=\"Resource\" format=3]");
    p.put(
        "actor.gd",
        r##"extends "base.gd"
func _process(_delta):
    var a = load ( # check on the literal line
        # comments can split a legal call
        'res://missing.tres'
    )
    var b = preload(
        "res://known.tres"
    )
    var c = load("uid://music")
    var d = load(
        "res://generated/"
        + suffix
    )
    var e = "load('res://ignore.txt')"
    # preload("res://comment.tres")
    var f = load(
        "uid://only"
    )
func _ready():
    var g = preload(
        'relative.tscn'
    )
    var h = load ("res://missing#1.png")
    var i = load("res://known.tres"); var j = preload("res://second.tres")
    var k = preload("C:/outside.gd")
    var l = preload("../outside.gd")
    var m = load("res://../above.gd")
    var n = preload("res://sub/../known.tres")
    var o = preload("\\\\server\\public\\other.gd")
"##,
    );
    p.put(
        "probe.tscn",
        r#"[gd_scene format=3]
[ext_resource type="Texture2D" uid="uid://known" path="res://moved.png" id="1"]
[ext_resource type="Resource" path="res://absent.tres" id="2"]
[ext_resource type="Resource" uid="uid://only" id="3"]
[node name="Probe" type="Node"]"#,
    );
    p
}

#[test]
fn script_and_scene_paths() {
    let p = parity_project("paths");
    let r = p.run(&["--unused"], 1);
    let rows: Vec<_> = r["issues"]
        .as_array()
        .unwrap()
        .iter()
        .map(|i| {
            (
                i["line"].as_u64().unwrap(),
                i["code"].as_str().unwrap(),
                i["severity"].as_str().unwrap(),
            )
        })
        .collect();
    assert_eq!(
        rows,
        vec![
            (1, "GD001", "error"),
            (5, "PERF001", "info"),
            (5, "GD001", "warning"),
            (10, "PERF001", "info"),
            (18, "PERF001", "info"),
            (22, "GD001", "error"),
            (24, "GD001", "warning"),
            (25, "GD001", "error"),
            (2, "RES001", "warning"),
            (3, "RES001", "error"),
        ]
    );
    assert!(
        r["issues"][8]["message"]
            .as_str()
            .unwrap()
            .contains("UID may still resolve")
    );
}

// Replay the identical fixture with Godot, comparing rows rather than log text.
#[test]
#[ignore = "set GODOT_BIN to an absolute path to Godot 4.7 and run --ignored"]
fn editor_scanner_parity() {
    let p = parity_project("plugin");
    p.run(&["--unused"], 1);
    let dest = p.0.join("addons/godot_doctor");
    fs::create_dir_all(&dest).unwrap();
    for entry in fs::read_dir("addons/godot_doctor").unwrap() {
        let entry = entry.unwrap();
        if entry.file_type().unwrap().is_file() {
            fs::copy(entry.path(), dest.join(entry.file_name())).unwrap();
        }
    }
    p.put("run.gd", include_str!("plugin.gd"));
    let out = Command::new(std::env::var_os("GODOT_BIN").expect("set GODOT_BIN"))
        .current_dir(&p.0)
        .args([
            "--headless",
            "--path",
            ".",
            "--quit-after",
            "180",
            "--script",
            "run.gd",
        ])
        .output()
        .unwrap();
    let log = String::from_utf8_lossy(&out.stdout);
    let errors = String::from_utf8_lossy(&out.stderr);
    assert!(
        out.status.success()
            && log.contains("GODOT_DOCTOR_PLUGIN_OK")
            && !errors.contains("ERROR:"),
        "{out:?}"
    );
}

#[test]
fn versioned_rule_metadata_preserves_issue_rows() {
    let p = parity_project("metadata");
    p.put("unreadable.png", "");
    p.put("unreferenced.svg", "");
    let report = p.run(&["--unused"], 1);
    assert_eq!(report["schema_version"], 1);
    let rules = report["rules"].as_object().unwrap();
    assert_eq!(rules.len(), 11);
    assert_eq!(rules["USE001"]["opt_in"], "--unused");
    for row in report["issues"].as_array().unwrap() {
        let meta = &rules[row["code"].as_str().unwrap()];
        assert!(
            meta["severities"]
                .as_array()
                .unwrap()
                .contains(&row["severity"])
        );
        assert!(!meta["title"].as_str().unwrap().is_empty());
        assert!(row["file"].is_string() && row["line"].is_u64() && row["message"].is_string());
    }
}
