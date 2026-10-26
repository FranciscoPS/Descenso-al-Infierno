"""Los grafos de VFX descritos una sola vez con el DSL (sgdsl)."""
import os
from sgdsl import Graph

HERE = os.path.dirname(os.path.abspath(__file__))
TEX = lambda name: os.path.join(HERE, "tex", name)

# ---------------------------------------------------------------- piezas comunes
def noise1d(g, coord, offset_y, grp, preview=False):
    """Gradient Noise evaluado en una línea (x = coord, y = constante): ruido que solo varía a lo largo de una dirección."""
    uv = g.n("Combine", group=grp, R=coord, G=offset_y)
    return g.n("GradientNoise", group=grp, preview=preview, UV=uv.o("RG"), Scale=1.0)

def smooth_band(g, x, lo, hi, grp):
    return g.n("Smoothstep", group=grp, Edge1=lo, Edge2=hi, In=x)

# ---------------------------------------------------------------- 1. humo rojo (textura de hebras animada)
def sway_vertex(g, along, t, amp, freq, spd, grp):
    """Vaivén de vértices: dos ruidos lentos a lo largo del eje mueven la columna en Y y Z (objeto); crece hacia la punta."""
    s1 = g.n("Subtract", group=grp, A=noise1d(g, g.n("Subtract", group=grp, A=g.n("Multiply", group=grp, A=along, B=g.P(freq, grp)), B=g.n("Multiply", group=grp, A=t, B=g.P(spd, grp))), 0.5, grp), B=0.5)
    s2 = g.n("Subtract", group=grp, A=noise1d(g, g.n("Add", group=grp, A=g.n("Subtract", group=grp, A=g.n("Multiply", group=grp, A=along, B=g.n("Multiply", group=grp, A=g.P(freq, grp), B=0.8)), B=g.n("Multiply", group=grp, A=t, B=g.n("Multiply", group=grp, A=g.P(spd, grp), B=0.9))), B=5.0), 3.5, grp), B=0.5)
    amount = g.n("Multiply", group=grp, A=g.n("Multiply", group=grp, A=g.P(amp, grp), B=2.0), B=g.n("Power", group=grp, A=along, B=1.5))
    return g.n("Multiply", group=grp, A=g.n("Combine", group=grp, R=0.0, G=s1, B=s2).o("RGB"), B=amount)

