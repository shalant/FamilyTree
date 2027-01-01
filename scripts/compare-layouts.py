"""One page showing a family drawn by every saved layout version and any experiment (2026-12-30).

    python scripts/compare-layouts.py <family.json> <your first name> [--experiments <folder of .patch files>]

Each version is checked out in a throwaway worktree and built there, so it is drawn by its own
code. An experiment is a patch against the last commit; its first line is its title.
The page holds real names: it is written to artifacts/ (gitignored) and stays on this computer.
"""
import argparse, hashlib, html, json, os, pathlib, shutil, subprocess, tempfile

REPO = pathlib.Path(__file__).resolve().parent.parent
TESTS = "tests/FamilyTree.Web.Tests"
PAGE = REPO / "artifacts" / "layout-compare" / "index.html"
SNAPSHOT = f"{TESTS}/LayoutQuality/LayoutSnapshotTests.cs"


def git(*args, cwd=REPO):
    return subprocess.run(["git", *args], cwd=cwd, check=True, capture_output=True, text=True).stdout


def draw(tree, family, me, engine, out):
    test = "HourglassSnapshot" if engine.startswith("Hourglass") else "LayoutSnapshot"
    env = dict(os.environ, FAMILYTREE_SNAPSHOT_FILE=str(family), FAMILYTREE_SNAPSHOT_ME=me,
               FAMILYTREE_SNAPSHOT_ENGINE=engine, FAMILYTREE_SNAPSHOT_OUT=str(out))
    run = subprocess.run(["dotnet", "test", TESTS, "-c", "Release", "--filter", f"FullyQualifiedName~{test}"],
                         cwd=tree, env=env, capture_output=True, text=True, errors="replace")
    if not out.exists():
        raise RuntimeError("\n".join(l for l in run.stdout.splitlines() if "error" in l.lower())[:1500] or run.stdout[-1500:])
    return json.loads(out.read_text(encoding="utf-8-sig"))


def distances(drawing):
    """How far each direct ancestor stands sideways from the child you descend from, by generation."""
    x = {n["id"]: n["x"] for n in drawing["nodes"]}
    parents = {n["id"]: n["parents"] or [] for n in drawing["nodes"]}
    found, row, depth = {}, [drawing["me"]], 0
    while row:
        depth += 1
        row_up = []
        for child in row:
            for p in parents[child]:
                if p in x:
                    found.setdefault(depth, []).append(abs(x[p] - x[child]))
                    row_up.append(p)
        row = row_up
    return {d: round(sum(v) / len(v)) for d, v in found.items()}


