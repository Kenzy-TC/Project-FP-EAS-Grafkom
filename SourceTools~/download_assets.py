"""Download external CC0 assets (ambientCG textures, Poly Haven models + HDRIs).
Usage: python -I download_assets.py <downloads_dir>
Writes credits.json (asset, source, url, license, author) next to the downloads."""
import json, os, sys, urllib.request, zipfile

OUT = sys.argv[1]
UA = {"User-Agent": "unity-student-project-asset-fetcher/1.0"}

def get(url):
    req = urllib.request.Request(url, headers=UA)
    with urllib.request.urlopen(req, timeout=120) as r:
        return r.read()

def save(url, path):
    if os.path.exists(path) and os.path.getsize(path) > 0:
        return
    os.makedirs(os.path.dirname(path), exist_ok=True)
    data = get(url)
    with open(path, "wb") as f:
        f.write(data)
    print("  saved", os.path.relpath(path, OUT), len(data) // 1024, "KB")

credits = []

# ---------- ambientCG (CC0) ----------
ACG = {
    "Metal048A": "1K-JPG", "Travertine009": "1K-JPG", "Rock051": "2K-JPG", "Moss002": "1K-JPG",
    "Planks023A": "2K-JPG", "Ground068": "1K-JPG", "Marble016": "1K-JPG",
}
meta = json.loads(get("https://ambientcg.com/api/v2/full_json?id=" + ",".join(ACG) + "&include=downloadData"))
for a in meta["foundAssets"]:
    aid = a["assetId"]; res = ACG[aid]
    dl = [d for d in a["downloadFolders"]["default"]["downloadFiletypeCategories"]["zip"]["downloads"] if d["attribute"] == res][0]
    print("ambientCG", aid, res)
    zp = os.path.join(OUT, "ambientcg", f"{aid}_{res}.zip")
    save(dl["downloadLink"], zp)
    dest = os.path.join(OUT, "ambientcg", aid)
    with zipfile.ZipFile(zp) as z:
        for n in z.namelist():  # only flat image files, no paths
            if n.lower().endswith((".jpg", ".png")) and "/" not in n and "\\" not in n and ".." not in n:
                os.makedirs(dest, exist_ok=True)
                with open(os.path.join(dest, n), "wb") as f:
                    f.write(z.read(n))
    credits.append({"asset": aid, "type": "PBR texture", "source": "ambientCG",
                    "url": f"https://ambientcg.com/view?id={aid}", "license": "CC0 1.0 Universal",
                    "author": "ambientCG (Lennart Demes)"})

# ---------- Poly Haven models (CC0) ----------
MODELS = ["painted_wooden_bench", "Lantern_01", "potted_plant_01", "potted_plant_02", "watering_can_metal_01",
          "vintage_microscope", "book_encyclopedia_set_01", "wooden_crate_01", "boulder_01", "rock_moss_set_01"]
for mid in MODELS:
    print("PolyHaven model", mid)
    files = json.loads(get(f"https://api.polyhaven.com/files/{mid}"))
    info = json.loads(get(f"https://api.polyhaven.com/info/{mid}"))
    fbx = files["fbx"]["1k"]["fbx"]
    base = os.path.join(OUT, "polyhaven", mid)
    save(fbx["url"], os.path.join(base, os.path.basename(fbx["url"])))
    # textures as 8-bit images (jpg/png) instead of EXR, easier for Unity
    for key in ["Diffuse", "nor_gl", "Rough", "Metal", "AO", "Alpha", "arm"]:
        if key in files and "1k" in files[key]:
            fmts = files[key]["1k"]
            fmt = "png" if "png" in fmts and key in ("Alpha",) else ("jpg" if "jpg" in fmts else ("png" if "png" in fmts else None))
            if fmt:
                u = fmts[fmt]["url"]
                save(u, os.path.join(base, "tex", os.path.basename(u)))
    credits.append({"asset": info["name"], "id": mid, "type": "3D model", "source": "Poly Haven",
                    "url": f"https://polyhaven.com/a/{mid}", "license": "CC0 1.0 Universal",
                    "author": ", ".join(info.get("authors", {}).keys())})

# ---------- Poly Haven HDRIs (CC0) ----------
for hid in ["qwantani_sunset_puresky", "kloofendal_overcast_puresky", "kloofendal_28d_misty_puresky"]:
    print("PolyHaven HDRI", hid)
    files = json.loads(get(f"https://api.polyhaven.com/files/{hid}"))
    info = json.loads(get(f"https://api.polyhaven.com/info/{hid}"))
    u = files["hdri"]["2k"]["hdr"]["url"]
    save(u, os.path.join(OUT, "polyhaven", "hdri", os.path.basename(u)))
    credits.append({"asset": info["name"], "id": hid, "type": "HDRI skybox", "source": "Poly Haven",
                    "url": f"https://polyhaven.com/a/{hid}", "license": "CC0 1.0 Universal",
                    "author": ", ".join(info.get("authors", {}).keys())})

with open(os.path.join(OUT, "credits.json"), "w", encoding="utf-8") as f:
    json.dump(credits, f, indent=2, ensure_ascii=False)
print("DONE", len(credits), "assets")
