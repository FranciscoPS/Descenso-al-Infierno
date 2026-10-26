"""Coloca una cinta (sin cizalla) para que su línea central vaya del punto u0 al u1 de pantalla (coords Unity 0..1),
saliendo con ángulo a0 y llegando con a1 (grados sobre la horizontal). Devuelve pos, escala, rot_z y _Bend."""
import math
TAN = math.tan(math.radians(18)); ASP = 16 / 9
def world(u, z):
    hh = TAN * (z + 12); hw = hh * ASP
    return ((u[0] - 0.5) * 2 * hw, (0.5 - u[1]) * 2 * hh)
def place(u0, u1, a0, a1, z, frac=1.0):
    """frac: fracción del largo de la cinta que ocupa el tramo u0->u1 (si la cinta sigue más allá)."""
    p0 = world(u0, z); p1 = world(u1, z)
    B = math.radians(a0 - a1)                 # positivo = se dobla a la derecha
    chord = math.hypot(p1[0] - p0[0], p1[1] - p0[1])
    Bs = B if abs(B) > 1e-4 else 1e-4
    Lseg = chord * Bs / (2 * math.sin(Bs / 2))
    L = Lseg / frac
    rot = a0 - 90.0
    # con la fracción, el giro total de la cinta es B/frac
    return dict(pos=[round(p0[0], 2), round(p0[1], 2), z], scale=round(L, 2), rot_z=round(rot, 1), bend=round(B / frac, 3))
if __name__ == "__main__":
    import json, sys
    for name, u0, u1, a0, a1, z, frac in json.loads(sys.argv[1]):
        print(name, place(u0, u1, a0, a1, z, frac))
