"""Texture pipeline - Skyward Botanical Observatory.
Run: blender -b --factory-startup --python process_textures.py -- <downloads_dir> <out_dir>
1) External PBR maps (ambientCG / Poly Haven, CC0) -> Unity URP Lit layout:
     T_<id>_BaseColor (sRGB), T_<id>_Normal (OpenGL = Unity), T_<id>_AO,
     T_<id>_MetallicSmoothness (R = metallic, A = smoothness = 1 - roughness)
2) The team's OWN procedural textures (numpy, tileable):
     T_FloorTiles_*   observatory floor tiles with brass inlays (BaseColor/Normal/MetallicSmoothness)
     T_BrassAged_*    aged brass with verdigris patina (BaseColor/Normal/MetallicSmoothness)
     T_BioPlant_Atlas leaf / bark / glow-pod atlas for the bioluminescent plants
     T_Frost_Normal   condensation droplets normal map for the dome glass (_FrostNormalMap)
     T_Particle_*     particle sprites (SoftGlow, RainStreak, Mist, Spark)"""
import bpy, sys, os, glob, shutil, re
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
DL, OUT = argv[0], argv[1]
EXT = os.path.join(OUT, "External"); OWN = os.path.join(OUT, "Own")
os.makedirs(EXT, exist_ok=True); os.makedirs(OWN, exist_ok=True)

def load(path):
    img = bpy.data.images.load(path); img.colorspace_settings.name = 'Non-Color'
    w, h = img.size
    a = np.empty(w * h * 4, dtype=np.float32); img.pixels.foreach_get(a)
    bpy.data.images.remove(img)
    return a.reshape(h, w, 4)

def save(arr, path):
    h, w = arr.shape[:2]
    if arr.ndim == 2: arr = np.dstack([arr, arr, arr])
    if arr.shape[2] == 3: arr = np.dstack([arr, np.ones((h, w), np.float32)])
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    img.colorspace_settings.name = 'Non-Color'
    img.pixels.foreach_set(np.clip(arr, 0, 1).astype(np.float32).ravel())
    img.filepath_raw = path; img.file_format = 'PNG'; img.save(); bpy.data.images.remove(img)
    print("wrote", os.path.relpath(path, OUT))

def resize_to(a, w, h):
    if a.shape[1] == w and a.shape[0] == h: return a
    ys = (np.arange(h) * a.shape[0] / h).astype(int); xs = (np.arange(w) * a.shape[1] / w).astype(int)
    return a[ys][:, xs]

def metal_smooth(metal, rough):
    h, w = rough.shape[:2]
    out = np.zeros((h, w, 4), np.float32)
    out[..., 0] = resize_to(metal, w, h)[..., 0] if metal is not None else 0.0
    out[..., 3] = 1.0 - rough[..., 0]
    return out

def copy(src, dst):
    shutil.copy(src, dst); print("copied", os.path.relpath(dst, OUT))

# ------------------------------------------------------------------ 1. external
for d in sorted(glob.glob(os.path.join(DL, "ambientcg", "*"))):
    if not os.path.isdir(d): continue
    aid = os.path.basename(d)
    f = lambda key: (glob.glob(os.path.join(d, f"*_{key}.jpg")) or [None])[0]
    dst = os.path.join(EXT, aid); os.makedirs(dst, exist_ok=True)
    copy(f("Color"), os.path.join(dst, f"T_{aid}_BaseColor.jpg"))
    copy(f("NormalGL"), os.path.join(dst, f"T_{aid}_Normal.jpg"))
    if f("AmbientOcclusion"): copy(f("AmbientOcclusion"), os.path.join(dst, f"T_{aid}_AO.jpg"))
    save(metal_smooth(load(f("Metalness")) if f("Metalness") else None, load(f("Roughness"))),
         os.path.join(dst, f"T_{aid}_MetallicSmoothness.png"))

KEYS = {"diff": "diff", "diffuse": "diff", "nor_gl": "nor", "rough": "rough", "roughness": "rough",
        "metal": "metal", "metallic": "metal", "alpha": "alpha", "opacity": "alpha", "ao": "ao"}
