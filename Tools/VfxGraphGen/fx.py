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
TWO_PI = 6.2832

def ribbon_deformer(g, G, wbase, wtop, wpow, taper_in, taper_out, turns, phase, spin, tn_amp, tn_scale, tn_speed, bend, sway_amp, sway_freq, sway_speed,
                    osc_amp=None, osc_speed=None, osc_waves=None, shear=None, bend_start=None, bend_end=None, curl=None, wneck=None, wrap=None, neck=None,
                    twist_pivot=None, wave=None, bend2=None):
    """Construye en el vértice una cinta retorcida y doblada a partir de las UV de una tira plana.
    UV.x = a lo largo (0 base, 1 punta); UV.y = a lo ancho (0..1).
    1) ancho según la altura, 2) torsión alrededor del eje (gira con el tiempo), 3) doblez en arco, 4) vaivén,
    5) (opcional) enrollado: la parte que queda a un lado de un eje se enrolla hacia atrás alrededor de él.
    Devuelve (posición objeto, normal objeto, a, c01, t)."""
    uv = g.n("UV", group=G)
    sp = g.n("Split", group=G, In=uv)
    a, c01 = sp.o("R"), sp.o("G")
    t = g.n("Time", group=G).o("Time")
    c = g.n("Subtract", group=G, A=c01, B=0.5)
    # 1) ancho: de la base a la punta, con puntas afiladas opcionales
    aw = a if wneck is None else g.n("Saturate", group=G, In=g.n("Divide", group=G, A=a, B=g.P(wneck, G)))   # el ancho cambia hasta el "cuello" y luego se mantiene
    w = g.n("Lerp", group=G, A=g.P(wbase, G), B=g.P(wtop, G), T=g.n("Power", group=G, A=aw, B=g.P(wpow, G)))
    taper = g.n("Multiply", group=G, A=g.n("Smoothstep", group=G, Edge1=0.0, Edge2=g.P(taper_in, G), In=a),
                B=g.n("OneMinus", group=G, In=g.n("Smoothstep", group=G, Edge1=g.n("OneMinus", group=G, In=g.P(taper_out, G)), Edge2=1.0, In=a)))
    wt = g.n("Multiply", group=G, A=w, B=taper)
    if wave is not None:
        # 0) PAÑUELO: una onda lenta recorre la cinta de la base a la punta (fase = 2π(ondas·a − velocidad·t)).
        #    Mueve el eje hacia la cámara y de lado, y cambia lo ahuecada que está la tela. La base queda quieta.
        GV = wave["group"]
        wph = g.n("Multiply", group=GV, A=g.n("Subtract", group=GV, A=g.n("Multiply", group=GV, A=a, B=g.P(wave["count"], GV)),
                  B=g.n("Multiply", group=GV, A=t, B=g.P(wave["speed"], GV))), B=TWO_PI)
        wenv = g.n("Smoothstep", group=GV, Edge1=0.0, Edge2=g.P(wave["base"], GV), In=a)
    if curl is None:
        x = g.n("Multiply", group=G, A=c, B=wt)
        sec, secn = g.n("Combine", group=G, R=x, G=0.0, B=0.0).o("RGB"), (0.0, 0.0, -1.0)
    else:
        # 1b) curvatura transversal: la sección no es una línea recta sino un arco de _Curl grados (180 = medio tubo).
        #     Los bordes se van hacia atrás: se ven de canto (siluetas) y las hebras se curvan al acercarse a ellos.
        cdeg = g.P(curl, G)
        if wave is not None:      # la tela se ahueca y se aplana al pasar la onda
            # (0.5 + 0.5·seno): siempre ≥ 0, así la curvatura nunca pasa por cero (evita dividir por cero)
            cup01 = g.n("Add", group=GV, A=0.5, B=g.n("Multiply", group=GV, A=g.n("Sine", group=GV, In=g.n("Add", group=GV, A=wph, B=0.9)), B=0.5))
            cdeg = g.n("Add", group=GV, A=cdeg, B=g.n("Multiply", group=GV, A=g.n("Multiply", group=GV, A=cup01, B=g.P(wave["cup"], GV)), B=wenv))
        crad = g.n("Add", group=G, A=g.n("Multiply", group=G, A=cdeg, B=0.0174533), B=0.0001)   # grados -> radianes (+0.0001: con 0 sigue plana)
        th_c = g.n("Multiply", group=G, A=c, B=crad)
        kap = g.n("Divide", group=G, A=crad, B=g.n("Add", group=G, A=wt, B=0.0001))
        sth, cth = g.n("Sine", group=G, In=th_c), g.n("Cosine", group=G, In=th_c)
        x = g.n("Divide", group=G, A=sth, B=kap)
        zc = g.n("Divide", group=G, A=g.n("OneMinus", group=G, In=cth), B=kap)
        sec = g.n("Combine", group=G, R=x, G=0.0, B=zc).o("RGB")
        secn = g.n("Combine", group=G, R=sth, G=0.0, B=g.n("Negate", group=G, In=cth)).o("RGB")
    # eje del tubo (pivote de todas las torsiones): el centro del arco; con poca curvatura tiende a 0 (la propia cinta)
    if curl is not None:
        zpiv = g.n("Multiply", group=G, A=g.n("Divide", group=G, A=wt, B=crad), B=g.n("Smoothstep", group=G, Edge1=0.0, Edge2=1.0, In=crad))
        piv = g.n("Combine", group=G, R=0.0, G=0.0, B=zpiv).o("RGB")
    else:
        zpiv, piv = None, None
    if neck is not None:
        # 1c) CUELLO (toalla retorcida): alrededor de _NeckPos la sección (el "anillo") se achica, se aplasta en elipse
        #     y gira _NeckTwist vueltas alrededor del centro del tubo. Con el tiempo el cuello respira (se retuerce y se
        #     suelta un poco) y el eje de la elipse va girando, así el anillo central se deforma mientras sube el humo.
        GN = neck["group"]
        npos, nsize = g.P(neck["pos"], GN), g.P(neck["size"], GN)
        dn = g.n("Divide", group=GN, A=g.n("Absolute", group=GN, In=g.n("Subtract", group=GN, A=a, B=npos)), B=g.n("Maximum", group=GN, A=nsize, B=0.001))
        bump = g.n("OneMinus", group=GN, preview=True, In=g.n("Smoothstep", group=GN, Edge1=0.0, Edge2=1.0, In=dn))     # 1 en el cuello, 0 fuera
        ramp = g.n("Smoothstep", group=GN, Edge1=g.n("Subtract", group=GN, A=npos, B=nsize), Edge2=g.n("Add", group=GN, A=npos, B=nsize), In=a)   # 0 antes, 1 después
        osc = g.n("Sine", group=GN, In=g.n("Multiply", group=GN, A=g.n("Multiply", group=GN, A=t, B=g.P(neck["speed"], GN)), B=TWO_PI))
        swing = g.P(neck["swing"], GN)
        # giro total al cruzar el cuello + respiración solo dentro del cuello (el techo no se mueve de sitio)
        nphi = g.n("Multiply", group=GN, A=g.n("Add", group=GN, A=g.n("Multiply", group=GN, A=g.P(neck["twist"], GN), B=ramp),
                   B=g.n("Multiply", group=GN, A=g.n("Multiply", group=GN, A=swing, B=osc), B=bump)), B=TWO_PI)
        # el anillo se achica (y respira)
        nscl = g.n("OneMinus", group=GN, In=g.n("Multiply", group=GN, A=g.n("Multiply", group=GN, A=g.P(neck["pinch"], GN), B=bump),
                   B=g.n("Add", group=GN, A=1.0, B=g.n("Multiply", group=GN, A=g.n("Multiply", group=GN, A=swing, B=osc), B=0.5))))
        nsq = g.n("Multiply", group=GN, A=g.P(neck["squash"], GN), B=bump)
        # eje de la elipse: gira despacio con el tiempo
        psi = g.n("Multiply", group=GN, A=g.n("Multiply", group=GN, A=t, B=g.n("Multiply", group=GN, A=g.P(neck["speed"], GN), B=0.7)), B=TWO_PI)
        # el giro y el aplastado se hacen alrededor del eje del tubo
        q = sec if piv is None else g.n("Subtract", group=GN, A=sec, B=piv)
        q = g.n("RotateAboutAxis", group=GN, In=q, Axis=(0.0, 1.0, 0.0), Rotation=g.n("Negate", group=GN, In=psi))
        sv = g.n("Combine", group=GN, R=g.n("Multiply", group=GN, A=nscl, B=g.n("Add", group=GN, A=1.0, B=nsq)), G=1.0,
                 B=g.n("Multiply", group=GN, A=nscl, B=g.n("Subtract", group=GN, A=1.0, B=nsq))).o("RGB")
        q = g.n("Multiply", group=GN, A=q, B=sv)
        rot = g.n("Add", group=GN, A=psi, B=nphi)
        q = g.n("RotateAboutAxis", group=GN, In=q, Axis=(0.0, 1.0, 0.0), Rotation=rot)
        sec = q if piv is None else g.n("Add", group=GN, A=q, B=piv)
        # la normal sigue la misma deformación (escala inversa) y el mismo giro
        nq = g.n("RotateAboutAxis", group=GN, In=secn, Axis=(0.0, 1.0, 0.0), Rotation=g.n("Negate", group=GN, In=psi))
        nq = g.n("Normalize", group=GN, In=g.n("Divide", group=GN, A=nq, B=sv))
        secn = g.n("RotateAboutAxis", group=GN, In=nq, Axis=(0.0, 1.0, 0.0), Rotation=rot)
    y = a
    # 2) torsión: ángulo = (vueltas·a + fase + giro·t)·2π + ruido lento
    ang = g.n("Add", group=G, A=g.n("Add", group=G, A=g.n("Multiply", group=G, A=a, B=g.P(turns, G)), B=g.P(phase, G)), B=g.n("Multiply", group=G, A=t, B=g.P(spin, G)))
    tn = noise1d(g, g.n("Subtract", group=G, A=g.n("Multiply", group=G, A=a, B=g.P(tn_scale, G)), B=g.n("Multiply", group=G, A=t, B=g.P(tn_speed, G))), 0.5, G)
    ang = g.n("Add", group=G, A=ang, B=g.n("Multiply", group=G, A=g.n("Subtract", group=G, A=tn, B=0.5), B=g.P(tn_amp, G)))
    if osc_amp is not None:
        # balanceo: la torsión va y viene como una ola que recorre la cinta (la sábana "rueda" sin dar la vuelta completa)
        oph = g.n("Multiply", group=G, A=g.n("Add", group=G, A=g.n("Multiply", group=G, A=t, B=g.P(osc_speed, G)), B=g.n("Multiply", group=G, A=a, B=g.P(osc_waves, G))), B=TWO_PI)
        ang = g.n("Add", group=G, A=ang, B=g.n("Multiply", group=G, A=g.n("Sine", group=G, In=oph), B=g.P(osc_amp, G)))
    theta = g.n("Multiply", group=G, A=ang, B=TWO_PI)
    # la torsión gira la sección alrededor de un pivote: 0 = el frente de la sábana, 1 = el eje del tubo (con cuello
    #    hay que usar 1: después de girar el anillo, el frente queda lejos y un giro pequeño movería todo el techo)
    if piv is None or twist_pivot is None:
        off = g.n("RotateAboutAxis", group=G, In=sec, Axis=(0.0, 1.0, 0.0), Rotation=theta)
    else:
        tpiv = g.n("Multiply", group=G, A=piv, B=g.P(twist_pivot, G))
        off = g.n("Add", group=G, A=g.n("RotateAboutAxis", group=G, In=g.n("Subtract", group=G, A=sec, B=tpiv), Axis=(0.0, 1.0, 0.0), Rotation=theta), B=tpiv)
    nrm = g.n("RotateAboutAxis", group=G, In=secn, Axis=(0.0, 1.0, 0.0), Rotation=theta)
    if wave is not None:
        # el eje de la cinta ondula: hacia la cámara (Z) y de lado (X). Derivadas para inclinar la normal igual.
        sz, cz = g.n("Sine", group=GV, In=wph), g.n("Cosine", group=GV, In=wph)
        ph2 = g.n("Add", group=GV, A=wph, B=g.P(wave["lag"], GV))
        sx, cx = g.n("Sine", group=GV, In=ph2), g.n("Cosine", group=GV, In=ph2)
        az = g.n("Multiply", group=GV, A=g.P(wave["amp_z"], GV), B=wenv); ax = g.n("Multiply", group=GV, A=g.P(wave["amp_x"], GV), B=wenv)
        k2 = g.n("Multiply", group=GV, A=g.P(wave["count"], GV), B=TWO_PI)
        dz = g.n("Multiply", group=GV, A=g.n("Multiply", group=GV, A=az, B=k2), B=cz)
        dx = g.n("Multiply", group=GV, A=g.n("Multiply", group=GV, A=ax, B=k2), B=cx)
        off = g.n("Add", group=GV, A=off, B=g.n("Combine", group=GV, R=g.n("Multiply", group=GV, A=ax, B=sx), G=0.0, B=g.n("Multiply", group=GV, A=az, B=sz)).o("RGB"))
        ns = g.n("Split", group=GV, In=nrm)
        ny = g.n("Negate", group=GV, In=g.n("Add", group=GV, A=g.n("Multiply", group=GV, A=ns.o("R"), B=dx), B=g.n("Multiply", group=GV, A=ns.o("B"), B=dz)))
        nrm = g.n("Normalize", group=GV, In=g.n("Add", group=GV, A=nrm, B=g.n("Combine", group=GV, R=0.0, G=ny, B=0.0).o("RGB")))
    # 3) doblez: la línea central es recta hasta _BendStart, gira _Bend radianes en arco hasta _BendEnd y luego
    #    sigue recta en la última dirección (con 0 y 1 es un arco uniforme en toda la cinta). La sección gira con ella.
    ys_ = g.P(bend_start, G); ye_ = g.P(bend_end, G)
    span = g.n("Maximum", group=G, A=g.n("Subtract", group=G, A=ye_, B=ys_), B=0.001)
    B = g.n("Divide", group=G, A=g.n("Add", group=G, A=g.P(bend, G), B=0.0001), B=span)      # curvatura dentro del arco
    yin = g.n("Minimum", group=G, A=y, B=ys_)                                                 # tramo recto inicial
    yarc = g.n("Clamp", group=G, In=g.n("Subtract", group=G, A=y, B=ys_), Min=0.0, Max=span)  # tramo en arco
    yout = g.n("Maximum", group=G, A=g.n("Subtract", group=G, A=y, B=ye_), B=0.0)            # tramo recto final
    phi = g.n("Multiply", group=G, A=yarc, B=B)
    sphi, cphi = g.n("Sine", group=G, In=phi), g.n("Cosine", group=G, In=phi)
    spine = g.n("Combine", group=G, R=g.n("Add", group=G, A=g.n("Divide", group=G, A=g.n("OneMinus", group=G, In=cphi), B=B), B=g.n("Multiply", group=G, A=yout, B=sphi)),
                G=g.n("Add", group=G, A=g.n("Add", group=G, A=yin, B=g.n("Divide", group=G, A=sphi, B=B)), B=g.n("Multiply", group=G, A=yout, B=cphi)), B=0.0).o("RGB")
    if bend2 is not None:
        # 3b) SEGUNDA CURVA: más arriba la cinta vuelve a girar (_Bend2 radianes entre _Bend2Start y _Bend2End).
        #     Sirve para que una tela muy larga salga de cuadro por donde queremos en vez de terminar a la vista.
        GB = bend2["group"]
        b1 = g.P(bend, G)                                   # dirección al terminar la primera curva
        s2_, e2_ = g.P(bend2["start"], GB), g.P(bend2["end"], GB)
        span2 = g.n("Maximum", group=GB, A=g.n("Subtract", group=GB, A=e2_, B=s2_), B=0.001)
        k2 = g.n("Divide", group=GB, A=g.n("Add", group=GB, A=g.P(bend2["angle"], GB), B=0.0001), B=span2)
        # el tramo recto después de la primera curva se corta donde empieza la segunda
        mid = g.n("Clamp", group=GB, In=g.n("Subtract", group=GB, A=y, B=ye_), Min=0.0, Max=g.n("Maximum", group=GB, A=g.n("Subtract", group=GB, A=s2_, B=ye_), B=0.0))
        d3 = g.n("Clamp", group=GB, In=g.n("Subtract", group=GB, A=y, B=s2_), Min=0.0, Max=span2)
        d4 = g.n("Maximum", group=GB, A=g.n("Subtract", group=GB, A=y, B=e2_), B=0.0)
        a2 = g.n("Add", group=GB, A=b1, B=g.n("Multiply", group=GB, A=k2, B=d3))                     # ángulo dentro de la segunda curva
        sb1, cb1 = g.n("Sine", group=GB, In=b1), g.n("Cosine", group=GB, In=b1)
        sa2, ca2 = g.n("Sine", group=GB, In=a2), g.n("Cosine", group=GB, In=a2)
        # posición = primera curva (con su tramo recto recortado) + arco 2 + tramo recto final
        arc2 = g.n("Combine", group=GB, R=g.n("Divide", group=GB, A=g.n("Subtract", group=GB, A=cb1, B=ca2), B=k2),
                   G=g.n("Divide", group=GB, A=g.n("Subtract", group=GB, A=sa2, B=sb1), B=k2), B=0.0).o("RGB")
        tail = g.n("Multiply", group=GB, A=g.n("Combine", group=GB, R=sa2, G=ca2, B=0.0).o("RGB"), B=d4)
        corr = g.n("Multiply", group=GB, A=g.n("Combine", group=GB, R=sphi, G=cphi, B=0.0).o("RGB"), B=g.n("Subtract", group=GB, A=yout, B=mid))
        spine = g.n("Add", group=GB, A=g.n("Add", group=GB, A=g.n("Subtract", group=GB, A=spine, B=corr), B=arc2), B=tail)
        phi = g.n("Add", group=GB, A=phi, B=g.n("Multiply", group=GB, A=k2, B=d3))
    nphi = g.n("Negate", group=G, In=phi)
    off2 = g.n("RotateAboutAxis", group=G, In=off, Axis=(0.0, 0.0, 1.0), Rotation=nphi)
    nrm2 = g.n("RotateAboutAxis", group=G, In=nrm, Axis=(0.0, 0.0, 1.0), Rotation=nphi)
    # 4) vaivén: ruido lento a lo largo, crece hacia la punta
    fr = g.P(sway_freq, G); spd = g.P(sway_speed, G)
    s1 = g.n("Subtract", group=G, A=noise1d(g, g.n("Subtract", group=G, A=g.n("Multiply", group=G, A=a, B=fr), B=g.n("Multiply", group=G, A=t, B=spd)), 2.5, G), B=0.5)
    s2 = g.n("Subtract", group=G, A=noise1d(g, g.n("Subtract", group=G, A=g.n("Multiply", group=G, A=a, B=fr), B=g.n("Multiply", group=G, A=t, B=spd)), 7.5, G), B=0.5)
    amt = g.n("Multiply", group=G, A=g.n("Multiply", group=G, A=g.P(sway_amp, G), B=2.0), B=g.n("Power", group=G, A=a, B=1.5))
    sway = g.n("Multiply", group=G, A=g.n("Combine", group=G, R=s1, G=0.0, B=s2).o("RGB"), B=amt)
    pos = g.n("Add", group=G, A=g.n("Add", group=G, A=spine, B=off2), B=sway)
    if shear is not None:
        # inclinación (cizalla): cada punto se desplaza a la derecha en proporción a su altura. Así las hebras suben
        # en diagonal pero la base de la sábana sigue horizontal (como el humo que sale de una fila de tejados)
        psh = g.n("Split", group=G, In=pos)
        pos = g.n("Add", group=G, A=pos, B=g.n("Combine", group=G, R=g.n("Multiply", group=G, A=psh.o("G"), B=g.P(shear, G)), G=0.0, B=0.0).o("RGB"))
        nsh = g.n("Split", group=G, In=nrm2)
        nrm2 = g.n("Normalize", group=G, In=g.n("Combine", group=G, R=nsh.o("R"), G=g.n("Subtract", group=G, A=nsh.o("G"), B=g.n("Multiply", group=G, A=nsh.o("R"), B=g.P(shear, G))), B=nsh.o("B")).o("RGB"))
    if wrap is None:
        return pos, nrm2, a, c01, t
    # 5) ENROLLADO: un eje recto (inclinado _WrapAxisAngle respecto al eje Y del objeto) parte la sábana en dos.
    #    Lo que queda del lado derecho del eje se enrolla hacia atrás (lejos de la cámara) sobre un cilindro de
    #    radio R; pasado el ángulo máximo sigue recto. Las hebras que cruzan el eje en diagonal se curvan hasta
    #    quedar verticales en la silueta y desaparecen por detrás: así se ve que el humo "se mete por detrás girando".
    GW = wrap["group"]
    beta = g.n("Multiply", group=GW, A=g.P(wrap["axis_angle"], GW), B=0.0174533)
    sb, cb = g.n("Sine", group=GW, In=beta), g.n("Cosine", group=GW, In=beta)
    psp = g.n("Split", group=GW, In=pos)
    # distancia (con signo) de cada punto al eje, medida en el plano XY del objeto
    cswing = g.n("Multiply", group=GW, A=g.n("Sine", group=GW, In=g.n("Add", group=GW, A=g.n("Multiply", group=GW, A=g.n("Multiply", group=GW, A=t, B=g.P(wrap["swing_speed"], GW)), B=TWO_PI), B=1.3)),
                 B=g.P(wrap["center_swing"], GW))
    u = g.n("Subtract", group=GW, A=g.n("Add", group=GW, A=g.n("Multiply", group=GW, A=psp.o("R"), B=cb), B=g.n("Multiply", group=GW, A=psp.o("G"), B=sb)),
            B=g.n("Add", group=GW, A=g.P(wrap["center"], GW), B=cswing))
    dp = g.n("Maximum", group=GW, A=u, B=0.0)
    # ángulo del enrollado: valor base + balanceo lento; se suelta por encima de cierta ALTURA (Y del objeto):
    #    abajo está enrollado del todo y arriba la sábana sigue hacia la derecha (el "techo" del humo)
    aswing = g.n("Multiply", group=GW, A=g.n("Sine", group=GW, In=g.n("Multiply", group=GW, A=g.n("Multiply", group=GW, A=t, B=g.P(wrap["swing_speed"], GW)), B=TWO_PI)), B=g.P(wrap["swing"], GW))
    wfade = g.n("OneMinus", group=GW, In=g.n("Smoothstep", group=GW, Edge1=g.P(wrap["fade_start"], GW), Edge2=g.P(wrap["fade_end"], GW), In=psp.o("G")))
    wphi = g.n("Add", group=GW, A=g.n("Multiply", group=GW, A=g.n("Multiply", group=GW, A=g.n("Add", group=GW, A=g.P(wrap["angle"], GW), B=aswing), B=0.0174533), B=wfade), B=0.0001)
    R = g.n("Maximum", group=GW, A=g.P(wrap["radius"], GW), B=0.001)
    Rphi = g.n("Multiply", group=GW, A=R, B=wphi)
    s_ = g.n("Minimum", group=GW, A=dp, B=Rphi)                                  # tramo sobre el cilindro
    r_ = g.n("Maximum", group=GW, A=g.n("Subtract", group=GW, A=dp, B=Rphi), B=0.0)  # tramo recto después
    al = g.n("Divide", group=GW, A=s_, B=R)                                      # ángulo girado en cada punto
    sa, ca = g.n("Sine", group=GW, In=al), g.n("Cosine", group=GW, In=al)
    spp, cpp = g.n("Sine", group=GW, In=wphi), g.n("Cosine", group=GW, In=wphi)
    inplane = g.n("Subtract", group=GW, A=g.n("Add", group=GW, A=g.n("Multiply", group=GW, A=R, B=sa), B=g.n("Multiply", group=GW, A=r_, B=cpp)), B=dp)
    depth = g.n("Add", group=GW, A=g.n("Multiply", group=GW, A=R, B=g.n("OneMinus", group=GW, In=ca)), B=g.n("Multiply", group=GW, A=r_, B=spp))
    shift = g.n("Combine", group=GW, R=g.n("Multiply", group=GW, A=cb, B=inplane), G=g.n("Multiply", group=GW, A=sb, B=inplane), B=depth).o("RGB")
    pos = g.n("Add", group=GW, A=pos, B=shift)
    # la normal gira lo mismo que la superficie alrededor del eje (cara trasera visible pasado 90°)
    axis = g.n("Combine", group=GW, R=g.n("Negate", group=GW, In=sb), G=cb, B=0.0).o("RGB")
    nrm2 = g.n("RotateAboutAxis", group=GW, In=nrm2, Axis=axis, Rotation=g.n("Negate", group=GW, In=al))
    return pos, nrm2, a, c01, t

