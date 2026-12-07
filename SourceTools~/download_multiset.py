"""Poly Haven models with several texture sets (keys like brass_diff, leaves_alpha). 1k jpg/png only."""
import json, os, sys, urllib.request
OUT = sys.argv[1]; UA = {"User-Agent": "unity-student-project-asset-fetcher/1.0"}
def get(u):
    with urllib.request.urlopen(urllib.request.Request(u, headers=UA), timeout=120) as r: return r.read()
SKIP = ("blend", "gltf", "usd", "fbx")
for mid in ["Lantern_01", "book_encyclopedia_set_01", "potted_plant_01", "potted_plant_02"]:
    files = json.loads(get(f"https://api.polyhaven.com/files/{mid}"))
    for key, v in files.items():
        if key in SKIP or key.endswith(("nor_dx", "disp", "arm", "ao")) or "1k" not in v: continue
        fm = v["1k"]; fmt = "png" if "png" in fm else ("jpg" if "jpg" in fm else None)
        if not fmt: continue
        u = fm[fmt]["url"]; p = os.path.join(OUT, "polyhaven", mid, "tex", os.path.basename(u))
        os.makedirs(os.path.dirname(p), exist_ok=True)
        if not os.path.exists(p): open(p, "wb").write(get(u)); print("saved", os.path.basename(p))