def main():
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument("family", type=pathlib.Path)
    args.add_argument("me")
    args.add_argument("--experiments", type=pathlib.Path)
    args = args.parse_args()
    family = args.family.resolve()

    tags = sorted(git("tag", "-l", "layout-v*").split(), key=lambda t: int(t.split("v")[1]))
    runs = [("Archived engine", "HEAD", None, "Legacy")] + [(t, t, None, "Timeline") for t in tags]
    runs.append(("Last commit", "HEAD", None, "Timeline"))
    if args.experiments:
        for patch in sorted(args.experiments.glob("*.patch")):
            title = patch.read_text(encoding="utf-8").splitlines()[0].lstrip("# ")
            runs.append((f"Experiment: {title}", "HEAD", patch.resolve(), "Timeline"))

    # Not committed yet, so drawn from a copy of the working files.
    runs += [("Hourglass, by birth year", "NOW", None, "Hourglass"), ("Hourglass, in rows", "NOW", None, "HourglassRows")]

    head = git("rev-parse", "HEAD").strip()
    snapshot = (REPO / SNAPSHOT).read_text(encoding="utf-8")
    work = pathlib.Path(tempfile.mkdtemp(prefix="ft-compare-"))
    tree = work / "tree"
    git("worktree", "add", "--detach", str(tree), head)
    results = []
    try:
        for i, (title, ref, patch, engine) in enumerate(runs):
            print(f"[{i + 1}/{len(runs)}] {title}", flush=True)
            # A tag never changes, so its drawing of the same family is kept.
            key = hashlib.sha256(family.read_bytes() + args.me.encode() + snapshot.encode()).hexdigest()[:12]
            kept = PAGE.parent / "kept" / f"{title}-{key}.json" if ref.startswith("layout-v") else None
            if kept and kept.exists():
                results.append((title, json.loads(kept.read_text(encoding="utf-8")), None))
                continue
            try:
                git("checkout", "--force", "--detach", head if ref in ("HEAD", "NOW") else ref, cwd=tree)
                git("clean", "-fdq", cwd=tree)  # build output is ignored, so it survives and saves time
                (tree / SNAPSHOT).write_text(snapshot, encoding="utf-8")
                if ref == "NOW":
                    for changed in git("ls-files", "-m", "-o", "--exclude-standard", "src", "tests").splitlines():
                        (tree / changed).parent.mkdir(parents=True, exist_ok=True)
                        shutil.copyfile(REPO / changed, tree / changed)
                if patch:
                    git("apply", "--ignore-whitespace", str(patch), cwd=tree)
                drawing = draw(tree, family, args.me, engine, work / f"{i}.json")
                results.append((title, drawing, None))
                if kept:
                    kept.parent.mkdir(parents=True, exist_ok=True)
                    kept.write_text(json.dumps(drawing), encoding="utf-8")
            except (RuntimeError, subprocess.CalledProcessError) as e:
                results.append((title, None, getattr(e, "stderr", None) or str(e)))
                print("    failed", flush=True)
    finally:
        git("worktree", "remove", "--force", str(tree))
        shutil.rmtree(work, ignore_errors=True)

    page = PAGE
    page.parent.mkdir(parents=True, exist_ok=True)
    page.write_text(render(results), encoding="utf-8")
    print(page)


def render(results):
    generations = sorted({d for _, r, _ in results if r for d in distances(r)})
    names = {1: "Parents", 2: "Grandparents", 3: "Great-grandparents"}
    head = "".join(f"<th>{names.get(d, f'{d} up')}</th>" for d in generations)
    rows, drawings = [], []
    for i, (title, r, error) in enumerate(results):
        if r is None:
            rows.append(f"<tr><th>{html.escape(title)}</th><td colspan=9>Could not be drawn</td></tr>")
            drawings.append(f"<section id=v{i}><h2>{html.escape(title)}</h2><pre>{html.escape(error)}</pre></section>")
            continue
        gaps = distances(r)
        cells = "".join(f"<td>{gaps.get(d, '')}</td>" for d in generations)
        rows.append(f"<tr><th><a href=#v{i}>{html.escape(title)}</a></th><td>{r['crossings']}</td>"
                    f"<td>{r['throughPeople']}</td><td>{r['width']}</td>{cells}</tr>")
        drawings.append(f"<section id=v{i}><h2>{html.escape(title)}</h2><div class=canvas>{r['svg']}</div></section>")
    drawings.reverse()  # newest first
    return f"""<!doctype html>
<html lang="en"><head><meta charset="utf-8"><title>Layout comparison</title><style>
 body {{ font-family: system-ui, sans-serif; margin: 16px; background: #f4f7f4; color: #1d2b1f; }}
 table {{ border-collapse: collapse; background: #fff; }} td, th {{ border: 1px solid #ccd; padding: 4px 10px; text-align: right; }}
 th:first-child {{ text-align: left; }} h2 {{ font-size: 1.1rem; }}
 .canvas {{ background: #e6f2e8; border: 1px solid #b9d3bf; overflow: auto; max-height: 85vh; }}
 .fit svg {{ width: 100%; height: auto; }}
</style></head><body>
<h1>Layout comparison</h1>
<p>Smaller is better everywhere. The last columns are how far your direct ancestors stand sideways
from the child you descend from. The hourglass shows close family only; +N counts who is behind each person. Folding and the saved "Improved" arrangement are not shown.</p>
<p><label><input type=checkbox onchange="document.body.classList.toggle('fit', this.checked)"> Fit each drawing to the window</label></p>
<table><tr><th>Version</th><th>Crossings</th><th>Lines through people</th><th>Width</th>{head}</tr>{''.join(rows)}</table>
{''.join(drawings)}
</body></html>"""


if __name__ == "__main__":
    main()