def bend2_props(g, group, angle=0.0, start=0.6, end=0.8):
    return dict(group=group,
        angle=g.prop("float", "Segunda curva: giro (radianes, positivo = a la derecha)", "_Bend2", angle, (-3, 3), slider=True),
        start=g.prop("float", "Segunda curva: dónde empieza (a lo largo)", "_Bend2Start", start, (0, 1), slider=True),
        end=g.prop("float", "Segunda curva: dónde termina (a lo largo)", "_Bend2End", end, (0, 1), slider=True))

def wave_props(g, group, amp_z=0.0, amp_x=0.0, count=1.0, speed=0.03, lag=1.6, cup=0.0, base=0.3):
    return dict(group=group,
        amp_z=g.prop("float", "Pañuelo: onda hacia la cámara (fracción del largo)", "_WaveAmpZ", amp_z, (0, 0.4), slider=True),
        amp_x=g.prop("float", "Pañuelo: onda de lado (fracción del largo)", "_WaveAmpX", amp_x, (0, 0.4), slider=True),
        count=g.prop("float", "Pañuelo: ondas a lo largo", "_WaveCount", count, (0, 4), slider=True),
        speed=g.prop("float", "Pañuelo: velocidad de la onda (ondas por segundo)", "_WaveSpeed", speed),
        lag=g.prop("float", "Pañuelo: desfase entre la onda de lado y la de cámara (radianes)", "_WaveLag", lag, (0, 6.3), slider=True),
        cup=g.prop("float", "Pañuelo: cuánto se ahueca la tela al pasar la onda (grados)", "_WaveCup", cup, (0, 180), slider=True),
        base=g.prop("float", "Pañuelo: largo de la base quieta", "_WaveBase", base, (0.01, 1), slider=True))

def neck_props(g, group, pos=0.4, size=0.15, pinch=0.0, twist=0.0, squash=0.0, speed=0.05, swing=0.25):
    return dict(group=group,
        pos=g.prop("float", "Cuello: posición a lo largo", "_NeckPos", pos, (0, 1), slider=True),
        size=g.prop("float", "Cuello: largo de la zona retorcida", "_NeckSize", size, (0.01, 0.5), slider=True),
        pinch=g.prop("float", "Cuello: cuánto se achica el anillo (0 = nada)", "_NeckPinch", pinch, (0, 0.9), slider=True),
        twist=g.prop("float", "Cuello: vueltas de torsión al cruzarlo", "_NeckTwist", twist, (-2, 2), slider=True),
        squash=g.prop("float", "Cuello: aplastado del anillo (elipse)", "_NeckSquash", squash, (0, 0.8), slider=True),
        speed=g.prop("float", "Cuello: velocidad de la respiración", "_NeckSpeed", speed),
        swing=g.prop("float", "Cuello: cuánto respira (vueltas y achique)", "_NeckSwing", swing, (0, 1), slider=True))

