use regex::Regex;
use serde_json::{Value, json};
use std::{
    collections::{BTreeSet, HashMap, HashSet},
    fs, io,
    path::Path,
};

fn walk(root: &Path, dir: &Path, files: &mut BTreeSet<String>) -> io::Result<()> {
    for entry in fs::read_dir(dir)? {
        let entry = entry?;
        let path = entry.path();
        let name = entry.file_name();
        let name = name.to_string_lossy();
        let kind = entry.file_type()?;
        if kind.is_dir() {
            if !name.starts_with('.')
                && !matches!(name.as_ref(), "target" | "node_modules")
                && !path.join(".gdignore").exists()
                && !path.join("project.godot").exists()
            {
                walk(root, &path, files)?;
            }
        } else if kind.is_file() {
            files.insert(
                path.strip_prefix(root)
                    .unwrap()
                    .to_str()
                    .ok_or_else(|| io::Error::other("Non-UTF8 path"))?
                    .replace('\\', "/"),
            );
        }
    }
    Ok(())
}

fn attr<'a>(line: &'a str, key: &str) -> Option<&'a str> {
    line.split_once(&format!(" {key}=\""))?
        .1
        .split_once('"')
        .map(|v| v.0)
}

// A compact, versioned lookup for report consumers. Keep severity on the
// individual issue: GD001 and RES001 can be either errors or warnings.
fn rules() -> Value {
    json!({
        "GD001":{"category":"script","title":"Unresolved GDScript path","severities":["error","warning"]},
        "RES001":{"category":"resource","title":"Unresolved project or resource path","severities":["error","warning"]},
        "SCN001":{"category":"scene","title":"Duplicate node path","severities":["error"]},
        "SCN002":{"category":"scene","title":"Missing node name","severities":["error"]},
        "SCN003":{"category":"scene","title":"Duplicate resource ID","severities":["error"]},
        "SCN004":{"category":"scene","title":"Undeclared resource ID","severities":["error"]},
        "SCN005":{"category":"scene","title":"Missing scene root","severities":["error"]},
        "TEX001":{"category":"texture","title":"Texture exceeds side limit","severities":["warning"]},
        "TEX002":{"category":"texture","title":"Unreadable texture dimensions","severities":["warning"]},
        "PERF001":{"category":"performance","title":"Frame-loop resource load","severities":["info"]},
        "USE001":{"category":"inventory","title":"Asset without a static reference","severities":["info"],"opt_in":"--unused"}
    })
}