def humo_rojo():
    g = Graph("SG_HumoRojo", render_face="front")
    tex = g.prop("tex", "Textura de hebras", "_StrandTex", None, tex_file=TEX("T_HumoRojo_Hebras.png"), wrap=("repeat", "repeat"))
    talong = g.prop("float", "Repeticiones a lo largo", "_TileAlong", 1.0)
    taround = g.prop("float", "Repeticiones alrededor", "_TileAround", 1.0)
    skew = g.prop("float", "Hélice (inclinación de las hebras)", "_Skew", 0.5, (-3, 3), slider=True)
    lvar = g.prop("float", "Variación de luz a lo largo", "_LightVar", 0.22, (0, 0.6), slider=True)
    vrise = g.prop("float", "Velocidad de subida", "_RiseSpeed", 0.05)
    vrot = g.prop("float", "Velocidad de giro", "_SpinSpeed", 0.1)
    lobes = g.prop("float", "Hebras gruesas: cantidad", "_Lobes", 5.0)
    lobeamp = g.prop("float", "Hebras gruesas: relieve", "_LobeAmp", 0.008, (0, 0.1), slider=True)
    gap = g.prop("float", "Hebras gruesas: separación arriba", "_GapStrength", 0.5, (0, 1.5), slider=True)
    swayamp = g.prop("float", "Vaivén: amplitud", "_SwayAmp", 0.035, (0, 0.2), slider=True)
    swayfreq = g.prop("float", "Vaivén: ondas a lo largo", "_SwayFreq", 1.4)
    swayspd = g.prop("float", "Vaivén: velocidad", "_SwaySpeed", 0.07)
    dscale = g.prop("float", "Ondulación de hebras: escala", "_DistortScale", 1.8)
    dstr = g.prop("float", "Ondulación de hebras: fuerza", "_DistortStrength", 0.07, (0, 0.3), slider=True)
    dspd = g.prop("float", "Ondulación de hebras: velocidad", "_DistortSpeed", 0.12)
    estart = g.prop("float", "Borde: dónde empieza (ángulo)", "_EdgeStart", 0.58, (0, 1), slider=True)
    enoise = g.prop("float", "Borde: desgarro", "_EdgeNoise", 0.5, (0, 1.5), slider=True)
    escale = g.prop("float", "Borde: escala del desgarro", "_EdgeScale", 5.0)
    espd = g.prop("float", "Borde: velocidad del desgarro", "_EdgeSpeed", 0.08)
    rimw = g.prop("float", "Contorno salmón: grosor", "_RimWidth", 0.06, (0, 0.5), slider=True)
    rimc = g.prop("color", "Contorno salmón: color", "_RimColor", (0.96, 0.50, 0.46, 1))
    rims = g.prop("float", "Contorno salmón: intensidad", "_RimStrength", 0.55, (0, 1), slider=True)
    fstart = g.prop("float", "Desvanecer base", "_FadeStart", 0.10, (0.001, 0.5), slider=True)
    fend = g.prop("float", "Desvanecer punta", "_FadeEnd", 0.20, (0.001, 0.5), slider=True)
    shade = g.prop("float", "Sombra del lado oscuro", "_ShadeDark", 0.18, (0, 0.7), slider=True)
    ldir = g.prop("color", "Dirección de la luz (x, y, z)", "_LightDir", (-0.55, 0.55, -0.63, 0))
    tint = g.prop("color", "Tinte", "_Tint", (1, 1, 1, 1))
    bright = g.prop("float", "Brillo", "_Brightness", 1.0, (0, 2), slider=True)
    opacity = g.prop("float", "Opacidad", "_Opacity", 1.0, (0, 1), slider=True)

    G1, G2, G3, G4, G5, G6, G7, G8, G9 = ("1. UV del tubo y tiempo", "2. Hélice que sube y gira", "3. Vértices: hebras gruesas que giran + vaivén",
                                          "4. Ondulación de las hebras (distorsión)", "5. Muestrear las hebras", "6. Borde desgarrado y hebras que se separan",
                                          "7. Contorno salmón", "8. Sombra por normal + desvanecer extremos", "9. Color y alpha")
    uv = g.n("UV", group=G1)
    sp = g.n("Split", group=G1, In=uv)
    u, v = sp.o("R"), sp.o("G")                      # u alrededor, v a lo largo
    t = g.n("Time", group=G1).o("Time")
    # 2. coordenadas de textura en hélice
    along = g.n("Add", group=G2, A=g.n("Multiply", group=G2, A=v, B=g.P(talong, G2)), B=g.n("Multiply", group=G2, A=t, B=g.P(vrise, G2)))
    around = g.n("Add", group=G2, A=g.n("Add", group=G2, A=g.n("Multiply", group=G2, A=u, B=g.P(taround, G2)), B=g.n("Multiply", group=G2, A=along, B=g.P(skew, G2))), B=g.n("Multiply", group=G2, A=t, B=g.P(vrot, G2)))
    tuv = g.n("Combine", group=G2, preview=True, R=along, G=around).o("RG")
    # 3. vértices: relieve de hebras gruesas (coseno alrededor, girando con la textura) + vaivén
    phase = g.n("Multiply", group=G3, A=g.n("Divide", group=G3, A=around, B=g.P(taround, G3)), B=g.n("Multiply", group=G3, A=g.P(lobes, G3), B=6.2832))
    lobe = g.n("Multiply", group=G3, preview=True, A=g.n("Cosine", group=G3, In=phase), B=g.n("Multiply", group=G3, A=g.P(lobeamp, G3), B=g.n("Smoothstep", group=G3, Edge1=0.1, Edge2=0.8, In=v)))
    sway = sway_vertex(g, v, t, swayamp, swayfreq, swayspd, G3)
    pos = g.n("Add", group=G3, A=g.n("Add", group=G3, A=g.n("Position", group=G3), B=g.n("Multiply", group=G3, A=g.n("NormalVector", group=G3), B=lobe)), B=sway)
    # 4. ondulación de la textura
    td = g.n("Multiply", group=G4, A=t, B=g.P(dspd, G4))
    sc = g.P(dscale, G4)
    n1 = g.n("GradientNoise", group=G4, preview=True, UV=g.n("TilingAndOffset", group=G4, UV=uv, Tiling=(1.0, 1.0), Offset=g.n("Multiply", group=G4, A=td, B=(-1.0, 0.3, 0.0, 0.0))), Scale=sc)
    n2 = g.n("GradientNoise", group=G4, UV=g.n("TilingAndOffset", group=G4, UV=uv, Tiling=(1.0, 1.0), Offset=g.n("Add", group=G4, A=g.n("Multiply", group=G4, A=td, B=(-0.8, -0.4, 0.0, 0.0)), B=(4.2, 1.3, 0.0, 0.0))), Scale=sc)
    dvec = g.n("Multiply", group=G4, A=g.n("Subtract", group=G4, A=g.n("Combine", group=G4, R=n1, G=n2).o("RG"), B=(0.5, 0.5, 0.0, 0.0)), B=g.P(dstr, G4))
    uvd = g.n("Add", group=G4, A=tuv, B=dvec)
    # 5. textura
    # OJO: la textura debe estar en modo Repeat en U y V: la coordenada "alrededor" sale de [0,1].
    smp = g.n("SampleTexture2D", group=G5, preview=True, Texture=g.P(tex, G5), UV=uvd)
    col = g.n("Multiply", group=G5, A=g.n("Multiply", group=G5, A=smp.o("RGBA"), B=g.P(tint, G5)), B=g.P(bright, G5))
    # zonas más claras y más oscuras a lo largo de la columna (ruido lento)
    lv = noise1d(g, g.n("Add", group=G5, A=g.n("Multiply", group=G5, A=v, B=1.6), B=g.n("Multiply", group=G5, A=t, B=0.012)), 2.5, G5)
    col = g.n("Multiply", group=G5, preview=True, A=col, B=g.n("Add", group=G5, A=1.0, B=g.n("Multiply", group=G5, A=g.n("Subtract", group=G5, A=lv, B=0.5), B=g.n("Multiply", group=G5, A=g.P(lvar, G5), B=2.0))))
    # 6. borde: de canto se desgarra; arriba las hebras gruesas se separan (huecos entre lóbulos)
    nv = g.n("NormalVectorView", group=G6)
    nsp = g.n("Split", group=G6, In=nv)
    rim = g.n("OneMinus", group=G6, preview=True, In=g.n("Absolute", group=G6, In=nsp.o("B")))
    en = g.n("GradientNoise", group=G6, preview=True, UV=g.n("TilingAndOffset", group=G6, UV=uv, Tiling=(1.0, 0.45), Offset=g.n("Multiply", group=G6, A=g.n("Multiply", group=G6, A=t, B=g.P(espd, G6)), B=(0.0, -1.0, 0.0, 0.0))), Scale=g.P(escale, G6))
    gaps = g.n("Multiply", group=G6, preview=True, A=g.n("Multiply", group=G6, A=g.n("Subtract", group=G6, A=0.5, B=g.n("Multiply", group=G6, A=g.n("Cosine", group=G6, In=phase), B=0.5)), B=g.P(gap, G6)), B=g.n("Smoothstep", group=G6, Edge1=0.2, Edge2=0.7, In=v))
    rimn = g.n("Add", group=G6, A=g.n("Add", group=G6, A=rim, B=g.n("Multiply", group=G6, A=g.n("Subtract", group=G6, A=en, B=0.5), B=g.P(enoise, G6))), B=gaps)
    es = g.P(estart, G6)
    body = g.n("OneMinus", group=G6, preview=True, In=g.n("Smoothstep", group=G6, Edge1=es, Edge2=g.n("Add", group=G6, A=es, B=0.04), In=rimn))
    # 7. contorno salmón justo antes del borde
    rimband = g.n("Multiply", group=G7, preview=True, A=g.n("Smoothstep", group=G7, Edge1=g.n("Subtract", group=G7, A=es, B=g.P(rimw, G7)), Edge2=es, In=rimn), B=body)
    col = g.n("Lerp", group=G7, A=col, B=g.P(rimc, G7), T=g.n("Multiply", group=G7, A=rimband, B=g.P(rims, G7)))
    # 8. sombra según la normal y desvanecer extremos
    ld = g.P(ldir, G8)
    ldsp = g.n("Split", group=G8, In=ld)
    l3 = g.n("Combine", group=G8, R=ldsp.o("R"), G=ldsp.o("G"), B=ldsp.o("B")).o("RGB")
    lit = g.n("Saturate", group=G8, preview=True, In=g.n("Add", group=G8, A=g.n("Multiply", group=G8, A=g.n("DotProduct", group=G8, A=nv, B=l3), B=0.5), B=0.5))
    col = g.n("Multiply", group=G8, preview=True, A=col, B=g.n("Lerp", group=G8, A=g.n("OneMinus", group=G8, In=g.P(shade, G8)), B=1.0, T=lit))
    vv = g.n("Add", group=G8, A=v, B=g.n("Multiply", group=G8, A=g.n("Subtract", group=G8, A=en, B=0.5), B=0.12))
    ends = g.n("Multiply", group=G8, A=g.n("Smoothstep", group=G8, Edge1=0.0, Edge2=g.P(fstart, G8), In=vv),
               B=g.n("OneMinus", group=G8, In=g.n("Smoothstep", group=G8, Edge1=g.n("OneMinus", group=G8, In=g.P(fend, G8)), Edge2=1.0, In=vv)))
    # 9. salida
    alpha = g.n("Multiply", group=G9, preview=True, A=g.n("Multiply", group=G9, A=body, B=ends), B=g.P(opacity, G9))
    g.output(col, alpha, position=pos)
    return g