def wrap_props(g, group, axis_angle=30.0, center=0.2, radius=0.06, angle=0.0, swing=0.0, center_swing=0.0, swing_speed=0.03, fade_start=0.35, fade_end=0.7):
    return dict(group=group,
        axis_angle=g.prop("float", "Enrollado: inclinación del eje (grados, compensa la rotación Z del objeto)", "_WrapAxisAngle", axis_angle, (-90, 90), slider=True),
        center=g.prop("float", "Enrollado: posición del eje (unidades del objeto)", "_WrapCenter", center, (-1, 1), slider=True),
        radius=g.prop("float", "Enrollado: radio del cilindro", "_WrapRadius", radius, (0.001, 0.5), slider=True),
        angle=g.prop("float", "Enrollado: ángulo (grados; 0 = plano, 180 = vuelve por detrás)", "_WrapAngle", angle, (0, 360), slider=True),
        swing=g.prop("float", "Enrollado: balanceo del ángulo (grados)", "_WrapSwing", swing, (0, 90), slider=True),
        center_swing=g.prop("float", "Enrollado: balanceo del eje (unidades)", "_WrapCenterSwing", center_swing, (0, 0.3), slider=True),
        swing_speed=g.prop("float", "Enrollado: velocidad del balanceo", "_WrapSwingSpeed", swing_speed),
        fade_start=g.prop("float", "Enrollado: empieza a soltarse (altura Y del objeto)", "_WrapFadeStart", fade_start, (-0.5, 1.5), slider=True),
        fade_end=g.prop("float", "Enrollado: suelto del todo (altura Y del objeto)", "_WrapFadeEnd", fade_end, (-0.5, 1.5), slider=True))

def ribbon_props(g, wbase, wtop, wpow, taper_in, taper_out, turns, phase, spin, tn_amp, bend, sway_amp):
    return dict(
        wbase=g.prop("float", "Forma: ancho en la base", "_WidthBase", wbase, (0, 3), slider=True),
        wtop=g.prop("float", "Forma: ancho en la punta", "_WidthTop", wtop, (0, 1.5), slider=True),
        wpow=g.prop("float", "Forma: curva del ancho", "_WidthPow", wpow, (0.1, 4), slider=True),
        wneck=g.prop("float", "Forma: dónde llega al ancho de la punta (cuello)", "_WidthNeck", 1.0, (0.05, 1), slider=True),
        taper_in=g.prop("float", "Forma: afilar la base", "_TaperIn", taper_in, (0.001, 0.5), slider=True),
        taper_out=g.prop("float", "Forma: afilar la punta", "_TaperOut", taper_out, (0.001, 0.5), slider=True),
        turns=g.prop("float", "Torsión: vueltas a lo largo", "_TwistTurns", turns, (-3, 3), slider=True),
        phase=g.prop("float", "Torsión: fase inicial (vueltas)", "_TwistPhase", phase, (-1, 1), slider=True),
        spin=g.prop("float", "Torsión: velocidad de giro (vueltas/s)", "_SpinSpeed", spin),
        tn_amp=g.prop("float", "Torsión: irregularidad", "_TwistNoise", tn_amp, (0, 1), slider=True),
        tn_scale=g.prop("float", "Torsión: escala de la irregularidad", "_TwistNoiseScale", 2.0),
        tn_speed=g.prop("float", "Torsión: velocidad de la irregularidad", "_TwistNoiseSpeed", 0.05),
        bend=g.prop("float", "Doblez: giro total (radianes)", "_Bend", bend, (-4, 4), slider=True),
        bend_start=g.prop("float", "Doblez: dónde empieza la curva (a lo largo)", "_BendStart", 0.0, (0, 1), slider=True),
        bend_end=g.prop("float", "Doblez: dónde termina la curva (a lo largo; 1 = toda la cinta)", "_BendEnd", 1.0, (0, 1), slider=True),
        sway_amp=g.prop("float", "Vaivén: amplitud", "_SwayAmp", sway_amp, (0, 0.3), slider=True),
        sway_freq=g.prop("float", "Vaivén: ondas a lo largo", "_SwayFreq", 1.5),
        sway_speed=g.prop("float", "Vaivén: velocidad", "_SwaySpeed", 0.05),
        osc_amp=g.prop("float", "Balanceo de la torsión: amplitud (vueltas)", "_RollAmp", 0.06, (0, 0.5), slider=True),
        osc_speed=g.prop("float", "Balanceo de la torsión: velocidad", "_RollSpeed", 0.05),
        osc_waves=g.prop("float", "Balanceo de la torsión: ondas a lo largo", "_RollWaves", 0.7),
        shear=g.prop("float", "Forma: inclinación de las hebras (cizalla)", "_Shear", 0.0, (-2, 2), slider=True),
        curl=g.prop("float", "Forma: curvatura transversal (grados; 0 = plana, 180 = medio tubo)", "_Curl", 0.0, (0, 330), slider=True),
        twist_pivot=g.prop("float", "Torsión: pivote (0 = frente de la sábana, 1 = eje del tubo)", "_TwistPivot", 0.0, (0, 1), slider=True),
    )

