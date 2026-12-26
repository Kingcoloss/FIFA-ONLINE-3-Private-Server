"""Build a standalone copy of the Python server that needs neither this repository nor a Python
install: run by build_solo.bat (double-click), or

    python tools\\build_solo.py [destination] [--ref develop]
    python tools\\build_solo.py --selftest   # the copy steps on temp folders (any OS, run_tests.py)

The destination defaults to FO3-SoloServer next to this repository
(C:\\MyProjects\\FO3-SoloServer on the user's PC). It gets:
    - the server code of `--ref` (default develop) from `git archive`, so another branch checked
      out here does not matter; the .NET code (dotnetVersion/, play_dotnet.bat) is left out
    - python\\ : a copy of the Python running this script (python.exe, its DLLs and standard
      library) and the packages the server imports (cryptography, Pillow and what they need)
    - this repository's gamedata\\ (fifadb.sqlite, state.json = the save, cdn images, ...),
      certs\\server.pem, fo3.local.env and launcher\\fifalauncher.exe
    - play.bat that starts everything with python\\python.exe

Run it again to update the code and the Python copy. Files that already exist in the destination's
gamedata\\, certs\\, fo3.local.env and the launcher exe are kept, so the save there is never
overwritten. Nothing in this repository is changed, moved or deleted.

The copy and this repository use the same ports (443, 28002, 8088, udp 28010): run one at a time.
"""
import argparse, compileall, os, re, shutil, subprocess, sys, tarfile, tempfile
from importlib import metadata

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DEFAULT_DEST = os.path.join(os.path.dirname(HERE), "FO3-SoloServer")
LEAVE_OUT = ["dotnetVersion", "play_dotnet.bat"]  # the .NET host: not part of the Python version
KEEP = ["gamedata", "certs", "music", "fo3.local.env", os.path.join("launcher", "fifalauncher.exe")]
PACKAGES = ["cryptography", "pillow"]  # third-party imports of the server and its tools
GIT_PATHS = [os.path.join(os.environ.get(v, ""), "Git", "cmd", "git.exe") for v in ("ProgramFiles", "ProgramFiles(x86)")]
LIB_SKIP = {"site-packages", "test", "idlelib", "tkinter", "turtledemo", "ensurepip"}

PLAY_BAT = r"""@echo off
rem FO3 solo server (built by tools\build_solo.py): the same as the repository's play.bat, but with
rem its own Python in python\. Close the "FO3 server" window to stop the server.
rem The repository's server uses the same ports: only one of the two can run at a time.
cd /d "%~dp0"
set "PY=%~dp0python\python.exe"
set PYTHONHOME=
set PYTHONPATH=
set PYTHONNOUSERSITE=1
rem a server still running (this copy or the repository's) holds the ports: stop it first
powershell -NoProfile -Command "Get-CimInstance Win32_Process | Where-Object { $_.CommandLine -match 'start_all\.py|http_config\.py|messenger\.py' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }"
call "%PY%" prepare.py > "%TEMP%\fo3_prepare.env" || (echo. & echo Fix what is listed above, then run play.bat again. & pause & exit /b 1)
for /f "usebackq tokens=1,* delims==" %%a in ("%TEMP%\fo3_prepare.env") do set "%%a=%%b"
start "FO3 server" "%PY%" start_all.py
timeout /t 4 /nobreak >nul
rem RunAsInvoker: start the game without the UAC prompt (it runs fine unelevated)
set __COMPAT_LAYER=RunAsInvoker
start "" "%~dp0launcher\fifalauncher.exe"
"""


def say(msg):
    print(msg, flush=True)


def export_code(ref, dest):
    """Unpack `ref`'s tracked files (CRLF, as checked out on Windows) into dest, except LEAVE_OUT."""
    git = shutil.which("git") or next((g for g in GIT_PATHS if os.path.isfile(g)), None)
    if not git:
        raise SystemExit("no git found (PATH, Git for Windows): install Git for Windows and run this again")
    excludes = [f":(exclude){p}" for p in LEAVE_OUT]
    with tempfile.TemporaryDirectory() as tmp:
        tar = os.path.join(tmp, "code.tar")
        subprocess.run([git, "-c", "core.autocrlf=true", "archive", "--format=tar", "-o", tar, ref, "--", ".",
                        *excludes], cwd=HERE, check=True)
        with tarfile.open(tar) as t:
            t.extractall(dest, **({"filter": "data"} if hasattr(tarfile, "data_filter") else {}))
            return len([m for m in t.getmembers() if m.isfile()])


