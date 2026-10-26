"""Escribe los assets de Unity (texturas, shader graphs, materiales y escena con sus .meta) en una carpeta de staging
con la misma estructura que el proyecto. GUID deterministas por nombre: regenerar no rompe referencias."""
import os, sys, uuid, math, shutil
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fx, sgdsl

HERE = os.path.dirname(os.path.abspath(__file__))
STAGE = sys.argv[1] if len(sys.argv) > 1 else "stage"
NS = uuid.UUID("5c3d7b2e-1a4f-4c9d-9e8b-0d6f1a2b3c4d")
def guid(name): return uuid.uuid5(NS, name).hex
def fid(name): return (uuid.uuid5(NS, name).int % (2 ** 62)) + 1
def f(x): return f"{x:.6g}"

ROOT = "Assets/DescensoCartas3D"
SH_DIR, MAT_DIR, TEX_DIR = f"{ROOT}/Shaders/VFX", f"{ROOT}/Materials/VFX", f"{ROOT}/Textures/VFX"
SCENE = f"{ROOT}/Scenes/VFX_Sample.unity"
FLATCOLOR_GUID = "d3bc295da8a342c7a0cbb04e620bdd89"
SG_MAIN_FILEID = -6465566751694194690

def write(rel, text):
    p = os.path.join(STAGE, rel); os.makedirs(os.path.dirname(p), exist_ok=True)
    open(p, "w", encoding="utf-8").write(text)

def folder_meta(rel):
    write(rel + ".meta", f"fileFormatVersion: 2\nguid: {guid('folder:' + rel)}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")

def native_meta(rel):
    return f"fileFormatVersion: 2\nguid: {guid('asset:' + rel)}\nNativeFormatImporter:\n  externalObjects: {{}}\n  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"

def texture_meta(rel, wrapU, wrapV, mips=1):
    plat = lambda target: (f"  - serializedVersion: 4\n    buildTarget: {target}\n    maxTextureSize: 2048\n    resizeAlgorithm: 0\n    textureFormat: -1\n"
                           "    textureCompression: 0\n    compressionQuality: 50\n    crunchedCompression: 0\n    allowsAlphaSplitting: 0\n    overridden: 0\n"
                           "    ignorePlatformSupport: 0\n    androidETC2FallbackOverride: 0\n    forceMaximumCompressionQuality_BC6H_BC7: 0\n")
    return (f"fileFormatVersion: 2\nguid: {guid('asset:' + rel)}\nTextureImporter:\n  internalIDToNameTable: []\n  externalObjects: {{}}\n  serializedVersion: 13\n"
            f"  mipmaps:\n    mipMapMode: 0\n    enableMipMap: {mips}\n    sRGBTexture: 1\n    linearTexture: 0\n    fadeOut: 0\n    borderMipMap: 0\n"
            "    mipMapsPreserveCoverage: 0\n    alphaTestReferenceValue: 0.5\n    mipMapFadeDistanceStart: 1\n    mipMapFadeDistanceEnd: 3\n"
            "  bumpmap:\n    convertToNormalMap: 0\n    externalNormalMap: 0\n    heightScale: 0.25\n    normalMapFilter: 0\n    flipGreenChannel: 0\n"
            "  isReadable: 0\n  streamingMipmaps: 0\n  streamingMipmapsPriority: 0\n  vTOnly: 0\n  ignoreMipmapLimit: 0\n  grayScaleToAlpha: 0\n"
            "  generateCubemap: 6\n  cubemapConvolution: 0\n  seamlessCubemap: 0\n  textureFormat: 1\n  maxTextureSize: 2048\n"
            f"  textureSettings:\n    serializedVersion: 2\n    filterMode: 1\n    aniso: 4\n    mipBias: 0\n    wrapU: {wrapU}\n    wrapV: {wrapV}\n    wrapW: 0\n"
            "  nPOTScale: 0\n  lightmap: 0\n  compressionQuality: 50\n  spriteMode: 0\n  spriteExtrude: 1\n  spriteMeshType: 1\n  alignment: 0\n"
            "  spritePivot: {x: 0.5, y: 0.5}\n  spritePixelsToUnits: 100\n  spriteBorder: {x: 0, y: 0, z: 0, w: 0}\n  spriteGenerateFallbackPhysicsShape: 1\n"
            "  alphaUsage: 1\n  alphaIsTransparency: 1\n  spriteTessellationDetail: -1\n  textureType: 0\n  textureShape: 1\n  singleChannelComponent: 0\n"
            "  flipbookRows: 1\n  flipbookColumns: 1\n  maxTextureSizeSet: 0\n  compressionQualitySet: 0\n  textureFormatSet: 0\n  ignorePngGamma: 0\n"
            "  applyGammaDecoding: 0\n  swizzle: 50462976\n  cookieLightType: 0\n  platformSettings:\n" + plat("DefaultTexturePlatform") + plat("Standalone") +
            "  spriteSheet:\n    serializedVersion: 2\n    sprites: []\n    outline: []\n    customData: \n    physicsShape: []\n    bones: []\n"
            "    spriteID: \n    internalID: 0\n    vertices: []\n    indices: \n    edges: []\n    weights: []\n    secondaryTextures: []\n"
            "    spriteCustomMetadata:\n      entries: []\n    nameFileIdTable: {}\n  mipmapLimitGroupName: \n  pSDRemoveMatte: 0\n"
            "  userData: \n  assetBundleName: \n  assetBundleVariant: \n")