def estela_humo():
    """Estela fina que rodea la columna: cinta helicoidal con color salmón, tramos que se deslizan, y que desaparece
    cuando pasa por detrás (normal de vista hacia atrás). Comparte el vaivén de vértices con la columna."""
    g = Graph("SG_EstelaHumo", render_face="both")
    ca = g.prop("color", "Color del borde", "_ColorEdge", (0.96, 0.42, 0.40, 1))
    cb = g.prop("color", "Color del centro", "_ColorCore", (1.0, 0.66, 0.52, 1))
    soft = g.prop("float", "Suavidad del borde", "_EdgeSoft", 0.55, (0.05, 1), slider=True)
    bscale = g.prop("float", "Tramos: escala", "_BreakScale", 3.0)
    bspd = g.prop("float", "Tramos: velocidad de deslizamiento", "_BreakSpeed", 0.06)
    bmin = g.prop("float", "Tramos: opacidad mínima", "_BreakMin", 0.25, (0, 1), slider=True)
    swayamp = g.prop("float", "Vaivén: amplitud", "_SwayAmp", 0.035, (0, 0.2), slider=True)
    swayfreq = g.prop("float", "Vaivén: ondas a lo largo", "_SwayFreq", 1.4)
    swayspd = g.prop("float", "Vaivén: velocidad", "_SwaySpeed", 0.07)
    fstart = g.prop("float", "Desvanecer base", "_FadeStart", 0.12, (0.001, 0.5), slider=True)
    fend = g.prop("float", "Desvanecer punta", "_FadeEnd", 0.20, (0.001, 0.5), slider=True)
    opacity = g.prop("float", "Opacidad", "_Opacity", 0.95, (0, 1), slider=True)
    G1, G2, G3, G4, G5 = "1. UV y tiempo", "2. Vértices: vaivén (igual que la columna)", "3. Forma de la cinta y tramos", "4. Ocultar al pasar por detrás", "5. Color y alpha"
    uv = g.n("UV", group=G1)
    sp = g.n("Split", group=G1, In=uv)
    u, v = sp.o("R"), sp.o("G")                      # u a lo largo del eje, v a lo ancho de la cinta
    t = g.n("Time", group=G1).o("Time")
    pos = g.n("Add", group=G2, A=g.n("Position", group=G2), B=sway_vertex(g, u, t, swayamp, swayfreq, swayspd, G2))
    across = g.n("OneMinus", group=G3, In=g.n("Absolute", group=G3, In=g.n("Subtract", group=G3, A=g.n("Multiply", group=G3, A=v, B=2.0), B=1.0)))
    edge = g.n("Smoothstep", group=G3, preview=True, Edge1=0.0, Edge2=g.P(soft, G3), In=across)
    br = noise1d(g, g.n("Subtract", group=G3, A=g.n("Multiply", group=G3, A=u, B=g.P(bscale, G3)), B=g.n("Multiply", group=G3, A=t, B=g.P(bspd, G3))), 0.5, G3, preview=True)
    vis = g.n("Lerp", group=G3, A=g.P(bmin, G3), B=1.0, T=g.n("Smoothstep", group=G3, Edge1=0.38, Edge2=0.55, In=br))
    ends = g.n("Multiply", group=G3, A=g.n("Smoothstep", group=G3, Edge1=0.0, Edge2=g.P(fstart, G3), In=u), B=g.n("OneMinus", group=G3, In=g.n("Smoothstep", group=G3, Edge1=g.n("OneMinus", group=G3, In=g.P(fend, G3)), Edge2=1.0, In=u)))
    nz = g.n("Split", group=G4, In=g.n("NormalVectorView", group=G4)).o("B")
    front = g.n("Smoothstep", group=G4, preview=True, Edge1=-0.05, Edge2=0.3, In=nz)
    col = g.n("Lerp", group=G5, preview=True, A=g.P(ca, G5), B=g.P(cb, G5), T=g.n("Smoothstep", group=G5, Edge1=0.3, Edge2=1.0, In=across))
    alpha = g.n("Multiply", group=G5, preview=True, A=g.n("Multiply", group=G5, A=g.n("Multiply", group=G5, A=edge, B=vis), B=g.n("Multiply", group=G5, A=ends, B=front)), B=g.P(opacity, G5))
    g.output(col, alpha, position=pos)
    return g

