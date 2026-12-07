"""Generates the Shader Graph assets of Skyward Botanical Observatory (Unity 6 / SG multi-JSON format).
Node + slot layouts are cloned from Unity's own .shadergraph files (sgref/ref.json, made by sg_extract.py),
so every node is serialized exactly like the Shader Graph editor would write it.
Run: python -I make_shadergraphs.py <ref.json> <out_dir>
  SG_ObservatoryGlass  - Lit, Transparent/Alpha, both faces, depth write off, no shadow casting (Langkah 2, bagian 2)
  SG_FoliageWindGlow   - Lit, opaque, both faces, vertex wind (vertex colour R mask) + fresnel glow (bagian 3)
  SG_TriplanarMossRock - Lit, triplanar rock + moss on top faces, wetter with the global _RainAmount (pulau melayang)
"""
import copy, json, os, sys, uuid

REF = json.load(open(sys.argv[1], encoding="utf-8"))
OUT = sys.argv[2]; os.makedirs(OUT, exist_ok=True)
def oid(): return uuid.uuid4().hex

class Graph:
    def __init__(self, name):
        self.name = name; self.props = []; self.nodes = []; self.slots = []; self.edges = []
        self.vblocks = []; self.fblocks = []; self.extra = []; self.targets = []

    # -------------------------------------------------------------- properties
    def _prop(self, key, name, ref, value, exposed=True, global_decl=False):
        p = copy.deepcopy(REF["props"][key])
        p["m_ObjectId"] = oid(); p["m_Guid"] = {"m_GuidSerialized": str(uuid.uuid4())}
        p["m_Name"] = name; p["m_RefNameGeneratedByDisplayName"] = name
        p["m_DefaultReferenceName"] = "_" + name.replace(" ", "_"); p["m_OverrideReferenceName"] = ref
        p["m_GeneratePropertyBlock"] = exposed
        p["overrideHLSLDeclaration"] = global_decl
        p["hlslDeclarationOverride"] = 1 if global_decl else 0          # 1 = Global (Shader.SetGlobalFloat)
        p["m_Value"] = value
        self.props.append(p); return p

    def color(self, name, ref, rgba, hdr=False, main=False):
        p = self._prop("ColorShaderProperty_hdr" if hdr else "ColorShaderProperty", name, ref,
                       {"r": rgba[0], "g": rgba[1], "b": rgba[2], "a": rgba[3]})
        p["m_ColorMode"] = 1 if hdr else 0; p["isMainColor"] = main
        return p

    def float(self, name, ref, v, rng=None, exposed=True, global_decl=False):
        p = self._prop("Vector1ShaderProperty", name, ref, v, exposed, global_decl)
        p["m_FloatType"] = 1 if rng else 0
        p["m_RangeValues"] = {"x": rng[0] if rng else 0.0, "y": rng[1] if rng else 1.0}
        return p

    def vec2(self, name, ref, x, y):
        return self._prop("Vector2ShaderProperty", name, ref, {"x": x, "y": y, "z": 0.0, "w": 0.0})

    def tex(self, name, ref, normal=False, main=False):
        p = self._prop("Texture2DShaderProperty", name, ref, {"m_SerializedTexture": "{\"texture\":{\"instanceID\":0}}", "m_Guid": ""})
        p["m_DefaultType"] = 3 if normal else 0; p["isMainTexture"] = main
        return p

    # -------------------------------------------------------------- nodes
    def add(self, ntype, x, y, values=None, extra=None):
        e = REF["nodes"][ntype]
        n = copy.deepcopy(e["node"]); n["m_ObjectId"] = oid()
        n["m_DrawState"]["m_Position"].update({"x": float(x), "y": float(y)})
        n["m_Group"] = {"m_Id": ""}
        sl = []
        for s in e["slots"]:
            s = copy.deepcopy(s); s["m_ObjectId"] = oid()
            if values and s["m_Id"] in values:
                v = values[s["m_Id"]]
                if s["m_Type"].endswith("DynamicValueMaterialSlot"):
                    v = {f"e{r}{c}": float(v) for r in range(4) for c in range(4)}
                elif isinstance(v, (int, float)) and isinstance(s.get("m_Value"), dict):
                    v = {k: float(v) for k in s["m_Value"]}
                elif isinstance(v, (tuple, list)):
                    v = dict(zip(["x", "y", "z", "w"], [float(a) for a in v]))
                s["m_Value"] = v
                if "m_DefaultValue" in s: s["m_DefaultValue"] = copy.deepcopy(v)
            if s["m_Type"].endswith("Texture2DInputMaterialSlot"):
                s["m_Texture"] = {"m_SerializedTexture": "{\"texture\":{\"instanceID\":0}}", "m_Guid": ""}
            sl.append(s)
        n["m_Slots"] = [{"m_Id": s["m_ObjectId"]} for s in sl]
        if extra: n.update(extra)
        self.nodes.append(n); self.slots += sl
        return n

    def prop(self, p, x, y):
        t = p["m_Type"].split(".")[-1]
        slot_type = {"ColorShaderProperty": "Vector4MaterialSlot", "Vector1ShaderProperty": "Vector1MaterialSlot",
                     "Vector2ShaderProperty": "Vector2MaterialSlot", "Texture2DShaderProperty": "Texture2DMaterialSlot"}[t]
        s = {"m_SGVersion": 0, "m_Type": "UnityEditor.ShaderGraph." + slot_type, "m_ObjectId": oid(), "m_Id": 0,
             "m_DisplayName": p["m_Name"], "m_SlotType": 1, "m_Hidden": False, "m_ShaderOutputName": "Out",
             "m_StageCapability": 3, "m_Labels": []}
        if slot_type == "Texture2DMaterialSlot": s["m_BareResource"] = False
        else:
            z = {"Vector4MaterialSlot": {"x": 0.0, "y": 0.0, "z": 0.0, "w": 0.0}, "Vector1MaterialSlot": 0.0,
                 "Vector2MaterialSlot": {"x": 0.0, "y": 0.0}}[slot_type]
            s["m_Value"] = copy.deepcopy(z); s["m_DefaultValue"] = copy.deepcopy(z)
        n = copy.deepcopy(REF["nodes"]["PropertyNode"]["node"]); n["m_ObjectId"] = oid()
        n["m_DrawState"]["m_Position"].update({"x": float(x), "y": float(y)}); n["m_Group"] = {"m_Id": ""}
        n["m_Slots"] = [{"m_Id": s["m_ObjectId"]}]; n["m_Property"] = {"m_Id": p["m_ObjectId"]}
        self.nodes.append(n); self.slots.append(s)
        return n

    def const(self, v, x, y):
        return self.add("Vector1Node", x, y, {1: float(v)}, {"m_Value": float(v)})

    def link(self, a, sa, b, sb):
        self.edges.append({"m_OutputSlot": {"m_Node": {"m_Id": a["m_ObjectId"]}, "m_SlotId": sa},
                           "m_InputSlot": {"m_Node": {"m_Id": b["m_ObjectId"]}, "m_SlotId": sb}})

    def block(self, desc):
        e = REF["nodes"]["BLK:" + desc]
        n = copy.deepcopy(e["node"]); n["m_ObjectId"] = oid(); n["m_Group"] = {"m_Id": ""}
        sl = []
        for s in e["slots"]:
            s = copy.deepcopy(s); s["m_ObjectId"] = oid(); sl.append(s)
        n["m_Slots"] = [{"m_Id": s["m_ObjectId"]} for s in sl]
        self.nodes.append(n); self.slots += sl
        (self.vblocks if desc.startswith("Vertex") else self.fblocks).append(n)
        return n

    def lit_blocks(self, alpha=False, clip=False):
        b = {}
        for d in ("VertexDescription.Position", "VertexDescription.Normal", "VertexDescription.Tangent"):
            b[d.split(".")[1]] = self.block(d)
        for d in ("BaseColor", "NormalTS", "Metallic", "Smoothness", "Emission", "Occlusion"):
            b[d] = self.block("SurfaceDescription." + d)
        if alpha or clip: b["Alpha"] = self.block("SurfaceDescription.Alpha")
        if clip: b["AlphaClipThreshold"] = self.block("SurfaceDescription.AlphaClipThreshold")
        return b

    def target(self, transparent=False, both_faces=False, zwrite_off=False, shadows=True, clip=False):
        sub = copy.deepcopy(REF["targets"]["UniversalLitSubTarget"]); sub["m_ObjectId"] = oid()
        sub["m_WorkflowMode"] = 1                                     # Metallic
        t = copy.deepcopy(REF["targets"]["UniversalTarget"]); t["m_ObjectId"] = oid()
        t["m_ActiveSubTarget"] = {"m_Id": sub["m_ObjectId"]}
        t["m_SurfaceType"] = 1 if transparent else 0                  # Transparent / Opaque
        t["m_AlphaMode"] = 0                                          # Alpha blending
        t["m_RenderFace"] = 0 if both_faces else 2                    # Both / Front
        t["m_ZWriteControl"] = 2 if zwrite_off else 0                 # ForceDisabled / Auto
        t["m_CastShadows"] = shadows; t["m_AlphaClip"] = clip
        self.extra += [t, sub]; self.targets.append(t)

    def write(self):
        cat = {"m_SGVersion": 0, "m_Type": "UnityEditor.ShaderGraph.CategoryData", "m_ObjectId": oid(),
               "m_Name": "", "m_ChildObjectList": [{"m_Id": p["m_ObjectId"]} for p in self.props]}
        g = copy.deepcopy(REF["graph"])
        g.update({"m_ObjectId": oid(), "m_Properties": [{"m_Id": p["m_ObjectId"]} for p in self.props],
                  "m_Keywords": [], "m_Dropdowns": [], "m_CategoryData": [{"m_Id": cat["m_ObjectId"]}],
                  "m_Nodes": [{"m_Id": n["m_ObjectId"]} for n in self.nodes], "m_GroupDatas": [], "m_StickyNoteDatas": [],
                  "m_Edges": self.edges, "m_Path": "Shader Graphs",
                  "m_VertexContext": {"m_Position": {"x": 600.0, "y": -400.0}, "m_Blocks": [{"m_Id": n["m_ObjectId"]} for n in self.vblocks]},
                  "m_FragmentContext": {"m_Position": {"x": 600.0, "y": 0.0}, "m_Blocks": [{"m_Id": n["m_ObjectId"]} for n in self.fblocks]},
                  "m_OutputNode": {"m_Id": ""}, "m_SubDatas": [], "m_ActiveTargets": [{"m_Id": t["m_ObjectId"]} for t in self.targets]})
        g["m_PreviewData"] = {"serializedMesh": {"m_SerializedMesh": "{\"mesh\":{\"instanceID\":0}}", "m_Guid": ""}, "preventRotation": False}
        objs = [g, cat] + self.props + self.nodes + self.slots + self.extra
        path = os.path.join(OUT, self.name + ".shadergraph")
        with open(path, "w", encoding="utf-8", newline="\n") as f:
            f.write("\n\n".join(json.dumps(o, indent=4) for o in objs))
        print("wrote", path, len(self.nodes), "nodes,", len(self.edges), "edges")