def material(name, shader_ref, floats, colors, texs, queue=-1):
    fl = ("\n" + "".join(f"    - {k}: {f(v)}\n" for k, v in sorted(floats.items()))) if floats else " []\n"
    co = ("\n" + "".join(f"    - {k}: {{r: {f(v[0])}, g: {f(v[1])}, b: {f(v[2])}, a: {f(v[3])}}}\n" for k, v in sorted(colors.items()))) if colors else " []\n"
    te = ("\n" + "".join(f"    - {k}:\n        m_Texture: {{fileID: 2800000, guid: {g_}, type: 3}}\n        m_Scale: {{x: 1, y: 1}}\n        m_Offset: {{x: 0, y: 0}}\n"
                         for k, g_ in sorted(texs.items()))) if texs else " []\n"
    return ("%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!21 &2100000\nMaterial:\n  serializedVersion: 8\n  m_ObjectHideFlags: 0\n"
            "  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n"
            f"  m_Name: {name}\n  m_Shader: {shader_ref}\n  m_Parent: {{fileID: 0}}\n  m_ModifiedSerializedProperties: 0\n"
            "  m_ValidKeywords: []\n  m_InvalidKeywords: []\n  m_LightmapFlags: 4\n  m_EnableInstancingVariants: 0\n  m_DoubleSidedGI: 0\n"
            f"  m_CustomRenderQueue: {queue}\n  stringTagMap: {{}}\n  disabledShaderPasses: []\n  m_LockedProperties: \n  m_SavedProperties:\n"
            f"    serializedVersion: 3\n    m_TexEnvs:{te}    m_Ints: []\n    m_Floats:{fl}    m_Colors:{co}  m_BuildTextureStacks: []\n  m_AllowLocking: 1\n")

# ------------------------------------------------------------------ texturas
TEXTURES = {"T_HumoRojo_Hebras": (0, 0), "T_Silueta_Ciudad": (1, 1), "T_Silueta_Rocas": (1, 1), "T_Silueta_Brasero": (1, 1), "T_Llama_Suave": (1, 1)}
tex_guid = {}
folder_meta(TEX_DIR)
for name, (wu, wv) in TEXTURES.items():
    rel = f"{TEX_DIR}/{name}.png"
    os.makedirs(os.path.dirname(os.path.join(STAGE, rel)), exist_ok=True)
    shutil.copyfile(os.path.join(HERE, "tex", name + ".png"), os.path.join(STAGE, rel))
    write(rel + ".meta", texture_meta(rel, wu, wv))
    tex_guid[name] = guid("asset:" + rel)