# ---------------------------------------------------------------- 2. cielo rojo con estratos
def cielo_rojo():
    g = Graph("SG_CieloRojo", surface="opaque")
    ca = g.prop("color", "Color base", "_ColorBase", (0.600, 0.105, 0.278, 1))
    cb = g.prop("color", "Color estrato oscuro", "_ColorDark", (0.565, 0.095, 0.265, 1))
    cc = g.prop("color", "Color estrato claro", "_ColorLight", (0.630, 0.120, 0.292, 1))
    scale = g.prop("vec2", "Escala de los estratos (x, y)", "_StrataScale", (1.2, 9.0))
    speed = g.prop("float", "Velocidad", "_Speed", 0.01)
    c1 = g.prop("float", "Corte oscuro", "_CutDark", 0.40, (0, 1), slider=True)
    c2 = g.prop("float", "Corte claro", "_CutLight", 0.63, (0, 1), slider=True)
    G1, G2 = "1. Estratos (ruido estirado)", "2. Tres tonos"
    uv = g.n("UV", group=G1)
    t = g.n("Time", group=G1).o("Time")
    uvs = g.n("TilingAndOffset", group=G1, UV=uv, Tiling=g.P(scale, G1), Offset=g.n("Multiply", group=G1, A=g.n("Multiply", group=G1, A=t, B=g.P(speed, G1)), B=(1.0, 0.0, 0.0, 0.0)))
    n = g.n("Add", group=G1, preview=True, A=g.n("Multiply", group=G1, A=g.n("GradientNoise", group=G1, UV=uvs, Scale=1.0), B=0.7),
            B=g.n("Multiply", group=G1, A=g.n("GradientNoise", group=G1, UV=g.n("TilingAndOffset", group=G1, UV=uvs, Tiling=(2.0, 2.0), Offset=(3.3, 1.1)), Scale=1.0), B=0.3))
    dark = g.n("OneMinus", group=G2, In=smooth_band(g, n, g.P(c1, G2), g.n("Add", group=G2, A=g.P(c1, G2), B=0.02), G2))
    light = smooth_band(g, n, g.P(c2, G2), g.n("Add", group=G2, A=g.P(c2, G2), B=0.02), G2)
    col = g.n("Lerp", group=G2, A=g.P(ca, G2), B=g.P(cb, G2), T=dark)
    col = g.n("Lerp", group=G2, preview=True, A=col, B=g.P(cc, G2), T=light)
    g.output(col, g.const(1.0, group=G2))
    return g

