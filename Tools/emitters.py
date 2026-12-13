"""Physical dimensions in metres, Blender axes. Output unit = 40 cd/m²."""

from pathlib import Path
import numpy as np
import json
import math

# Rated flux through the shade, CCT, centroid, radius and axial half-length.
# The last record is flux admitted at the aperture before grille occlusion.
fixtures = [
    ("Entry", 785, 5650, (-0.725, 2.65, 2.081), 0.083, 0.119),
    ("Desk", 365, 5250, (-0.725, 6.87, 2.081), 0.083, 0.119),
    ("End", 775, 5450, (3.49, 9.085, 2.081), 0.083, 0.119),
    ("Pendant", 980, 5550, (0, 8.41, 2.318), 0.128, 0.087),
    ("Reading", 104, 3960, (-0.65, 5.448, 1.097), 0.051, 0.016),
    ("Night", 172, 6680, (0, 9.453, 1.595), 0.415, 0.65),
]


def planck(t):
    # Planckian locus xy approximation in the 2222-25000 K range.
    if t <= 4000:
        x = -0.2661239e9 / t**3 - 0.234358e6 / t**2 + 0.8776956e3 / t + 0.17991
        y = -0.9549476 * x**3 - 1.37418593 * x * x + 2.09137015 * x - 0.16748867
    else:
        x = -3.0258469e9 / t**3 + 2.1070379e6 / t**2 + 0.2226347e3 / t + 0.24039
        y = 3.081758 * x**3 - 5.8733867 * x * x + 3.75112997 * x - 0.37001483
    return np.array([x / y, 1, (1 - x - y) / y])


def color(t):
    bradford = np.array([[0.8951, 0.2664, -0.1614], [-0.7502, 1.7135, 0.0367], [0.0389, -0.0685, 1.0296]])
    ratio = (bradford @ [0.95047, 1, 1.08883]) / (bradford @ planck(4820))
    xyz = np.linalg.solve(bradford, ratio * (bradford @ planck(t)))
    rgb = (
        np.array(
            [[3.24045, -1.53714, -0.49853], [-0.96927, 1.87601, 0.04156], [0.05564, -0.20403, 1.05723]]
        )
        @ xyz
    )
    return rgb / (rgb @ [0.2126, 0.7152, 0.0722])


def vec(a):
    return dict(zip("xyz", map(float, a)))


def records():
    for i, (name, lm, t, (x, y, z), r, h) in enumerate(fixtures):
        area = 4 * r * h if i == 5 else 4 * math.pi * r * (h + 0.5 * r)
        yield dict(
            name=name,
            lumens=lm,
            kelvin=t,
            position=vec((x, z, y)),
            radius=r,
            halfHeight=h,
            color=vec(color(t)),
            radiance=lm / (40 * math.pi * area),
        )


if __name__ == "__main__":
    import sys

    out = Path(sys.argv[1])
    np.float32([[*pos, r, h, lm, *color(temp)] for _, lm, temp, pos, r, h in fixtures]).tofile(
        out / "sources.bin"
    )
    print([(f["name"], round(f["radiance"], 2)) for f in records()])
