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

# Sábana calcada del juego (Screen Recording 7.10.48): malla en abanico de sabana_mesh.py + SG_SabanaHumo + T_HumoHebras.
# Colores medidos en la grabación: fondo #B7034D, facetas hasta #D12654, líneas #F35275, destello salmón #EF6C68.
# Orden de dibujo fijo (cola): estelas de atrás 2989, sábana 2990, estelas de adelante 2991, ciudad 3000.
SABANA_TEXTURA_SEMILLA = 23
PANEL_TEXTURA_SEMILLA = 21
SABANA_MATERIALS = {
    # Contorno medido en el juego (desvío del borde por escalas): 0,70 px en 1,5-6 px, 2,35 px en 6-20 px, 7,8 px en 20-60 px;
    # el borde se mueve ~0,22 % del ancho de pantalla por segundo.
    # Velocidad del dibujo: 0,029 vueltas/s = 2,8 % del ancho de pantalla por segundo a lo largo de las hebras, lo medido en la
    # toma del cuadro 140 (desenrollando la imagen a lo largo de las hebras, cuadros 123-155 sin corte ni paneo de cámara).
    "M_VFX_Sabana": dict(queue=2990, _Velocidad=0.029, _BordeFlujo=0.02, _EscalaLargo=1.0, _LineasAnchoTela=2.5, _LineasColumna=0.25, _LineasColumnaHasta=0.45, _LineasBrazo=1.8,
                         _MargenPx=4.0, _ContornoPx=7.0, _ContornoEscala=7.0, _RasgadoPx=3.5, _RasgadoEscala=50.0,
                         _DientesPx=0.6, _DientesEscala=230.0, _BordeVelocidad=1.0,
                         _CantoPx=1.1, _CantoPresencia=0.65, _CantoDespegue=0.0,
                         _LuzFuerza=0.9, _LuzVariacion=0.2, _LuzVelocidad=0.03,
                         _FlecoLargo=0.0, _FlecoCantidad=6.0, _FlecoProporcion=0.35, _FlecoVelocidad=0.04,
                         _ColorDestello=(0.961, 0.373, 0.439, 1),
                         _OndaAmp=0.45, _OndaCantidad=1.6, _OndaVelocidad=0.07, _OndaInicio=0.2,
                         _AleteoAmp=0.45, _AleteoEscala=5.0, _AleteoVelocidad=0.45,
                         # Torsión (medida en la cinemática): la cara delantera termina en un pliegue que deja ver la tira
                         # trasera; el pliegue se abre y se cierra con un periodo de ~9 s. El borde exterior se enrolla.
                         _PliegueAncho=0.25, _PliegueDesde=0.19, _PliegueHasta=0.455, _PliegueCierre=0.045, _PliegueOscila=0.35,
                         _PliegueVelocidad=0.14, _PliegueOndas=0.8, _PliegueRasgadoPx=1.5,
                         _GiroInclinacion=0.0, _GiroDesdeV=0.4, _GiroPicoT=0.40, _GiroHastaT=0.50,
                         _RizoAnchoPx=26.0, _RizoDesde=0.24, _RizoHasta=0.52, _RizoOscila=0.5, _RizoVelocidad=0.09, _RizoLineaPx=1.3),
    # Tira trasera (Panel_Trasero): la otra cara de la tela en el borde derecho de la columna. Misma paleta que la sábana
    # (medido: fondo #BA0350, facetas #C40E58/#D3285F, líneas #EF5667), dibujo propio con muchas líneas finas casi rectas
    # (T_HumoPanel) y flujo hacia arriba a ~45 % de la velocidad de la cara delantera (cinemática: 0,8 contra 1,9 % del ancho/s).
    # Ondula con los mismos valores que la sábana: comparten t y su borde derecho es la silueta.
    "M_VFX_Panel": dict(queue=2989, _HebrasTex="T_HumoPanel", _Velocidad=0.013, _BordeFlujo=0.02, _EscalaLargo=1.0, _LineasAnchoTela=0.6, _LineasColumna=0.0,
                        _ColorBase=(0.729, 0.012, 0.314, 1), _ColorClaro=(0.827, 0.157, 0.373, 1), _ColorLinea=(0.937, 0.337, 0.404, 1),
                        _ColorDestello=(0.961, 0.373, 0.439, 1),
                        _MargenPx=4.0, _ContornoPx=7.0, _ContornoEscala=7.0, _RasgadoPx=3.5, _RasgadoEscala=50.0,
                        _DientesPx=0.6, _DientesEscala=230.0, _BordeVelocidad=1.0,
                        _CantoPx=1.1, _CantoPresencia=0.65, _CantoDespegue=0.0,
                        _LuzFuerza=0.0, _LuzVariacion=0.15, _LuzVelocidad=0.03,
                        _FlecoLargo=0.0,
                        _OndaAmp=0.45, _OndaCantidad=1.6, _OndaVelocidad=0.07, _OndaInicio=0.2,
                        _AleteoAmp=0.45, _AleteoEscala=5.0, _AleteoVelocidad=0.45),
    # Estelas: cintas finas color salmón (#EC6268 medido) que cruzan delante de la columna; borde casi liso.
    "M_VFX_Estela_Salmon": dict(queue=2991, _ColorBase=(0.925, 0.384, 0.408, 1), _ColorClaro=(0.957, 0.455, 0.431, 1),
                                _ColorLinea=(0.965, 0.49, 0.45, 1), _ColorDestello=(0.965, 0.49, 0.45, 1), _ColorCanto=(0.94, 0.43, 0.43, 1),
                                _Velocidad=0.03, _BordeFlujo=0.03, _EscalaLargo=3.0, _CantoPx=0.0, _CantoPresencia=1.0, _CantoDespegue=0.0, _LuzFuerza=0.0, _LuzVariacion=0.0, _LineasColumna=0.0,
                                _MargenPx=0.6, _ContornoPx=1.2, _ContornoEscala=5.0, _RasgadoPx=0.5, _RasgadoEscala=40.0, _DientesPx=0.4,
                                _FlecoLargo=0.0, _OndaAmp=0.35, _OndaCantidad=1.2, _OndaVelocidad=0.06, _OndaInicio=0.0,
                                _AleteoAmp=0.08, _AleteoEscala=4.0, _AleteoVelocidad=0.1),
    # Lenguas: rosa más claro que la tela (bajo la cortina final del brazo).
    "M_VFX_Lengua": dict(queue=2991, _ColorBase=(0.851, 0.204, 0.376, 1), _ColorClaro=(0.894, 0.267, 0.408, 1),
                         _ColorLinea=(0.93, 0.36, 0.45, 1), _ColorDestello=(0.93, 0.36, 0.45, 1), _ColorCanto=(0.93, 0.36, 0.45, 1),
                         _Velocidad=0.02, _BordeFlujo=0.02, _EscalaLargo=2.0, _CantoPx=1.0, _CantoPresencia=1.0, _CantoDespegue=0.0, _LuzFuerza=0.0, _LuzVariacion=0.0, _LineasColumna=0.0,
                         _MargenPx=0.6, _ContornoPx=1.0, _ContornoEscala=5.0, _RasgadoPx=0.6, _RasgadoEscala=40.0, _DientesPx=0.4,
                         _FlecoLargo=0.0, _OndaAmp=0.25, _OndaCantidad=1.0, _OndaVelocidad=0.06, _OndaInicio=0.0,
                         _AleteoAmp=0.1, _AleteoEscala=4.0, _AleteoVelocidad=0.1),
}
# Prototipo "ramas torcidas" (estación VFX_1b_HumoRamas, a la izquierda de la del humo rojo): la misma tela hecha de tres
# ramas trenzadas fijas por las que sube el dibujo (ramas_mesh.py). Mismos valores que la sábana, sin pliegue ni rizo (la
# torsión la hacen las ramas) y con luz de tubo por rama (T_HumoLuzRama: un costado iluminado, el otro en el fondo).
SABANA_MATERIALS["M_VFX_Ramas"] = dict(SABANA_MATERIALS["M_VFX_Sabana"], _LuzTex="T_HumoLuzRama",
                                       _PliegueAncho=0.0, _RizoAnchoPx=0.0, _GiroInclinacion=0.0)
