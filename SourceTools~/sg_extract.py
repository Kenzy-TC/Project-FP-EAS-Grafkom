import json, os, sys, glob, re
root = sys.argv[1]; out = sys.argv[2]
want = ["FresnelEffectNode","FresnelNode","LerpNode","NormalStrengthNode","TilingAndOffsetNode","SampleTexture2DNode","PositionNode",
        "VertexColorNode","SplitNode","CombineNode","RemapNode","NoiseNode","TimeNode","ClampNode","TriplanarNode","MultiplyNode","AddNode",
        "SubtractNode","PropertyNode","Vector1Node","NormalVectorNode","SaturateNode","PowerNode","SmoothstepNode","AbsoluteNode","ScreenPositionNode"]
def parse(path):
    txt = open(path, encoding="utf-8").read()
    objs = []; dec = json.JSONDecoder(); i = 0
    while i < len(txt):
        while i < len(txt) and txt[i] in " \r\n\t": i += 1
        if i >= len(txt): break
        o, j = dec.raw_decode(txt, i); objs.append(o); i = j
    return objs
found = {}; props = {}; targets = {}; graph = None
files = glob.glob(os.path.join(root, "**", "*.shadergraph"), recursive=True)
for f in files:
    try: objs = parse(f)
    except Exception as e: continue
    byid = {o.get("m_ObjectId"): o for o in objs}
    for o in objs:
        t = o.get("m_Type", "").split(".")[-1]
        if t in want and t not in found:
            found[t] = {"file": os.path.basename(f), "node": o, "slots": [byid.get(s["m_Id"]) for s in o.get("m_Slots", [])]}
        if t.endswith("ShaderProperty"):
            key = t + ("_hdr" if o.get("m_ColorMode") == 1 else "") + ("_ovr" if o.get("overrideHLSLDeclaration") else "") + ("_hidden" if not o.get("m_GeneratePropertyBlock", True) else "")
            props.setdefault(key, o)
        if t in ("UniversalTarget","UniversalLitSubTarget","UniversalUnlitSubTarget"): targets.setdefault(t, o)
        if t == "GraphData" and graph is None: graph = o
        if t == "BlockNode":
            d = o.get("m_SerializedDescriptor")
            if d and ("BLK:" + d) not in found: found["BLK:" + d] = {"file": os.path.basename(f), "node": o, "slots": [byid.get(s["m_Id"]) for s in o.get("m_Slots", [])]}
json.dump({"nodes": found, "props": props, "targets": targets, "graph": graph}, open(out, "w"), indent=1)
print("files", len(files)); print("found", sorted(found)); print("props", sorted(props)); print("missing", [w for w in want if w not in found])