# ---------------------------------------------------------------- 3. niebla verde (capas con cresta, degradado e hilos)
def niebla_verde():
    g = Graph("SG_NieblaVerde")
    ctop = g.prop("color", "Color de la cresta", "_ColorTop", (0.62, 0.98, 0.94, 1))
    cmid = g.prop("color", "Color medio", "_ColorMid", (0.26, 0.93, 0.87, 1))
    cdeep = g.prop("color", "Color profundo", "_ColorDeep", (0.16, 0.83, 0.76, 1))
    ch = g.prop("float", "Cresta: altura", "_CrestHeight", 0.62, (0, 1), slider=True)
    camp = g.prop("float", "Cresta: amplitud de las olas", "_CrestAmp", 0.10, (0, 0.5), slider=True)
    cscale = g.prop("float", "Cresta: cantidad de olas", "_CrestScale", 2.4)
    cspd = g.prop("float", "Cresta: velocidad", "_CrestSpeed", 0.04)
    csoft = g.prop("float", "Cresta: suavidad del borde", "_CrestSoft", 0.07, (0.001, 0.5), slider=True)
    depth = g.prop("float", "Profundidad del degradado", "_GradDepth", 0.5, (0.05, 1), slider=True)
    bscale = g.prop("vec2", "Bandas claras: escala", "_BandScale", (0.6, 5.0))
    bspd = g.prop("float", "Bandas claras: velocidad", "_BandSpeed", 0.03)
    bstr = g.prop("float", "Bandas claras: intensidad", "_BandStrength", 0.3, (0, 1), slider=True)
    wscale = g.prop("vec2", "Vetas: (ondulación a lo largo, filas a lo alto)", "_WispScale", (0.9, 16.0))
    wspd = g.prop("float", "Vetas: velocidad", "_WispSpeed", 0.05)
    wwid = g.prop("float", "Vetas: grosor", "_WispWidth", 0.03, (0.001, 0.3), slider=True)
    wca = g.prop("color", "Vetas: color A (amarillento)", "_WispColorA", (0.88, 0.99, 0.70, 1))
    wcb = g.prop("color", "Vetas: color B (blanco)", "_WispColorB", (0.94, 1.0, 0.99, 1))
    wstr = g.prop("float", "Vetas: intensidad", "_WispStrength", 0.6, (0, 1), slider=True)
    opacity = g.prop("float", "Opacidad", "_Opacity", 0.96, (0, 1), slider=True)

    G1, G2, G3, G4, G5, G6 = "1. UV y tiempo", "2. Cresta (silueta suave)", "3. Degradado bajo la cresta", "4. Bandas claras", "5. Vetas horizontales", "6. Alpha"
    uv = g.n("UV", group=G1)
    sp = g.n("Split", group=G1, In=uv)
    u, v = sp.o("R"), sp.o("G")
    t = g.n("Time", group=G1).o("Time")
    # 2. cresta: lomas suaves a lo largo de U con borde superior difuminado (niebla, no agua dura)
    cu = g.n("Subtract", group=G2, A=g.n("Multiply", group=G2, A=u, B=g.P(cscale, G2)), B=g.n("Multiply", group=G2, A=t, B=g.P(cspd, G2)))
    nA = noise1d(g, cu, 0.5, G2, preview=True)
    nB = noise1d(g, g.n("Multiply", group=G2, A=cu, B=2.3), 4.5, G2)
    crest = g.n("Add", group=G2, A=g.P(ch, G2), B=g.n("Multiply", group=G2, A=g.n("Subtract", group=G2, A=g.n("Add", group=G2, A=g.n("Multiply", group=G2, A=nA, B=0.7), B=g.n("Multiply", group=G2, A=nB, B=0.3)), B=0.5), B=g.n("Multiply", group=G2, A=g.P(camp, G2), B=2.0)))
    cs = g.P(csoft, G2)
    mask = g.n("OneMinus", group=G2, preview=True, In=g.n("Smoothstep", group=G2, Edge1=g.n("Subtract", group=G2, A=crest, B=cs), Edge2=g.n("Add", group=G2, A=crest, B=cs), In=v))
    # 3. degradado: claro arriba (cresta), más saturado hacia abajo
    d = g.n("Saturate", group=G3, In=g.n("Divide", group=G3, A=g.n("Subtract", group=G3, A=crest, B=v), B=g.P(depth, G3)))
    col = g.n("Lerp", group=G3, A=g.P(ctop, G3), B=g.P(cmid, G3), T=g.n("Smoothstep", group=G3, Edge1=0.0, Edge2=0.45, In=d))
    col = g.n("Lerp", group=G3, preview=True, A=col, B=g.P(cdeep, G3), T=g.n("Smoothstep", group=G3, Edge1=0.5, Edge2=1.0, In=d))
    # 4. bandas claras: ruido muy estirado en horizontal -> franjas suaves de niebla más clara
    buv = g.n("TilingAndOffset", group=G4, UV=uv, Tiling=g.P(bscale, G4), Offset=g.n("Multiply", group=G4, A=g.n("Multiply", group=G4, A=t, B=g.P(bspd, G4)), B=(-1.0, 0.0, 0.0, 0.0)))
    bn = g.n("GradientNoise", group=G4, preview=True, UV=buv, Scale=1.0)
    band = g.n("Multiply", group=G4, A=g.n("Smoothstep", group=G4, Edge1=0.45, Edge2=0.7, In=bn), B=g.P(bstr, G4))
    col = g.n("Lerp", group=G4, preview=True, A=col, B=g.P(ctop, G4), T=g.n("Multiply", group=G4, A=band, B=d))
    # 5. vetas: líneas horizontales (frac(v*k + ondulación) ~ 0.5) dobladas por ruido y cortadas en tramos
    ww = g.P(wwid, G5)
    wsc = g.P(wscale, G5)
    def wisp(off, kmul, phase):
        wuv = g.n("TilingAndOffset", group=G5, UV=uv, Tiling=g.n("Multiply", group=G5, A=wsc, B=(1.0, 0.0, 0.0, 0.0)),
                  Offset=g.n("Add", group=G5, A=g.n("Multiply", group=G5, A=g.n("Multiply", group=G5, A=t, B=g.P(wspd, G5)), B=(-1.0, 0.0, 0.0, 0.0)), B=off))
        bendn = g.n("GradientNoise", group=G5, UV=wuv, Scale=1.0)                       # ondulación lenta a lo largo de U
        rows = g.n("Add", group=G5, A=g.n("Multiply", group=G5, A=v, B=g.n("Multiply", group=G5, A=g.n("Split", group=G5, In=wsc).o("G"), B=kmul)), B=g.n("Multiply", group=G5, A=g.n("Subtract", group=G5, A=bendn, B=0.5), B=1.6))
        line = g.n("OneMinus", group=G5, preview=True, In=g.n("Smoothstep", group=G5, Edge1=0.0, Edge2=ww, In=g.n("Absolute", group=G5, In=g.n("Subtract", group=G5, A=g.n("Fraction", group=G5, In=g.n("Add", group=G5, A=rows, B=phase)), B=0.5))))
        cuts = g.n("Smoothstep", group=G5, Edge1=0.42, Edge2=0.55, In=g.n("GradientNoise", group=G5, UV=g.n("TilingAndOffset", group=G5, UV=wuv, Tiling=(2.5, 3.0), Offset=(1.7, 4.4)), Scale=1.0))
        return g.n("Multiply", group=G5, A=line, B=cuts)
    wa = wisp((0.0, 0.0, 0.0, 0.0), 1.0, 0.0)
    wb = wisp((7.1, 3.3, 0.0, 0.0), 0.7, 0.37)
    wst = g.P(wstr, G5)
    col = g.n("Lerp", group=G5, A=col, B=g.P(wca, G5), T=g.n("Multiply", group=G5, A=wa, B=wst))
    col = g.n("Lerp", group=G5, preview=True, A=col, B=g.P(wcb, G5), T=g.n("Multiply", group=G5, A=wb, B=g.n("Multiply", group=G5, A=wst, B=0.8)))
    alpha = g.n("Multiply", group=G6, A=mask, B=g.P(opacity, G6))
    g.output(col, alpha)
    return g