for d in sorted(glob.glob(os.path.join(DL, "polyhaven", "*"))):
    mid = os.path.basename(d)
    if mid == "hdri":
        dst = os.path.join(EXT, "HDRI"); os.makedirs(dst, exist_ok=True)
        for h in glob.glob(os.path.join(d, "*.hdr")): copy(h, os.path.join(dst, os.path.basename(h)))
        continue
    dst = os.path.join(EXT, mid); os.makedirs(dst, exist_ok=True)
    for fbx in glob.glob(os.path.join(d, "*.fbx")): copy(fbx, os.path.join(dst, f"{mid}.fbx"))
    sets = {}
    for t in glob.glob(os.path.join(d, "tex", "*_1k.*")):
        stem = os.path.basename(t)[len(mid) + 1:].rsplit("_1k", 1)[0]       # e.g. "brass_nor_gl" or "diff"
        for k in sorted(KEYS, key=len, reverse=True):
            if stem == k or stem.endswith("_" + k):
                setname = stem[: -len(k)].rstrip("_")
                sets.setdefault(setname, {})[KEYS[k]] = t
                break
    for setname, m in sets.items():
        base = f"T_{mid}" + (f"_{setname}" if setname else "")
        if "diff" not in m: continue
        if "alpha" in m:
            col = load(m["diff"]); al = resize_to(load(m["alpha"]), col.shape[1], col.shape[0])
            col[..., 3] = al[..., 0]; save(col, os.path.join(dst, base + "_BaseColor.png"))
        else:
            ext = os.path.splitext(m["diff"])[1]; copy(m["diff"], os.path.join(dst, base + "_BaseColor" + ext))
        if "nor" in m: copy(m["nor"], os.path.join(dst, base + "_Normal" + os.path.splitext(m["nor"])[1]))
        if "ao" in m: copy(m["ao"], os.path.join(dst, base + "_AO" + os.path.splitext(m["ao"])[1]))
        if "rough" in m:
            save(metal_smooth(load(m["metal"]) if "metal" in m else None, load(m["rough"])),
                 os.path.join(dst, base + "_MetallicSmoothness.png"))