# ------------------------------------------------------------------ mallas (cintas curvas para los velos)
MODEL_DIR = f"{ROOT}/3D Models"
import gen_meshes
MODEL_TEMPLATE = open(os.path.join(HERE, "model_meta_template.yaml")).read()
mesh_ref = {}
def write_mesh(mname, text):
    rel = f"{MODEL_DIR}/{mname}.obj"
    write(rel, text)
    meta = MODEL_TEMPLATE.replace("guid: GUID", f"guid: {guid('asset:' + rel)}")
    meta = meta.replace("  internalIDToNameTable: []\n", f"  internalIDToNameTable:\n  - first:\n      43: 4300000\n    second: {mname}\n")
    write(rel + ".meta", meta)
    mesh_ref[mname] = f"{{fileID: 4300000, guid: {guid('asset:' + rel)}, type: 3}}"
for mname, (ctrl, rfn) in gen_meshes.TUBES.items():
    write_mesh(mname, gen_meshes.tube(mname, ctrl, rfn))
    for wname, turns, phase, width in gen_meshes.WISPS[mname]:
        write_mesh(wname, gen_meshes.helix_ribbon(wname, ctrl, rfn, turns, phase, width))

# ------------------------------------------------------------------ shader graphs
GRAPHS = {"humo_rojo": "SG_HumoRojo", "estela_humo": "SG_EstelaHumo", "cielo_rojo": "SG_CieloRojo", "niebla_verde": "SG_NieblaVerde", "llama_verde": "SG_LlamaVerde",
          "resplandor": "SG_Resplandor", "chispas": "SG_Chispas", "silueta": "SG_Silueta"}
graph_props, sg_guid = {}, {}
folder_meta(SH_DIR); folder_meta(MAT_DIR)
for key, sgname in GRAPHS.items():
    g = fx.ALL[key]()
    for p in g.props:
        if p.kind == "tex":
            p.tex_guid = tex_guid[os.path.splitext(os.path.basename(p.tex_file))[0]]
    errs = sgdsl.validate(g)
    if errs: raise SystemExit(f"{sgname}: {errs}")
    rel = f"{SH_DIR}/{sgname}.shadergraph"
    write(rel, sgdsl.emit(g))
    write(rel + ".meta", f"fileFormatVersion: 2\nguid: {guid('sg:' + rel)}\nScriptedImporter:\n  internalIDToNameTable: []\n  externalObjects: {{}}\n"
          f"  serializedVersion: 2\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n  script: {{fileID: 11500000, guid: 625f186215c104763be7675aa2d941aa, type: 3}}\n")
    sg_guid[key] = guid("sg:" + rel)
    graph_props[key] = g.props
    print(f"{sgname}: {len(g.nodes)} nodos, {len(g.props)} propiedades")

# ------------------------------------------------------------------ materiales (variantes por capa)
mat_guid = {}
def make_mat(name, key, queue=-1, **over):
    floats, colors, texs = {}, {}, {}
    for p in graph_props[key]:
        v = over.get(p.ref, p.default)
        if p.kind == "float": floats[p.ref] = v
        elif p.kind == "vec2": colors[p.ref] = (v[0], v[1], 0.0, 0.0)
        elif p.kind == "color": colors[p.ref] = tuple(v) if len(v) == 4 else tuple(v) + (1.0,)
        elif p.kind == "tex": texs[p.ref] = tex_guid[over.get(p.ref, os.path.splitext(os.path.basename(p.tex_file))[0])]
    rel = f"{MAT_DIR}/{name}.mat"
    write(rel, material(name, f"{{fileID: {SG_MAIN_FILEID}, guid: {sg_guid[key]}, type: 3}}", floats, colors, texs, queue))
    write(rel + ".meta", native_meta(rel)); mat_guid[name] = guid("asset:" + rel)

def flat_mat(name, c):
    rel = f"{MAT_DIR}/{name}.mat"
    write(rel, material(name, f"{{fileID: 4800000, guid: {FLATCOLOR_GUID}, type: 3}}", {}, {"_Color": c}, {}))
    write(rel + ".meta", native_meta(rel)); mat_guid[name] = guid("asset:" + rel)

