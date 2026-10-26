"""Mini DSL: describe a Shader Graph once, evaluate it in numpy (preview) and emit a .shadergraph file.
Node math mirrors the HLSL that Shader Graph 17.3 generates (see package sources)."""
import numpy as np, uuid, json, math

IN, OUT = 0, 1
F32 = np.float32

def oid():
    return uuid.uuid4().hex

# ---------------------------------------------------------------- slot classes
SLOT_TYPES = {
    "V1": "UnityEditor.ShaderGraph.Vector1MaterialSlot",
    "V2": "UnityEditor.ShaderGraph.Vector2MaterialSlot",
    "V3": "UnityEditor.ShaderGraph.Vector3MaterialSlot",
    "V4": "UnityEditor.ShaderGraph.Vector4MaterialSlot",
    "DV": "UnityEditor.ShaderGraph.DynamicVectorMaterialSlot",
    "DVal": "UnityEditor.ShaderGraph.DynamicValueMaterialSlot",
    "UV": "UnityEditor.ShaderGraph.UVMaterialSlot",
    "RGB": "UnityEditor.ShaderGraph.ColorRGBMaterialSlot",
    "POS": "UnityEditor.ShaderGraph.PositionMaterialSlot",
    "NRM": "UnityEditor.ShaderGraph.NormalMaterialSlot",
    "TAN": "UnityEditor.ShaderGraph.TangentMaterialSlot",
    "TEX_IN": "UnityEditor.ShaderGraph.Texture2DInputMaterialSlot",
    "TEX_OUT": "UnityEditor.ShaderGraph.Texture2DMaterialSlot",
    "SAMPLER": "UnityEditor.ShaderGraph.SamplerStateMaterialSlot",
}
FIXED_DIM = {"V1": 1, "V2": 2, "V3": 3, "V4": 4, "UV": 2, "RGB": 3, "POS": 3, "NRM": 3, "TAN": 3}

def S(sid, disp, cls, d, default=0.0, out_name=None):
    return dict(id=sid, disp=disp, name=out_name or disp, cls=cls, dir=d, default=default)