# ---------------------------------------------------------------- 4. llama verde (cinta en zigzag)
def llama_verde():
    g = Graph("SG_LlamaVerde")
    tex = g.prop("tex", "Llama pintada (A forma, R núcleo)", "_FlameTex", None, tex_file=TEX("T_Llama_Suave.png"), wrap=("clamp", "clamp"))
    kamp = g.prop("float", "Zigzag: amplitud", "_KinkAmp", 0.10, (0, 0.4), slider=True)
    kfreq = g.prop("float", "Zigzag: pliegues", "_KinkFreq", 2.2)
    kspd = g.prop("float", "Zigzag: velocidad de subida", "_KinkSpeed", 1.0)
    samp = g.prop("float", "Vaivén: amplitud", "_SwayAmp", 0.09, (0, 0.4), slider=True)
    sfreq = g.prop("float", "Vaivén: ondas", "_SwayFreq", 1.0)
    sspd = g.prop("float", "Vaivén: velocidad", "_SwaySpeed", 0.8)
    namp = g.prop("float", "Ruido: amplitud", "_NoiseAmp", 0.06, (0, 0.3), slider=True)
    nscale = g.prop("float", "Ruido: escala", "_NoiseScale", 3.0)
    nspd = g.prop("float", "Ruido: velocidad de subida", "_NoiseSpeed", 0.9)
    erode = g.prop("float", "Erosión (deshilachado)", "_Erode", 0.35, (0, 1), slider=True)
    escale = g.prop("float", "Erosión: escala", "_ErodeScale", 4.0)
    espd = g.prop("float", "Erosión: velocidad", "_ErodeSpeed", 0.7)
    cbody = g.prop("color", "Color del cuerpo", "_ColorBody", (0.24, 0.90, 0.52, 1), hdr=True)
    ccore = g.prop("color", "Color del núcleo", "_ColorCore", (0.60, 1.0, 0.76, 1), hdr=True)
    crim = g.prop("color", "Color del borde", "_ColorRim", (0.58, 1.0, 0.74, 1), hdr=True)
    bright = g.prop("float", "Brillo", "_Brightness", 1.0, (0, 3), slider=True)
    opacity = g.prop("float", "Opacidad", "_Opacity", 0.9, (0, 1), slider=True)

    G1, G2, G3, G4, G5 = "1. UV y tiempo", "2. Desplazamiento lateral (zigzag + vaivén + ruido)", "3. Muestrear la llama pintada", "4. Erosión con ruido que sube", "5. Color y alpha"
    uv = g.n("UV", group=G1)
    sp = g.n("Split", group=G1, In=uv)
    u, v = sp.o("R"), sp.o("G")
    t = g.n("Time", group=G1).o("Time")
    # 2. la llama se dobla: cada altura v se desplaza en x; la base queda anclada
    kph = g.n("Multiply", group=G2, A=g.n("Subtract", group=G2, A=g.n("Multiply", group=G2, A=v, B=g.P(kfreq, G2)), B=g.n("Multiply", group=G2, A=t, B=g.P(kspd, G2))), B=6.2832)
    kink = g.n("Multiply", group=G2, A=g.n("Add", group=G2, A=g.n("Sine", group=G2, preview=True, In=kph), B=g.n("Multiply", group=G2, A=g.n("Sine", group=G2, In=g.n("Multiply", group=G2, A=kph, B=2.0)), B=0.35)), B=g.P(kamp, G2))
    sway = g.n("Multiply", group=G2, A=g.n("Sine", group=G2, In=g.n("Multiply", group=G2, A=g.n("Subtract", group=G2, A=g.n("Multiply", group=G2, A=v, B=g.P(sfreq, G2)), B=g.n("Multiply", group=G2, A=t, B=g.P(sspd, G2))), B=6.2832)), B=g.P(samp, G2))
    nz = g.n("Multiply", group=G2, A=g.n("Subtract", group=G2, A=noise1d(g, g.n("Subtract", group=G2, A=g.n("Multiply", group=G2, A=v, B=g.P(nscale, G2)), B=g.n("Multiply", group=G2, A=t, B=g.P(nspd, G2))), 0.5, G2, preview=True), B=0.5), B=g.n("Multiply", group=G2, A=g.P(namp, G2), B=2.0))
    lateral = g.n("Multiply", group=G2, preview=True, A=g.n("Add", group=G2, A=g.n("Add", group=G2, A=kink, B=sway), B=nz), B=g.n("Smoothstep", group=G2, Edge1=0.05, Edge2=0.45, In=v))
    uvf = g.n("Combine", group=G2, R=g.n("Subtract", group=G2, A=u, B=lateral), G=v).o("RG")
    # 3. textura
    smp = g.n("SampleTexture2D", group=G3, preview=True, Texture=g.P(tex, G3), UV=uvf)
    # 4. erosión: ruido que sube resta alpha, más cuanto más arriba (deshilacha la punta)
    euv = g.n("TilingAndOffset", group=G4, UV=uvf, Tiling=(1.0, 0.6), Offset=g.n("Multiply", group=G4, A=g.n("Multiply", group=G4, A=t, B=g.P(espd, G4)), B=(0.0, -1.0, 0.0, 0.0)))
    en = g.n("GradientNoise", group=G4, preview=True, UV=euv, Scale=g.P(escale, G4))
    er = g.n("Multiply", group=G4, A=g.n("Multiply", group=G4, A=g.n("Subtract", group=G4, A=en, B=0.5), B=g.n("Multiply", group=G4, A=g.P(erode, G4), B=2.0)), B=v)
    shape = g.n("Saturate", group=G4, preview=True, In=g.n("Multiply", group=G4, A=smp.o("A"), B=g.n("Add", group=G4, A=1.0, B=g.n("Multiply", group=G4, A=er, B=2.0))))
    core = g.n("Saturate", group=G4, In=g.n("Multiply", group=G4, A=smp.o("R"), B=g.n("Add", group=G4, A=1.0, B=er)))
    # 5. color: borde -> cuerpo -> núcleo según la intensidad de la forma
    col = g.n("Lerp", group=G5, A=g.P(crim, G5), B=g.P(cbody, G5), T=g.n("Smoothstep", group=G5, Edge1=0.15, Edge2=0.9, In=shape))
    col = g.n("Lerp", group=G5, A=col, B=g.P(ccore, G5), T=core)
    col = g.n("Multiply", group=G5, preview=True, A=col, B=g.P(bright, G5))
    alpha = g.n("Multiply", group=G5, preview=True, A=shape, B=g.P(opacity, G5))
    g.output(col, alpha)
    return g