def sample(g, x, y, normal=False):
    return g.add("SampleTexture2DNode", x, y, extra={"m_TextureType": 1 if normal else 0})

# ===================================================================== SG_ObservatoryGlass
g = Graph("SG_ObservatoryGlass")
pTint = g.color("Base Tint", "_BaseTint", (0.75, 0.90, 0.95, 0.15))
pEdge = g.color("Edge Color", "_EdgeColor", (0.85, 0.96, 1.0, 0.65))
pFP = g.float("Fresnel Power", "_FresnelPower", 3.5)
pSm = g.float("Smoothness", "_Smoothness", 0.92, (0.0, 1.0))
pFN = g.tex("Frost Normal Map", "_FrostNormalMap", normal=True)
pFT = g.vec2("Frost Tiling", "_FrostTiling", 4.0, 4.0)
pRain = g.float("Rain Amount", "_RainAmount", 0.2, (0.0, 1.0), exposed=False, global_decl=True)
B = g.lit_blocks(alpha=True)
g.target(transparent=True, both_faces=True, zwrite_off=True, shadows=False)
# 1. fresnel -> Lerp_Color (RGB) and Lerp_Alpha (A)
nFP = g.prop(pFP, -1300, -300)
nFr = g.add("FresnelNode", -1100, -300, {2: 3.5}); g.link(nFP, 0, nFr, 2)
nTint = g.prop(pTint, -1100, -520); nEdge = g.prop(pEdge, -1100, -440)
nLc = g.add("LerpNode", -800, -500); g.link(nTint, 0, nLc, 0); g.link(nEdge, 0, nLc, 1); g.link(nFr, 3, nLc, 2)
g.link(nLc, 3, B["BaseColor"], 0)
nSpT = g.add("SplitNode", -900, -200); g.link(nTint, 0, nSpT, 0)
nSpE = g.add("SplitNode", -900, -100); g.link(nEdge, 0, nSpE, 0)
nLa = g.add("LerpNode", -650, -180); g.link(nSpT, 4, nLa, 0); g.link(nSpE, 4, nLa, 1); g.link(nFr, 3, nLa, 2)
# 2. frost normal: Tiling&Offset -> Sample (Normal) -> Normal Strength (_RainAmount) -> NormalTS
nFT = g.prop(pFT, -1300, 80)
nTO = g.add("TilingAndOffsetNode", -1100, 60); g.link(nFT, 0, nTO, 1)
nFN = g.prop(pFN, -1100, 200)
nS = sample(g, -880, 60, normal=True); g.link(nFN, 0, nS, 1); g.link(nTO, 3, nS, 2)
nRain = g.prop(pRain, -880, 320)
nNS = g.add("NormalStrengthNode", -600, 80); g.link(nS, 0, nNS, 0); g.link(nRain, 0, nNS, 1)
g.link(nNS, 2, B["NormalTS"], 0)
# 3. alpha = clamp(Lerp_Alpha + rain * 0.35, 0.05, 0.95); smoothness = _Smoothness - rain * 0.45
nM035 = g.add("MultiplyNode", -600, 300, {1: 0.35}); g.link(nRain, 0, nM035, 0)
nAdd = g.add("AddNode", -420, 220); g.link(nLa, 3, nAdd, 0); g.link(nM035, 2, nAdd, 1)
nCl = g.add("ClampNode", -250, 220, {1: 0.05, 2: 0.95}); g.link(nAdd, 2, nCl, 0)
g.link(nCl, 3, B["Alpha"], 0)
nSmP = g.prop(pSm, -600, 420)
nM045 = g.add("MultiplyNode", -600, 520, {1: 0.45}); g.link(nRain, 0, nM045, 0)
nSub = g.add("SubtractNode", -400, 440); g.link(nSmP, 0, nSub, 0); g.link(nM045, 2, nSub, 1)
g.link(nSub, 2, B["Smoothness"], 0)
# 4. constant metallic
nMet = g.const(0.05, -250, 380); g.link(nMet, 0, B["Metallic"], 0)
g.write()