# ---------------------------------------------------------------- node specs
# every spec: type, name, slots (in order of AddSlot), optional fields, optional version
SG = "UnityEditor.ShaderGraph."
NODES = {
    "UV":       dict(type=SG+"UVNode", name="UV", slots=[S(0,"Out","V4",OUT,(0,0,0,0))], fields={"m_OutputChannel": 0}),
    "Time":     dict(type=SG+"TimeNode", name="Time", slots=[S(0,"Time","V1",OUT),S(1,"Sine Time","V1",OUT),S(2,"Cosine Time","V1",OUT),S(3,"Delta Time","V1",OUT),S(4,"Smooth Delta","V1",OUT)]),
    "Float":    dict(type=SG+"Vector1Node", name="Float", slots=[S(1,"X","V1",IN),S(0,"Out","V1",OUT)]),
    "Vector2":  dict(type=SG+"Vector2Node", name="Vector 2", slots=[S(1,"X","V1",IN),S(2,"Y","V1",IN),S(0,"Out","V2",OUT,(0,0))]),
    "Vector3":  dict(type=SG+"Vector3Node", name="Vector 3", slots=[S(1,"X","V1",IN),S(2,"Y","V1",IN),S(3,"Z","V1",IN),S(0,"Out","V3",OUT,(0,0,0))]),
    "Color":    dict(type=SG+"ColorNode", name="Color", slots=[S(0,"Out","V4",OUT,(0,0,0,0))]),
    "Property": dict(type=SG+"PropertyNode", name="Property", slots=[]),  # slot built from property
    "Rotate":   dict(type=SG+"RotateNode", name="Rotate", slots=[S(0,"UV","UV",IN,(0,0)),S(1,"Center","V2",IN,(0.5,0.5)),S(2,"Rotation","V1",IN,0.0),S(3,"Out","V2",OUT,(0,0))], fields={"m_Unit": 1}),
    "TilingAndOffset": dict(type=SG+"TilingAndOffsetNode", name="Tiling And Offset", slots=[S(0,"UV","UV",IN,(0,0)),S(1,"Tiling","V2",IN,(1,1)),S(2,"Offset","V2",IN,(0,0)),S(3,"Out","V2",OUT,(0,0))]),
    "GradientNoise": dict(type=SG+"GradientNoiseNode", name="Gradient Noise", slots=[S(0,"UV","UV",IN,(0,0)),S(1,"Scale","V1",IN,10.0),S(2,"Out","V1",OUT)], fields={"m_HashType": 0}, version=1),
    "Add":      dict(type=SG+"AddNode", name="Add", slots=[S(0,"A","DV",IN,(0,0,0,0)),S(1,"B","DV",IN,(0,0,0,0)),S(2,"Out","DV",OUT,(0,0,0,0))]),
    "Subtract": dict(type=SG+"SubtractNode", name="Subtract", slots=[S(0,"A","DV",IN,(1,1,1,1)),S(1,"B","DV",IN,(1,1,1,1)),S(2,"Out","DV",OUT,(0,0,0,0))]),
    "Multiply": dict(type=SG+"MultiplyNode", name="Multiply", slots=[S(0,"A","DVal",IN,0.0),S(1,"B","DVal",IN,2.0),S(2,"Out","DVal",OUT,0.0)]),
    "Divide":   dict(type=SG+"DivideNode", name="Divide", slots=[S(0,"A","DV",IN,(0,0,0,0)),S(1,"B","DV",IN,(2,2,2,2)),S(2,"Out","DV",OUT,(0,0,0,0))]),
    "Lerp":     dict(type=SG+"LerpNode", name="Lerp", slots=[S(0,"A","DV",IN,(0,0,0,0)),S(1,"B","DV",IN,(1,1,1,1)),S(2,"T","DV",IN,(0,0,0,0)),S(3,"Out","DV",OUT,(0,0,0,0))]),
    "Smoothstep": dict(type=SG+"SmoothstepNode", name="Smoothstep", slots=[S(0,"Edge1","DV",IN,(0,0,0,0)),S(1,"Edge2","DV",IN,(1,1,1,1)),S(2,"In","DV",IN,(0,0,0,0)),S(3,"Out","DV",OUT,(0,0,0,0))]),
    "Step":     dict(type=SG+"StepNode", name="Step", slots=[S(0,"Edge","DV",IN,(1,1,1,1)),S(1,"In","DV",IN,(0,0,0,0)),S(2,"Out","DV",OUT,(0,0,0,0))]),
    "Fraction": dict(type=SG+"FractionNode", name="Fraction", slots=[S(0,"In","DV",IN,(0,0,0,0)),S(1,"Out","DV",OUT,(0,0,0,0))]),
    "Posterize": dict(type=SG+"PosterizeNode", name="Posterize", slots=[S(0,"In","DV",IN,(0,0,0,0)),S(1,"Steps","DV",IN,(4,4,4,4)),S(2,"Out","DV",OUT,(0,0,0,0))]),
    "Saturate": dict(type=SG+"SaturateNode", name="Saturate", slots=[S(0,"In","DV",IN,(0,0,0,0)),S(1,"Out","DV",OUT,(0,0,0,0))]),
    "OneMinus": dict(type=SG+"OneMinusNode", name="One Minus", slots=[S(0,"In","DV",IN,(1,1,1,1)),S(1,"Out","DV",OUT,(0,0,0,0))]),
    "Absolute": dict(type=SG+"AbsoluteNode", name="Absolute", slots=[S(0,"In","DV",IN,(0,0,0,0)),S(1,"Out","DV",OUT,(0,0,0,0))]),
    "Negate":   dict(type=SG+"NegateNode", name="Negate", slots=[S(0,"In","DV",IN,(0,0,0,0)),S(1,"Out","DV",OUT,(0,0,0,0))]),
    "Floor":    dict(type=SG+"FloorNode", name="Floor", slots=[S(0,"In","DV",IN,(0,0,0,0)),S(1,"Out","DV",OUT,(0,0,0,0))]),
    "SquareRoot": dict(type=SG+"SquareRootNode", name="Square Root", slots=[S(0,"In","DV",IN,(0,0,0,0)),S(1,"Out","DV",OUT,(0,0,0,0))]),
    "Sine":     dict(type=SG+"SineNode", name="Sine", slots=[S(0,"In","DV",IN,(0,0,0,0)),S(1,"Out","DV",OUT,(0,0,0,0))]),
    "Power":    dict(type=SG+"PowerNode", name="Power", slots=[S(0,"A","DV",IN,(0,0,0,0)),S(1,"B","DV",IN,(2,2,2,2)),S(2,"Out","DV",OUT,(0,0,0,0))]),
    "Maximum":  dict(type=SG+"MaximumNode", name="Maximum", slots=[S(0,"A","DV",IN,(0,0,0,0)),S(1,"B","DV",IN,(0,0,0,0)),S(2,"Out","DV",OUT,(0,0,0,0))]),
    "Minimum":  dict(type=SG+"MinimumNode", name="Minimum", slots=[S(0,"A","DV",IN,(0,0,0,0)),S(1,"B","DV",IN,(1,1,1,1)),S(2,"Out","DV",OUT,(0,0,0,0))]),
    "Clamp":    dict(type=SG+"ClampNode", name="Clamp", slots=[S(0,"In","DV",IN,(0,0,0,0)),S(1,"Min","DV",IN,(0,0,0,0)),S(2,"Max","DV",IN,(1,1,1,1)),S(3,"Out","DV",OUT,(0,0,0,0))]),
    "Remap":    dict(type=SG+"RemapNode", name="Remap", slots=[S(0,"In","DV",IN,(-1,-1,-1,-1)),S(1,"InMinMax","V2",IN,(-1,1)),S(2,"OutMinMax","V2",IN,(0,1)),S(3,"Out","DV",OUT,(0,0,0,0))]),
    "Length":   dict(type=SG+"LengthNode", name="Length", slots=[S(0,"In","DV",IN,(0,0,0,0)),S(1,"Out","V1",OUT)]),
    "Normalize": dict(type=SG+"NormalizeNode", name="Normalize", slots=[S(0,"In","DV",IN,(0,0,0,0)),S(1,"Out","DV",OUT,(0,0,0,0))]),
    "Distance": dict(type=SG+"DistanceNode", name="Distance", slots=[S(0,"A","DV",IN,(0,0,0,0)),S(1,"B","DV",IN,(0,0,0,0)),S(2,"Out","V1",OUT)]),
    "Split":    dict(type=SG+"SplitNode", name="Split", slots=[S(0,"In","DV",IN,(0,0,0,0)),S(1,"R","V1",OUT),S(2,"G","V1",OUT),S(3,"B","V1",OUT),S(4,"A","V1",OUT)]),
    "Combine":  dict(type=SG+"CombineNode", name="Combine", slots=[S(0,"R","V1",IN),S(1,"G","V1",IN),S(2,"B","V1",IN),S(3,"A","V1",IN),S(4,"RGBA","V4",OUT,(0,0,0,0)),S(5,"RGB","V3",OUT,(0,0,0)),S(6,"RG","V2",OUT,(0,0))]),
    "RandomRange": dict(type=SG+"RandomRangeNode", name="Random Range", slots=[S(0,"Seed","V2",IN,(0,0)),S(1,"Min","V1",IN,0.0),S(2,"Max","V1",IN,1.0),S(3,"Out","V1",OUT)]),
    "SampleTexture2D": dict(type=SG+"SampleTexture2DNode", name="Sample Texture 2D", slots=[
        dict(id=0, disp="RGBA", name="RGBA", cls="V4", dir=OUT, default=(0, 0, 0, 0), stage=2, labels=[]),
        dict(id=4, disp="R", name="R", cls="V1", dir=OUT, default=0.0, stage=2, labels=[]),
        dict(id=5, disp="G", name="G", cls="V1", dir=OUT, default=0.0, stage=2, labels=[]),
        dict(id=6, disp="B", name="B", cls="V1", dir=OUT, default=0.0, stage=2, labels=[]),
        dict(id=7, disp="A", name="A", cls="V1", dir=OUT, default=0.0, stage=2, labels=[]),
        dict(id=1, disp="Texture", name="Texture", cls="TEX_IN", dir=IN, default=None),
        dict(id=2, disp="UV", name="UV", cls="UV", dir=IN, default=(0, 0), labels=[]),
        dict(id=3, disp="Sampler", name="Sampler", cls="SAMPLER", dir=IN, default=None)],
        fields={"m_TextureType": 0, "m_NormalMapSpace": 0, "m_EnableGlobalMipBias": True, "m_MipSamplingMode": 0}),
    "RotateAboutAxis": dict(type=SG+"RotateAboutAxisNode", name="Rotate About Axis", slots=[S(0,"In","V3",IN,(0,0,0)),S(1,"Axis","V3",IN,(0,0,0)),S(2,"Rotation","V1",IN,0.0),S(3,"Out","V3",OUT,(0,0,0))], fields={"m_Unit": 0}),
    "SampleTexture2DLOD": dict(type=SG+"SampleTexture2DNode", name="Sample Texture 2D", slots=[
        dict(id=0, disp="RGBA", name="RGBA", cls="V4", dir=OUT, default=(0, 0, 0, 0), stage=3, labels=[]),
        dict(id=4, disp="R", name="R", cls="V1", dir=OUT, default=0.0, stage=3, labels=[]),
        dict(id=5, disp="G", name="G", cls="V1", dir=OUT, default=0.0, stage=3, labels=[]),
        dict(id=6, disp="B", name="B", cls="V1", dir=OUT, default=0.0, stage=3, labels=[]),
        dict(id=7, disp="A", name="A", cls="V1", dir=OUT, default=0.0, stage=3, labels=[]),
        dict(id=1, disp="Texture", name="Texture", cls="TEX_IN", dir=IN, default=None),
        dict(id=2, disp="UV", name="UV", cls="UV", dir=IN, default=(0, 0), labels=[]),
        dict(id=3, disp="Sampler", name="Sampler", cls="SAMPLER", dir=IN, default=None),
        dict(id=9, disp="LOD", name="LOD", cls="V1", dir=IN, default=0.0, labels=["X"])],
        fields={"m_TextureType": 0, "m_NormalMapSpace": 0, "m_EnableGlobalMipBias": True, "m_MipSamplingMode": 1}),
    "Position": dict(type=SG+"PositionNode", name="Position", slots=[S(0,"Out","V3",OUT,(0,0,0))], fields={"m_PreviewMode": 2, "m_Space": 0, "m_PositionSource": 0}, version=1),
    "NormalVector": dict(type=SG+"NormalVectorNode", name="Normal Vector", slots=[S(0,"Out","V3",OUT,(0,0,1))], fields={"m_PreviewMode": 2, "m_Space": 0}),
    "VertexColor": dict(type=SG+"VertexColorNode", name="Vertex Color", slots=[S(0,"Out","V4",OUT,(1,1,1,1))]),
    "NormalVectorView": dict(type=SG+"NormalVectorNode", name="Normal Vector", slots=[S(0,"Out","V3",OUT,(0,0,1))], fields={"m_PreviewMode": 2, "m_Space": 1}),
    "TriangleWave": dict(type=SG+"TriangleWaveNode", name="Triangle Wave", slots=[S(0,"In","DV",IN,(0,0,0,0)),S(1,"Out","DV",OUT,(0,0,0,0))]),
    "Cosine":   dict(type=SG+"CosineNode", name="Cosine", slots=[S(0,"In","DV",IN,(0,0,0,0)),S(1,"Out","DV",OUT,(0,0,0,0))]),
    "DotProduct": dict(type=SG+"DotProductNode", name="Dot Product", slots=[S(0,"A","DV",IN,(0,0,0,0)),S(1,"B","DV",IN,(0,1,0,0)),S(2,"Out","V1",OUT)]),
    # DDXY = abs(ddx) + abs(ddy): cuánto cambia el valor por píxel de pantalla (solo en el fragmento)
    "DDXY":     dict(type=SG+"DDXYNode", name="DDXY", slots=[S(0,"In","DV",IN,(0,0,0,0)),dict(id=1,disp="Out",name="Out",cls="DV",dir=OUT,default=(0,0,0,0),stage=2)]),
    # block nodes
    "BlockBaseColor": dict(type=SG+"BlockNode", name="SurfaceDescription.BaseColor", slots=[dict(id=0,disp="Base Color",name="BaseColor",cls="RGB",dir=IN,default=(0.5,0.5,0.5),stage=2)], fields={"m_SerializedDescriptor": "SurfaceDescription.BaseColor"}),
    "BlockAlpha":     dict(type=SG+"BlockNode", name="SurfaceDescription.Alpha", slots=[dict(id=0,disp="Alpha",name="Alpha",cls="V1",dir=IN,default=1.0,stage=2)], fields={"m_SerializedDescriptor": "SurfaceDescription.Alpha"}),
    "BlockAlphaClip": dict(type=SG+"BlockNode", name="SurfaceDescription.AlphaClipThreshold", slots=[dict(id=0,disp="Alpha Clip Threshold",name="AlphaClipThreshold",cls="V1",dir=IN,default=0.5,stage=2)], fields={"m_SerializedDescriptor": "SurfaceDescription.AlphaClipThreshold"}),
    "BlockPosition":  dict(type=SG+"BlockNode", name="VertexDescription.Position", slots=[dict(id=0,disp="Position",name="Position",cls="POS",dir=IN,default=(0,0,0),stage=1)], fields={"m_SerializedDescriptor": "VertexDescription.Position"}),
    "BlockNormal":    dict(type=SG+"BlockNode", name="VertexDescription.Normal", slots=[dict(id=0,disp="Normal",name="Normal",cls="NRM",dir=IN,default=(0,0,0),stage=1)], fields={"m_SerializedDescriptor": "VertexDescription.Normal"}),
    "BlockTangent":   dict(type=SG+"BlockNode", name="VertexDescription.Tangent", slots=[dict(id=0,disp="Tangent",name="Tangent",cls="TAN",dir=IN,default=(0,0,0),stage=1)], fields={"m_SerializedDescriptor": "VertexDescription.Tangent"}),
}