# ---------------------------------------------------------------- 5. resplandor suave (aditivo)
def resplandor():
    g = Graph("SG_Resplandor", blend="additive")
    col = g.prop("color", "Color", "_Color", (0.30, 0.95, 0.55, 1), hdr=True)
    inten = g.prop("float", "Intensidad", "_Intensity", 0.6, (0, 3), slider=True)
    power = g.prop("float", "Concentración", "_Power", 1.8, (0.2, 8), slider=True)
    fl = g.prop("float", "Parpadeo: cantidad", "_Flicker", 0.12, (0, 1), slider=True)
    fs = g.prop("float", "Parpadeo: velocidad", "_FlickerSpeed", 2.5)
    G1, G2, G3 = "1. Distancia al centro", "2. Caída suave", "3. Parpadeo"
    uv = g.n("UV", group=G1)
    sp = g.n("Split", group=G1, In=uv)
    uv2 = g.n("Combine", group=G1, R=sp.o("R"), G=sp.o("G")).o("RG")       # solo (u, v): el canal w del nodo UV vale 1
    r = g.n("Length", group=G1, preview=True, In=g.n("Subtract", group=G1, A=uv2, B=(0.5, 0.5, 0.0, 0.0)))
    glow = g.n("Multiply", group=G2, preview=True, A=g.n("Power", group=G2, A=g.n("Saturate", group=G2, In=g.n("OneMinus", group=G2, In=g.n("Multiply", group=G2, A=r, B=2.0))), B=g.P(power, G2)), B=g.P(inten, G2))
    t = g.n("Time", group=G3).o("Time")
    fn = noise1d(g, g.n("Multiply", group=G3, A=t, B=g.P(fs, G3)), 0.5, G3)
    flick = g.n("Add", group=G3, A=1.0, B=g.n("Multiply", group=G3, A=g.n("Subtract", group=G3, A=fn, B=0.5), B=g.n("Multiply", group=G3, A=g.P(fl, G3), B=2.0)))
    g.output(g.P(col, G3), g.n("Multiply", group=G3, preview=True, A=glow, B=flick))
    return g