def copy_missing(src, dst):
    """Copy file or tree src to dst, keeping every file dst already has. Returns (copied, kept)."""
    if os.path.isfile(src):
        if os.path.exists(dst):
            return 0, 1
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        shutil.copy2(src, dst)
        return 1, 0
    copied = kept = 0
    for root, _, files in os.walk(src):
        for f in files:
            c, k = copy_missing(os.path.join(root, f), os.path.join(dst, os.path.relpath(root, src), f))
            copied, kept = copied + c, kept + k
    return copied, kept


def copy_runtime(base, dest):
    """The Windows Python in `base` (sys.base_prefix): top-level exe/dll files, DLLs\\ and Lib\\
    without site-packages and the parts the server does not use."""
    os.makedirs(dest, exist_ok=True)
    for f in os.listdir(base):
        if f.lower().endswith((".exe", ".dll")) or f.upper().startswith("LICENSE"):
            shutil.copy2(os.path.join(base, f), os.path.join(dest, f))
    if os.path.isdir(os.path.join(base, "DLLs")):
        shutil.copytree(os.path.join(base, "DLLs"), os.path.join(dest, "DLLs"), dirs_exist_ok=True)
    lib = os.path.join(base, "Lib")
    shutil.copytree(lib, os.path.join(dest, "Lib"), dirs_exist_ok=True,
                    ignore=lambda d, names: [n for n in names if os.path.normcase(d) == os.path.normcase(lib) and n in LIB_SKIP])


def needed_dists(names):
    """The installed distributions in `names` and everything they require (extras left out)."""
    seen, todo, found = set(), list(names), []
    while todo:
        name = re.sub(r"[-_.]+", "-", todo.pop()).lower()
        if name in seen:
            continue
        seen.add(name)
        try:
            dist = metadata.distribution(name)
        except metadata.PackageNotFoundError:
            continue
        found.append(dist)
        for req in dist.requires or []:
            if "extra ==" not in req:
                todo.append(re.match(r"[A-Za-z0-9._-]+", req).group(0))
    return found


def copy_packages(dists, site):
    """Every file of each distribution (its RECORD) into `site`; scripts outside the package dir
    (bin\\, Scripts\\) are skipped."""
    n = 0
    for dist in dists:
        if dist.files is None:
            raise SystemExit(f"{dist.metadata['Name']} has no file list (RECORD); reinstall it with pip")
        for f in dist.files:
            rel = os.path.normpath(str(f))
            if rel.startswith(".."):
                continue
            src = str(dist.locate_file(f))
            if os.path.isfile(src):
                out = os.path.join(site, rel)
                os.makedirs(os.path.dirname(out), exist_ok=True)
                shutil.copy2(src, out)
                n += 1
    return n


def check(dest):
    """The copy imports what the server needs from itself only, then start_all.py --selftest."""
    py = os.path.join(dest, "python", "python.exe")
    env = {k: v for k, v in os.environ.items() if k not in ("PYTHONHOME", "PYTHONPATH")}
    env["PYTHONNOUSERSITE"] = "1"
    probe = ("import os, sys, ssl, sqlite3, cryptography.x509, fo3conf;"
             "here = os.path.normcase(os.getcwd());"
             "bad = [p for p in (sys.executable, fo3conf.__file__, cryptography.__file__)"
             " if not os.path.normcase(os.path.abspath(p)).startswith(here)];"
             "print('outside the copy:', bad) if bad else print('imports OK, all from the copy');"
             "sys.exit(1 if bad else 0)")
    if subprocess.run([py, "-c", probe], cwd=dest, env=env).returncode:
        return False
    say("starting the servers for 3 seconds (start_all.py --selftest) ...")
    return subprocess.run([py, "start_all.py", "--selftest"], cwd=dest, env=env).returncode == 0