class Ref:
    def __init__(self, node, slot):
        self.node, self.slot = node, slot

class Prop:
    def __init__(self, kind, disp, ref, default, rng=None, hdr=False, slider=False, tex_file=None, wrap=("repeat", "repeat")):
        self.kind, self.disp, self.ref, self.default, self.rng, self.hdr, self.slider = kind, disp, ref, default, rng, hdr, slider
        self.id = oid(); self.guid = str(uuid.uuid4())
        self.tex_file, self.wrap, self.tex_guid = tex_file, wrap, None   # tex_guid is filled in by the asset builder

class Node:
    def __init__(self, g, kind, inputs=None, group=None, preview=False, prop=None, label=None, fields=None, literal=None):
        self.g, self.kind, self.group, self.preview, self.prop, self.label = g, kind, group, preview, prop, label
        self.id = oid()
        spec = NODES[kind]
        self.spec = spec
        self.fields = dict(spec.get("fields", {}))
        if fields: self.fields.update(fields)
        self.literal = literal  # for Float/Vector2/Vector3/Color nodes: constant value
        self.slots = [dict(s) for s in spec["slots"]]
        if kind == "Property":
            cls = {"float": "V1", "vec2": "V2", "color": "V4", "tex": "TEX_OUT"}[prop.kind]
            dflt = {"V1": 0.0, "V2": (0, 0), "V4": (0, 0, 0, 0), "TEX_OUT": None}[cls]
            self.slots = [S(0, prop.disp, cls, OUT, dflt, out_name="Out")]
        for s in self.slots:
            s["oid"] = oid()
        self.inputs = {}   # slot id -> Ref
        self.values = {}   # slot id -> literal value override
        if inputs:
            for key, val in inputs.items():
                sl = self.slot_by_name(key)
                if isinstance(val, Ref):
                    self.inputs[sl["id"]] = val
                elif isinstance(val, Node):
                    self.inputs[sl["id"]] = val.out()
                else:
                    self.values[sl["id"]] = val
        self.pos = (0.0, 0.0)
    def slot_by_name(self, name):
        for s in self.slots:
            if s["disp"] == name or s["name"] == name:
                return s
        raise KeyError(f"{self.kind} has no slot {name}")
    def out(self, name=None):
        if name is None:
            outs = [s for s in self.slots if s["dir"] == OUT]
            return Ref(self, outs[0]["id"])
        return Ref(self, self.slot_by_name(name)["id"])
    def o(self, name):
        return self.out(name)