# ---------------------------------------------------------------- 6. chispas / motas (aditivo)
def chispas():
    g = Graph("SG_Chispas", blend="additive")
    cells = g.prop("vec2", "Celdas (columnas, filas)", "_Cells", (10.0, 4.0))
    speed = g.prop("float", "Velocidad de subida", "_Speed", 0.12)
    drift = g.prop("float", "Deriva horizontal", "_Drift", 0.05)
    size = g.prop("float", "Tamaño", "_Size", 0.05, (0.01, 0.5), slider=True)
    sway = g.prop("float", "Vaivén lateral", "_Sway", 0.15, (0, 1), slider=True)
    dens = g.prop("float", "Densidad", "_Density", 0.5, (0, 1), slider=True)
    col = g.prop("color", "Color", "_Color", (0.85, 1.0, 0.96, 1), hdr=True)
    inten = g.prop("float", "Intensidad", "_Intensity", 0.9, (0, 4), slider=True)
    G1, G2, G3, G4, G5 = "1. Celdas", "2. Aleatorios por celda", "3. Trayectoria", "4. Punto y vida", "5. Salida"
    uv = g.n("UV", group=G1)
    t = g.n("Time", group=G1).o("Time")
    uvm = g.n("Add", group=G1, A=uv, B=g.n("Multiply", group=G1, A=g.n("Multiply", group=G1, A=t, B=g.P(drift, G1)), B=(-1.0, 0.0, 0.0, 0.0)))
    uvc = g.n("Multiply", group=G1, A=uvm, B=g.P(cells, G1))
    idc = g.n("Floor", group=G1, In=uvc)
    f = g.n("Fraction", group=G1, preview=True, In=uvc)
    r1 = g.n("RandomRange", group=G2, preview=True, Seed=idc, Min=0.0, Max=1.0)
    r2 = g.n("RandomRange", group=G2, Seed=g.n("Add", group=G2, A=idc, B=(3.7, 9.1, 0.0, 0.0)), Min=0.0, Max=1.0)
    r3 = g.n("RandomRange", group=G2, Seed=g.n("Add", group=G2, A=idc, B=(17.3, 5.9, 0.0, 0.0)), Min=0.0, Max=1.0)
    spd = g.n("Multiply", group=G3, A=g.P(speed, G3), B=g.n("Add", group=G3, A=0.6, B=g.n("Multiply", group=G3, A=r1, B=0.8)))
    life = g.n("Fraction", group=G3, preview=True, In=g.n("Add", group=G3, A=g.n("Multiply", group=G3, A=t, B=spd), B=r2))
    swing = g.n("Sine", group=G3, In=g.n("Add", group=G3, A=g.n("Multiply", group=G3, A=t, B=1.7), B=g.n("Multiply", group=G3, A=r1, B=6.2832)))
    px = g.n("Add", group=G3, A=g.n("Add", group=G3, A=0.5, B=g.n("Multiply", group=G3, A=g.n("Subtract", group=G3, A=r3, B=0.5), B=0.6)), B=g.n("Multiply", group=G3, A=g.n("Multiply", group=G3, A=swing, B=g.P(sway, G3)), B=life))
    pos = g.n("Combine", group=G3, R=px, G=life)
    dist = g.n("Distance", group=G4, preview=True, A=f, B=pos.o("RG"))
    sz = g.P(size, G4)
    dot = g.n("Smoothstep", group=G4, preview=True, Edge1=sz, Edge2=g.n("Multiply", group=G4, A=sz, B=0.3), In=dist)
    fade = g.n("Multiply", group=G4, A=g.n("Smoothstep", group=G4, Edge1=0.0, Edge2=0.2, In=life), B=g.n("OneMinus", group=G4, In=g.n("Smoothstep", group=G4, Edge1=0.6, Edge2=1.0, In=life)))
    active = g.n("Step", group=G4, Edge=g.n("OneMinus", group=G4, In=g.P(dens, G4)), In=r2)
    a = g.n("Multiply", group=G5, A=g.n("Multiply", group=G5, A=dot, B=fade), B=g.n("Multiply", group=G5, A=active, B=g.P(inten, G5)))
    g.output(g.P(col, G5), a)
    return g

# ---------------------------------------------------------------- 7. silueta plana (textura con alpha x color)
def silueta():
    g = Graph("SG_Silueta")
    tex = g.prop("tex", "Silueta (alpha)", "_MainTex", None, tex_file=TEX("T_Silueta_Ciudad.png"), wrap=("clamp", "clamp"))
    col = g.prop("color", "Color", "_Color", (0.36, 0.09, 0.22, 1))
    G1 = "1. Textura con alpha teñida"
    smp = g.n("SampleTexture2D", group=G1, preview=True, Texture=g.P(tex, G1), UV=g.n("UV", group=G1))
    cc = g.P(col, G1)
    alpha = g.n("Multiply", group=G1, A=smp.o("A"), B=g.n("Split", group=G1, In=cc).o("A"))
    g.output(cc, alpha)
    return g

ALL = {"humo_rojo": humo_rojo, "estela_humo": estela_humo, "cielo_rojo": cielo_rojo, "niebla_verde": niebla_verde, "llama_verde": llama_verde,
       "resplandor": resplandor, "chispas": chispas, "silueta": silueta}
