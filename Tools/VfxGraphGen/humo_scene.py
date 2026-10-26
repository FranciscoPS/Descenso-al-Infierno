"""Fuente única de la estación del humo rojo: materiales (grafo + valores) y objetos (malla CintaHumo).
La usan build_assets.py (para escribir la escena) y preview3d.py (para previsualizar sin Unity).
Cámara de la estación: z=-12, FOV vertical 36°, 16:9. Euler Z negativo inclina la cinta a la derecha.
Encaje con la grabación (2.8:1) en proporciones reales: ocupa todo el ancho y su borde superior queda al 25% del alto."""

MATERIALS = {
    # Velo principal: abanico curvado (medio tubo) que sube, converge en una esquina y se dobla a la derecha ("techo").
    "M_VFX_Velo_Frente": ("velo_humo", dict(_Shear=0.152, _WidthBase=0.842, _WidthTop=0.169, _WidthPow=0.562, _WidthNeck=1.0, _Curl=160.8,
                                            _Bend=1.453, _BendStart=0.269, _BendEnd=0.529, _TwistTurns=0.0, _TwistPhase=0.0, _RollAmp=0.02,
                                            _BandSkew=-1.0, _BandSpin=0.0, _FlowScale=4.0, _FlowSpeed=0.21, _FlowPow=1.5, _GlowPos=0.12, _GlowWidth=0.06,
                                            _Bands=20.0, _LineAmount=0.4, _LineWidth=0.06, _ToneVar=1.2, _ToneScale=2.2, _BandWobble=0.18, _BandWobbleScale=2.2,
                                            _VeryLightAmount=0.3, _FineStrength=0.2, _FineDensity=1.5, _FadeBase=0.05)),
    # Pliegue: la parte de abajo a la derecha que asoma por detrás de la silueta del velo principal y sube despacio.
    "M_VFX_Velo_Pliegue": ("velo_humo", dict(_WidthBase=0.50, _WidthTop=0.32, _Curl=60.0, _Bend=0.21, _TwistTurns=-0.05, _RollAmp=0.08, _RollSpeed=0.07,
                                             _FlowSpeed=0.15, _Bands=3.0, _GlowPos=0.85, _GlowWidth=0.06, _LineAmount=0.9, _FineStrength=0.6,
                                             _ColorDark=(0.62, 0.12, 0.29, 1), _ColorLight=(0.73, 0.14, 0.29, 1), _TipStart=0.9)),
    "M_VFX_Velo_Izquierda": ("velo_humo", dict(_WidthBase=0.72, _WidthTop=0.55, _Curl=165.0, _Bend=0.17, _TipStart=0.92, _LineAmount=0.45,
                                               _FineStrength=0.25, _FineDensity=1.5, _TwistTurns=0.0, _TwistPhase=0.0, _RollAmp=0.03, _RollSpeed=0.04,
                                               _BandSkew=-0.7, _BandSpin=0.0, _Bands=14.0, _GlowPos=0.10, _FlowSpeed=0.06, _ToneVar=1.0, _ToneScale=2.0, _BandWobble=0.08, _BandWobbleScale=1.8,
                                               _ColorDark=(0.66, 0.11, 0.29, 1), _ColorLight=(0.77, 0.13, 0.30, 1))),
    "M_VFX_Velo_Derecha": ("velo_humo", dict(_WidthBase=0.80, _WidthTop=0.60, _Curl=150.0, _Bend=0.35, _TwistTurns=0.0, _RollAmp=0.04, _Bands=14.0, _GlowPos=0.08,
                                             _BandSkew=-0.7, _BandSpin=0.0, _FlowSpeed=0.08, _ToneVar=1.0, _ToneScale=2.5, _BandWobble=0.08, _BandWobbleScale=1.8, _ColorDark=(0.64, 0.10, 0.28, 1), _ColorLight=(0.74, 0.12, 0.30, 1))),
    "M_VFX_Estela_1": ("estela_cinta", dict(_WidthBase=0.09, _WidthTop=0.12, _TwistTurns=0.15, _Bend=0.52, _SpinSpeed=0.0, _RollAmp=0.05, _TaperIn=0.25, _TaperOut=0.3, _GapCut=0.12)),
    "M_VFX_Estela_2": ("estela_cinta", dict(_WidthBase=0.14, _WidthTop=0.16, _TwistTurns=0.2, _Bend=0.18, _SpinSpeed=0.0, _RollAmp=0.06, _TwistPhase=0.05, _TaperIn=0.2, _TaperOut=0.35, _GapCut=0.1)),
    "M_VFX_Estela_3": ("estela_cinta", dict(_WidthBase=0.12, _WidthTop=0.15, _TwistTurns=0.2, _Bend=0.98, _SpinSpeed=0.0, _RollAmp=0.06, _TwistPhase=0.1, _GapCut=0.2)),
    "M_VFX_Estela_4": ("estela_cinta", dict(_WidthBase=0.16, _WidthTop=0.18, _TwistTurns=0.2, _Bend=0.14, _SpinSpeed=0.0, _RollAmp=0.06, _TwistPhase=0.05, _GapCut=0.15)),
}

# (nombre, material, posición, escala, rotación Z en grados)
OBJECTS = [
    ("Velo_Derecha", "M_VFX_Velo_Derecha", (30.15, -9.36, 48), 19.79, -20.0),
    ("Velo_Izquierda", "M_VFX_Velo_Izquierda", (-30.08, -5.82, 44), 25.25, -8.0),
    ("Velo_Pliegue", "M_VFX_Velo_Pliegue", (-6.48, -4.47, 43), 5.93, 16.0),
    ("Velo_Frente", "M_VFX_Velo_Frente", (-19.79, -5.6, 40), 41.34, -7.69),
    ("Estela_1", "M_VFX_Estela_1", (-11.96, -4.58, 18), 7.15, -38.0),
    ("Estela_2", "M_VFX_Estela_2", (1.04, -3.22, 18), 4.02, -38.0),
    ("Estela_3", "M_VFX_Estela_3", (4.69, -5.73, 16), 6.86, -22.0),
    ("Estela_4", "M_VFX_Estela_4", (11.71, -3.28, 18), 2.37, -24.0),
]
