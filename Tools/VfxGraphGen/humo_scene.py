"""Fuente única de la estación del humo rojo: materiales (grafo + valores) y objetos (malla CintaHumo).
La usan build_assets.py (para escribir la escena) y preview3d.py (para previsualizar sin Unity).
Cámara de la estación: z=-12, FOV vertical 36°, 16:9. Euler Z negativo inclina la cinta a la derecha.
Encaje con la grabación (2.8:1) en proporciones reales: ocupa todo el ancho y su borde superior queda al 25% del alto."""

MATERIALS = {
    # Velo principal: un pañuelo de seda larguísimo flotando muy despacio. Sábana plana que sube desde detrás de la
    # ciudad, se dobla a la derecha y se va dando vuelta sobre sí misma (torsión que recorre la tela) mientras una
    # onda lenta la ondula hacia la cámara y de lado. Mide el doble de lo que se ve: la segunda curva la saca de
    # cuadro por arriba a la derecha, así nunca se ve dónde termina.
    "M_VFX_Velo_Frente": ("velo_humo", dict(_Shear=0.264, _WidthBase=0.33, _WidthTop=0.11, _WidthPow=0.6, _WidthNeck=0.5, _Curl=0.0,
                                            _Bend=1.367, _BendStart=0.106, _BendEnd=0.22, _Bend2=-0.7, _Bend2Start=0.30, _Bend2End=0.48,
                                            _TwistTurns=0.8, _TwistPhase=0.072, _SpinSpeed=-0.012, _RollAmp=0.0, _TwistNoise=0.03, _TwistNoiseScale=4.0,
                                            _WaveAmpZ=0.05, _WaveAmpX=0.02, _WaveCount=3.0, _WaveSpeed=0.016, _WaveLag=1.6, _WaveCup=80.0, _WaveBase=0.125,
                                            _SwayAmp=0.006, _SwayFreq=3.0,
                                            _BandSkew=-0.15, _BandSpin=0.0, _FlowScale=11.3, _FlowSpeed=0.21, _FlowPow=1.5, _GlowPos=0.12, _GlowWidth=0.06,
                                            _Bands=14.0, _LineAmount=0.45, _LineWidth=0.06, _ToneVar=1.2, _ToneScale=2.2, _BandWobble=0.12, _BandWobbleScale=2.2,
                                            _VeryLightAmount=0.3, _FineStrength=0.2, _FineDensity=1.5, _FadeBase=0.025)),
    # Velos laterales: la misma tela, más lejos, con su propia torsión y onda (desfasadas para que no se muevan a la vez).
    "M_VFX_Velo_Izquierda": ("velo_humo", dict(_WidthBase=0.25, _WidthTop=0.19, _WidthNeck=0.5, _Curl=0.0, _Bend=0.34,
                                               _TwistTurns=0.5, _TwistPhase=-0.175, _SpinSpeed=0.01, _RollAmp=0.0, _TwistNoiseScale=4.0,
                                               _WaveAmpZ=0.04, _WaveAmpX=0.015, _WaveCount=2.5, _WaveSpeed=0.013, _WaveLag=2.2, _WaveCup=60.0, _WaveBase=0.15,
                                               _SwayAmp=0.006, _SwayFreq=3.0, _TipStart=0.92, _LineAmount=0.45, _FineStrength=0.25, _FineDensity=1.5,
                                               _BandSkew=-0.15, _BandSpin=0.0, _Bands=9.0, _GlowPos=0.10, _FlowScale=6.0, _FlowSpeed=0.06,
                                               _ToneVar=1.0, _ToneScale=2.0, _BandWobble=0.08, _BandWobbleScale=1.8,
                                               _ColorDark=(0.66, 0.11, 0.29, 1), _ColorLight=(0.77, 0.13, 0.30, 1))),
    "M_VFX_Velo_Derecha": ("velo_humo", dict(_WidthBase=0.295, _WidthTop=0.22, _WidthNeck=0.5, _Curl=0.0, _Bend=0.70,
                                             _TwistTurns=0.5, _TwistPhase=0.015, _SpinSpeed=-0.009, _RollAmp=0.0, _TwistNoiseScale=4.0,
                                             _WaveAmpZ=0.04, _WaveAmpX=0.015, _WaveCount=2.5, _WaveSpeed=0.014, _WaveLag=0.8, _WaveCup=60.0, _WaveBase=0.15,
                                             _SwayAmp=0.006, _SwayFreq=3.0, _Bands=14.0, _GlowPos=0.08, _BandSkew=-0.15, _BandSpin=0.0,
                                             _FlowScale=6.0, _FlowSpeed=0.08, _ToneVar=1.0, _ToneScale=2.5, _BandWobble=0.08, _BandWobbleScale=1.8,
                                             _ColorDark=(0.64, 0.10, 0.28, 1), _ColorLight=(0.74, 0.12, 0.30, 1))),
    "M_VFX_Estela_1": ("estela_cinta", dict(_WidthBase=0.09, _WidthTop=0.12, _TwistTurns=0.15, _Bend=0.52, _SpinSpeed=0.0, _RollAmp=0.05, _TaperIn=0.25, _TaperOut=0.3, _GapCut=0.12)),
    "M_VFX_Estela_2": ("estela_cinta", dict(_WidthBase=0.14, _WidthTop=0.16, _TwistTurns=0.2, _Bend=0.18, _SpinSpeed=0.0, _RollAmp=0.06, _TwistPhase=0.05, _TaperIn=0.2, _TaperOut=0.35, _GapCut=0.1)),
    "M_VFX_Estela_3": ("estela_cinta", dict(_WidthBase=0.12, _WidthTop=0.15, _TwistTurns=0.2, _Bend=0.98, _SpinSpeed=0.0, _RollAmp=0.06, _TwistPhase=0.1, _GapCut=0.2)),
    "M_VFX_Estela_4": ("estela_cinta", dict(_WidthBase=0.16, _WidthTop=0.18, _TwistTurns=0.2, _Bend=0.14, _SpinSpeed=0.0, _RollAmp=0.06, _TwistPhase=0.05, _GapCut=0.15)),
}

# (nombre, material, posición, escala, rotación Z en grados)
OBJECTS = [
    ("Velo_Derecha", "M_VFX_Velo_Derecha", (30.15, -9.36, 48), 39.6, -20.0),
    ("Velo_Izquierda", "M_VFX_Velo_Izquierda", (-30.08, -5.82, 44), 50.5, -8.0),
    ("Velo_Frente", "M_VFX_Velo_Frente", (-18.11, -5.6, 40), 85.4, -9.29),
    ("Estela_1", "M_VFX_Estela_1", (-11.96, -4.58, 18), 7.15, -38.0),
    ("Estela_2", "M_VFX_Estela_2", (1.04, -3.22, 18), 4.02, -38.0),
    ("Estela_3", "M_VFX_Estela_3", (4.69, -5.73, 16), 6.86, -22.0),
    ("Estela_4", "M_VFX_Estela_4", (11.71, -3.28, 18), 2.37, -24.0),
]
