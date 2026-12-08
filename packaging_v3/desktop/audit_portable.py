"""Audit the assembled desktop distribution (never a user's data directory)."""
import hashlib
import json
from pathlib import Path
import re
import sys
import zipfile
import io

ROOT_FILES = {
    "EnvManagerDesktop.exe", "Microsoft.Web.WebView2.Core.dll", "Microsoft.Web.WebView2.WinForms.dll",
    "WebView2Loader.dll", "WebView2-LICENSE.txt", "WebView2-NOTICE.txt", "使用说明.md",
    "desktop-build.json", "LICENSE", "THIRD_PARTY_NOTICES.md", "engine",
}
CREDENTIAL = re.compile(rb"-----BEGIN (?:[A-Z ]+ )?PRIVATE KEY-----|gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{45,}")
STATE = {"environment.json", "state.sqlite3", "env.toml", "instance.lock", ".env", ".git",
         "desktopwebview2", "profiles", "workspaces", "node_modules", "tests_v3", "artifacts", "design-evidence"}

def check(folder):
    if {p.name for p in folder.iterdir()} != ROOT_FILES:
        raise ValueError("Unexpected or missing distribution root file")
    build = json.loads((folder/"desktop-build.json").read_text("utf-8-sig"))
    if not re.fullmatch(r"3\.1\.0\+[0-9a-f]{7,40}",build["build"]):
        raise ValueError("Desktop build version missing")
    manifest = json.loads((folder/"engine/_internal/runtime-manifest.json").read_text("utf-8-sig"))
    if not manifest["node"]["source"].startswith("https://nodejs.org/dist/"):
        raise ValueError("Runtime source must be a public pinned URL, not a local path")
    identity = json.loads((folder/"engine/system-package.json").read_text("utf-8-sig"))
    engine = folder/"engine"
    files = {p.relative_to(engine).as_posix() for p in engine.rglob("*") if p.is_file()}
    if files != set(identity["files"])|{"system-package.json"}: raise ValueError("Unexpected engine file")
    paths = {str(Path.home()), str(Path(__file__).resolve().parents[2]), str(folder.resolve())}
    markers = [value.encode(enc).lower() for p in paths for value in (p,p.replace("\\","/"),p.replace("\\","\\\\")) for enc in ("utf-8","utf-16-le")]
    def inspect(name, data):
        lower=data.lower()
        if any(m in lower for m in markers): raise ValueError(f"Local build path in {name}")
        if (Path(name).suffix.lower() in {".js",".cjs",".html",".md",".json",".txt",".css"}
            and CREDENTIAL.search(data)): raise ValueError(f"Unexpected credential-like text in {name}")
    for p in folder.rglob("*"):
        if not p.is_file():continue
        rel=p.relative_to(folder);name=rel.as_posix();data=p.read_bytes()
        if any(c.lower() in STATE for c in rel.parts) or p.suffix.lower() in {".lnk",".log",".sqlite",".sqlite3",".toml",".pfx",".pem",".key"}:
            raise ValueError(f"Unexpected configuration/state artifact: {name}")
        if p.is_relative_to(engine) and p.name!="system-package.json":
            key=p.relative_to(engine).as_posix()
            if hashlib.sha256(data).hexdigest()!=identity["files"][key]:raise ValueError(f"Engine hash mismatch: {key}")
        inspect(name,data)
        if p.suffix.lower()==".zip":
            with zipfile.ZipFile(io.BytesIO(data)) as arc:
                for info in arc.infolist():inspect(name+"/"+info.filename,arc.read(info))
    print(f"PASS portable-only root; {len(files)} sealed engine files; no local build paths or user state")

if __name__=="__main__":check(Path(sys.argv[1]).resolve())