def selftest():
    """The steps that do not need Windows, on temp folders: the code export leaves out the .NET
    code, a save already in the destination is kept, the Python copy leaves out site-packages."""
    with tempfile.TemporaryDirectory() as tmp:
        dest = os.path.join(tmp, "solo")
        assert export_code("HEAD", dest) > 0
        assert os.path.isfile(os.path.join(dest, "start_all.py")), "code missing"
        assert not any(os.path.exists(os.path.join(dest, p)) for p in LEAVE_OUT), ".NET code copied"
        src = os.path.join(tmp, "gamedata")
        os.makedirs(os.path.join(src, "cdn"))
        for name, text in (("state.json", "repo save"), ("fifadb.sqlite", "db"), (os.path.join("cdn", "a.png"), "png")):
            with open(os.path.join(src, name), "w") as f:
                f.write(text)
        assert copy_missing(src, os.path.join(dest, "gamedata")) == (3, 0)
        with open(os.path.join(dest, "gamedata", "state.json"), "w") as f:
            f.write("solo save")
        os.remove(os.path.join(dest, "gamedata", "fifadb.sqlite"))
        assert copy_missing(src, os.path.join(dest, "gamedata")) == (1, 2)  # second run
        with open(os.path.join(dest, "gamedata", "state.json")) as f:
            assert f.read() == "solo save", "the solo save was overwritten"
        base = os.path.join(tmp, "py")
        for rel in ("python.exe", "python313.dll", os.path.join("DLLs", "_ssl.pyd"), os.path.join("Lib", "os.py"),
                    os.path.join("Lib", "site-packages", "big", "x.py"), os.path.join("Lib", "test", "t.py"),
                    os.path.join("Lib", "email", "test", "keep.py"), os.path.join("Scripts", "pip.exe")):
            os.makedirs(os.path.dirname(os.path.join(base, rel)), exist_ok=True)
            open(os.path.join(base, rel), "w").close()
        out = os.path.join(dest, "python")
        copy_runtime(base, out)
        have = {os.path.relpath(os.path.join(r, f), out) for r, _, fs in os.walk(out) for f in fs}
        want = {"python.exe", "python313.dll", os.path.join("DLLs", "_ssl.pyd"), os.path.join("Lib", "os.py"),
                os.path.join("Lib", "email", "test", "keep.py")}
        assert have == want, have ^ want
        dists = needed_dists(["cryptography"])
        names = {re.sub(r"[-_.]+", "-", d.metadata["Name"]).lower() for d in dists}
        assert "cryptography" in names, names
        site = os.path.join(out, "Lib", "site-packages")
        assert copy_packages(dists, site) > 0 and os.path.isdir(os.path.join(site, "cryptography"))
    print("[build_solo] selftest OK")


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("dest", nargs="?", default=DEFAULT_DEST)
    ap.add_argument("--ref", default="develop", help="branch or commit to take the code from")
    ap.add_argument("--selftest", action="store_true")
    a = ap.parse_args()
    if a.selftest:
        selftest()
        return 0
    dest = os.path.abspath(a.dest)
    if os.path.normcase(dest).startswith(os.path.normcase(HERE + os.sep)) or os.path.normcase(dest) == os.path.normcase(HERE):
        raise SystemExit("the destination must be outside this repository")
    if os.name != "nt":
        raise SystemExit("build the solo copy on Windows: it copies the Windows python.exe")
    say(f"building {dest} from {HERE} ({a.ref})")
    os.makedirs(dest, exist_ok=True)
    say(f"  code: {export_code(a.ref, dest)} files from {a.ref}")
    with open(os.path.join(dest, "play.bat"), "w", newline="\r\n") as f:
        f.write(PLAY_BAT)
    os.makedirs(os.path.join(dest, "captures"), exist_ok=True)  # the servers' logs
    for item in KEEP:
        src = os.path.join(HERE, item)
        if os.path.exists(src):
            c, k = copy_missing(src, os.path.join(dest, item))
            say(f"  {item}: {c} copied, {k} already there (kept)")
        else:
            say(f"  {item}: not in this repository, skipped")
    save = os.path.join(dest, "gamedata", "state.json")
    say(f"  save: {save}" if os.path.isfile(save) else "  save: none yet (the game starts a new account)")
    say(f"  python: {sys.version.split()[0]} from {sys.base_prefix}")
    copy_runtime(sys.base_prefix, os.path.join(dest, "python"))
    dists = needed_dists(PACKAGES)
    names = {re.sub(r"[-_.]+", "-", d.metadata["Name"]).lower() for d in dists}
    if "cryptography" not in names:
        raise SystemExit("cryptography is not installed for this Python: pip install cryptography")
    n = copy_packages(dists, os.path.join(dest, "python", "Lib", "site-packages"))
    say(f"  packages: {', '.join(sorted(names))} ({n} files)")
    if not compileall.compile_dir(dest, quiet=1, rx=re.compile(re.escape(os.path.join(dest, "python") + os.sep)),
                                  workers=0):
        say("  compile: some files did not compile (see above)")
    ok = check(dest)
    say(f"\n{'DONE' if ok else 'BUILT, BUT THE CHECK FAILED (see above; a server already running holds 443)'}"
        f": {dest}\nPlay with {os.path.join(dest, 'play.bat')}. Close this repository's server first: same ports.")
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