# ---------------------------------------------------------------- 1. velo de humo (sábana retorcida)
def velo_humo():
    g = Graph("SG_VeloHumo", surface="opaque", render_face="both", alpha_clip=True)
    rp = ribbon_props(g, wbase=0.42, wtop=0.46, wpow=1.0, taper_in=0.01, taper_out=0.05, turns=0.10, phase=0.0, spin=0.0, tn_amp=0.05, bend=0.5, sway_amp=0.012)
    hc = g.prop("color", "Destello: color", "_GlowColor", (0.980, 0.400, 0.380, 1))
    hp = g.prop("float", "Destello: posición a lo ancho", "_GlowPos", 0.9, (0, 1), slider=True)
    fscale = g.prop("float", "Flujo: escala a lo largo", "_FlowScale", 3.0)
    flow = g.prop("float", "Flujo: velocidad de subida", "_FlowSpeed", 0.09)
    fpow = g.prop("float", "Flujo: frenado hacia la punta (1 = constante, 2 = 4 veces más lento arriba)", "_FlowPow", 1.0, (0.5, 3), slider=True)
    nb = g.prop("float", "Bandas: cantidad a lo ancho", "_Bands", 5.0)
    skew = g.prop("float", "Hebras: inclinación respecto al eje (hélice; negativo = suben a la derecha)", "_BandSkew", 0.45, (-2, 2), slider=True)
    spin = g.prop("float", "Hebras: giro (deslizamiento de lado, anchos/s)", "_BandSpin", 0.0135, (-0.1, 0.1), slider=True)
    wob = g.prop("float", "Bandas: ondulación de los bordes", "_BandWobble", 0.09, (0, 0.3), slider=True)
    wobs = g.prop("float", "Bandas: escala de la ondulación", "_BandWobbleScale", 1.3)
    warpv = g.prop("float", "Bandas: variación de ancho", "_BandWidthVar", 2.0, (0, 4), slider=True)
    shadeg = g.prop("float", "Bandas: degradado a lo ancho (luz de un lado)", "_AcrossShade", 0.10, (0, 0.5), slider=True)
    cdark = g.prop("color", "Bandas: color oscuro", "_ColorDark", (0.730, 0.100, 0.300, 1))
    clight = g.prop("color", "Bandas: color claro", "_ColorLight", (0.805, 0.150, 0.318, 1))
    cvl = g.prop("color", "Bandas: color muy claro", "_ColorVeryLight", (0.860, 0.225, 0.340, 1))
    vlp = g.prop("float", "Bandas: cuántas son muy claras", "_VeryLightAmount", 0.3, (0, 1), slider=True)
    tvs = g.prop("float", "Trazos: escala del cambio de tono a lo largo de la hebra", "_ToneScale", 0.6)
    tva = g.prop("float", "Trazos: cuánto cambia el tono a lo largo (0 = banda lisa)", "_ToneVar", 0.0, (0, 2), slider=True)
    lcol = g.prop("color", "Líneas: color", "_LineColor", (0.974, 0.388, 0.392, 1))
    lw = g.prop("float", "Líneas: grosor (fracción de banda)", "_LineWidth", 0.035, (0, 0.3), slider=True)
    lp = g.prop("float", "Líneas: cuántos bordes tienen línea", "_LineAmount", 0.6, (0, 1), slider=True)
    lb = g.prop("float", "Líneas: cortes", "_LineBreaks", 0.35, (0, 1), slider=True)
    fn = g.prop("float", "Líneas finas: densidad", "_FineDensity", 3.0)
    fs = g.prop("float", "Líneas finas: intensidad", "_FineStrength", 0.45, (0, 1), slider=True)

    hw = g.prop("float", "Destello: grosor", "_GlowWidth", 0.045, (0, 0.3), slider=True)
    hs = g.prop("float", "Destello: intensidad", "_GlowStrength", 1.0, (0, 1), slider=True)
    btint = g.prop("color", "Cara trasera: tinte", "_BackTint", (0.88, 0.84, 0.92, 1))
    rimc = g.prop("color", "Pliegue de canto: color", "_RimColor", (0.97, 0.40, 0.40, 1))
    rimw = g.prop("float", "Pliegue de canto: grosor", "_RimWidth", 0.15, (0, 0.6), slider=True)
    rims = g.prop("float", "Pliegue de canto: intensidad", "_RimStrength", 0.7, (0, 1), slider=True)
    ecut = g.prop("float", "Borde: dónde corta", "_EdgeCut", 0.03, (0, 0.6), slider=True)
    enoise = g.prop("float", "Borde: desgarro", "_EdgeNoise", 0.08, (0, 1), slider=True)
    escale = g.prop("vec2", "Borde: escala del desgarro (largo, ancho)", "_EdgeScale", (5.0, 2.0))
    elw = g.prop("float", "Borde: grosor de la línea clara", "_EdgeLineWidth", 0.012, (0, 0.2), slider=True)
    els = g.prop("float", "Borde: intensidad de la línea clara", "_EdgeLineStrength", 0.7, (0, 1), slider=True)
    tips = g.prop("float", "Puntas: dónde empiezan los dedos", "_TipStart", 0.80, (0, 1), slider=True)
    tipn = g.prop("float", "Puntas: irregularidad", "_TipNoise", 0.06, (0, 0.5), slider=True)
    fbase = g.prop("float", "Base: desvanecer", "_FadeBase", 0.10, (0.001, 0.5), slider=True)

    G1 = "1. Vértices: cinta retorcida + doblez + vaivén + balanceo"
    G2, G3, G4, G5, G6, G7, G8 = ("2. Flujo y ondulación", "3. Bandas de color (como pinceladas planas)", "4. Líneas claras entre bandas",
                                  "5. Destello salmón cerca del borde", "6. Cara trasera y pliegue de canto", "7. Borde rasgado y línea clara", "8. Dedos en la punta y base")
    rp["wave"] = wave_props(g, "1c. Vértices: pañuelo (ondas lentas que recorren la tela)")
    rp["bend2"] = bend2_props(g, "1d. Vértices: segunda curva (para que la tela larga salga de cuadro)")
    pos, nrm, a, c01, t = ribbon_deformer(g, G1, **rp)
    # 2. coordenada de flujo: avanza hacia la punta con el tiempo; ruido para ondular los bordes de las bandas
    # s = escala·a^frenado − t·velocidad: con frenado > 1 el humo sube rápido abajo y se frena en la punta (el "techo")
    s = g.n("Subtract", group=G2, A=g.n("Multiply", group=G2, A=g.n("Power", group=G2, A=a, B=g.P(fpow, G2)), B=g.P(fscale, G2)), B=g.n("Multiply", group=G2, A=t, B=g.P(flow, G2)))
    # coordenada de hebra: constante a lo largo de cada hebra. Las hebras van inclinadas respecto al eje de la cinta
    # (hélice alrededor de la columna) y se deslizan de lado con el tiempo; todo el dibujo usa (s, cs), así los
    # detalles viajan A LO LARGO de las hebras y desaparecen por la silueta: el humo "gira" mientras sube
    cs = g.n("Subtract", group=G2, A=g.n("Add", group=G2, A=c01, B=g.n("Multiply", group=G2, A=a, B=g.P(skew, G2))), B=g.n("Multiply", group=G2, A=t, B=g.P(spin, G2)))
    ws = g.P(wobs, G2)
    wn = g.n("GradientNoise", group=G2, preview=True, UV=g.n("Combine", group=G2, R=g.n("Multiply", group=G2, A=s, B=ws), G=g.n("Add", group=G2, A=g.n("Multiply", group=G2, A=cs, B=ws), B=1.7)).o("RG"), Scale=1.0)
    wobble = g.n("Multiply", group=G2, A=g.n("Subtract", group=G2, A=wn, B=0.5), B=g.P(wob, G2))
    # 3. campo de bandas: a lo ancho + ondulación + inclinación que avanza con el flujo (las bandas se deslizan de lado = giro)
    # deformación fija a lo ancho: hace que las bandas tengan anchos distintos (no todas iguales)
    wv = g.P(warpv, G3)
    xw = g.n("GradientNoise", group=G3, UV=g.n("Combine", group=G3, R=g.n("Multiply", group=G3, A=cs, B=2.5), G=9.1).o("RG"), Scale=1.0)
    across = g.n("Add", group=G3, A=cs, B=g.n("Divide", group=G3, A=g.n("Multiply", group=G3, A=g.n("Subtract", group=G3, A=xw, B=0.5), B=wv), B=g.P(nb, G3)))
    field = g.n("Multiply", group=G3, A=g.n("Add", group=G3, A=across, B=wobble), B=g.P(nb, G3))
    band = g.n("Floor", group=G3, In=field)
    fr = g.n("Fraction", group=G3, preview=True, In=field)
    def rnd(seed_y, grp):
        return g.n("RandomRange", group=grp, Seed=g.n("Combine", group=grp, R=band, G=seed_y).o("RG"), Min=0.0, Max=1.0)
    r1, r2, r3 = rnd(0.37, G3), rnd(4.21, G3), rnd(9.13, G3)
    # tono por trazo: cada banda cambia de tono a lo largo (ruido que viaja con el flujo) y se cuantiza a 3 tonos
    #    planos -> trazos de pincel con principio y fin que suben con el humo (es lo que se ve moverse)
    tn_ = g.n("GradientNoise", group=G3, UV=g.n("Combine", group=G3, R=g.n("Add", group=G3, A=g.n("Multiply", group=G3, A=s, B=g.P(tvs, G3)), B=g.n("Multiply", group=G3, A=band, B=3.7)),
              G=g.n("Multiply", group=G3, A=band, B=1.3)).o("RG"), Scale=1.0)
    # + (fr-0.5)·0.5: el corte entre trazos cruza la banda en diagonal -> extremos en punta, no cortes rectos
    tvar = g.n("Add", group=G3, A=g.n("Subtract", group=G3, A=tn_, B=0.5), B=g.n("Multiply", group=G3, A=g.n("Subtract", group=G3, A=fr, B=0.5), B=0.5))
    tsel = g.n("Saturate", group=G3, In=g.n("Add", group=G3, A=r1, B=g.n("Multiply", group=G3, A=tvar, B=g.P(tva, G3))))
    tlev = g.n("Divide", group=G3, A=g.n("Floor", group=G3, In=g.n("Multiply", group=G3, A=tsel, B=2.999)), B=2.0)
    tone = g.n("Lerp", group=G3, A=g.P(cdark, G3), B=g.P(clight, G3), T=tlev)
    tone = g.n("Lerp", group=G3, preview=True, A=tone, B=g.P(cvl, G3), T=g.n("Step", group=G3, Edge=g.n("OneMinus", group=G3, In=g.P(vlp, G3)), In=r2))
    # luz de un lado de la sábana (el lado del destello) a oscuro del otro
    sg = g.P(shadeg, G3)
    tone = g.n("Multiply", group=G3, A=tone, B=g.n("Lerp", group=G3, A=g.n("OneMinus", group=G3, In=sg), B=g.n("Add", group=G3, A=1.0, B=g.n("Multiply", group=G3, A=sg, B=0.5)),
               T=g.n("Lerp", group=G3, A=c01, B=g.n("OneMinus", group=G3, In=c01), T=g.n("Step", group=G3, Edge=0.5, In=g.P(hp, G3)))))
    # 4. línea clara al inicio de algunas bandas, con grosor variable y cortes que viajan con el flujo
    lwv = g.n("Multiply", group=G4, A=g.P(lw, G4), B=g.n("Add", group=G4, A=0.5, B=r2))
    show = g.n("Step", group=G4, Edge=g.n("OneMinus", group=G4, In=g.P(lp, G4)), In=r3)
    bn = g.n("GradientNoise", group=G4, UV=g.n("Combine", group=G4, R=g.n("Multiply", group=G4, A=s, B=2.0), G=g.n("Multiply", group=G4, A=band, B=3.7)).o("RG"), Scale=1.0)
    brk = g.n("Smoothstep", group=G4, Edge1=g.P(lb, G4), Edge2=g.n("Add", group=G4, A=g.P(lb, G4), B=0.08), In=bn)
    line = g.n("Multiply", group=G4, preview=True, A=g.n("OneMinus", group=G4, In=g.n("Smoothstep", group=G4, Edge1=lwv, Edge2=g.n("Add", group=G4, A=lwv, B=0.02), In=fr)), B=g.n("Multiply", group=G4, A=show, B=brk))
    # líneas finas: más onduladas que las bandas (un ruido extra más fino las hace temblar como trazos a mano)
    wig = g.n("GradientNoise", group=G4, UV=g.n("Combine", group=G4, R=g.n("Multiply", group=G4, A=s, B=2.0), G=g.n("Add", group=G4, A=g.n("Multiply", group=G4, A=cs, B=3.0), B=2.2)).o("RG"), Scale=1.0)
    f2 = g.n("Add", group=G4, A=g.n("Multiply", group=G4, A=field, B=g.P(fn, G4)), B=g.n("Multiply", group=G4, A=g.n("Subtract", group=G4, A=wig, B=0.5), B=0.35))
    b2 = g.n("Floor", group=G4, In=f2)
    r4 = g.n("RandomRange", group=G4, Seed=g.n("Combine", group=G4, R=b2, G=2.9).o("RG"), Min=0.0, Max=1.0)
    bn2 = g.n("GradientNoise", group=G4, UV=g.n("Combine", group=G4, R=g.n("Multiply", group=G4, A=s, B=3.0), G=g.n("Multiply", group=G4, A=b2, B=5.3)).o("RG"), Scale=1.0)
    fine = g.n("Multiply", group=G4, preview=True, A=g.n("OneMinus", group=G4, In=g.n("Smoothstep", group=G4, Edge1=0.05, Edge2=0.10, In=g.n("Fraction", group=G4, In=f2))),
               B=g.n("Multiply", group=G4, A=g.n("Step", group=G4, Edge=0.7, In=r4), B=g.n("Smoothstep", group=G4, Edge1=0.45, Edge2=0.55, In=bn2)))
    col = g.n("Lerp", group=G4, A=tone, B=g.P(lcol, G4), T=g.n("Multiply", group=G4, A=fine, B=g.P(fs, G4)))
    col = g.n("Lerp", group=G4, preview=True, A=col, B=g.P(lcol, G4), T=line)
    # 5. destello: franja salmón gruesa cerca de un borde (la luz del fuego en el pliegue superior), a tramos
    hcoord = g.n("Add", group=G5, A=cs, B=g.n("Multiply", group=G5, A=wobble, B=0.8))
    hpv = g.P(hp, G5); hwv = g.P(hw, G5)
    hband = g.n("Multiply", group=G5, A=g.n("Smoothstep", group=G5, Edge1=g.n("Subtract", group=G5, A=hpv, B=hwv), Edge2=g.n("Add", group=G5, A=g.n("Subtract", group=G5, A=hpv, B=hwv), B=0.01), In=hcoord),
                B=g.n("OneMinus", group=G5, In=g.n("Smoothstep", group=G5, Edge1=hpv, Edge2=g.n("Add", group=G5, A=hpv, B=0.01), In=hcoord)))
    hseg = g.n("Smoothstep", group=G5, Edge1=0.28, Edge2=0.36, In=g.n("GradientNoise", group=G5, UV=g.n("Combine", group=G5, R=g.n("Multiply", group=G5, A=s, B=0.6), G=5.5).o("RG"), Scale=1.0))
    col = g.n("Lerp", group=G5, preview=True, A=col, B=g.P(hc, G5), T=g.n("Multiply", group=G5, A=g.n("Multiply", group=G5, A=hband, B=hseg), B=g.P(hs, G5)))
    # 6. cara trasera más apagada; banda clara donde la sábana se ve de canto (pliegue)
    nz = g.n("Split", group=G6, In=g.n("NormalVectorView", group=G6)).o("B")
    front = g.n("Smoothstep", group=G6, Edge1=-0.02, Edge2=0.02, In=nz)
    col = g.n("Lerp", group=G6, A=g.n("Multiply", group=G6, A=col, B=g.P(btint, G6)), B=col, T=front)
    edgeon = g.n("OneMinus", group=G6, preview=True, In=g.n("Smoothstep", group=G6, Edge1=0.0, Edge2=g.P(rimw, G6), In=g.n("Absolute", group=G6, In=nz)))
    col = g.n("Lerp", group=G6, A=col, B=g.P(rimc, G6), T=g.n("Multiply", group=G6, A=edgeon, B=g.P(rims, G6)))
    # 7. borde rasgado: distancia al borde + ruido (mordiscos + dientes); línea clara justo dentro del borde
    e = g.n("Multiply", group=G7, A=g.n("Minimum", group=G7, A=c01, B=g.n("OneMinus", group=G7, In=c01)), B=2.0)
    euv = g.n("Multiply", group=G7, A=g.n("Combine", group=G7, R=s, G=c01).o("RG"), B=g.P(escale, G7))
    en = g.n("GradientNoise", group=G7, preview=True, UV=euv, Scale=1.0)
    en2 = g.n("GradientNoise", group=G7, UV=g.n("Multiply", group=G7, A=euv, B=(4.0, 3.0, 0.0, 0.0)), Scale=1.0)
    teeth = g.n("OneMinus", group=G7, In=g.n("Absolute", group=G7, In=g.n("Subtract", group=G7, A=g.n("Multiply", group=G7, A=en2, B=2.0), B=1.0)))
    rough = g.n("Add", group=G7, A=g.n("Subtract", group=G7, A=en, B=0.5), B=g.n("Multiply", group=G7, A=g.n("Subtract", group=G7, A=teeth, B=0.5), B=0.15))
    eN = g.n("Add", group=G7, A=e, B=g.n("Multiply", group=G7, A=rough, B=g.P(enoise, G7)))
    ec = g.P(ecut, G7)
    body = g.n("Smoothstep", group=G7, preview=True, Edge1=ec, Edge2=g.n("Add", group=G7, A=ec, B=0.01), In=eN)
    lwe = g.n("Add", group=G7, A=ec, B=g.P(elw, G7))
    eline = g.n("Multiply", group=G7, A=body, B=g.n("OneMinus", group=G7, In=g.n("Smoothstep", group=G7, Edge1=lwe, Edge2=g.n("Add", group=G7, A=lwe, B=0.01), In=eN)))
    col = g.n("Lerp", group=G7, preview=True, A=col, B=g.P(lcol, G7), T=g.n("Multiply", group=G7, A=eline, B=g.P(els, G7)))
    # 8. dedos: cada banda termina a una altura distinta (la punta se abre en tiras); la base aparece con ruido
    tipv = g.n("Add", group=G8, A=g.P(tips, G8), B=g.n("Multiply", group=G8, A=g.n("OneMinus", group=G8, In=g.P(tips, G8)), B=r2))
    tipv = g.n("Add", group=G8, A=tipv, B=g.n("Multiply", group=G8, A=g.n("Subtract", group=G8, A=en, B=0.5), B=g.P(tipn, G8)))
    keep = g.n("OneMinus", group=G8, preview=True, In=g.n("Smoothstep", group=G8, Edge1=tipv, Edge2=g.n("Add", group=G8, A=tipv, B=0.005), In=a))
    ab = g.n("Add", group=G8, A=a, B=g.n("Multiply", group=G8, A=g.n("Subtract", group=G8, A=en, B=0.5), B=0.08))
    base = g.n("Smoothstep", group=G8, Edge1=0.0, Edge2=g.P(fbase, G8), In=ab)
    alpha = g.n("Multiply", group=G8, preview=True, A=g.n("Multiply", group=G8, A=body, B=keep), B=base)
    g.output(col, alpha, position=pos, normal=nrm, clip=0.5)
    return g

# ---------------------------------------------------------------- 1b. estela (cinta fina salmón que se retuerce)
def estela_cinta():
    g = Graph("SG_EstelaCinta", surface="opaque", render_face="both", alpha_clip=True)
    rp = ribbon_props(g, wbase=0.02, wtop=0.035, wpow=1.0, taper_in=0.25, taper_out=0.35, turns=1.2, phase=0.0, spin=0.04, tn_amp=0.2, bend=0.6, sway_amp=0.04)
    cf = g.prop("color", "Color: cara delantera", "_ColorFront", (0.97, 0.47, 0.42, 1))
    cb = g.prop("color", "Color: cara trasera", "_ColorBack", (0.86, 0.30, 0.35, 1))
    cl = g.prop("color", "Color: línea central", "_ColorLine", (1.0, 0.66, 0.54, 1))
    lw = g.prop("float", "Línea central: grosor", "_LineWidth", 0.18, (0, 0.5), slider=True)
    gsc = g.prop("float", "Tramos: escala", "_GapScale", 3.0)
    gsp = g.prop("float", "Tramos: velocidad", "_GapSpeed", 0.12)
    gcut = g.prop("float", "Tramos: huecos (0 = ninguno)", "_GapCut", 0.25, (0, 1), slider=True)
    G1, G2, G3 = "1. Vértices: cinta retorcida + doblez + vaivén", "2. Color de cada cara y línea central", "3. Tramos que se deslizan"
    pos, nrm, a, c01, t = ribbon_deformer(g, G1, **rp)
    nz = g.n("Split", group=G2, In=g.n("NormalVectorView", group=G2)).o("B")
    front = g.n("Smoothstep", group=G2, Edge1=-0.02, Edge2=0.02, In=nz)
    col = g.n("Lerp", group=G2, A=g.P(cb, G2), B=g.P(cf, G2), T=front)
    ce = g.n("Absolute", group=G2, In=g.n("Subtract", group=G2, A=c01, B=0.5))
    line = g.n("OneMinus", group=G2, In=g.n("Smoothstep", group=G2, Edge1=g.P(lw, G2), Edge2=g.n("Add", group=G2, A=g.P(lw, G2), B=0.03), In=ce))
    col = g.n("Lerp", group=G2, preview=True, A=col, B=g.P(cl, G2), T=g.n("Multiply", group=G2, A=line, B=front))
    gn = noise1d(g, g.n("Subtract", group=G3, A=g.n("Multiply", group=G3, A=a, B=g.P(gsc, G3)), B=g.n("Multiply", group=G3, A=t, B=g.P(gsp, G3))), 0.5, G3, preview=True)
    gc = g.P(gcut, G3)
    alpha = g.n("Smoothstep", group=G3, preview=True, Edge1=gc, Edge2=g.n("Add", group=G3, A=gc, B=0.02), In=gn)
    g.output(col, alpha, position=pos, normal=nrm, clip=0.5)
    return g

