# blender -b <blend> --python preview_assets.py -- <out.png> <mode: grid|layout>
import bpy, sys, math, colorsys
from mathutils import Vector
argv = sys.argv[sys.argv.index("--") + 1:]; out = argv[0]; mode = argv[1]
sc = bpy.context.scene
COL = {"Brass_Aged": (0.55, 0.42, 0.18), "Brass_Polished": (0.85, 0.68, 0.3), "Dome_Glass": (0.6, 0.85, 0.95),
       "Floor_Tiles": (0.82, 0.8, 0.74), "Pot_Stone": (0.75, 0.7, 0.6), "Soil": (0.25, 0.18, 0.12),
       "Console_Marble": (0.12, 0.12, 0.14), "Orrery_Core": (0.4, 1.0, 1.0), "BioPlant_Foliage": (0.2, 0.75, 0.6),
       "Island_Rock": (0.42, 0.4, 0.36), "Wood_Deck": (0.45, 0.3, 0.18), "Lamp_Glow": (1.0, 0.85, 0.6), "Indicator": (0.9, 0.2, 0.2)}
for m in bpy.data.materials:
    c = COL.get(m.name, (1, 0, 1)); m.diffuse_color = (*c, 0.35 if m.name == "Dome_Glass" else 1.0)
for o in sc.objects:
    if "_LOD1" in o.name or "_LOD2" in o.name: o.hide_render = True
roots = [o for o in sc.objects if o.parent is None]
def place(name, loc, rz=0.0, s=1.0):
    o = bpy.data.objects.get(name)
    if o: o.location = loc; o.rotation_euler = (0, 0, math.radians(rz)); o.scale = (s, s, s)
    return o
if mode == "grid":
    x = 0; y = 0
    for o in sorted(roots, key=lambda o: o.name):
        if o.name in ("SM_FloatingIsland_Base", "SM_Dome_Structure", "SM_Dome_Glass", "SM_Floor_Tiles", "SM_Balcony_Observation"): o.hide_render = True; [setattr(c, "hide_render", True) for c in o.children_recursive]; continue
        o.location = (x, y, 0); x += 5
        if x > 25: x = 0; y += 6
    cam_loc, look = Vector((14, -14, 12)), Vector((12, 6, 0)); lens = 22
else:
    # rough version of the Unity layout (Unity +Z north == Blender -Y)
    place("SM_FloatingIsland_Base", (0, 0, 0)); place("SM_Floor_Tiles", (0, 0, 0))
    place("SM_Dome_Structure", (0, 0, 0)); place("SM_Dome_Glass", (0, 0, 0)); place("SM_Orrery_Core_01", (0, 0, 0))
    place("SM_Planter_Bed", (0, 0, 0), 45)
    place("SM_Weather_Console", (0, -5.6, 0), 0)
    place("SM_Walkway_Bridge", (0, 14.5, 0)); place("SM_Dock_Platform", (0, 22.5, 0), 0); place("SM_FloatingIsland_Small", (0, 22.5, -0.05))
    place("SM_Balcony_Observation", (0, -9.6, 0), 0)
    place("SM_BioPlant_Tree", (4.0, -4.0, 0.38)); place("SM_BioPlant_Fern", (4.6, 3.3, 0.38)); place("SM_Pot_Stone", (8.2, 0, 0))
    place("SM_Telescope", (2.5, -14.0, 0)); place("SM_InfoLectern", (-2.4, -14.5, 0)); place("SM_HangingLamp", (6.0, 0, 7.5)); place("SM_LampPost", (3.6, 25.5, 0))
    cam_loc, look = Vector((0, 31, 1.7)), Vector((0, 0, 3.5)); lens = 18
    if len(argv) > 2 and argv[2] == "inside": cam_loc, look, lens = Vector((5.5, 7.5, 1.7)), Vector((0, -2, 2.8)), 16
    if len(argv) > 2 and argv[2] == "top": cam_loc, look, lens = Vector((18, 30, 26)), Vector((0, 4, 0)), 20
cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam)
cam.location = cam_loc; cam.rotation_euler = (look - cam_loc).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = lens
sc.camera = cam
sc.render.engine = 'BLENDER_WORKBENCH'
sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'; sc.display.shading.show_cavity = True
sc.display.shading.show_xray = False
sc.render.resolution_x = 1280; sc.render.resolution_y = 720; sc.render.filepath = out
bpy.ops.render.render(write_still=True)