# humo rojo (colas de render: de atrás hacia delante, cada columna seguida de sus estelas)
make_mat("M_VFX_CieloRojo", "cielo_rojo")
make_mat("M_VFX_HumoRojo_Fondo", "humo_rojo", queue=2990, _Tint=(0.84, 0.80, 0.90, 1), _RiseSpeed=0.03, _SpinSpeed=0.06, _RimStrength=0.5, _TileAlong=0.8, _DistortSpeed=0.1)
make_mat("M_VFX_Estela_Fondo", "estela_humo", queue=2991, _Opacity=0.7)
make_mat("M_VFX_HumoRojo_Medio", "humo_rojo", queue=2995, _Tint=(0.93, 0.90, 0.95, 1), _RiseSpeed=0.04, _SpinSpeed=0.08, _TileAlong=1.2)
make_mat("M_VFX_Estela_Medio", "estela_humo", queue=2996, _Opacity=0.85)
make_mat("M_VFX_HumoRojo_Frente", "humo_rojo", queue=3000)
make_mat("M_VFX_Estela_Frente", "estela_humo", queue=3001, _Opacity=1.0)
make_mat("M_VFX_Silueta_Ciudad", "silueta", _MainTex="T_Silueta_Ciudad", _Color=(0.34, 0.085, 0.21, 1))
# niebla verde
flat_mat("M_VFX_FondoNiebla", (0.16, 0.58, 0.56, 1))
make_mat("M_VFX_Niebla_Fondo", "niebla_verde", _ColorTop=(0.66, 0.97, 0.94, 1), _ColorMid=(0.42, 0.90, 0.86, 1), _ColorDeep=(0.30, 0.82, 0.78, 1),
         _CrestHeight=0.70, _CrestAmp=0.10, _CrestScale=2.0, _CrestSpeed=0.02, _WispStrength=0.35, _Opacity=0.92)
make_mat("M_VFX_Niebla_Medio", "niebla_verde", _CrestHeight=0.66, _CrestAmp=0.12, _CrestScale=2.6, _CrestSpeed=0.035, _WispSpeed=0.05)
make_mat("M_VFX_Niebla_Frente", "niebla_verde", _ColorTop=(0.55, 0.98, 0.93, 1), _ColorMid=(0.26, 0.94, 0.88, 1), _ColorDeep=(0.15, 0.80, 0.73, 1),
         _CrestHeight=0.62, _CrestAmp=0.14, _CrestScale=3.2, _CrestSpeed=0.05, _WispSpeed=0.08, _WispStrength=0.6)
make_mat("M_VFX_Motas", "chispas", _Size=0.03, _Density=0.35, _Intensity=0.7)
make_mat("M_VFX_Silueta_Rocas", "silueta", _MainTex="T_Silueta_Rocas", _Color=(0.015, 0.03, 0.03, 1))
# llama verde
flat_mat("M_VFX_ParedCripta", (0.035, 0.115, 0.095, 1))
flat_mat("M_VFX_Hornacina", (0.05, 0.17, 0.14, 1))
make_mat("M_VFX_LlamaVerde", "llama_verde", _Brightness=1.1, _Opacity=0.95, _ColorBody=(0.20, 0.92, 0.48, 1), _ColorCore=(0.55, 1.0, 0.72, 1))
make_mat("M_VFX_Resplandor", "resplandor", _Intensity=0.4, _Power=2.4, _Color=(0.22, 0.90, 0.48, 1))
make_mat("M_VFX_Silueta_Brasero", "silueta", _MainTex="T_Silueta_Brasero", _Color=(0.03, 0.10, 0.08, 1))

# ------------------------------------------------------------------ escena
QUAD = "{fileID: 10210, guid: 0000000000000000e000000000000000, type: 0}"
blocks = []
HEADER = open(os.path.join(HERE, "scene_header.yaml")).read()

def q_euler(x=0.0, y=0.0, z=0.0):
    def mul(a, b):
        ax, ay, az, aw = a; bx, by, bz, bw = b
        return (aw*bx + ax*bw + ay*bz - az*by, aw*by - ax*bz + ay*bw + az*bx, aw*bz + ax*by - ay*bx + az*bw, aw*bw - ax*bx - ay*by - az*bz)
    h = lambda d: math.radians(d) / 2
    return mul(mul((0, math.sin(h(y)), 0, math.cos(h(y))), (math.sin(h(x)), 0, 0, math.cos(h(x)))), (0, 0, math.sin(h(z)), math.cos(h(z))))