# ---------------------------------------------------------------- 1b. humo rojo calcado del juego: sábana en abanico
def sabana_humo():
    """Sábana de humo rojo calcada de la grabación (malla de sabana_mesh.py, textura de gen_humo_hebras.py).
    La malla trae las hebras ya dibujadas en sus UV: uv0 = (s a lo largo, v a lo ancho, desvío del v de la textura, flujo),
    uv1 = (t de la fuente a la punta, ancho), uv2 = dirección transversal, uv3 = (distancia a la punta, distancia a la fuente)
    en unidades de mundo. uv0.z = 0 y uv0.w = 1 en la sábana; el prototipo de ramas (ramas_mesh.py) los usa."""
    g = Graph("SG_SabanaHumo", surface="transparent", render_face="both")
    tex = g.prop("tex", "Hebras (R tono, G líneas, B destello)", "_HebrasTex", None, tex_file=TEX("T_HumoHebras.png"), wrap=("repeat", "clamp"))
    luz_tex = g.prop("tex", "Mapa de luz (blanco = pliegue iluminado)", "_LuzTex", None, tex_file=TEX("T_HumoLuz.png"), wrap=("clamp", "clamp"))
    luz_f = g.prop("float", "Luz: fuerza (niveles de tono)", "_LuzFuerza", 0.6)
    luz_var = g.prop("float", "Luz: variación con el tiempo (niveles)", "_LuzVariacion", 0.25)
    luz_vel = g.prop("float", "Luz: velocidad de la variación", "_LuzVelocidad", 0.03)
    c_base = g.prop("color", "Color: fondo de la tela", "_ColorBase", (0.718, 0.012, 0.302, 1))
    c_claro = g.prop("color", "Color: faceta más clara", "_ColorClaro", (0.820, 0.149, 0.329, 1))
    c_linea = g.prop("color", "Color: líneas", "_ColorLinea", (0.953, 0.322, 0.459, 1))
    c_dest = g.prop("color", "Color: destello salmón", "_ColorDestello", (0.937, 0.424, 0.408, 1))
    c_canto = g.prop("color", "Color: canto", "_ColorCanto", (0.953, 0.353, 0.451, 1))
    vel = g.prop("float", "Flujo: velocidad (vueltas de textura por segundo)", "_Velocidad", 0.016)
    esc = g.prop("float", "Hebras: escala a lo largo", "_EscalaLargo", 1.0)
    l_ancho = g.prop("float", "Líneas: ancho de tela con líneas completas (mundo)", "_LineasAnchoTela", 5.0)
    l_col = g.prop("float", "Líneas extra en la columna", "_LineasColumna", 0.8, (0, 1), slider=True)
    l_col_fin = g.prop("float", "Líneas extra: hasta dónde llegan (0 fuente, 1 punta)", "_LineasColumnaHasta", 0.45, (0, 1), slider=True)
    l_brazo = g.prop("float", "Líneas extra en el brazo (desde donde terminan las de la columna; más de 1 aclara las tenues)", "_LineasBrazo", 0.0, (0, 2), slider=True)
    margen = g.prop("float", "Borde: recorte medio (px)", "_MargenPx", 4.0)
    ond = g.prop("float", "Contorno ondulado: amplitud (px)", "_ContornoPx", 6.0)
    ond_esc = g.prop("float", "Contorno ondulado: escala", "_ContornoEscala", 7.0)
    ras = g.prop("float", "Borde rasgado: amplitud (px)", "_RasgadoPx", 3.7)
    ras_esc = g.prop("float", "Borde rasgado: escala", "_RasgadoEscala", 70.0)
    dien = g.prop("float", "Dientes del borde: amplitud (px)", "_DientesPx", 2.3)
    dien_esc = g.prop("float", "Dientes del borde: escala", "_DientesEscala", 230.0)
    b_vel = g.prop("float", "Borde: velocidad con que cambia", "_BordeVelocidad", 0.3)
    b_flujo = g.prop("float", "Borde: velocidad con que corre a lo largo (igual a la de la sábana en sus piezas)", "_BordeFlujo", 0.016)
    canto = g.prop("float", "Canto: grosor (px)", "_CantoPx", 1.6)
    c_pres = g.prop("float", "Canto: parte del borde con canto", "_CantoPresencia", 0.7, (0, 1), slider=True)
    c_desp = g.prop("float", "Canto: cuánto se despega donde se corta (px)", "_CantoDespegue", 4.0)
    f_largo = g.prop("float", "Punta: largo de las lenguas (mundo)", "_FlecoLargo", 2.0)
    f_cant = g.prop("float", "Punta: cantidad de lenguas", "_FlecoCantidad", 9.0)
    f_frac = g.prop("float", "Punta: proporción de hebras con lengua", "_FlecoProporcion", 0.45, (0, 1), slider=True)
    f_vel = g.prop("float", "Punta: velocidad de las lenguas", "_FlecoVelocidad", 0.04)
    o_amp = g.prop("float", "Ondulación: amplitud (mundo)", "_OndaAmp", 0.45)
    o_num = g.prop("float", "Ondulación: ondas a lo largo", "_OndaCantidad", 1.6)
    o_vel = g.prop("float", "Ondulación: velocidad", "_OndaVelocidad", 0.05)
    o_ini = g.prop("float", "Ondulación: empieza en (0 fuente, 1 punta)", "_OndaInicio", 0.2, (0, 1), slider=True)
    a_amp = g.prop("float", "Aleteo de los bordes: amplitud (mundo)", "_AleteoAmp", 0.3)
    a_esc = g.prop("float", "Aleteo de los bordes: escala", "_AleteoEscala", 5.0)
    a_vel = g.prop("float", "Aleteo de los bordes: velocidad", "_AleteoVelocidad", 0.08)
    pl_ancho = g.prop("float", "Pliegue: ancho máximo (fracción del ancho de la tela; 0 = sin pliegue)", "_PliegueAncho", 0.0)
    pl_desde = g.prop("float", "Pliegue: desde (t)", "_PliegueDesde", 0.19, (0, 1), slider=True)
    pl_hasta = g.prop("float", "Pliegue: hasta, donde se cierra (t)", "_PliegueHasta", 0.455, (0, 1), slider=True)
    pl_cierre = g.prop("float", "Pliegue: largo del cierre (t; igual que en la malla de la tira)", "_PliegueCierre", 0.145)
    pl_osc = g.prop("float", "Pliegue: cuánto se abre y se cierra", "_PliegueOscila", 0.5, (0, 1), slider=True)
    pl_vel = g.prop("float", "Pliegue: velocidad (vueltas por segundo)", "_PliegueVelocidad", 0.11)
    pl_ondas = g.prop("float", "Pliegue: ondas a lo largo", "_PliegueOndas", 0.8)
    pl_ras = g.prop("float", "Pliegue: rasgado (px)", "_PliegueRasgadoPx", 2.5)
    rz_sep = g.prop("float", "Rizo del borde exterior: separación (px; 0 = sin rizo)", "_RizoAnchoPx", 0.0)
    rz_desde = g.prop("float", "Rizo: desde (t)", "_RizoDesde", 0.24, (0, 1), slider=True)
    rz_hasta = g.prop("float", "Rizo: hasta (t)", "_RizoHasta", 0.52, (0, 1), slider=True)
    rz_osc = g.prop("float", "Rizo: cuánto se abre y se cierra", "_RizoOscila", 0.5, (0, 1), slider=True)
    rz_vel = g.prop("float", "Rizo: velocidad (vueltas por segundo)", "_RizoVelocidad", 0.09)
    rz_linea = g.prop("float", "Rizo: grosor de la línea (px)", "_RizoLineaPx", 1.3)
    gi_amp = g.prop("float", "Giro: inclinación de las hebras junto al pliegue (desplazamiento en v; 0 = sin giro)", "_GiroInclinacion", 0.0)
    gi_v0 = g.prop("float", "Giro: desde qué v se inclinan", "_GiroDesdeV", 0.4, (0, 1), slider=True)
    gi_t1 = g.prop("float", "Giro: t de inclinación máxima", "_GiroPicoT", 0.40, (0, 1), slider=True)
    gi_t2 = g.prop("float", "Giro: t donde vuelve a cero", "_GiroHastaT", 0.50, (0, 1), slider=True)
    G1 = "1. Vértices: la tela ondula de lado y los bordes aletean"
    G2 = "2. Hebras: la textura corre a lo largo de la tela; el mapa de luz sube o baja el tono de las facetas"
    G3 = "3. Contorno: ondas, rasgado y dientes; canto claro; lenguas en la punta"
    G4 = "4. Torsión: el pliegue deja ver la tira trasera y el borde exterior se enrolla"
    g.note(G1, "Ondulación", "Cada vértice se mueve en la dirección transversal de la tela (uv2). Una onda lenta viaja de la fuente a la punta "
           "y crece hacia la punta (como una bandera); encima, un ruido (aleteo) mueve toda la tela, más los bordes que el centro.")
    g.note(G2, "Hebras", "La malla ya trae las hebras en sus UV: s corre a lo largo y v a lo ancho. Restar Tiempo x Velocidad a s hace que el "
           "dibujo avance por la tela y siga la curva sin deformarse. R = (nivel de tono + fracción) / 4, G = líneas, B = destello. "
           "El mapa de luz, fijo en la tela (t, v), suma niveles: las facetas cuya fracción alcanza el siguiente entero suben de tono, "
           "así la luz aparece por facetas enteras y en colores planos (Floor filtrado con DDXY: nítido de cerca y sin sesgo donde los mipmaps mezclan tonos). Donde la "
           "tela se angosta (el pellizco y la punta) las líneas se juntan: ahí se apagan según el ancho de la tela (uv1.y).")
    g.note(G3, "Contorno", "DDXY(v) dice cuánto cambia v por píxel: dividir la distancia al borde por eso da la distancia en píxeles. Al contorno "
           "se le restan tres ruidos centrados (ondas grandes, rasgado y dientes en V con ruido 'ridged'), que corren con la tela y además "
           "cambian con el tiempo. El canto claro se corta a trozos y donde falta aparece una línea despegada unos píxeles hacia adentro.")
    g.note(G4, "Torsión", "La tela se tuerce: en el borde interior de la columna la cara delantera termina en un pliegue y detrás asoma la "
           "tira trasera (otra malla, Panel_Trasero). El pliegue es otro borde más: se recorta una franja de ancho 'corte' (en v) y su "
           "distancia en píxeles entra en el mínimo con los otros bordes, así hereda el canto claro. El corte se abre y se cierra con "
           "un seno lento que viaja hacia arriba: eso se lee como rotación. El rizo es una línea paralela al borde exterior que se "
           "separa y vuelve a juntarse (el canto que se enrolla).")

    # 1. vértices
    tm = g.n("Time", group=G1).o("Time")
    sp1v = g.n("Split", group=G1, In=g.n("UV", group=G1, fields={"m_OutputChannel": 1}))
    t_along = sp1v.o("R")
    v_vert = sp1v.o("B")                                   # v de la sábana: la tira trasera ondula pegada a ella
    acr = g.n("Split", group=G1, In=g.n("UV", group=G1, fields={"m_OutputChannel": 2}))
    across = g.n("Combine", group=G1, R=acr.o("R"), G=acr.o("G"), B=0.0).o("RGB")
    ramp = g.n("Smoothstep", group=G1, Edge1=g.P(o_ini, G1), Edge2=1.0, In=t_along)
    phase = g.n("Multiply", group=G1, A=g.n("Subtract", group=G1, A=g.n("Multiply", group=G1, A=t_along, B=g.P(o_num, G1)),
                                                B=g.n("Multiply", group=G1, A=tm, B=g.P(o_vel, G1))), B=TWO_PI)
    wave = g.n("Multiply", group=G1, A=g.n("Sine", group=G1, In=phase), B=g.P(o_amp, G1))
    nuv = g.n("Combine", group=G1, R=g.n("Subtract", group=G1, A=g.n("Multiply", group=G1, A=t_along, B=g.P(a_esc, G1)),
                                         B=g.n("Multiply", group=G1, A=tm, B=g.P(a_vel, G1))),
              G=g.n("Multiply", group=G1, A=v_vert, B=3.0))
    flut = g.n("Subtract", group=G1, A=g.n("Multiply", group=G1, A=g.n("GradientNoise", group=G1, UV=nuv.o("RG"), Scale=1.0), B=2.0), B=1.0)
    edge = g.n("Add", group=G1, A=0.35, B=g.n("Multiply", group=G1, A=g.n("Absolute", group=G1, In=g.n("Subtract", group=G1, A=g.n("Multiply", group=G1, A=v_vert, B=2.0), B=1.0)), B=0.65))
    flut = g.n("Multiply", group=G1, A=g.n("Multiply", group=G1, A=flut, B=edge), B=g.P(a_amp, G1))
    # la onda crece hacia la punta; el aleteo mueve toda la tela salvo justo en el pellizco (donde la tela es un punto)
    dist_src = g.n("Split", group=G1, In=g.n("UV", group=G1, fields={"m_OutputChannel": 3})).o("G")
    flut = g.n("Multiply", group=G1, A=flut, B=g.n("Saturate", group=G1, In=g.n("Divide", group=G1, A=dist_src, B=4.0)))
    amount = g.n("Add", group=G1, A=g.n("Multiply", group=G1, A=wave, B=ramp), B=flut)
    pos = g.n("Add", group=G1, A=g.n("Position", group=G1), B=g.n("Multiply", group=G1, A=across, B=amount))

    # 2. hebras
    sp0 = g.n("Split", group=G2, In=g.n("UV", group=G2))
    v = sp0.o("G")
    # uv0.w multiplica la velocidad del flujo (1 en la sábana; en el prototipo de ramas cada rama fluye a la suya)
    s = g.n("Subtract", group=G2, A=g.n("Multiply", group=G2, A=sp0.o("R"), B=g.P(esc, G2)),
            B=g.n("Multiply", group=G2, A=g.n("Multiply", group=G2, A=g.n("Time", group=G2).o("Time"), B=g.P(vel, G2)), B=sp0.o("A")))
    # uv0.z desplaza el v de la textura respecto del v de los bordes (0 en la sábana; en las ramas el dibujo queda fijo
    # en el ángulo del tubo aunque la rama se recorte en la silueta)
    v_dib = g.n("Add", group=G2, A=v, B=sp0.o("B"))
    sp1 = g.n("Split", group=G2, In=g.n("UV", group=G2, fields={"m_OutputChannel": 1}))
    t_tela, ancho = sp1.o("R"), sp1.o("G")                                                            # t y ancho de la tela (mundo)
    # giro: junto al pliegue las hebras dibujadas se inclinan (corren hacia el borde interior al subir) y chocan en diagonal
    # contra el pliegue, como en el juego; la inclinación crece a lo largo de la columna y vuelve a cero pasada la esquina
    sube = g.n("Saturate", group=G2, In=g.n("Divide", group=G2, A=g.n("Subtract", group=G2, A=t_tela, B=g.P(pl_desde, G2)),
                                                     B=g.n("Subtract", group=G2, A=g.P(gi_t1, G2), B=g.P(pl_desde, G2))))
    baja = g.n("OneMinus", group=G2, In=g.n("Smoothstep", group=G2, Edge1=g.P(gi_t1, G2), Edge2=g.P(gi_t2, G2), In=t_tela))
    giro = g.n("Multiply", group=G2, A=g.n("Multiply", group=G2, A=g.P(gi_amp, G2), B=g.n("Multiply", group=G2, A=sube, B=baja)),
               B=g.n("Smoothstep", group=G2, Edge1=g.P(gi_v0, G2), Edge2=1.0, In=v))
    v_tex = g.n("Subtract", group=G2, preview=True, A=v_dib, B=giro)
    smp = g.n("SampleTexture2D", group=G2, preview=True, Texture=g.P(tex, G2), UV=g.n("Combine", group=G2, R=s, G=v_tex).o("RG"))
    # luz: mapa fijo en la tela + una variación lenta; se suma en "niveles" al tono codificado
    luz = g.n("SampleTexture2D", group=G2, Texture=g.P(luz_tex, G2), UV=g.n("Combine", group=G2, R=t_tela, G=v_dib).o("RG")).o("R")
    var = g.n("GradientNoise", group=G2, UV=g.n("Combine", group=G2, R=g.n("Add", group=G2, A=g.n("Multiply", group=G2, A=t_tela, B=3.0),
                                                                          B=g.n("Multiply", group=G2, A=g.n("Time", group=G2).o("Time"), B=g.P(luz_vel, G2))),
                                                  G=g.n("Multiply", group=G2, A=v, B=2.5)).o("RG"), Scale=1.0)
    sesgo = g.n("Add", group=G2, A=g.n("Multiply", group=G2, A=g.n("Subtract", group=G2, A=luz, B=0.5), B=g.n("Multiply", group=G2, A=g.P(luz_f, G2), B=2.0)),
                B=g.n("Multiply", group=G2, A=g.n("Subtract", group=G2, A=var, B=0.5), B=g.n("Multiply", group=G2, A=g.P(luz_var, G2), B=2.0)))
    h = g.n("Add", group=G2, A=g.n("Multiply", group=G2, A=smp.o("R"), B=4.0), B=sesgo)
    # Floor filtrado: promedio exacto de floor(x) sobre el ancho del píxel w = DDXY(h). Con w chico es un escalón nítido
    # (bordes de luz sin dientes); donde la tela se angosta y los mipmaps mezclan tonos (w grande) da el promedio sin sesgo.
    # Antiderivada de floor: G(x) = n * f + n * (n - 1) / 2, con n = floor(x), f = frac(x).
    w = g.n("Maximum", group=G2, A=g.n("DDXY", group=G2, In=h), B=0.0001)
    def antiderivada(x):
        n = g.n("Floor", group=G2, In=x)
        return g.n("Add", group=G2, A=g.n("Multiply", group=G2, A=n, B=g.n("Fraction", group=G2, In=x)),
                   B=g.n("Multiply", group=G2, A=g.n("Multiply", group=G2, A=n, B=g.n("Subtract", group=G2, A=n, B=1.0)), B=0.5))
    mitad = g.n("Multiply", group=G2, A=w, B=0.5)
    nivel = g.n("Divide", group=G2, A=g.n("Subtract", group=G2, A=antiderivada(g.n("Add", group=G2, A=h, B=mitad)),
                                          B=antiderivada(g.n("Subtract", group=G2, A=h, B=mitad))), B=w)
    nivel = g.n("Clamp", group=G2, In=nivel, Min=0.0, Max=3.0)
    col = g.n("Lerp", group=G2, preview=True, A=g.P(c_base, G2), B=g.P(c_claro, G2), T=g.n("Divide", group=G2, A=nivel, B=3.0))
    l_fade = g.n("Saturate", group=G2, In=g.n("Divide", group=G2, A=g.n("Subtract", group=G2, A=ancho, B=2.0), B=g.P(l_ancho, G2)))
    # segunda capa de líneas (la misma textura espejada y a otra escala), con su propia cantidad en la columna y en el brazo:
    # en el juego las hebras se juntan al ir hacia la punta y el brazo tiene muchas más líneas finas que la columna
    smp2 = g.n("SampleTexture2D", group=G2, Texture=g.P(tex, G2),
               UV=g.n("Combine", group=G2, R=g.n("Add", group=G2, A=g.n("Multiply", group=G2, A=s, B=1.31), B=0.27),
                      G=g.n("OneMinus", group=G2, In=v_tex)).o("RG"))
    k_col = g.n("OneMinus", group=G2, In=g.n("Smoothstep", group=G2, Edge1=g.n("Subtract", group=G2, A=g.P(l_col_fin, G2), B=0.12),
                                             Edge2=g.n("Add", group=G2, A=g.P(l_col_fin, G2), B=0.12), In=t_tela))
    en_col = g.n("Lerp", group=G2, A=g.P(l_brazo, G2), B=g.P(l_col, G2), T=k_col)
    lineas = g.n("Maximum", group=G2, A=smp.o("G"), B=g.n("Saturate", group=G2, In=g.n("Multiply", group=G2, A=smp2.o("G"), B=en_col)))
    col = g.n("Lerp", group=G2, A=col, B=g.P(c_linea, G2), T=g.n("Multiply", group=G2, A=lineas, B=l_fade))
    col = g.n("Lerp", group=G2, preview=True, A=col, B=g.P(c_dest, G2), T=g.n("Multiply", group=G2, A=smp.o("B"), B=l_fade))

    # 3. contorno. e = coordenada a lo largo del borde (vueltas de textura): s en los costados, v x ancho / 58 en la punta.
    tm3 = g.n("Time", group=G3).o("Time")
    tb = g.n("Multiply", group=G3, A=tm3, B=g.P(b_vel, G3))                                   # tiempo del borde
    # coordenada del borde a lo largo: corre a _BordeFlujo (no a la velocidad del dibujo), así piezas con distinto flujo
    # (la sábana y su tira trasera) comparten exactamente el mismo contorno donde se tocan
    s_b = g.n("Subtract", group=G3, A=g.n("Multiply", group=G3, A=sp0.o("R"), B=g.P(esc, G3)), B=g.n("Multiply", group=G3, A=tm3, B=g.P(b_flujo, G3)))
    side = g.n("Multiply", group=G3, A=g.n("Step", group=G3, Edge=0.5, In=v), B=7.3)           # cada costado su propio ruido
    e_tip = g.n("Divide", group=G3, A=g.n("Multiply", group=G3, A=v, B=ancho), B=58.0)

    def centrado(e, escala, semilla, rapidez):
        """Ruido de gradiente centrado (de -1 a 1) a lo largo del borde, que además cambia con el tiempo."""
        uv = g.n("Combine", group=G3, R=g.n("Multiply", group=G3, A=e, B=escala),
                 G=g.n("Add", group=G3, A=semilla, B=g.n("Multiply", group=G3, A=tb, B=rapidez))).o("RG")
        return g.n("Subtract", group=G3, A=g.n("Multiply", group=G3, A=g.n("GradientNoise", group=G3, UV=uv, Scale=1.0), B=2.0), B=1.0)

    def contorno(e, semilla):
        """Recorte del borde en px: margen + ondas grandes + rasgado + dientes en V (ruido 'ridged': 1 - |ruido|)."""
        grande = g.n("Multiply", group=G3, A=centrado(e, g.P(ond_esc, G3), g.n("Add", group=G3, A=semilla, B=2.1), 0.5), B=g.P(ond, G3))
        medio = g.n("Multiply", group=G3, A=centrado(e, g.P(ras_esc, G3), semilla, 1.0), B=g.P(ras, G3))
        diente = g.n("Multiply", group=G3, A=g.n("Subtract", group=G3, A=g.n("OneMinus", group=G3, In=g.n("Absolute", group=G3,
                     In=centrado(e, g.P(dien_esc, G3), g.n("Add", group=G3, A=semilla, B=5.3), 2.0))), B=0.64), B=g.P(dien, G3))
        # los dientes aparecen a tramos (en el juego hay trechos lisos y trechos dentados)
        tramo = g.n("Smoothstep", group=G3, Edge1=-0.1, Edge2=0.3, In=centrado(e, g.n("Multiply", group=G3, A=g.P(ras_esc, G3), B=0.25),
                                                                                 g.n("Add", group=G3, A=semilla, B=17.7), 0.5))
        diente = g.n("Multiply", group=G3, A=diente, B=tramo)
        return g.n("Add", group=G3, A=g.P(margen, G3), B=g.n("Add", group=G3, A=grande, B=g.n("Add", group=G3, A=medio, B=diente)))

    dpx = g.n("Divide", group=G3, A=g.n("Minimum", group=G3, A=v, B=g.n("OneMinus", group=G3, In=v)), B=g.n("DDXY", group=G3, In=v))
    d_side = g.n("Subtract", group=G3, A=dpx, B=contorno(s_b, side))
    sp3 = g.n("Split", group=G3, In=g.n("UV", group=G3, fields={"m_OutputChannel": 3}))
    d_end = sp3.o("R")
    ph = g.n("Add", group=G3, A=g.n("Multiply", group=G3, A=v, B=g.P(f_cant, G3)),
             B=g.n("Multiply", group=G3, A=g.n("GradientNoise", group=G3, UV=g.n("Combine", group=G3, R=g.n("Multiply", group=G3, A=v, B=2.0),
                                                                                    G=g.n("Multiply", group=G3, A=tm3, B=g.P(f_vel, G3))).o("RG"), Scale=1.0), B=0.6))
    tri = g.n("Absolute", group=G3, In=g.n("Subtract", group=G3, A=g.n("Multiply", group=G3, A=g.n("Fraction", group=G3, In=ph), B=2.0), B=1.0))
    rnd = g.n("RandomRange", group=G3, Seed=g.n("Combine", group=G3, R=g.n("Floor", group=G3, In=ph), G=3.1).o("RG"), Min=0.0, Max=1.0)
    # lengua = 1 en el eje de las hebras elegidas (afilada hacia los lados), 0 en el resto; donde no hay lengua se recorta todo el largo
    has = g.n("Step", group=G3, Edge=g.n("OneMinus", group=G3, In=g.P(f_frac, G3)), In=rnd)
    tongue = g.n("Multiply", group=G3, A=g.n("Power", group=G3, A=g.n("OneMinus", group=G3, In=tri), B=1.5), B=has)
    cut = g.n("Multiply", group=G3, A=g.n("OneMinus", group=G3, In=tongue), B=g.P(f_largo, G3))
    d_tip = g.n("Subtract", group=G3, A=g.n("Divide", group=G3, A=g.n("Subtract", group=G3, A=d_end, B=cut), B=g.n("DDXY", group=G3, In=d_end)),
                B=contorno(e_tip, 13.7))
    # 4. torsión: pliegue en el borde interior de la columna (corte animado) y rizo en el borde exterior
    tm4 = g.n("Time", group=G4).o("Time")
    zona_pl = g.n("Multiply", group=G4, A=g.n("Smoothstep", group=G4, Edge1=g.P(pl_desde, G4), Edge2=g.n("Add", group=G4, A=g.P(pl_desde, G4), B=0.03), In=t_tela),
                  B=g.n("OneMinus", group=G4, In=g.n("Smoothstep", group=G4, Edge1=g.n("Subtract", group=G4, A=g.P(pl_hasta, G4), B=g.P(pl_cierre, G4)), Edge2=g.P(pl_hasta, G4), In=t_tela)))
    seno_pl = g.n("Sine", group=G4, In=g.n("Multiply", group=G4, A=g.n("Add", group=G4, A=g.n("Multiply", group=G4, A=tm4, B=g.P(pl_vel, G4)),
                                                                        B=g.n("Multiply", group=G4, A=t_tela, B=g.P(pl_ondas, G4))), B=TWO_PI))
    abre = g.n("OneMinus", group=G4, In=g.n("Multiply", group=G4, A=g.P(pl_osc, G4), B=g.n("Add", group=G4, A=0.5, B=g.n("Multiply", group=G4, A=seno_pl, B=0.5))))
    corte = g.n("Multiply", group=G4, preview=True, A=g.n("Multiply", group=G4, A=g.P(pl_ancho, G4), B=zona_pl), B=abre)
    d_pl = g.n("Divide", group=G4, A=g.n("Subtract", group=G4, A=g.n("OneMinus", group=G4, In=corte), B=v), B=g.n("DDXY", group=G4, In=v))
    d_pl = g.n("Subtract", group=G4, A=d_pl, B=g.n("Multiply", group=G4, A=centrado(s_b, 45.0, 23.3, 0.6), B=g.P(pl_ras, G4)))
    # donde no hay corte, el pliegue no cuenta (sumarle mucho lo saca del mínimo)
    d_pl = g.n("Add", group=G4, A=d_pl, B=g.n("Multiply", group=G4, A=g.n("OneMinus", group=G4, In=g.n("Saturate", group=G4, In=g.n("Multiply", group=G4, A=corte, B=400.0))), B=1000.0))
    d = g.n("Minimum", group=G3, A=g.n("Minimum", group=G3, A=d_side, B=d_tip), B=d_pl)
    alpha = g.n("Saturate", group=G3, preview=True, In=g.n("Add", group=G3, A=d, B=0.5))
    # canto: línea clara pegada al borde, cortada a trozos; donde se corta aparece despegada unos píxeles hacia adentro
    e_all = g.n("Add", group=G3, A=s_b, B=e_tip)
    pres = g.n("Smoothstep", group=G3, Edge1=-0.05, Edge2=0.05,
               In=g.n("Subtract", group=G3, A=g.n("Multiply", group=G3, A=centrado(e_all, 18.0, g.n("Add", group=G3, A=side, B=9.1), 0.3), B=0.5),
                      B=g.n("Subtract", group=G3, A=0.5, B=g.P(c_pres, G3))))
    pegado = g.n("OneMinus", group=G3, In=g.n("Saturate", group=G3, In=g.n("Subtract", group=G3, A=d, B=g.P(canto, G3))))
    d_desp = g.n("Absolute", group=G3, In=g.n("Subtract", group=G3, A=d, B=g.P(c_desp, G3)))
    despegado = g.n("OneMinus", group=G3, In=g.n("Saturate", group=G3, In=g.n("Subtract", group=G3, A=d_desp, B=g.n("Multiply", group=G3, A=g.P(canto, G3), B=0.4))))
    rim = g.n("Lerp", group=G3, A=g.n("Multiply", group=G3, A=despegado, B=0.8), B=pegado, T=pres)
    # cerca del pellizco y de la punta la tela mide pocos píxeles: sin canto ahí
    near_src = g.n("Saturate", group=G3, In=g.n("Multiply", group=G3, A=g.n("Minimum", group=G3, A=sp3.o("R"), B=sp3.o("G")), B=0.5))
    # rizo: línea paralela al borde exterior (solo v < 0.5) a 'sep' px, que se abre, se cierra y se une al borde en los extremos
    zona_rz = g.n("Multiply", group=G4, A=g.n("Smoothstep", group=G4, Edge1=g.P(rz_desde, G4), Edge2=g.n("Add", group=G4, A=g.P(rz_desde, G4), B=0.04), In=t_tela),
                  B=g.n("OneMinus", group=G4, In=g.n("Smoothstep", group=G4, Edge1=g.n("Subtract", group=G4, A=g.P(rz_hasta, G4), B=0.08), Edge2=g.P(rz_hasta, G4), In=t_tela)))
    seno_rz = g.n("Sine", group=G4, In=g.n("Multiply", group=G4, A=g.n("Add", group=G4, A=g.n("Multiply", group=G4, A=tm4, B=g.P(rz_vel, G4)),
                                                                        B=g.n("Add", group=G4, A=g.n("Multiply", group=G4, A=t_tela, B=1.7), B=0.37)), B=TWO_PI))
    abre_rz = g.n("OneMinus", group=G4, In=g.n("Multiply", group=G4, A=g.P(rz_osc, G4), B=g.n("Add", group=G4, A=0.5, B=g.n("Multiply", group=G4, A=seno_rz, B=0.5))))
    var_rz = g.n("Add", group=G4, A=1.0, B=g.n("Multiply", group=G4, A=centrado(s_b, 9.0, 31.7, 0.4), B=0.25))
    sep = g.n("Multiply", group=G4, A=g.n("Multiply", group=G4, A=g.P(rz_sep, G4), B=zona_rz), B=g.n("Multiply", group=G4, A=abre_rz, B=var_rz))
    exterior = g.n("OneMinus", group=G4, In=g.n("Step", group=G4, Edge=0.5, In=v))
    linea_rz = g.n("OneMinus", group=G4, In=g.n("Saturate", group=G4, In=g.n("Subtract", group=G4, A=g.n("Absolute", group=G4, In=g.n("Subtract", group=G4, A=d_side, B=sep)),
                                                                                         B=g.n("Multiply", group=G4, A=g.P(rz_linea, G4), B=0.5))))
    linea_rz = g.n("Multiply", group=G4, preview=True, A=g.n("Multiply", group=G4, A=linea_rz, B=exterior), B=g.n("Saturate", group=G4, In=g.n("Subtract", group=G4, A=sep, B=2.0)))
    col = g.n("Lerp", group=G4, A=col, B=g.P(c_canto, G4), T=g.n("Multiply", group=G4, A=linea_rz, B=0.85))
    col = g.n("Lerp", group=G3, preview=True, A=col, B=g.P(c_canto, G3), T=g.n("Multiply", group=G3, A=rim, B=near_src))
    g.output(col, alpha, position=pos)
    return g