class Graph:
    def __init__(self, name, path="Descenso/VFX", surface="transparent", blend="alpha", render_face="both", zwrite="auto", notes_at=None, alpha_clip=False):
        self.name, self.path = name, path
        self.surface, self.blend, self.render_face, self.zwrite = surface, blend, render_face, zwrite
        self.alpha_clip = alpha_clip
        self.nodes, self.props, self.groups, self.notes = [], [], [], []
        self.group_order = []
        self.base_color = None; self.alpha = None; self.position = None; self.normal = None; self.clip = None
        self.id = oid()
    # ---- builders
    def prop(self, kind, disp, ref, default, rng=None, hdr=False, slider=False, **kw):
        p = Prop(kind, disp, ref, default, rng, hdr, slider, **kw); self.props.append(p); return p
    def P(self, prop, group=None):
        return self.add(Node(self, "Property", prop=prop, group=group))
    def add(self, node):
        self.nodes.append(node)
        if node.group and node.group not in self.group_order:
            self.group_order.append(node.group)
        return node
    def n(self, kind, group=None, preview=False, label=None, fields=None, **inputs):
        return self.add(Node(self, kind, inputs=inputs, group=group, preview=preview, label=label, fields=fields))
    def const(self, x, group=None):
        return self.add(Node(self, "Float", inputs={"X": float(x)}, group=group, literal=float(x)))
    def vec2(self, x, y, group=None):
        return self.add(Node(self, "Vector2", inputs={"X": float(x), "Y": float(y)}, group=group, literal=(float(x), float(y))))
    def vec3(self, x, y, z, group=None):
        return self.add(Node(self, "Vector3", inputs={"X": float(x), "Y": float(y), "Z": float(z)}, group=group, literal=(float(x), float(y), float(z))))
    def color(self, r, g, b, a=1.0, group=None, hdr=False):
        return self.add(Node(self, "Color", group=group, literal=(r, g, b, a), fields={"m_Color": {"color": {"r": r, "g": g, "b": b, "a": a}, "mode": 1 if hdr else 0}}))
    def note(self, group, title, content, size=(420, 160)):
        self.notes.append(dict(group=group, title=title, content=content, size=size, id=oid()))
    def output(self, base_color, alpha, position=None, normal=None, clip=None):
        R = lambda x: None if x is None else (x if isinstance(x, Ref) else x.out())
        self.base_color = R(base_color); self.alpha = R(alpha)
        self.position = R(position); self.normal = R(normal)
        self.clip = clip if (clip is None or isinstance(clip, (int, float))) else R(clip)

    # ---------------------------------------------------------------- evaluation (numpy)
    def eval(self, W, H, t, overrides=None):
        overrides = overrides or {}
        u = (np.arange(W, dtype=F32) + 0.5) / W
        v = (np.arange(H, dtype=F32) + 0.5) / H
        U, V = np.meshgrid(u, v)          # V row 0 = bottom (we flip at save time)
        ctx = dict(W=W, H=H, t=F32(t), U=U.astype(F32), V=V.astype(F32), overrides=overrides)
        cache = {}
        def val(ref):
            node = ref.node
            if node.id not in cache:
                cache[node.id] = self._eval_node(node, val, ctx)
            return cache[node.id][ref.slot]
        bc = val(self.base_color); al = val(self.alpha)
        bc = adapt(bc, 3); al = adapt(al, 1)
        return bc, al

    def eval_uv(self, U, V, t, overrides=None, view_normal=None, want=("base_color", "alpha", "position", "normal")):
        """Evalúa salidas del grafo en UV arbitrarias (arrays (H, W)). view_normal: array (H, W, 3) para Normal Vector (View)."""
        overrides = overrides or {}
        H, W = U.shape
        ctx = dict(W=W, H=H, t=F32(t), U=U.astype(F32), V=V.astype(F32), overrides=overrides)
        if view_normal is not None: ctx["view_normal"] = view_normal.astype(F32)
        cache = {}
        def val(ref):
            node = ref.node
            if node.id not in cache:
                cache[node.id] = self._eval_node(node, val, ctx)
            return cache[node.id][ref.slot]
        out = {}
        for k in want:
            ref = getattr(self, k, None)
            if ref is None: continue
            out[k] = adapt(val(ref), 1 if k == "alpha" else 3)
        return out

    def _eval_node(self, node, val, ctx):
        k = node.kind; W, H = ctx["W"], ctx["H"]
        def inp(slot_name, dim=None):
            sl = node.slot_by_name(slot_name)
            sid = sl["id"]
            if sid in node.inputs:
                a = val(node.inputs[sid])
            elif sl["cls"] == "UV" and sid not in node.values:
                z = np.zeros_like(ctx["U"]); a = np.stack([ctx["U"], ctx["V"]], -1)
            else:
                dv = node.values.get(sid, sl["default"])
                a = lit(dv, W, H)
            if dim is not None:
                a = adapt(a, dim)
            return a
        def dyn(*names):
            arrs = [inp(n) for n in names]
            dims = [a.shape[2] for a in arrs]
            big = [d for d in dims if d > 1]
            dim = max(big) if big else 1
            return [adapt(a, dim) for a in arrs]
        if k == "UV":
            z = np.zeros_like(ctx["U"])
            return {0: np.stack([ctx["U"], ctx["V"], z, z], -1)}
        if k == "Time":
            t = ctx["t"]
            f = lambda x: np.full((H, W, 1), x, F32)
            return {0: f(t), 1: f(math.sin(t)), 2: f(math.cos(t)), 3: f(1/60), 4: f(1/60)}
        if k == "Float":
            return {0: inp("X", 1)}
        if k == "Vector2":
            return {0: np.concatenate([inp("X", 1), inp("Y", 1)], -1)}
        if k == "Vector3":
            return {0: np.concatenate([inp("X", 1), inp("Y", 1), inp("Z", 1)], -1)}
        if k == "Color":
            c = node.literal
            return {0: lit(c, W, H)}
        if k == "Property":
            p = node.prop
            if p.kind == "tex":
                return {0: load_tex(p.tex_file, p.wrap)}
            v = ctx["overrides"].get(p.ref, p.default)
            return {0: lit(v, W, H)}
        if k in ("SampleTexture2D", "SampleTexture2DLOD"):
            tex = val(node.inputs[1]) if 1 in node.inputs else None
            uv = inp("UV", 2)
            rgba = sample_bilinear(tex, uv) if tex is not None else np.ones((H, W, 4), F32)
            return {0: rgba, 4: rgba[..., 0:1], 5: rgba[..., 1:2], 6: rgba[..., 2:3], 7: rgba[..., 3:4]}
        if k == "Rotate":
            uv = inp("UV", 2); c = inp("Center", 2); rot = inp("Rotation", 1)[..., 0]
            r = rot * F32(math.pi / 180.0)
            s, co = np.sin(r), np.cos(r)
            x = uv[..., 0] - c[..., 0]; y = uv[..., 1] - c[..., 1]
            ox = x * co + y * s; oy = -x * s + y * co
            return {3: np.stack([ox + c[..., 0], oy + c[..., 1]], -1).astype(F32)}
        if k == "TilingAndOffset":
            return {3: (inp("UV", 2) * inp("Tiling", 2) + inp("Offset", 2)).astype(F32)}
        if k == "GradientNoise":
            return {2: gradient_noise(inp("UV", 2), inp("Scale", 1))}
        if k == "Add":
            a, b = dyn("A", "B"); return {2: a + b}
        if k == "Subtract":
            a, b = dyn("A", "B"); return {2: a - b}
        if k == "Multiply":
            a, b = dyn("A", "B"); return {2: a * b}
        if k == "Divide":
            a, b = dyn("A", "B"); return {2: a / b}
        if k == "Lerp":
            a, b, t = dyn("A", "B", "T"); return {3: a + (b - a) * t}
        if k == "Smoothstep":
            e1, e2, x = dyn("Edge1", "Edge2", "In")
            tt = np.clip((x - e1) / (e2 - e1), 0, 1); return {3: (tt * tt * (3 - 2 * tt)).astype(F32)}
        if k == "Step":
            e, x = dyn("Edge", "In"); return {2: (x >= e).astype(F32)}
        if k == "Fraction":
            x, = dyn("In"); return {1: (x - np.floor(x)).astype(F32)}
        if k == "Posterize":
            x, s = dyn("In", "Steps"); return {2: (np.floor(x * s) / s).astype(F32)}
        if k == "Saturate":
            x, = dyn("In"); return {1: np.clip(x, 0, 1).astype(F32)}
        if k == "OneMinus":
            x, = dyn("In"); return {1: (1 - x).astype(F32)}
        if k == "DDXY":
            a = inp("In")
            return {1: (np.abs(np.gradient(a, axis=1)) + np.abs(np.gradient(a, axis=0))).astype(F32)}
        if k == "Absolute":
            x, = dyn("In"); return {1: np.abs(x)}
        if k == "Negate":
            x, = dyn("In"); return {1: -x}
        if k == "Floor":
            x, = dyn("In"); return {1: np.floor(x).astype(F32)}
        if k == "SquareRoot":
            x, = dyn("In"); return {1: np.sqrt(np.maximum(x, 0)).astype(F32)}
        if k == "Sine":
            x, = dyn("In"); return {1: np.sin(x).astype(F32)}
        if k == "Power":
            a, b = dyn("A", "B"); return {2: np.power(np.maximum(a, 0), b).astype(F32)}
        if k == "Maximum":
            a, b = dyn("A", "B"); return {2: np.maximum(a, b)}
        if k == "Minimum":
            a, b = dyn("A", "B"); return {2: np.minimum(a, b)}
        if k == "Clamp":
            x, lo, hi = dyn("In", "Min", "Max"); return {3: np.clip(x, lo, hi).astype(F32)}
        if k == "Remap":
            x, = dyn("In"); imm = inp("InMinMax", 2); omm = inp("OutMinMax", 2)
            return {3: (omm[..., :1] + (x - imm[..., :1]) * (omm[..., 1:2] - omm[..., :1]) / (imm[..., 1:2] - imm[..., :1])).astype(F32)}
        if k == "Normalize":
            x, = dyn("In"); n = np.sqrt((x * x).sum(-1, keepdims=True)); return {1: (x / np.maximum(n, 1e-12)).astype(F32)}
        if k == "Length":
            x, = dyn("In"); return {1: np.sqrt((x * x).sum(-1, keepdims=True)).astype(F32)}
        if k == "Distance":
            a, b = dyn("A", "B"); d = a - b; return {2: np.sqrt((d * d).sum(-1, keepdims=True)).astype(F32)}
        if k == "Split":
            x = adapt(inp("In"), 4)
            return {1: x[..., 0:1], 2: x[..., 1:2], 3: x[..., 2:3], 4: x[..., 3:4]}
        if k == "Combine":
            r, g, b, a = inp("R", 1), inp("G", 1), inp("B", 1), inp("A", 1)
            rgba = np.concatenate([r, g, b, a], -1)
            return {4: rgba, 5: rgba[..., :3], 6: rgba[..., :2]}
        if k == "Position":
            z = np.zeros_like(ctx["U"])
            return {0: np.stack([ctx["U"] - 0.5, ctx["V"] - 0.5, z], -1)}
        if k == "VertexColor":
            o = np.ones_like(ctx["U"])
            return {0: np.stack([o, o, o, o], -1)}
        if k == "NormalVector":
            z = np.zeros_like(ctx["U"])
            return {0: np.stack([z, z, z + 1], -1)}
        if k == "NormalVectorView":
            if "view_normal" in ctx:
                return {0: ctx["view_normal"]}
            # vista previa como tubo desenrollado: u=0.25..0.75 es la cara visible, nz = cos, nx = -sin
            a = (ctx["U"] - 0.5) * 2 * np.pi
            return {0: np.stack([-np.sin(a), np.zeros_like(a), np.cos(a)], -1).astype(F32)}
        if k == "RotateAboutAxis":
            v = inp("In", 3); ax = inp("Axis", 3); r = inp("Rotation", 1)[..., 0]
            n = np.sqrt((ax * ax).sum(-1, keepdims=True)); ax = ax / np.maximum(n, 1e-8)
            s, c = np.sin(r)[..., None], np.cos(r)[..., None]
            cr = np.cross(ax, v); dt = (ax * v).sum(-1, keepdims=True)
            return {3: (v * c + cr * s + ax * dt * (1 - c)).astype(F32)}
        if k == "TriangleWave":
            x, = dyn("In"); return {1: (2.0 * np.abs(2 * (x - np.floor(0.5 + x))) - 1.0).astype(F32)}
        if k == "Cosine":
            x, = dyn("In"); return {1: np.cos(x).astype(F32)}
        if k == "DotProduct":
            a, b = dyn("A", "B"); return {2: (a * b).sum(-1, keepdims=True).astype(F32)}
        if k == "RandomRange":
            seed = inp("Seed", 2); mn = inp("Min", 1); mx = inp("Max", 1)
            d = seed[..., 0:1] * F32(12.9898) + seed[..., 1:2] * F32(78.233)
            r = np.sin(d) * F32(43758.5453); r = r - np.floor(r)
            return {3: (mn + (mx - mn) * r).astype(F32)}
        raise NotImplementedError(k)