def tr_block(tid, goid, pos, scale, father, children, euler=(0, 0, 0)):
    r = q_euler(*euler)
    ch = ("\n" + "".join(f"  - {{fileID: {c}}}\n" for c in children)) if children else " []\n"
    return (f"--- !u!4 &{tid}\nTransform:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {{fileID: 0}}\n  m_PrefabInstance: {{fileID: 0}}\n"
            f"  m_PrefabAsset: {{fileID: 0}}\n  m_GameObject: {{fileID: {goid}}}\n  serializedVersion: 2\n"
            f"  m_LocalRotation: {{x: {f(r[0])}, y: {f(r[1])}, z: {f(r[2])}, w: {f(r[3])}}}\n"
            f"  m_LocalPosition: {{x: {f(pos[0])}, y: {f(pos[1])}, z: {f(pos[2])}}}\n  m_LocalScale: {{x: {f(scale[0])}, y: {f(scale[1])}, z: {f(scale[2])}}}\n"
            f"  m_ConstrainProportionsScale: 0\n  m_Children:{ch}  m_Father: {{fileID: {father}}}\n"
            f"  m_LocalEulerAnglesHint: {{x: {f(euler[0])}, y: {f(euler[1])}, z: {f(euler[2])}}}\n")

def go_block(goid, name, comps, tag="Untagged"):
    cl = "".join(f"  - component: {{fileID: {c}}}\n" for c in comps)
    return (f"--- !u!1 &{goid}\nGameObject:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {{fileID: 0}}\n  m_PrefabInstance: {{fileID: 0}}\n"
            f"  m_PrefabAsset: {{fileID: 0}}\n  serializedVersion: 6\n  m_Component:\n{cl}  m_Layer: 0\n  m_Name: {name}\n  m_TagString: {tag}\n"
            f"  m_Icon: {{fileID: 0}}\n  m_NavMeshLayer: 0\n  m_StaticEditorFlags: 0\n  m_IsActive: 1\n")

def mf_block(mid, goid, mesh):
    return (f"--- !u!33 &{mid}\nMeshFilter:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {{fileID: 0}}\n  m_PrefabInstance: {{fileID: 0}}\n"
            f"  m_PrefabAsset: {{fileID: 0}}\n  m_GameObject: {{fileID: {goid}}}\n  m_Mesh: {mesh}\n")

def mr_block(rid, goid, mat_ref):
    return (f"--- !u!23 &{rid}\nMeshRenderer:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {{fileID: 0}}\n  m_PrefabInstance: {{fileID: 0}}\n"
            f"  m_PrefabAsset: {{fileID: 0}}\n  m_GameObject: {{fileID: {goid}}}\n  m_Enabled: 1\n  m_CastShadows: 0\n  m_ReceiveShadows: 0\n"
            "  m_DynamicOccludee: 1\n  m_StaticShadowCaster: 0\n  m_MotionVectors: 1\n  m_LightProbeUsage: 0\n  m_ReflectionProbeUsage: 0\n"
            "  m_RayTracingMode: 2\n  m_RayTraceProcedural: 0\n  m_RayTracingAccelStructBuildFlagsOverride: 0\n  m_RayTracingAccelStructBuildFlags: 1\n"
            "  m_SmallMeshCulling: 1\n  m_ForceMeshLod: -1\n  m_MeshLodSelectionBias: 0\n  m_RenderingLayerMask: 1\n  m_RendererPriority: 0\n"
            f"  m_Materials:\n  - {mat_ref}\n  m_StaticBatchInfo:\n    firstSubMesh: 0\n    subMeshCount: 0\n  m_StaticBatchRoot: {{fileID: 0}}\n"
            "  m_ProbeAnchor: {fileID: 0}\n  m_LightProbeVolumeOverride: {fileID: 0}\n  m_ScaleInLightmap: 1\n  m_ReceiveGI: 1\n  m_PreserveUVs: 0\n"
            "  m_IgnoreNormalsForChartDetection: 0\n  m_ImportantGI: 0\n  m_StitchLightmapSeams: 1\n  m_SelectedEditorRenderState: 3\n"
            "  m_MinimumChartSize: 4\n  m_AutoUVMaxDistance: 0.5\n  m_AutoUVMaxAngle: 89\n  m_LightmapParameters: {fileID: 0}\n"
            "  m_GlobalIlluminationMeshLod: 0\n  m_SortingLayerID: 0\n  m_SortingLayer: 0\n  m_SortingOrder: 0\n  m_MaskInteraction: 0\n"
            "  m_AdditionalVertexStreams: {fileID: 0}\n")