pub fn scan(root: &Path, max: usize, unused: bool) -> io::Result<Value> {
    let mut files = BTreeSet::new();
    walk(root, root, &mut files)?;
    if !files.contains("project.godot") {
        return Err(io::Error::other("Select a folder containing project.godot"));
    }
    let mut issues = vec![];
    let mut used = HashSet::new();
    let mut rgba_bytes = 0u64;
    let mut textures = Vec::new();
    let frame_fn = Regex::new(r"^func\s+_(?:physics_)?process\s*\(").unwrap();
    let runtime = Regex::new(r"\bload\s*\(\s*$").unwrap();
    let mut assets = vec![];
    let mut uid_map = HashMap::new();
    let mut uids = HashSet::new();
    let mut add = |level: &str, code: &str, path: &str, line: usize, message: String| {
        issues.push(json!({"severity":level,"code":code,"file":path,"line":line,"message":message}))
    };
    let literal = Regex::new(r#""(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*'|[#;].*"#).unwrap();
    let script_tokens = Regex::new(r#""(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*'|#.*"#).unwrap();
    let load = Regex::new(r#"(?:\b(?:preload|load)\s*\(\s*|^\s*extends\s+)$"#).unwrap();
    let ext_ref = Regex::new(r#"\b(ExtResource|SubResource)\(\s*"([^"]+)"\s*\)"#).unwrap();
    for file in &files {
        let p = root.join(file);
        let ext = file
            .rsplit_once('.')
            .map_or("", |v| v.1)
            .to_ascii_lowercase();
        if ext == "uid" || ext == "import" {
            let text = fs::read_to_string(&p)?;
            let id = if ext == "uid" {
                Some(text.trim())
            } else {
                text.lines()
                    .find_map(|l| l.strip_prefix("uid=\"").and_then(|s| s.strip_suffix('"')))
            };
            if let Some(id) = id {
                uid_map.insert(id.to_string(), file.rsplit_once('.').unwrap().0.to_string());
            }
            continue;
        }
        if matches!(
            ext.as_str(),
            "png" | "jpg" | "jpeg" | "webp" | "bmp" | "tga" | "exr" | "dds"
        ) {
            match imagesize::size(&p) {
                Ok(s) => {
                    let bytes = (s.width as u64)
                        .saturating_mul(s.height as u64)
                        .saturating_mul(4);
                    rgba_bytes = rgba_bytes.saturating_add(bytes);
                    textures.push((bytes, file));
                    if s.width.max(s.height) > max {
                        add(
                            "warning",
                            "TEX001",
                            file,
                            0,
                            format!("{} × {} px exceeds {max} px", s.width, s.height),
                        );
                    }
                }
                Err(_) => add(
                    "warning",
                    "TEX002",
                    file,
                    0,
                    "Cannot read image dimensions".into(),
                ),
            }
            assets.push(file);
        } else if matches!(
            ext.as_str(),
            "wav" | "ogg" | "mp3" | "svg" | "glb" | "gltf" | "obj" | "ttf" | "otf"
        ) {
            assets.push(file);
        }
        if !matches!(
            ext.as_str(),
            "godot" | "gd" | "tscn" | "tres" | "gdshader" | "gdshaderinc" | "gdextension" | "cfg"
        ) {
            continue;
        }
        let text = fs::read_to_string(&p).map_err(|e| io::Error::other(format!("{file}: {e}")))?;
        let mut nodes = HashSet::new();
        let mut resources = HashSet::new();
        let mut roots = 0;
        let scene = ext == "tscn";
        let gd = ext == "gd";
        let mut hot = false;
        let mut continued = None;
        let mut block = None;
        let mut lines = text.lines().enumerate();
        while let Some((index, raw)) = lines.next() {
            let n = index + 1;
            let line = raw.trim().trim_start_matches('\u{feff}');
            if let Some(delim) = block {
                if line.contains(delim) {
                    block = None;
                }
                continue;
            }
            let tokens = if gd { &script_tokens } else { &literal };
            let line = if gd {
                // A comment after the opening parenthesis is legal. Ignore
                // only unquoted # characters so res:// paths can contain #.
                let code = if line.contains('#') {
                    tokens
                        .find_iter(line)
                        .find(|m| m.as_str().starts_with('#'))
                        .map_or(line, |m| line[..m.start()].trim_end())
                } else {
                    line
                };
                if !code.is_empty()
                    && let Some(d) = ["\"\"\"", "'''"]
                        .into_iter()
                        .find(|d| code.matches(d).count() % 2 == 1)
                {
                    block = Some(d);
                    continue;
                }
                code
            } else {
                line
            };
            if scene && line.starts_with("[node ") {
                if let Some(name) = attr(line, "name") {
                    let path = match attr(line, "parent") {
                        None => {
                            roots += 1;
                            ".".to_string()
                        }
                        Some(".") => name.to_string(),
                        Some(parent) => format!("{parent}/{name}"),
                    };
                    if !nodes.insert(path.clone()) {
                        add(
                            "error",
                            "SCN001",
                            file,
                            n,
                            format!("Duplicate node path {path}"),
                        );
                    }
                } else {
                    add("error", "SCN002", file, n, "Node has no name".into());
                }
            }
            if matches!(ext.as_str(), "tscn" | "tres") {
                if let Some(uid) = attr(line, "uid").filter(|_| line.starts_with("[ext_resource "))
                {
                    uids.insert(uid.to_string());
                }
                for (prefix, kind) in [
                    ("[ext_resource ", "ExtResource"),
                    ("[sub_resource ", "SubResource"),
                ] {
                    if line.starts_with(prefix)
                        && let Some(id) = attr(line, "id")
                        && !resources.insert((kind, id))
                    {
                        add(
                            "error",
                            "SCN003",
                            file,
                            n,
                            format!("Duplicate {kind} ID {id}"),
                        );
                    }
                }
                if !line.starts_with(';') && !line.starts_with('#') {
                    for cap in ext_ref.captures_iter(line) {
                        if !resources.contains(&(&cap[1], &cap[2])) {
                            add(
                                "error",
                                "SCN004",
                                file,
                                n,
                                format!("Undeclared {} ID {}", &cap[1], &cap[2]),
                            );
                        }
                    }
                }
            }
            if gd && (line.is_empty() || line.starts_with('#')) {
                continue;
            }
            if gd && continued.is_none() && !raw.starts_with(char::is_whitespace) {
                hot = frame_fn.is_match(line);
            }
            let previous = continued.take();
            if gd && load.is_match(line) && line.ends_with('(') {
                continued = Some(line);
            }
            for m in tokens.find_iter(line) {
                let s = m.as_str();
                if s.starts_with(['#', ';']) {
                    break;
                }
                let value = s[1..s.len() - 1].trim_start_matches('*');
                let before = if m.start() == 0 {
                    previous.unwrap_or("")
                } else {
                    &line[..m.start()]
                };
                let rest = line[m.end()..].trim_start();
                if rest.starts_with(['+', '%', '.']) || value.contains(['%', '{', '*']) {
                    continue;
                }
                let direct = gd && load.is_match(before);
                let is_load = direct && runtime.is_match(before);
                if direct && before.trim_end().ends_with('(') {
                    // When the closing parenthesis is on a later line, a
                    // following + or % turns this into a dynamic expression.
                    let next = if rest.is_empty() {
                        lines
                            .clone()
                            .map(|(_, r)| r.trim())
                            .find(|r| !r.is_empty() && !r.starts_with('#'))
                            .unwrap_or("")
                    } else {
                        rest
                    };
                    if !next.starts_with([')', ',']) {
                        continue;
                    }
                }
                if is_load && hot {
                    add(
                        "info",
                        "PERF001",
                        file,
                        n,
                        "Consider caching this frame-loop load".into(),
                    );
                }
                if value.starts_with("uid://") {
                    uids.insert(value.to_string());
                    continue;
                }
                // Do not reinterpret host-specific absolute paths or string
                // escapes as project-relative paths on a different OS.
                if value.contains('\\') || value.as_bytes().get(1) == Some(&b':') {
                    continue;
                }
                let path = if let Some(v) = value.strip_prefix("res://") {
                    v.to_string()
                } else if direct
                    && !value.contains("://")
                    && !value.starts_with('/')
                    && value.contains('.')
                {
                    format!(
                        "{}{}",
                        file.rsplit_once('/').map_or("", |v| &file[..=v.0.len()]),
                        value
                    )
                } else {
                    continue;
                };
                let mut parts = vec![];
                for part in path.split('/') {
                    match part {
                        "" | "." => (),
                        ".." => {
                            if parts.pop().is_none() {
                                // A path above the project root is not a res:// file.
                                break;
                            }
                        }
                        _ => parts.push(part),
                    }
                }
                let target = parts.join("/");
                if files.contains(&target) {
                    used.insert(target);
                    continue;
                }
                if target.is_empty() || target.starts_with(".godot/") {
                    continue;
                }
                let main = file == "project.godot"
                    && (before.starts_with("run/main_scene=")
                        || s.contains("*res://")
                        || before.starts_with("config/icon="));
                let resource = line.starts_with("[ext_resource ") && before.ends_with("path=");
                if direct || main || resource {
                    let code = if gd { "GD001" } else { "RES001" };
                    let uid_fallback = resource
                        && attr(line, "uid")
                            .is_some_and(|uid| uid.starts_with("uid://") && uid.len() > 6);
                    let level = if is_load || uid_fallback {
                        "warning"
                    } else {
                        "error"
                    };
                    add(
                        level,
                        code,
                        file,
                        n,
                        if uid_fallback {
                            format!("Unresolved path res://{target} (UID may still resolve)")
                        } else {
                            format!("Unresolved path res://{target}")
                        },
                    );
                }
            }
        }
        if scene && roots == 0 {
            add("error", "SCN005", file, 1, "Missing scene root".into());
        }
    }
    for uid in uids {
        if let Some(path) = uid_map.remove(&uid) {
            used.insert(path);
        }
    }
    for file in assets {
        if unused && !used.contains(file) {
            add(
                "info",
                "USE001",
                file,
                0,
                "No static reference found. Check dynamic loads before removal.".into(),
            );
        }
    }
    textures.sort_unstable_by(|a, b| b.0.cmp(&a.0).then(a.1.cmp(b.1)));
    let largest: Vec<_> = textures
        .iter()
        .take(10)
        .map(|(bytes, file)| json!({"file":file,"rgba8_bytes":bytes}))
        .collect();
    let count = |level: &str| issues.iter().filter(|i| i["severity"] == level).count();
    Ok(json!({
        "schema_version": 1,
        "rules": rules(),
        "texture_count": textures.len(),
        "rgba8_bytes": rgba_bytes,
        "largest_textures": largest,
        "files": files.len(),
        "errors": count("error"),
        "warnings": count("warning"),
        "info": count("info"),
        "issues": issues,
    }))
}