# ---------------------------------------------------------------- numpy helpers
_TEX_CACHE = {}
def load_tex(path, wrap):
    key = (path, wrap)
    if key not in _TEX_CACHE:
        from PIL import Image
        im = np.asarray(Image.open(path).convert("RGBA"), np.float32) / 255.0
        _TEX_CACHE[key] = (im, wrap)
    return _TEX_CACHE[key]

def sample_bilinear(tex, uv):
    im, wrap = tex
    th, tw = im.shape[:2]
    x = uv[..., 0] * tw - 0.5
    y = (1.0 - uv[..., 1]) * th - 0.5          # UV v=0 is the bottom row of the image
    x0 = np.floor(x); y0 = np.floor(y); fx = (x - x0)[..., None]; fy = (y - y0)[..., None]
    def idx(i, n, mode):
        i = i.astype(np.int64)
        return np.mod(i, n) if mode == "repeat" else np.clip(i, 0, n - 1)
    xa, xb = idx(x0, tw, wrap[0]), idx(x0 + 1, tw, wrap[0])
    ya, yb = idx(y0, th, wrap[1]), idx(y0 + 1, th, wrap[1])
    c00 = im[ya, xa]; c10 = im[ya, xb]; c01 = im[yb, xa]; c11 = im[yb, xb]
    return ((c00 * (1 - fx) + c10 * fx) * (1 - fy) + (c01 * (1 - fx) + c11 * fx) * fy).astype(F32)