# ------------------------------------------------------------------ 2. own procedural (tileable)
def tnoise(n, octaves=(4, 8, 16, 32, 64), seed=0, stretch=(1, 1)):
    """Tileable value noise, n x n, values 0..1. stretch=(sx, sy) makes brushed / streaky noise."""
    r = np.random.default_rng(seed); acc = np.zeros((n, n), np.float32); amp = 1.0; tot = 0.0
    for o in octaves:
        ox, oy = max(1, int(o * stretch[0])), max(1, int(o * stretch[1]))
        g = r.random((oy, ox)).astype(np.float32)
        ys = np.arange(n, dtype=np.float32) * oy / n; xs = np.arange(n, dtype=np.float32) * ox / n
        y0 = ys.astype(int); x0 = xs.astype(int)
        fy = (ys - y0)[:, None]; fx = (xs - x0)[None, :]
        fy = fy * fy * (3 - 2 * fy); fx = fx * fx * (3 - 2 * fx)
        y1 = (y0 + 1) % oy; x1 = (x0 + 1) % ox
        a = g[y0][:, x0]; b = g[y0][:, x1]; c = g[y1][:, x0]; d = g[y1][:, x1]
        acc += amp * ((a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy)
        tot += amp; amp *= 0.55
    return acc / tot

def normal_from_height(h, strength):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * strength
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * strength
    n = np.dstack([-dx, -dy, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n * 0.5 + 0.5          # OpenGL (+Y) convention, like Unity

def srgb(c): return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(np.clip(c, 0, None), 1 / 2.4) - 0.055)

def mix(a, b, t): return a * (1 - t[..., None]) + b * t[..., None]

def own(name, kind, arr):
    dst = os.path.join(OWN, name); os.makedirs(dst, exist_ok=True)
    save(arr, os.path.join(dst, f"T_{name}_{kind}.png"))

# ---- Floor tiles: 1024 px = 2 m, 4x4 tiles of 0.5 m, grout + brass diamond inlays
N = 1024
y, x = np.mgrid[0:N, 0:N].astype(np.float32) / N
tile = 0.25
tx, ty = (x % tile) / tile, (y % tile) / tile
ix, iy = (x // tile).astype(int), (y // tile).astype(int)
edge = np.minimum(np.minimum(tx, 1 - tx), np.minimum(ty, 1 - ty))           # 0 at grout
grout = np.clip(1 - (edge - 0.012) / 0.01, 0, 1)
checker = ((ix + iy) % 2).astype(np.float32)
vein = tnoise(N, (6, 12, 24, 48, 96), seed=3)
veins = np.clip(1 - np.abs(vein - 0.5) * 22, 0, 1) * 0.6
per_tile = np.random.default_rng(7).random((4, 4)).astype(np.float32)[iy % 4, ix % 4]
cream = np.array([0.86, 0.82, 0.73], np.float32); celadon = np.array([0.62, 0.74, 0.70], np.float32)
base = mix(cream[None, None], celadon[None, None], checker * 0.85)
base = base * (0.93 + 0.1 * per_tile[..., None]) * (0.96 + 0.08 * tnoise(N, seed=4)[..., None])
base = mix(base, base * 0.78, veins)
# brass diamond inlay where four tiles meet
cx = np.minimum(x % tile, tile - x % tile) / tile; cy = np.minimum(y % tile, tile - y % tile) / tile
dia = np.clip(1 - (cx + cy - 0.07) / 0.006, 0, 1)
brass = np.array([0.78, 0.6, 0.28], np.float32)
groutc = np.array([0.35, 0.33, 0.3], np.float32)
col = mix(base, groutc[None, None], grout)
col = mix(col, brass[None, None], dia)
own("FloorTiles", "BaseColor", srgb(col))
height = (1 - grout) * 0.6 + veins * 0.03 + tnoise(N, (32, 64, 128), seed=5) * 0.05 + dia * 0.1
own("FloorTiles", "Normal", normal_from_height(height, 6.0))
ms = np.zeros((N, N, 4), np.float32)
ms[..., 0] = dia
ms[..., 3] = np.clip(0.72 - grout * 0.55 - veins * 0.1 + dia * 0.05 - tnoise(N, seed=6) * 0.12, 0, 1)
own("FloorTiles", "MetallicSmoothness", ms)

# ---- Aged brass with verdigris: 1024 px = 1 m
brushed = tnoise(N, (2, 4, 8, 16, 32, 64), seed=11, stretch=(0.08, 4.0))
blot = tnoise(N, (3, 6, 12, 24, 48), seed=12)
patina = np.clip((blot - 0.6) / 0.08, 0, 1) * (0.7 + 0.3 * tnoise(N, (24, 48, 96), seed=13))
grime = np.clip((tnoise(N, (4, 8, 16), seed=14) - 0.55) / 0.2, 0, 1) * 0.35
brass_a = np.array([0.80, 0.60, 0.26], np.float32); brass_b = np.array([0.62, 0.44, 0.17], np.float32)
verd = np.array([0.30, 0.58, 0.48], np.float32)
col = mix(brass_b[None, None], brass_a[None, None], brushed)
col = col * (1 - grime[..., None])
col = mix(col, verd[None, None] * (0.85 + 0.3 * blot[..., None]), patina)
own("BrassAged", "BaseColor", srgb(col))
own("BrassAged", "Normal", normal_from_height(brushed * 0.15 + patina * 0.35 + tnoise(N, (64, 128, 256), seed=15) * 0.08, 5.0))
ms = np.zeros((N, N, 4), np.float32)
ms[..., 0] = 1 - patina
ms[..., 3] = np.clip(0.72 * (1 - patina) + 0.22 * patina - grime * 0.4 + brushed * 0.08, 0, 1)
own("BrassAged", "MetallicSmoothness", ms)

# ---- Bioluminescent plant atlas (1024): leaf u<0.5 | bark u>0.5 v<0.85 | glow pod v>0.88
A = 1024
v, u = np.mgrid[0:A, 0:A].astype(np.float32) / A
v = 1.0 - v                                       # image row 0 = top (v = 1)
col = np.zeros((A, A, 3), np.float32)
leaf = u < 0.5
lu = u / 0.5                                      # 0..1 across the leaf, 0.5 = mid rib
mid = np.clip(1 - np.abs(lu - 0.5) / 0.025, 0, 1)
side = np.clip(1 - np.abs(((np.abs(lu - 0.5) * 1.6 - v * 0.9) * 9.0) % 1.0 - 0.5) / 0.08, 0, 1) * (np.abs(lu - 0.5) > 0.03)
deep = np.array([0.04, 0.26, 0.24], np.float32); tip = np.array([0.20, 0.72, 0.58], np.float32)
glow = np.array([0.55, 1.0, 0.92], np.float32)
lc = mix(deep[None, None], tip[None, None], np.clip(v * 1.1, 0, 1))
lc = lc * (0.9 + 0.2 * tnoise(A, (8, 16, 32), seed=21)[..., None])
lc = mix(lc, glow[None, None], np.clip(mid * 0.9 + side * 0.45, 0, 1))
edge_l = np.clip(1 - np.minimum(lu, 1 - lu) / 0.05, 0, 1)
lc = mix(lc, np.array([0.38, 0.4, 0.95], np.float32)[None, None], edge_l * 0.5)   # violet rim
col[leaf] = lc[leaf]
bark = (~leaf) & (v < 0.86)
streak = tnoise(A, (2, 4, 8, 16, 32), seed=22, stretch=(4.0, 0.15))
bc = mix(np.array([0.10, 0.06, 0.10], np.float32)[None, None], np.array([0.26, 0.17, 0.24], np.float32)[None, None], streak)
vein_b = np.clip(1 - np.abs(((u - 0.5) * 2 * 6 + streak * 0.6) % 1.0 - 0.5) / 0.04, 0, 1)
bc = mix(bc, np.array([0.2, 0.75, 0.8], np.float32)[None, None], vein_b * 0.35)
col[bark] = bc[bark]
pod = (~leaf) & (v >= 0.86)
pc = mix(np.array([0.5, 0.95, 1.0], np.float32)[None, None], np.array([0.95, 1.0, 1.0], np.float32)[None, None], tnoise(A, (4, 8), seed=23))
col[pod] = pc[pod]
own("BioPlant", "Atlas", srgb(col))

# ---- Frost / condensation droplets normal map (512, tileable)
F = 512
rng = np.random.default_rng(31)
h = tnoise(F, (16, 32, 64, 128), seed=32) * 0.08
yy, xx = np.mgrid[0:F, 0:F].astype(np.float32)
for i in range(420):
    r = rng.uniform(2.0, 9.0) if i > 40 else rng.uniform(9.0, 16.0)
    cx_, cy_ = rng.uniform(0, F), rng.uniform(0, F)
    dx = (xx - cx_ + F / 2) % F - F / 2; dy = (yy - cy_ + F / 2) % F - F / 2
    d2 = (dx * dx + dy * dy) / (r * r)
    h = np.maximum(h, np.sqrt(np.clip(1 - d2, 0, 1)) * (r / 16.0))
dst = os.path.join(OWN, "Frost"); os.makedirs(dst, exist_ok=True)
save(normal_from_height(h, 9.0), os.path.join(dst, "T_Frost_Normal.png"))

# ---- particle sprites (the glow fills ~85% of the quad to keep overdraw low)
def radial(n, power=1.6, fill=0.92):
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    d = np.sqrt((xx - n / 2 + 0.5) ** 2 + (yy - n / 2 + 0.5) ** 2) / (n / 2 * fill)
    return np.clip(1 - d, 0, 1) ** power
P = os.path.join(OWN, "Particles"); os.makedirs(P, exist_ok=True)
g = radial(128, 1.4)
save(np.dstack([np.ones_like(g)] * 3 + [g]), os.path.join(P, "T_Particle_SoftGlow.png"))
sp = np.clip(radial(64, 3.0) * 1.6, 0, 1)
save(np.dstack([np.ones_like(sp)] * 3 + [sp]), os.path.join(P, "T_Particle_Spark.png"))
yy, xx = np.mgrid[0:128, 0:32].astype(np.float32)
streak = np.clip(1 - np.abs(xx - 15.5) / 6.0, 0, 1) ** 1.5 * np.clip(np.sin(np.pi * (yy + 0.5) / 128), 0, 1) ** 0.8
save(np.dstack([np.ones_like(streak)] * 3 + [streak]), os.path.join(P, "T_Particle_RainStreak.png"))
m = radial(256, 1.2, 0.95) * (0.55 + 0.45 * tnoise(256, (4, 8, 16), seed=41))
save(np.dstack([np.ones_like(m)] * 3 + [m]), os.path.join(P, "T_Particle_Mist.png"))
print("TEXTURES DONE")