def cam_block(cid, goid, display, bg):
    return f"""--- !u!20 &{cid}
Camera:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {goid}}}
  m_Enabled: 1
  serializedVersion: 2
  m_ClearFlags: 2
  m_BackGroundColor: {{r: {f(bg[0])}, g: {f(bg[1])}, b: {f(bg[2])}, a: 1}}
  m_projectionMatrixMode: 1
  m_GateFitMode: 2
  m_FOVAxisMode: 0
  m_Iso: 200
  m_ShutterSpeed: 0.005
  m_Aperture: 16
  m_FocusDistance: 10
  m_FocalLength: 50
  m_BladeCount: 5
  m_Curvature: {{x: 2, y: 11}}
  m_BarrelClipping: 0.25
  m_Anamorphism: 0
  m_SensorSize: {{x: 36, y: 24}}
  m_LensShift: {{x: 0, y: 0}}
  m_NormalizedViewPortRect:
    serializedVersion: 2
    x: 0
    y: 0
    width: 1
    height: 1
  near clip plane: 0.3
  far clip plane: 100
  field of view: 36
  orthographic: 0
  orthographic size: 5
  m_Depth: {display}
  m_CullingMask:
    serializedVersion: 2
    m_Bits: 4294967295
  m_RenderingPath: -1
  m_TargetTexture: {{fileID: 0}}
  m_TargetDisplay: {display}
  m_TargetEye: 3
  m_HDR: 0
  m_AllowMSAA: 0
  m_AllowDynamicResolution: 0
  m_ForceIntoRT: 0
  m_OcclusionCulling: 0
  m_StereoConvergence: 10
  m_StereoSeparation: 0.022
"""

def mesh_object(path, mat, pos, scale, father, euler=(0, 0, 0), mesh=None):
    if isinstance(scale, (int, float)): scale = (scale, scale, scale)
    goid, tid, mfid, mrid = fid(path + ":go"), fid(path + ":tr"), fid(path + ":mf"), fid(path + ":mr")
    blocks.append(go_block(goid, path.split("/")[-1], [tid, mfid, mrid]))
    blocks.append(tr_block(tid, goid, pos, scale, father, [], euler))
    blocks.append(mf_block(mfid, goid, mesh or QUAD))
    blocks.append(mr_block(mrid, goid, f"{{fileID: 2100000, guid: {mat_guid[mat]}, type: 2}}"))
    return tid

def camera_object(path, display, bg, father, tag="Untagged"):
    goid, tid, cid = fid(path + ":go"), fid(path + ":tr"), fid(path + ":cam")
    blocks.append(go_block(goid, path.split("/")[-1], [tid, cid], tag=tag))
    blocks.append(tr_block(tid, goid, (0, 0, -12), (1, 1, 1), father, []))
    blocks.append(cam_block(cid, goid, display, bg))
    return tid

def station(name, pos, build):
    goid, tid = fid(name + ":go"), fid(name + ":tr")
    kids = build(tid)
    blocks.append(go_block(goid, name, [tid]))
    blocks.append(tr_block(tid, goid, pos, (1, 1, 1), 0, kids))

# Estación 1 · París: cielo con estratos, una columna gigante que cruza el encuadre en diagonal (con estelas que la
# rodean), dos columnas más atrás, y la ciudad recortada.
def column(p, name, mesh, mat, wisp_mat, pos, scale, euler):
    objs = [mesh_object(f"VFX_1_HumoRojo/{name}", mat, pos, (scale, scale, scale), p, euler=euler, mesh=mesh_ref[mesh])]
    for wname, turns, phase, width in gen_meshes.WISPS[mesh]:
        objs.append(mesh_object(f"VFX_1_HumoRojo/{name}_{wname}", wisp_mat, pos, (scale, scale, scale), p, euler=euler, mesh=mesh_ref[wname]))
    return objs