def lit(v, W, H):
    if isinstance(v, (int, float)):
        return np.full((H, W, 1), v, F32)
    v = list(v)
    return np.broadcast_to(np.array(v, F32), (H, W, len(v))).copy()

def adapt(a, dim):
    d = a.shape[2]
    if d == dim: return a
    if d == 1: return np.repeat(a, dim, axis=2)
    if d > dim: return a[..., :dim]
    pad = np.zeros(a.shape[:2] + (dim - d,), F32)
    return np.concatenate([a, pad], -1)

def hash_tchou(p):
    with np.errstate(over="ignore"):
        v = np.rint(p).astype(np.int32).astype(np.uint32)
        vx = v[..., 0].copy(); vy = v[..., 1].copy()
        vy ^= np.uint32(1103515245)
        vx += vy
        vx *= vy
        vx ^= vx >> np.uint32(5)
        vx *= np.uint32(0x27d4eb2d)
        return ((vx >> np.uint32(8)).astype(np.float64) * (1.0 / float(0x00ffffff))).astype(F32)

def gn_dir(p):
    x = hash_tchou(p)
    d = np.stack([x - np.floor(x + 0.5), np.abs(x) - 0.5], -1)
    n = np.sqrt((d * d).sum(-1, keepdims=True))
    return d / np.maximum(n, 1e-12)

def gradient_noise(uv, scale):
    p = uv * scale
    ip = np.floor(p); fp = p - ip
    def dotp(off):
        o = np.array(off, F32)
        return (gn_dir(ip + o) * (fp - o)).sum(-1)
    d00, d01, d10, d11 = dotp((0, 0)), dotp((0, 1)), dotp((1, 0)), dotp((1, 1))
    f = fp * fp * fp * (fp * (fp * 6 - 15) + 10)
    fx, fy = f[..., 0], f[..., 1]
    out = (d00 + (d01 - d00) * fy) * (1 - fx) + (d10 + (d11 - d10) * fy) * fx + 0.5
    return out[..., None].astype(F32)

# ---------------------------------------------------------------- emission
def vec(v, keys):
    return {k: float(x) for k, x in zip(keys, v)}

def slot_json(node, s, stage=None):
    cls = s["cls"]; d = s["default"]
    j = {"m_SGVersion": 0, "m_Type": SLOT_TYPES[cls], "m_ObjectId": s["oid"], "m_Id": s["id"],
         "m_DisplayName": s["disp"], "m_SlotType": s["dir"], "m_Hidden": False,
         "m_ShaderOutputName": s["name"], "m_StageCapability": s.get("stage", 3)}
    val = node.values.get(s["id"], d)
    if cls == "TEX_IN":
        j["m_BareResource"] = False
        j["m_Texture"] = {"m_SerializedTexture": "{\"texture\":{\"instanceID\":0}}", "m_Guid": ""}
        j["m_DefaultType"] = 0
        return j
    if cls in ("TEX_OUT", "SAMPLER"):
        j["m_BareResource"] = False
        return j
    if cls == "V1":
        j["m_Value"] = float(val); j["m_DefaultValue"] = float(d); j["m_Labels"] = ["X"]
    elif cls in ("V2", "UV"):
        j["m_Value"] = vec(val, "xy"); j["m_DefaultValue"] = vec(d, "xy"); j["m_Labels"] = ["X", "Y"]
        if cls == "UV": j["m_Channel"] = 0
    elif cls in ("V3", "RGB", "POS", "NRM", "TAN"):
        j["m_Value"] = vec(val, "xyz"); j["m_DefaultValue"] = vec((0, 0, 0) if cls != "V3" else d, "xyz"); j["m_Labels"] = ["X", "Y", "Z"]
        if cls == "RGB": j["m_ColorMode"] = 0; j["m_DefaultColor"] = {"r": 0.5, "g": 0.5, "b": 0.5, "a": 1.0}
        if cls in ("POS", "NRM", "TAN"): j["m_Space"] = 0
    elif cls == "V4":
        j["m_Value"] = vec(val, "xyzw"); j["m_DefaultValue"] = vec(d, "xyzw"); j["m_Labels"] = ["X", "Y", "Z", "W"]
    elif cls == "DV":
        vv = val if isinstance(val, (list, tuple)) else (val, val, val, val)
        j["m_Value"] = vec(vv, "xyzw"); j["m_DefaultValue"] = vec((0, 0, 0, 0), "xyzw")
    if "labels" in s and "m_Labels" in j:
        j["m_Labels"] = list(s["labels"])
    elif cls == "DVal":
        x = float(val) if isinstance(val, (int, float)) else float(val[0])
        j["m_Value"] = {f"e{r}{c}": x for r in range(4) for c in range(4)}
        j["m_DefaultValue"] = {f"e{r}{c}": (1.0 if r == c else 0.0) for r in range(4) for c in range(4)}
    return j