# ===================================================================== SG_FoliageWindGlow
g = Graph("SG_FoliageWindGlow")
pBase = g.tex("Base Albedo", "_BaseMap", main=True)
pCol = g.color("Base Color", "_BaseColor", (0.25, 0.65, 0.55, 1.0), main=True)
pWS = g.float("Wind Speed", "_WindSpeed", 1.5)
pWSc = g.float("Wind Scale", "_WindScale", 2.0)
pWSt = g.float("Wind Strength", "_WindStrength", 0.08, exposed=False, global_decl=True)
pGC = g.color("Glow Color", "_GlowColor", (0.0, 5.66, 5.19, 1.0), hdr=True)       # #00FFE5, intensity 2.5
pGI = g.float("Glow Intensity", "_GlowIntensity", 1.5)
pGF = g.float("Glow Fresnel Power", "_GlowFresnelPower", 2.5)
B = g.lit_blocks()
g.target(both_faces=True)
# A. vertex stage
nPW = g.add("PositionNode", -1900, -900, extra={"m_Space": 2})                   # World
nSpP = g.add("SplitNode", -1700, -900); g.link(nPW, 0, nSpP, 0)
nRB = g.add("CombineNode", -1500, -900); g.link(nSpP, 1, nRB, 0); g.link(nSpP, 3, nRB, 1)
nTime = g.add("TimeNode", -1700, -700)
nWS = g.prop(pWS, -1700, -580)
nTm = g.add("MultiplyNode", -1500, -700); g.link(nTime, 0, nTm, 0); g.link(nWS, 0, nTm, 1)
nWSc = g.prop(pWSc, -1500, -580)
nTO = g.add("TilingAndOffsetNode", -1300, -800); g.link(nRB, 6, nTO, 0); g.link(nWSc, 0, nTO, 1); g.link(nTm, 2, nTO, 2)
nNo = g.add("NoiseNode", -1100, -800, {1: 3.0}); g.link(nTO, 3, nNo, 0)
nRm = g.add("RemapNode", -900, -800, {1: (0.0, 1.0), 2: (-1.0, 1.0)}); g.link(nNo, 2, nRm, 0)
nVC = g.add("VertexColorNode", -1100, -560)
nSpV = g.add("SplitNode", -900, -560); g.link(nVC, 0, nSpV, 0)
nWSt = g.prop(pWSt, -900, -440)
nM1 = g.add("MultiplyNode", -700, -700); g.link(nRm, 3, nM1, 0); g.link(nSpV, 1, nM1, 1)
nAmp = g.add("MultiplyNode", -550, -650); g.link(nM1, 2, nAmp, 0); g.link(nWSt, 0, nAmp, 1)     # Mask_Amp
nHalf = g.add("MultiplyNode", -550, -520, {1: 0.5}); g.link(nAmp, 2, nHalf, 0)
nCo = g.add("CombineNode", -380, -650); g.link(nAmp, 2, nCo, 0); g.link(nHalf, 2, nCo, 2)
nPO = g.add("PositionNode", -380, -800, extra={"m_Space": 0})                    # Object
nAddP = g.add("AddNode", -180, -700); g.link(nPO, 0, nAddP, 0); g.link(nCo, 5, nAddP, 1)
g.link(nAddP, 2, B["Position"], 0)
# B. fragment stage
nB = g.prop(pBase, -900, -150)
nS = sample(g, -700, -200); g.link(nB, 0, nS, 1)
nC = g.prop(pCol, -700, 20)
nBC = g.add("MultiplyNode", -450, -150); g.link(nS, 0, nBC, 0); g.link(nC, 0, nBC, 1)
g.link(nBC, 2, B["BaseColor"], 0)
nGF = g.prop(pGF, -1100, 200)
nFr = g.add("FresnelNode", -900, 200, {2: 2.5}); g.link(nGF, 0, nFr, 2)
nT2 = g.add("TimeNode", -1100, 380)
nRm2 = g.add("RemapNode", -900, 400, {1: (-1.0, 1.0), 2: (0.7, 1.2)}); g.link(nT2, 1, nRm2, 0)
nE1 = g.add("MultiplyNode", -700, 260); g.link(nFr, 3, nE1, 0); g.link(nRm2, 3, nE1, 1)
nGI = g.prop(pGI, -700, 400)
nE2 = g.add("MultiplyNode", -520, 300); g.link(nE1, 2, nE2, 0); g.link(nGI, 0, nE2, 1)
nGC = g.prop(pGC, -520, 440)
nE3 = g.add("MultiplyNode", -340, 320); g.link(nE2, 2, nE3, 0); g.link(nGC, 0, nE3, 1)
g.link(nE3, 2, B["Emission"], 0)
g.link(g.const(0.0, -200, 120), 0, B["Metallic"], 0)
g.link(g.const(0.35, -200, 200), 0, B["Smoothness"], 0)
g.write()