def st_humo(p):
    objs = [camera_object("VFX_1_HumoRojo/Cam_1_HumoRojo", 0, (0.6, 0.105, 0.278), p, tag="MainCamera"),
            mesh_object("VFX_1_HumoRojo/Cielo", "M_VFX_CieloRojo", (0, 0, 60), (110, 70, 1), p)]
    objs += column(p, "Columna_Fondo", "ColumnaHumo_B", "M_VFX_HumoRojo_Fondo", "M_VFX_Estela_Fondo", (-20, 3, 30), 34, (0, 0, 118))
    objs += column(p, "Columna_Medio", "ColumnaHumo_C", "M_VFX_HumoRojo_Medio", "M_VFX_Estela_Medio", (17, 0, 34), 38, (0, 0, 42))
    objs += column(p, "Columna_Frente", "ColumnaHumo_A", "M_VFX_HumoRojo_Frente", "M_VFX_Estela_Frente", (1, -5, 24), 56, (0, 0, 24))
    objs.append(mesh_object("VFX_1_HumoRojo/Ciudad", "M_VFX_Silueta_Ciudad", (0, -3.4, 0.5), (16, 2.6, 1), p))
    return objs
station("VFX_1_HumoRojo", (-60, 0, 0), st_humo)

# Estación 2 · Estigia: niebla verde en tres capas con paralaje, motas y rocas negras delante.
def st_niebla(p):
    return [camera_object("VFX_2_NieblaVerde/Cam_2_NieblaVerde", 1, (0.16, 0.58, 0.56), p),
            mesh_object("VFX_2_NieblaVerde/Fondo", "M_VFX_FondoNiebla", (0, 0, 30), (48, 30, 1), p),
            mesh_object("VFX_2_NieblaVerde/Niebla_Fondo", "M_VFX_Niebla_Fondo", (0, -1.5, 12), (36, 12, 1), p),
            mesh_object("VFX_2_NieblaVerde/Niebla_Medio", "M_VFX_Niebla_Medio", (0, -2.6, 6), (28, 9, 1), p),
            mesh_object("VFX_2_NieblaVerde/Niebla_Frente", "M_VFX_Niebla_Frente", (0, -3.4, 2), (20, 6.5, 1), p),
            mesh_object("VFX_2_NieblaVerde/Motas", "M_VFX_Motas", (0, -1.0, 1), (16, 6, 1), p),
            mesh_object("VFX_2_NieblaVerde/Rocas", "M_VFX_Silueta_Rocas", (0, -3.0, -1), (12, 4.5, 1), p)]
station("VFX_2_NieblaVerde", (0, 0, 0), st_niebla)

# Estación 3 · Cripta: llama verde fantasmal saliendo de un brasero de huesos dentro de una hornacina.
def st_llama(p):
    return [camera_object("VFX_3_LlamaVerde/Cam_3_LlamaVerde", 2, (0.035, 0.115, 0.095), p),
            mesh_object("VFX_3_LlamaVerde/Pared", "M_VFX_ParedCripta", (0, 0, 3), (30, 20, 1), p),
            mesh_object("VFX_3_LlamaVerde/Resplandor", "M_VFX_Resplandor", (0, 0.2, 1.5), (9, 9, 1), p),
            mesh_object("VFX_3_LlamaVerde/Llama", "M_VFX_LlamaVerde", (0, 0.9, 0.6), (2.6, 6.0, 1), p),
            mesh_object("VFX_3_LlamaVerde/Brasero", "M_VFX_Silueta_Brasero", (0, -2.0, 0.3), (4.0, 4.0, 1), p)]
station("VFX_3_LlamaVerde", (60, 0, 0), st_llama)

write(SCENE, HEADER + "".join(blocks))
write(SCENE + ".meta", f"fileFormatVersion: 2\nguid: {guid('asset:' + SCENE)}\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
print("escena escrita:", SCENE, "| materiales:", len(mat_guid))