def node_json(node):
    spec = node.spec
    j = {"m_SGVersion": spec.get("version", 0), "m_Type": spec["type"], "m_ObjectId": node.id,
         "m_Group": {"m_Id": node.group_id if getattr(node, "group_id", None) else ""},
         "m_Name": spec["name"],
         "m_DrawState": {"m_Expanded": True, "m_Position": {"serializedVersion": "2", "x": float(node.pos[0]), "y": float(node.pos[1]), "width": float(node.size[0]), "height": float(node.size[1])}},
         "m_Slots": [{"m_Id": s["oid"]} for s in node.slots],
         "synonyms": [], "m_Precision": 0, "m_PreviewExpanded": bool(node.preview), "m_DismissedVersion": 0,
         "m_PreviewMode": 0, "m_CustomColors": {"m_SerializableColors": []}}
    if node.kind == "Float":
        j["m_Value"] = float(node.literal); j["m_ConstIntMode"] = False
    elif node.kind == "Vector2":
        j["m_Value"] = vec(node.literal, "xy")
    elif node.kind == "Vector3":
        j["m_Value"] = vec(node.literal, "xyz")
    elif node.kind == "Property":
        j["m_Property"] = {"m_Id": node.prop.id}
    for k, v in node.fields.items():
        j[k] = v
    return j

def prop_json(p):
    base = {"m_Guid": {"m_GuidSerialized": p.guid}, "m_Name": p.disp, "m_DefaultRefNameVersion": 1,
            "m_RefNameGeneratedByDisplayName": p.disp, "m_DefaultReferenceName": p.ref, "m_OverrideReferenceName": p.ref,
            "m_GeneratePropertyBlock": True, "m_UseCustomSlotLabel": False, "m_CustomSlotLabel": "", "m_DismissedVersion": 0,
            "m_Precision": 0, "overrideHLSLDeclaration": False, "hlslDeclarationOverride": 0, "m_Hidden": False}
    if p.kind == "float":
        j = {"m_SGVersion": 1, "m_Type": SG+"Internal.Vector1ShaderProperty", "m_ObjectId": p.id}
        j.update(base)
        j["m_Value"] = float(p.default); j["m_FloatType"] = 1 if p.slider else 0
        j["m_RangeValues"] = vec(p.rng or (0, 1), "xy")
    elif p.kind == "vec2":
        j = {"m_SGVersion": 1, "m_Type": SG+"Internal.Vector2ShaderProperty", "m_ObjectId": p.id}
        j.update(base); j["m_Value"] = vec(tuple(p.default) + (0, 0), "xyzw")
    elif p.kind == "color":
        j = {"m_SGVersion": 3, "m_Type": SG+"Internal.ColorShaderProperty", "m_ObjectId": p.id}
        j.update(base); j["m_Value"] = vec(p.default, "rgba"); j["isMainColor"] = False; j["m_ColorMode"] = 1 if p.hdr else 0
    elif p.kind == "tex":
        j = {"m_SGVersion": 0, "m_Type": SG+"Internal.Texture2DShaderProperty", "m_ObjectId": p.id}
        j.update(base)
        tex_ref = ('{"texture":{"fileID":2800000,"guid":"%s","type":3}}' % p.tex_guid) if p.tex_guid else '{"texture":{"instanceID":0}}'
        j["m_Value"] = {"m_SerializedTexture": tex_ref, "m_Guid": ""}
        j["isMainTexture"] = False; j["useTilingAndOffset"] = False; j["useTexelSize"] = True; j["m_Modifiable"] = True; j["m_DefaultType"] = 0
    return j

def layout(g):
    """Groups left-to-right in creation order; inside a group nodes are placed by local depth."""
    nodes = g.nodes
    deps = {n.id: [r.node for r in n.inputs.values()] for n in nodes}
    # global depth
    depth = {}
    def dp(n):
        if n.id in depth: return depth[n.id]
        d = 0
        for m in deps[n.id]:
            d = max(d, dp(m) + 1)
        depth[n.id] = d; return d
    for n in nodes: dp(n)
    for n in nodes:
        nslots = len(n.slots)
        n.size = (170.0, 100.0 + 22.0 * nslots + (170.0 if n.preview else 0.0))
    groups = g.group_order[:]
    x0 = 0.0
    g.group_rects = {}
    ungrouped = [n for n in nodes if n.group is None and not n.kind.startswith("Block")]
    for grp in groups:
        members = [n for n in nodes if n.group == grp]
        # local depth relative to members
        mem_ids = {m.id for m in members}
        ldepth = {}
        def ld(n):
            if n.id in ldepth: return ldepth[n.id]
            d = 0
            for m in deps[n.id]:
                if m.id in mem_ids:
                    d = max(d, ld(m) + 1)
            ldepth[n.id] = d; return d
        cols = {}
        for m in members:
            cols.setdefault(ld(m), []).append(m)
        maxc = max(cols) if cols else 0
        y_top = 0.0
        for c in range(maxc + 1):
            y = y_top
            for m in cols.get(c, []):
                m.pos = (x0 + c * 230.0, y)
                y += m.size[1] + 30.0
        width = (maxc + 1) * 230.0 + 40.0
        g.group_rects[grp] = (x0 - 20.0, -40.0, width)
        x0 += width + 60.0
    # ungrouped (e.g. property nodes without group) : put in a column at far left
    y = 0.0
    for n in ungrouped:
        n.pos = (-320.0, y); y += n.size[1] + 20.0
    g.block_x = x0 + 40.0

