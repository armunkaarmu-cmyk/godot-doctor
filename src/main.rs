mod scan;
use std::{env, fs::OpenOptions, io::Write, path::PathBuf, process::ExitCode};
const HELP: &str = concat!("Godot Doctor ", env!("CARGO_PKG_VERSION"), " | Read-only Godot 4 project checks
Usage: godot-doctor [PROJECT] [--html FILE] [--json FILE] [--max-texture PX] [--strict] [--unused]
PROJECT defaults to the current folder. Reports must use new filenames.
--unused lists assets without static references. Default max texture side: 4096. --strict fails on warnings too.
Exit codes: 0 passed, 1 findings, 2 usage or I/O error.");

fn save(path: PathBuf, data: &str) -> std::io::Result<()> {
    OpenOptions::new()
        .write(true)
        .create_new(true)
        .open(&path)
        .and_then(|mut f| f.write_all(data.as_bytes()))
        .map_err(|e| std::io::Error::other(format!("{}: {e}", path.display())))
}
fn run() -> Result<u8, Box<dyn std::error::Error>> {
    let mut args = env::args().skip(1);
    let (mut root, mut html, mut json) = (None, None, None);
    let mut max = 4096;
    let mut strict = false;
    let mut unused = false;
    while let Some(arg) = args.next() {
        match arg.as_str() {
            "-h" | "--help" => {
                println!("{HELP}");
                return Ok(0);
            }
            "-V" | "--version" => {
                println!("godot-doctor {}", env!("CARGO_PKG_VERSION"));
                return Ok(0);
            }
            "--unused" => unused = true,
            "--strict" => strict = true,
            "--max-texture" => {
                max = args.next().ok_or("Missing size")?.parse()?;
                if max == 0 {
                    return Err("Size must be positive".into());
                }
            }
            "--html" => html = Some(PathBuf::from(args.next().ok_or("Missing HTML filename")?)),
            "--json" => json = Some(PathBuf::from(args.next().ok_or("Missing JSON filename")?)),
            _ if !arg.starts_with('-') && root.is_none() => root = Some(PathBuf::from(arg)),
            _ => return Err(format!("Unexpected argument {arg}\n{HELP}").into()),
        }
    }
    let r = scan::scan(&root.unwrap_or_else(|| PathBuf::from(".")), max, unused)?;
    println!(
        "Godot Doctor | {} files | {} errors | {} warnings | {} hints",
        r["files"], r["errors"], r["warnings"], r["info"]
    );
    println!(
        "{} textures | {:.2} MiB estimated base RGBA8",
        r["texture_count"],
        r["rgba8_bytes"].as_u64().unwrap() as f64 / 1048576.0
    );
    let list = r["issues"].as_array().unwrap();
    for item in list.iter().take(40) {
        let field = |k: &str| item[k].as_str().unwrap();
        println!(
            "{} {} {}:{}  {}",
            field("severity"),
            field("code"),
            field("file"),
            item["line"],
            field("message")
        );
    }
    if list.len() > 40 {
        println!(
            "{} more findings. Use --html or --json for the full list.",
            list.len() - 40
        );
    }
    if let Some(path) = html {
        save(
            path,
            &include_str!("report.html")
                .replace("__DATA__", &r.to_string().replace('<', "\\u003c")),
        )?;
    }
    if let Some(path) = json {
        save(path, &serde_json::to_string_pretty(&r)?)?;
    }
    Ok(u8::from(r["errors"] != 0 || strict && r["warnings"] != 0))
}
fn main() -> ExitCode {
    match run() {
        Ok(n) => n.into(),
        Err(e) => {
            eprintln!("Godot Doctor: {e}");
            2.into()
        }
    }
}