# ===================================================================== SG_TriplanarMossRock (extra 3rd graph)
g = Graph("SG_TriplanarMossRock")
pRock = g.tex("Rock Albedo", "_RockMap", main=True)
pRockN = g.tex("Rock Normal", "_RockNormal", normal=True)
pMoss = g.tex("Moss Albedo", "_MossMap")
pTile = g.float("Tile", "_Tile", 0.25)
pMA = g.float("Moss Amount", "_MossAmount", 0.55, (0.0, 1.0))
pMS = g.float("Moss Sharpness", "_MossSharpness", 6.0)
pMC = g.color("Moss Tint", "_MossTint", (0.75, 0.95, 0.8, 1.0))
pSm = g.float("Smoothness", "_Smoothness", 0.18, (0.0, 1.0))
pRain = g.float("Rain Amount", "_RainAmount", 0.2, (0.0, 1.0), exposed=False, global_decl=True)
B = g.lit_blocks()
g.target()
nTile = g.prop(pTile, -1500, 0)
nR = g.prop(pRock, -1500, -300); nTR = g.add("TriplanarNode", -1250, -300); g.link(nR, 0, nTR, 1); g.link(nTile, 0, nTR, 5)
nRN = g.prop(pRockN, -1500, 300)
nTN = g.add("TriplanarNode", -1250, 300, extra={"m_TextureType": 1, "m_NormalOutputSpace": 3})
g.link(nRN, 0, nTN, 1); g.link(nTile, 0, nTN, 5); g.link(nTN, 0, B["NormalTS"], 0)
nM = g.prop(pMoss, -1500, -100); nTM = g.add("TriplanarNode", -1250, -100); g.link(nM, 0, nTM, 1); g.link(nTile, 0, nTM, 5)
nMC = g.prop(pMC, -1250, 80)
nMoss = g.add("MultiplyNode", -1000, -80); g.link(nTM, 0, nMoss, 0); g.link(nMC, 0, nMoss, 1)
# moss mask = saturate((N.y - (1 - MossAmount)) * Sharpness)
nN = g.add("NormalVectorNode", -1500, 520, extra={"m_Space": 2})
nSpN = g.add("SplitNode", -1300, 520); g.link(nN, 0, nSpN, 0)
nMA = g.prop(pMA, -1300, 680)
nOm = g.add("SubtractNode", -1100, 680, {0: 1.0}); g.link(nMA, 0, nOm, 1)
nD = g.add("SubtractNode", -950, 560); g.link(nSpN, 2, nD, 0); g.link(nOm, 2, nD, 1)
nMS = g.prop(pMS, -950, 700)
nMm = g.add("MultiplyNode", -780, 600); g.link(nD, 2, nMm, 0); g.link(nMS, 0, nMm, 1)
nSat = g.add("SaturateNode", -620, 600); g.link(nMm, 2, nSat, 0)
nL = g.add("LerpNode", -700, -200); g.link(nTR, 0, nL, 0); g.link(nMoss, 2, nL, 1); g.link(nSat, 1, nL, 2)
# rain: darker albedo, smoother surface
nRain = g.prop(pRain, -700, 200)
nWet = g.add("MultiplyNode", -520, 220, {1: 0.35}); g.link(nRain, 0, nWet, 0)
nDark = g.add("SubtractNode", -380, 220, {0: 1.0}); g.link(nWet, 2, nDark, 1)
nBC = g.add("MultiplyNode", -250, -150); g.link(nL, 3, nBC, 0); g.link(nDark, 2, nBC, 1)
g.link(nBC, 2, B["BaseColor"], 0)
nSmP = g.prop(pSm, -520, 380)
nWs = g.add("MultiplyNode", -520, 480, {1: 0.5}); g.link(nRain, 0, nWs, 0)
nSmA = g.add("AddNode", -300, 420); g.link(nSmP, 0, nSmA, 0); g.link(nWs, 2, nSmA, 1)
g.link(nSmA, 2, B["Smoothness"], 0)
g.link(g.const(0.0, -250, 320), 0, B["Metallic"], 0)
g.write()