def emit(g):
    layout(g)
    group_ids = {grp: oid() for grp in g.group_order}
    for n in g.nodes:
        n.group_id = group_ids.get(n.group) if n.group else None
    # block nodes
    bpos = g.n("BlockPosition"); bnrm = g.n("BlockNormal"); btan = g.n("BlockTangent")
    bcol = g.n("BlockBaseColor"); balp = g.n("BlockAlpha")
    frag_blocks = [bcol, balp]
    if g.alpha_clip:
        bclip = g.n("BlockAlphaClip"); frag_blocks.append(bclip)
        if isinstance(g.clip, Ref): bclip.inputs[0] = g.clip
        elif g.clip is not None: bclip.values[0] = float(g.clip)
    for b in [bpos, bnrm, btan] + frag_blocks:
        b.size = (200.0, 41.0); b.group_id = None
    bcol.inputs[0] = g.base_color; balp.inputs[0] = g.alpha
    if g.position is not None: bpos.inputs[0] = g.position
    if g.normal is not None: bnrm.inputs[0] = g.normal
    bx = g.block_x
    bpos.pos = (bx, -600.0); bnrm.pos = (bx, -559.0); btan.pos = (bx, -518.0)
    for i, b in enumerate(frag_blocks): b.pos = (bx, 41.0 * i)
    objs = []
    # properties
    for p in g.props:
        objs.append(prop_json(p))
    cat = {"m_SGVersion": 0, "m_Type": SG+"CategoryData", "m_ObjectId": oid(), "m_Name": "", "m_ChildObjectList": [{"m_Id": p.id} for p in g.props]}
    objs.append(cat)
    # nodes + slots
    for n in g.nodes:
        objs.append(node_json(n))
        for s in n.slots:
            objs.append(slot_json(n, s))
    # groups
    for grp in g.group_order:
        x, y, w = g.group_rects[grp]
        objs.append({"m_SGVersion": 0, "m_Type": SG+"GroupData", "m_ObjectId": group_ids[grp], "m_Title": grp, "m_Position": {"x": float(x), "y": float(y)}})
    # notes
    notes = []
    for nt in g.notes:
        if nt["group"] in g.group_rects:
            x, y, w = g.group_rects[nt["group"]]
            px, py = x, y - nt["size"][1] - 30.0
        else:
            px, py = -320.0, -400.0
        objs.append({"m_SGVersion": 0, "m_Type": SG+"StickyNoteData", "m_ObjectId": nt["id"], "m_Title": nt["title"], "m_Content": nt["content"],
                     "m_TextSize": 0, "m_Theme": 0, "m_Position": {"serializedVersion": "2", "x": float(px), "y": float(py), "width": float(nt["size"][0]), "height": float(nt["size"][1])},
                     "m_Group": {"m_Id": ""}})
        notes.append(nt["id"])
    # edges
    edges = []
    for n in g.nodes:
        for sid, ref in n.inputs.items():
            edges.append({"m_OutputSlot": {"m_Node": {"m_Id": ref.node.id}, "m_SlotId": ref.slot}, "m_InputSlot": {"m_Node": {"m_Id": n.id}, "m_SlotId": sid}})
    # target
    sub_id = oid(); tgt_id = oid()
    objs.append({"m_SGVersion": 0, "m_Type": "UnityEditor.Rendering.BuiltIn.ShaderGraph.BuiltInUnlitSubTarget", "m_ObjectId": sub_id})
    objs.append({"m_SGVersion": 0, "m_Type": "UnityEditor.Rendering.BuiltIn.ShaderGraph.BuiltInTarget", "m_ObjectId": tgt_id, "m_Datas": [],
                 "m_ActiveSubTarget": {"m_Id": sub_id}, "m_AllowMaterialOverride": False,
                 "m_SurfaceType": 1 if g.surface == "transparent" else 0, "m_ZWriteControl": {"auto": 0, "on": 1, "off": 2}[g.zwrite], "m_ZTestMode": 4,
                 "m_AlphaMode": {"alpha": 0, "premultiply": 1, "additive": 2, "multiply": 3}[g.blend],
                 "m_RenderFace": {"front": 2, "back": 1, "both": 0}[g.render_face], "m_AlphaClip": bool(g.alpha_clip), "m_CustomEditorGUI": ""})
    graph = {"m_SGVersion": 3, "m_Type": SG+"GraphData", "m_ObjectId": g.id,
             "m_Properties": [{"m_Id": p.id} for p in g.props], "m_Keywords": [], "m_Dropdowns": [],
             "m_CategoryData": [{"m_Id": cat["m_ObjectId"]}],
             "m_Nodes": [{"m_Id": n.id} for n in g.nodes],
             "m_GroupDatas": [{"m_Id": group_ids[grp]} for grp in g.group_order],
             "m_StickyNoteDatas": [{"m_Id": i} for i in notes],
             "m_Edges": edges,
             "m_VertexContext": {"m_Position": {"x": float(bx), "y": -600.0}, "m_Blocks": [{"m_Id": bpos.id}, {"m_Id": bnrm.id}, {"m_Id": btan.id}]},
             "m_FragmentContext": {"m_Position": {"x": float(bx), "y": 0.0}, "m_Blocks": [{"m_Id": b.id} for b in frag_blocks]},
             "m_PreviewData": {"serializedMesh": {"m_SerializedMesh": "{\"mesh\":{\"fileID\":10210,\"guid\":\"0000000000000000e000000000000000\",\"type\":0}}", "m_Guid": ""}, "preventRotation": True},
             "m_Path": g.path, "m_GraphPrecision": 0, "m_PreviewMode": 2, "m_OutputNode": {"m_Id": ""}, "m_SubDatas": [],
             "m_ActiveTargets": [{"m_Id": tgt_id}]}
    objs.sort(key=lambda o: o["m_ObjectId"])
    parts = [json.dumps(graph, indent=4, ensure_ascii=False)] + [json.dumps(o, indent=4, ensure_ascii=False) for o in objs]
    return "\n\n".join(parts) + "\n"

def validate(g):
    """Structural checks before writing: every edge connects an output to an input of compatible kind."""
    errors = []
    ids = {n.id for n in g.nodes}
    for n in g.nodes:
        for sid, ref in n.inputs.items():
            if ref.node.id not in ids: errors.append(f"{n.kind}: input from unknown node")
            src = [s for s in ref.node.slots if s["id"] == ref.slot]
            dst = [s for s in n.slots if s["id"] == sid]
            if not src or src[0]["dir"] != OUT: errors.append(f"{n.kind}.{sid}: source slot {ref.slot} of {ref.node.kind} is not an output")
            if not dst or dst[0]["dir"] != IN: errors.append(f"{n.kind}.{sid}: destination is not an input")
    return errors