RAMAS_OBJECTS = [("Ramas_Humo", "Ramas_Humo", "M_VFX_Ramas"), ("Trenza_Humo", "Trenza_Humo", "M_VFX_Ramas")]

# Prototipo "tubos torcidos" (estación VFX_1c_HumoTubos): malla 3D de cuatro tubos trenzados fijos (tubos_mesh.py) con
# SG_TuboHumo: el dibujo de la sábana (T_HumoTubo, que se repite alrededor del tubo) corre por cada tubo, la luz sale de la
# normal en niveles de tono y la opacidad deja ver los tubos de atrás. Misma paleta y contorno que la sábana.
TUBO_TEXTURA_SEMILLA = 25
TUBO_MATERIALS = {
    # Francisco: "se ve muy uniforme, fino en lugar de grande y masivo". Segunda pasada: dibujo más grande, mapa de luz de
    # pantalla medido en el juego, más opacidad, menos líneas. Tercera: la luz sale del tronco entero (_LuzTronco), los tubos
    # de adelante oscurecen a los de atrás (_SombraFuerza), el dibujo se reparte como en un medio tubo achatado (_Aplanado)
    # y la textura otra vez al doble de tamaño.
    "M_VFX_Tubos": dict(queue=2990, _Velocidad=0.029, _BordeFlujo=0.02, _Opacidad=0.95, _EscalaLargo=1.0, _EscalaVuelta=1.0,
                        _Helice=0.0, _GiroVelocidad=0.0, _LuzX=-0.45, _LuzY=0.6, _LuzZ=-0.65, _LuzFuerza=0.8, _LuzBase=-0.4,
                        _LuzTronco=0.7, _SombraFuerza=1.0, _Aplanado=1.0,
                        # luz en dos tonos: el lado iluminado deja el dibujo como está (el fondo no sube: así las manchas
                        # claras son las facetas, como en la trenza) y el lado en sombra baja las facetas un nivel
                        _LuzEscalonado=0.9, _LuzEscalon=0.5, _LuzCorte=0.1, _LuzSuavidad=0.2,
                        _LuzMapa="T_HumoLuzPantalla", _LuzMapaFuerza=0.9,
                        _LineasRadio=1.5, _LineasColumna=0.5, _LineasColumnaHasta=0.45, _LineasBrazo=1.8, _BordeUmbral=0.1, _MargenPx=2.0, _ContornoPx=6.0, _ContornoEscala=7.0,
                        _RasgadoPx=3.0, _RasgadoEscala=50.0, _BordeVelocidad=1.0, _CantoPx=1.1, _CantoPresencia=0.5,
                        _OndaAmp=0.45, _OndaCantidad=1.6, _OndaVelocidad=0.07, _OndaInicio=0.2,
                        _AleteoAmp=0.3, _AleteoEscala=5.0, _AleteoVelocidad=0.45),
}
TUBO_OBJECTS = [("Tubos_Humo", "Tubos_Humo", "M_VFX_Tubos")]

# Objetos de la sábana: (nombre, malla, material). La posición la trae cada malla (x, y del encuadre y su z).
SABANA_OBJECTS = [
    ("Panel_Trasero", "Panel_Trasero", "M_VFX_Panel"),
    ("Sabana_Humo", "Sabana_Humo", "M_VFX_Sabana"),
    ("Estela_Larga", "Estela_Larga", "M_VFX_Estela_Salmon"),
    ("Estela_Esquina", "Estela_Esquina", "M_VFX_Estela_Salmon"),
    ("Lengua_1", "Lengua_1", "M_VFX_Lengua"),
    ("Lengua_2", "Lengua_2", "M_VFX_Lengua"),
]