def tubo_humo():
    """Prototipo de tubos de humo trenzados (malla 3D de tubos_mesh.py, textura T_HumoTubo que se repite en los dos ejes).
    El dibujo de la sábana corre a lo largo de cada tubo; la luz y el contorno salen de la normal del tubo (tubos de verdad,
    no planos) y la opacidad deja ver los tubos de atrás. uv0 = (s a lo largo del tubo, vuelta 0..1, multiplicador de flujo,
    número de tubo); uv1 = (t del eje, radio del tubo, vuelta del medio tubo achatado); uv2 = (normal del eje en el plano,
    posición en el cuadro de referencia); uv3 = (distancia a la punta, distancia al comienzo), en unidades de mundo;
    color de vértice = (normal del tronco x 0,5 + 0,5, sombra de los tubos de adelante; Built-in no tiene uv4)."""
    g = Graph("SG_TuboHumo", surface="transparent", render_face="front")
    tex = g.prop("tex", "Hebras (R tono, G líneas, B destello; se repite en los dos ejes)", "_HebrasTex", None, tex_file=TEX("T_HumoTubo.png"), wrap=("repeat", "repeat"))
    luz_mapa = g.prop("tex", "Mapa de luz de pantalla (blanco = más facetas claras; medido en el juego)", "_LuzMapa", None, tex_file=TEX("T_HumoLuzPantalla.png"), wrap=("clamp", "clamp"))
    luz_mapa_f = g.prop("float", "Mapa de luz de pantalla: fuerza (niveles de tono)", "_LuzMapaFuerza", 0.9)
    c_base = g.prop("color", "Color: fondo de la tela", "_ColorBase", (0.718, 0.012, 0.302, 1))
    c_claro = g.prop("color", "Color: faceta más clara", "_ColorClaro", (0.820, 0.149, 0.329, 1))
    c_linea = g.prop("color", "Color: líneas", "_ColorLinea", (0.953, 0.322, 0.459, 1))
    c_dest = g.prop("color", "Color: destello salmón", "_ColorDestello", (0.961, 0.373, 0.439, 1))
    c_canto = g.prop("color", "Color: canto", "_ColorCanto", (0.953, 0.353, 0.451, 1))
    opac = g.prop("float", "Opacidad (1 = opaco; menos deja ver los tubos de atrás)", "_Opacidad", 0.85, (0, 1), slider=True)
    vel = g.prop("float", "Flujo: velocidad a lo largo (vueltas de textura por segundo)", "_Velocidad", 0.029)
    esc = g.prop("float", "Hebras: escala a lo largo", "_EscalaLargo", 1.0)
    vueltas = g.prop("float", "Hebras: repeticiones alrededor del tubo", "_EscalaVuelta", 1.0)
    helice = g.prop("float", "Hebras: hélice (vueltas alrededor por cada vuelta de textura a lo largo)", "_Helice", 0.0)
    giro = g.prop("float", "Giro: la textura da vueltas alrededor del tubo (vueltas por segundo)", "_GiroVelocidad", 0.0)
    luz_x = g.prop("float", "Luz: dirección x (derecha)", "_LuzX", -0.45)
    luz_y = g.prop("float", "Luz: dirección y (arriba)", "_LuzY", 0.6)
    luz_z = g.prop("float", "Luz: dirección z (negativo = desde la cámara)", "_LuzZ", -0.65)
    luz_f = g.prop("float", "Luz: fuerza (niveles de tono entre el lado en sombra y el iluminado)", "_LuzFuerza", 1.2)
    luz_b = g.prop("float", "Luz: nivel base", "_LuzBase", 0.2)
    luz_tronco = g.prop("float", "Luz: del tronco (1 = el haz entero se ilumina como un solo volumen; 0 = cada tubo por separado)", "_LuzTronco", 0.7, (0, 1), slider=True)
    sombra_f = g.prop("float", "Sombra de contacto: los tubos de adelante oscurecen a los de atrás (niveles de tono)", "_SombraFuerza", 1.0)
    esc_k = g.prop("float", "Luz en dos tonos: cuánto (0 = luz continua; 1 = lado iluminado y lado en sombra con borde definido)", "_LuzEscalonado", 0.8, (0, 1), slider=True)
    esc_a = g.prop("float", "Luz en dos tonos: niveles que sube el lado iluminado (y baja el lado en sombra)", "_LuzEscalon", 1.0)
    corte = g.prop("float", "Luz en dos tonos: dónde se corta (valor del campo de luz)", "_LuzCorte", 0.0)
    suav = g.prop("float", "Luz en dos tonos: suavidad del borde", "_LuzSuavidad", 0.2)
    aplanado = g.prop("float", "Hebras: aplanado (0 = tubo redondo, el dibujo se aprieta en los costados; 1 = medio tubo achatado, como la trenza)", "_Aplanado", 1.0, (0, 1), slider=True)
    l_radio = g.prop("float", "Líneas: radio de tubo con líneas completas (mundo)", "_LineasRadio", 1.5)
    # segunda capa de líneas (la textura espejada), como en la sábana: pocas en la columna y muchas en el brazo (medido en el juego)
    l_col = g.prop("float", "Líneas extra en la columna (segunda capa de la textura, espejada)", "_LineasColumna", 0.25, (0, 1), slider=True)
    l_col_fin = g.prop("float", "Líneas extra: dónde termina la columna (0 fuente, 1 punta)", "_LineasColumnaHasta", 0.45, (0, 1), slider=True)
    l_brazo = g.prop("float", "Líneas extra en el brazo (más de 1 aclara las tenues)", "_LineasBrazo", 1.0, (0, 2), slider=True)
    umbral = g.prop("float", "Contorno: dónde se corta el tubo (cuánto mira a la cámara, 0-1)", "_BordeUmbral", 0.1, (0, 0.5), slider=True)
    margen = g.prop("float", "Borde: recorte medio (px)", "_MargenPx", 2.0)
    ond = g.prop("float", "Contorno ondulado: amplitud (px)", "_ContornoPx", 6.0)
    ond_esc = g.prop("float", "Contorno ondulado: escala", "_ContornoEscala", 7.0)
    ras = g.prop("float", "Borde rasgado: amplitud (px)", "_RasgadoPx", 3.0)
    ras_esc = g.prop("float", "Borde rasgado: escala", "_RasgadoEscala", 50.0)
    b_vel = g.prop("float", "Borde: velocidad con que cambia", "_BordeVelocidad", 1.0)
    b_flujo = g.prop("float", "Borde: velocidad con que corre a lo largo", "_BordeFlujo", 0.02)
    canto = g.prop("float", "Canto: grosor (px)", "_CantoPx", 1.1)
    c_pres = g.prop("float", "Canto: parte del borde con canto", "_CantoPresencia", 0.65, (0, 1), slider=True)
    o_amp = g.prop("float", "Ondulación: amplitud (mundo)", "_OndaAmp", 0.45)
    o_num = g.prop("float", "Ondulación: ondas a lo largo", "_OndaCantidad", 1.6)
    o_vel = g.prop("float", "Ondulación: velocidad", "_OndaVelocidad", 0.07)
    o_ini = g.prop("float", "Ondulación: empieza en (0 abajo, 1 punta)", "_OndaInicio", 0.2, (0, 1), slider=True)
    a_amp = g.prop("float", "Aleteo de cada tubo: amplitud (mundo)", "_AleteoAmp", 0.3)
    a_esc = g.prop("float", "Aleteo de cada tubo: escala", "_AleteoEscala", 5.0)
    a_vel = g.prop("float", "Aleteo de cada tubo: velocidad", "_AleteoVelocidad", 0.45)
    G1 = "1. Vértices: el tronco ondula de lado y cada tubo aletea"
    G2 = "2. Hebras: la textura corre por cada tubo; la luz sale de la normal en niveles de tono"
    G3 = "3. Contorno: donde el tubo deja de mirar a la cámara; canto claro y transparencia"
    g.note(G1, "Ondulación", "Todos los vértices de un corte del tronco se mueven juntos de lado (uv2 = normal del eje en el plano): "
           "una onda lenta que sube hacia la punta. Encima, un ruido distinto por tubo (uv0.w) los hace aletear un poco cada uno.")
    g.note(G2, "Tubos fijos, humo que corre", "La malla ya viene torcida y no se mueve: como en los tornados hechos con mallas, la "
           "rotación es una ilusión del dibujo que corre por los tubos torcidos (s - Tiempo x Velocidad x flujo del tubo). La textura "
           "da la vuelta al tubo (v = vuelta) y se repite en los dos ejes; con Aplanado se reparte como en un medio tubo achatado "
           "(uv1.z), así no se aprieta en los costados de cada tubo. El campo de luz suma Lambert con una mezcla de la normal "
           "del tubo y la del tronco (color de vértice RGB: con Luz del tronco en 1 el haz entero se ilumina como un solo volumen "
           "grande), un mapa de luz de pantalla medido en el juego (regiones grandes claras y oscuras) y, restando, la sombra de "
           "contacto de los tubos de adelante (color de vértice A). Ese campo se corta en dos tonos (Smoothstep: lado iluminado "
           "y lado en sombra) y sube o baja niveles enteros de tono (Floor filtrado).")
    g.note(G3, "Contorno de un tubo", "Cuánto mira la superficie a la cámara (-normal.z del objeto) baja a 0 en la silueta del "
           "tubo. Dividirlo por DDXY da la distancia en píxeles a esa silueta (vale el doble de la real: se multiplica por 0,5). "
           "Se le restan ruidos que corren con el tubo (ondas y rasgado), y la línea clara del canto va pegada al corte. La "
           "opacidad final deja ver los tubos de atrás (los triángulos vienen ordenados de atrás hacia adelante).")

    # 1. vértices
    tm = g.n("Time", group=G1).o("Time")
    sp1v = g.n("Split", group=G1, In=g.n("UV", group=G1, fields={"m_OutputChannel": 1}))
    t_eje = sp1v.o("R")
    tubo_v = g.n("Split", group=G1, In=g.n("UV", group=G1)).o("A")
    acr = g.n("Split", group=G1, In=g.n("UV", group=G1, fields={"m_OutputChannel": 2}))
    across = g.n("Combine", group=G1, R=acr.o("R"), G=acr.o("G"), B=0.0).o("RGB")
    ramp = g.n("Smoothstep", group=G1, Edge1=g.P(o_ini, G1), Edge2=1.0, In=t_eje)
    phase = g.n("Multiply", group=G1, A=g.n("Subtract", group=G1, A=g.n("Multiply", group=G1, A=t_eje, B=g.P(o_num, G1)),
                                                B=g.n("Multiply", group=G1, A=tm, B=g.P(o_vel, G1))), B=TWO_PI)
    wave = g.n("Multiply", group=G1, A=g.n("Sine", group=G1, In=phase), B=g.P(o_amp, G1))
    nuv = g.n("Combine", group=G1, R=g.n("Subtract", group=G1, A=g.n("Multiply", group=G1, A=t_eje, B=g.P(a_esc, G1)),
                                         B=g.n("Multiply", group=G1, A=tm, B=g.P(a_vel, G1))),
              G=g.n("Multiply", group=G1, A=tubo_v, B=3.7))
    flut = g.n("Subtract", group=G1, A=g.n("Multiply", group=G1, A=g.n("GradientNoise", group=G1, UV=nuv.o("RG"), Scale=1.0), B=2.0), B=1.0)
    flut = g.n("Multiply", group=G1, A=flut, B=g.P(a_amp, G1))
    amount = g.n("Add", group=G1, A=g.n("Multiply", group=G1, A=wave, B=ramp), B=flut)
    pos = g.n("Add", group=G1, A=g.n("Position", group=G1), B=g.n("Multiply", group=G1, A=across, B=amount))

    # 2. hebras y luz
    tm2 = g.n("Time", group=G2).o("Time")
    sp0 = g.n("Split", group=G2, In=g.n("UV", group=G2))
    s0, vuelta, flujo, tubo = sp0.o("R"), sp0.o("G"), sp0.o("B"), sp0.o("A")
    s = g.n("Subtract", group=G2, A=g.n("Multiply", group=G2, A=s0, B=g.P(esc, G2)),
            B=g.n("Multiply", group=G2, A=g.n("Multiply", group=G2, A=tm2, B=g.P(vel, G2)), B=flujo))
    sp1 = g.n("Split", group=G2, In=g.n("UV", group=G2, fields={"m_OutputChannel": 1}))
    # medio tubo achatado: uv1.z es la misma vuelta corregida en la cara visible (la diferencia es chica y sin costura)
    vuelta = g.n("Lerp", group=G2, A=vuelta, B=sp1.o("B"), T=g.P(aplanado, G2))
    vt = g.n("Add", group=G2, A=g.n("Add", group=G2, A=g.n("Multiply", group=G2, A=vuelta, B=g.P(vueltas, G2)),
                                     B=g.n("Multiply", group=G2, A=s0, B=g.P(helice, G2))),
             B=g.n("Multiply", group=G2, A=tm2, B=g.P(giro, G2)))
    smp = g.n("SampleTexture2D", group=G2, preview=True, Texture=g.P(tex, G2), UV=g.n("Combine", group=G2, R=s, G=vt).o("RG"))
    nrm = g.n("Normalize", group=G2, In=g.n("NormalVector", group=G2))
    mira = g.n("Saturate", group=G2, preview=True, In=g.n("Negate", group=G2, In=g.n("Split", group=G2, In=nrm).o("B")))
    luz_dir = g.n("Normalize", group=G2, In=g.n("Combine", group=G2, R=g.P(luz_x, G2), G=g.P(luz_y, G2), B=g.P(luz_z, G2)).o("RGB"))
    # normal de la luz: la del tubo mezclada con la del tronco (color de vértice RGB = normal x 0,5 + 0,5, desde el eje): con
    # la del tronco el haz entero tiene un lado iluminado y otro en sombra, en vez de una franja clara repetida en cada tubo
    sp4 = g.n("Split", group=G2, In=g.n("VertexColor", group=G2))
    n_tronco = g.n("Subtract", group=G2, A=g.n("Multiply", group=G2, A=g.n("Combine", group=G2, R=sp4.o("R"), G=sp4.o("G"), B=sp4.o("B")).o("RGB"),
                                                    B=2.0), B=1.0)
    n_luz = g.n("Normalize", group=G2, In=g.n("Lerp", group=G2, A=nrm, B=n_tronco, T=g.P(luz_tronco, G2)))
    lam = g.n("DotProduct", group=G2, A=n_luz, B=luz_dir)
    # luz grande: el mapa de pantalla medido en el juego (uv2.zw = dónde cae el vértice en el cuadro de referencia). Como la
    # cámara es fija, una luz pegada a la pantalla queda pegada a la forma: aclara regiones enteras como en la sábana
    sp2 = g.n("Split", group=G2, In=g.n("UV", group=G2, fields={"m_OutputChannel": 2}))
    luzp = g.n("SampleTexture2D", group=G2, preview=True, Texture=g.P(luz_mapa, G2), UV=g.n("Combine", group=G2, R=sp2.o("B"), G=sp2.o("A")).o("RG")).o("R")
    grande = g.n("Multiply", group=G2, A=g.n("Subtract", group=G2, A=luzp, B=0.5), B=g.n("Multiply", group=G2, A=g.P(luz_mapa_f, G2), B=2.0))
    campo = g.n("Add", group=G2, A=g.n("Multiply", group=G2, A=lam, B=g.P(luz_f, G2)), B=grande)
    # sombra de contacto (color de vértice A): junto a la silueta de un tubo de adelante, el de atrás baja de tono
    campo = g.n("Subtract", group=G2, preview=True, A=campo, B=g.n("Multiply", group=G2, A=sp4.o("A"), B=g.P(sombra_f, G2)))
    # luz en dos tonos (cel shading): el campo de luz se corta en un lado iluminado y otro en sombra con un borde definido.
    # Una luz continua deja bandas anchas de tono intermedio; cortada, quedan masas claras y oscuras grandes, y su borde,
    # al cruzar las facetas del dibujo, toma forma de llama (como las manchas de la trenza)
    cel = g.n("Smoothstep", group=G2, Edge1=g.n("Subtract", group=G2, A=g.P(corte, G2), B=g.P(suav, G2)),
              Edge2=g.n("Add", group=G2, A=g.P(corte, G2), B=g.P(suav, G2)), In=campo)
    escalon = g.n("Multiply", group=G2, A=g.n("Subtract", group=G2, A=g.n("Multiply", group=G2, A=cel, B=2.0), B=1.0), B=g.P(esc_a, G2))
    sesgo = g.n("Add", group=G2, A=g.n("Lerp", group=G2, A=campo, B=escalon, T=g.P(esc_k, G2)), B=g.P(luz_b, G2))
    h = g.n("Add", group=G2, A=g.n("Multiply", group=G2, A=smp.o("R"), B=4.0), B=sesgo)
    # Floor filtrado (igual que en la sábana): nítido de cerca, promedio sin sesgo donde los mipmaps mezclan tonos
    w = g.n("Maximum", group=G2, A=g.n("DDXY", group=G2, In=h), B=0.0001)
    def antiderivada(x):
        n = g.n("Floor", group=G2, In=x)
        return g.n("Add", group=G2, A=g.n("Multiply", group=G2, A=n, B=g.n("Fraction", group=G2, In=x)),
                   B=g.n("Multiply", group=G2, A=g.n("Multiply", group=G2, A=n, B=g.n("Subtract", group=G2, A=n, B=1.0)), B=0.5))
    mitad = g.n("Multiply", group=G2, A=w, B=0.5)
    nivel = g.n("Divide", group=G2, A=g.n("Subtract", group=G2, A=antiderivada(g.n("Add", group=G2, A=h, B=mitad)),
                                          B=antiderivada(g.n("Subtract", group=G2, A=h, B=mitad))), B=w)
    nivel = g.n("Clamp", group=G2, In=nivel, Min=0.0, Max=3.0)
    col = g.n("Lerp", group=G2, preview=True, A=g.P(c_base, G2), B=g.P(c_claro, G2), T=g.n("Divide", group=G2, A=nivel, B=3.0))
    radio = sp1.o("G")
    l_fade =g.n("Saturate", group=G2, In=g.n("Divide", group=G2, A=g.n("Subtract", group=G2, A=radio, B=0.3), B=g.P(l_radio, G2)))
    smp2 = g.n("SampleTexture2D", group=G2, Texture=g.P(tex, G2),
               UV=g.n("Combine", group=G2, R=g.n("Add", group=G2, A=g.n("Multiply", group=G2, A=s, B=1.31), B=0.27),
                      G=g.n("OneMinus", group=G2, In=vt)).o("RG"))
    k_col = g.n("OneMinus", group=G2, In=g.n("Smoothstep", group=G2, Edge1=g.n("Subtract", group=G2, A=g.P(l_col_fin, G2), B=0.12),
                                             Edge2=g.n("Add", group=G2, A=g.P(l_col_fin, G2), B=0.12), In=sp1.o("R")))
    en_col = g.n("Lerp", group=G2, A=g.P(l_brazo, G2), B=g.P(l_col, G2), T=k_col)
    lineas = g.n("Maximum", group=G2, A=smp.o("G"), B=g.n("Saturate", group=G2, In=g.n("Multiply", group=G2, A=smp2.o("G"), B=en_col)))
    col = g.n("Lerp", group=G2, A=col, B=g.P(c_linea, G2), T=g.n("Multiply", group=G2, A=lineas, B=l_fade))
    col = g.n("Lerp", group=G2, preview=True, A=col, B=g.P(c_dest, G2), T=g.n("Multiply", group=G2, A=smp.o("B"), B=l_fade))

    # 3. contorno, canto y transparencia
    tm3 = g.n("Time", group=G3).o("Time")
    tb = g.n("Multiply", group=G3, A=tm3, B=g.P(b_vel, G3))
    s_b = g.n("Subtract", group=G3, A=g.n("Multiply", group=G3, A=s0, B=g.P(esc, G3)), B=g.n("Multiply", group=G3, A=tm3, B=g.P(b_flujo, G3)))
    semilla = g.n("Multiply", group=G3, A=tubo, B=7.3)

    def centrado(e, escala, sem, rapidez):
        uv = g.n("Combine", group=G3, R=g.n("Multiply", group=G3, A=e, B=escala),
                 G=g.n("Add", group=G3, A=sem, B=g.n("Multiply", group=G3, A=tb, B=rapidez))).o("RG")
        return g.n("Subtract", group=G3, A=g.n("Multiply", group=G3, A=g.n("GradientNoise", group=G3, UV=uv, Scale=1.0), B=2.0), B=1.0)

    grande = g.n("Multiply", group=G3, A=centrado(s_b, g.P(ond_esc, G3), g.n("Add", group=G3, A=semilla, B=2.1), 0.5), B=g.P(ond, G3))
    medio = g.n("Multiply", group=G3, A=centrado(s_b, g.P(ras_esc, G3), semilla, 1.0), B=g.P(ras, G3))
    # en los tubos finos (cerca de la punta) las ondas del borde se achican con el radio
    finos = g.n("Saturate", group=G3, In=g.n("Divide", group=G3, A=g.n("Split", group=G3, In=g.n("UV", group=G3, fields={"m_OutputChannel": 1})).o("G"), B=2.0))
    recorte = g.n("Add", group=G3, A=g.P(margen, G3), B=g.n("Multiply", group=G3, A=g.n("Add", group=G3, A=grande, B=medio), B=finos))
    dpx = g.n("Multiply", group=G3, A=g.n("Divide", group=G3, A=g.n("Subtract", group=G3, A=mira, B=g.P(umbral, G3)),
                                          B=g.n("Maximum", group=G3, A=g.n("DDXY", group=G3, In=mira), B=0.0001)), B=0.5)
    d_side = g.n("Subtract", group=G3, A=dpx, B=recorte)
    d_end = g.n("Split", group=G3, In=g.n("UV", group=G3, fields={"m_OutputChannel": 3})).o("R")
    d_tip = g.n("Subtract", group=G3, A=g.n("Divide", group=G3, A=d_end, B=g.n("Maximum", group=G3, A=g.n("DDXY", group=G3, In=d_end), B=0.0001)),
                B=g.P(margen, G3))
    d = g.n("Minimum", group=G3, A=d_side, B=d_tip)
    alpha = g.n("Multiply", group=G3, preview=True, A=g.n("Saturate", group=G3, In=g.n("Add", group=G3, A=d, B=0.5)), B=g.P(opac, G3))
    pres = g.n("Smoothstep", group=G3, Edge1=-0.05, Edge2=0.05,
               In=g.n("Subtract", group=G3, A=g.n("Multiply", group=G3, A=centrado(s_b, 18.0, g.n("Add", group=G3, A=semilla, B=9.1), 0.3), B=0.5),
                      B=g.n("Subtract", group=G3, A=0.5, B=g.P(c_pres, G3))))
    pegado = g.n("OneMinus", group=G3, In=g.n("Saturate", group=G3, In=g.n("Subtract", group=G3, A=d, B=g.P(canto, G3))))
    col = g.n("Lerp", group=G3, preview=True, A=col, B=g.P(c_canto, G3), T=g.n("Multiply", group=G3, A=pegado, B=pres))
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
    hzc = g.prop("color", "Bruma del horizonte: color", "_HorizonColor", (0.706, 0.117, 0.296, 1))
    hzh = g.prop("float", "Bruma del horizonte: altura", "_HorizonHeight", 0.45, (0, 1), slider=True)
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
    v = g.n("Split", group=G2, In=uv).o("G")
    hz = g.n("Smoothstep", group=G2, Edge1=g.P(hzh, G2), Edge2=0.0, In=v)
    col = g.n("Lerp", group=G2, preview=True, A=col, B=g.P(hzc, G2), T=hz)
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
def chispas(name="SG_Chispas", blend="additive"):
    g = Graph(name, blend=blend)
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
    fall = g.P(g.prop("float", "Caer en vez de subir (0/1)", "_Fall", 0.0, (0, 1), slider=True), G3)
    pos = g.n("Combine", group=G3, R=px, G=g.n("Lerp", group=G3, A=life, B=g.n("OneMinus", group=G3, In=life), T=fall))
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
    g.output(g.n("Multiply", group=G1, A=smp.o("RGBA"), B=cc), alpha)
    return g

ALL = {"velo_humo": velo_humo, "estela_cinta": estela_cinta, "sabana_humo": sabana_humo, "tubo_humo": tubo_humo, "cielo_rojo": cielo_rojo, "niebla_verde": niebla_verde, "llama_verde": llama_verde,
       "resplandor": resplandor, "chispas": chispas, "ceniza": lambda: chispas("SG_Ceniza", "alpha"), "silueta": silueta}
