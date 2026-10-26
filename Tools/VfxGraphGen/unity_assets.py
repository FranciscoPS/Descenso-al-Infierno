"""Piezas compartidas para escribir assets de Unity a mano: GUID deterministas, .meta de texturas y materiales."""
import uuid

NS = uuid.UUID("5c3d7b2e-1a4f-4c9d-9e8b-0d6f1a2b3c4d")
def guid(name): return uuid.uuid5(NS, name).hex
def fid(name): return (uuid.uuid5(NS, name).int % (2 ** 62)) + 1
def f(x): return f"{x:.6g}"

FLATCOLOR_GUID = "d3bc295da8a342c7a0cbb04e620bdd89"
SG_MAIN_FILEID = -6465566751694194690


def native_meta(rel):
    return f"fileFormatVersion: 2\nguid: {guid('asset:' + rel)}\nNativeFormatImporter:\n  externalObjects: {{}}\n  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"

def texture_meta(rel, wrapU, wrapV, mips=1, max_size=2048, srgb=1):
    plat = lambda target: (f"  - serializedVersion: 4\n    buildTarget: {target}\n    maxTextureSize: {max_size}\n    resizeAlgorithm: 0\n    textureFormat: -1\n"
                           "    textureCompression: 0\n    compressionQuality: 50\n    crunchedCompression: 0\n    allowsAlphaSplitting: 0\n    overridden: 0\n"
                           "    ignorePlatformSupport: 0\n    androidETC2FallbackOverride: 0\n    forceMaximumCompressionQuality_BC6H_BC7: 0\n")
    return (f"fileFormatVersion: 2\nguid: {guid('asset:' + rel)}\nTextureImporter:\n  internalIDToNameTable: []\n  externalObjects: {{}}\n  serializedVersion: 13\n"
            f"  mipmaps:\n    mipMapMode: 0\n    enableMipMap: {mips}\n    sRGBTexture: {srgb}\n    linearTexture: 0\n    fadeOut: 0\n    borderMipMap: 0\n"
            "    mipMapsPreserveCoverage: 0\n    alphaTestReferenceValue: 0.5\n    mipMapFadeDistanceStart: 1\n    mipMapFadeDistanceEnd: 3\n"
            "  bumpmap:\n    convertToNormalMap: 0\n    externalNormalMap: 0\n    heightScale: 0.25\n    normalMapFilter: 0\n    flipGreenChannel: 0\n"
            "  isReadable: 0\n  streamingMipmaps: 0\n  streamingMipmapsPriority: 0\n  vTOnly: 0\n  ignoreMipmapLimit: 0\n  grayScaleToAlpha: 0\n"
            f"  generateCubemap: 6\n  cubemapConvolution: 0\n  seamlessCubemap: 0\n  textureFormat: 1\n  maxTextureSize: {max_size}\n"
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


def shadergraph_meta(rel):
    return (f"fileFormatVersion: 2\nguid: {guid('sg:' + rel)}\nScriptedImporter:\n  internalIDToNameTable: []\n  externalObjects: {{}}\n"
            f"  serializedVersion: 2\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n  script: {{fileID: 11500000, guid: 625f186215c104763be7675aa2d941aa, type: 3}}\n")
