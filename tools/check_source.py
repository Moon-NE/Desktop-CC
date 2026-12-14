"""Check the Git index and local commit history before publishing Desktop CC."""
import re
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ALLOWED = re.compile(
    r"\.gitignore|README(?:\.md|(?:-Codex)?\.txt)|ARCHITECTURE\.md|build\.ps1"
    r"|Assets/(?:Scripts|Editor|Resources|Shaders)\.meta"
    r"|Assets/(?:(?:Scripts|Editor)/[\w.-]+\.cs|Editor/KeqingClothProbe\.compute"
    r"|Shaders/[\w.-]+\.(?:shader|cginc)"
    r"|Resources/(?:(?:PopupCoverage|MintComposite)\.shader|CrossSeatSurface\.compute))(?:\.meta)?"
    r"|Packages/(?:manifest|packages-lock)\.json"
    r"|ProjectSettings/(?:ProjectVersion\.txt|SceneTemplateSettings\.json"
    r"|(?:AudioManager|ClusterInputManager|DynamicsManager|EditorBuildSettings|EditorSettings"
    r"|GraphicsSettings|InputManager|MemorySettings|MultiplayerManager|NavMeshAreas"
    r"|Physics2DSettings|PresetManager|ProjectSettings|QualitySettings|TagManager"
    r"|TimeManager|UnityConnectSettings|VersionControlSettings|VFXManager)\.asset)"
    r"|tools/(?:[\w-]+\.(?:ps1|py)|SigningIntegrity\.cs)"
)
SUSPICIOUS = re.compile(
    r"(?m)^version https://git-lfs\.github\.com/spec/|^--- !u!(?:21|28|43|74|83|90|137)\s"
    r"|-----BEGIN (?:[A-Z]+ )*PRIVATE KEY-----|[A-Za-z0-9+/]{1024,}"
)


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT).decode("utf-8")


def inventory(tree=None):
    entries = git("ls-tree", "-r", "-z", tree) if tree else git("ls-files", "-s", "-z")
    files = {}
    for entry in entries.split("\0")[:-1]:
        header, name = entry.split("\t", 1)
        if tree:
            mode, kind, oid = header.split()
            regular = kind == "blob"
        else:
            mode, oid, stage = header.split()
            regular = stage == "0"
        if not regular or mode not in {"100644", "100755"} or not ALLOWED.fullmatch(name):
            raise SystemExit(f"Unexpected file or mode in {tree or 'index'}: {name!r}")
        files[name] = oid
    for name in files:
        if name.endswith(".meta") and name.count("/") > 1 and name[:-5] not in files:
            raise SystemExit(f"Orphaned Unity metadata: {name}")
    return files


def check_blobs(blobs):
    with subprocess.Popen(["git", "cat-file", "--batch"], cwd=ROOT,
                          stdin=subprocess.PIPE, stdout=subprocess.PIPE) as proc:
        for oid, name in blobs.items():
            proc.stdin.write((oid + "\n").encode("ascii"))
            proc.stdin.flush()
            actual, kind, size = proc.stdout.readline().split()
            if actual.decode() != oid or kind != b"blob" or int(size) > 256 * 1024:
                raise SystemExit(f"Unexpected object or file over 256 KiB: {name}")
            data = proc.stdout.read(int(size))
            if len(data) != int(size) or proc.stdout.read(1) != b"\n":
                raise SystemExit(f"Incomplete Git object: {name}")
            try:
                text = data.decode("utf-8-sig")
            except UnicodeDecodeError:
                raise SystemExit(f"Non-UTF-8 file: {name}") from None
            if "\0" in text or SUSPICIOUS.search(text):
                raise SystemExit(f"Possible binary, LFS pointer, asset data or private key: {name}")
        proc.stdin.close()
        if proc.wait():
            raise SystemExit("git cat-file failed")


def main():
    if git("rev-parse", "--is-shallow-repository").strip() != "false":
        raise SystemExit("Full history required. Fetch the missing commits before checking.")
    index = inventory()
    blobs = {oid: name for name, oid in index.items()}
    trees = set(git("log", "--all", "--format=%T").splitlines())
    for tree in trees:
        blobs.update((oid, name) for name, oid in inventory(tree).items())
    check_blobs(blobs)
    print(f"OK - {len(index)} indexed files, {len(trees)} committed trees, {len(blobs)} unique blobs")


if __name__ == "__main__":
    main()
