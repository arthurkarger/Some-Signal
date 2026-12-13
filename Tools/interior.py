"""The relay house. Metres, Z up. Wall-local -Y points into the corridor."""

from math import pi, sin, cos, radians
import random
import bpy, bmesh
from mathutils import Vector, Matrix
from collections import defaultdict

rng = random.Random(4711)
H = 2.58
pools = defaultdict(list)


def place(file, zone, x, y, angle=0):
    global transform, key
    key = file, zone
    transform = Matrix.Translation((x, y, 0)) @ Matrix.Rotation(radians(angle), 4, "Z")


def part(mat, verts, faces, bevel=0, uv=None, grain=None, smooth=False):
    pools[key + (mat,)].append(([transform @ Vector(v) for v in verts], faces, bevel, uv, grain, smooth))


def join_parts(k, parts):
    mesh = bpy.data.meshes.new("_".join(k))
    bm = bmesh.new()
    tex = bm.loops.layers.uv.new("Surface")
    for verts, faces, b, uv, grain, smooth in parts:
        vv = [bm.verts.new(v) for v in verts]
        fs = [bm.faces.new([vv[i] for i in f]) for f in faces]
        if b:
            edges = {e for f in fs for e in f.edges if e.is_manifold}
            bmesh.ops.bevel(
                bm,
                geom=list(edges),
                offset=b,
                segments=2 if b >= 0.006 else 1,
                affect="EDGES",
                profile=0.5,
            )
            # Bevel replaces original vertices, collect every newly created face.
            fs = [f for f in bm.faces if not f.tag]
        scale = {
            "Boards": 2.0,
            "Lime": 2.23,
            "Stucco": 2.0,
            "Damask": 2.5,
            "Walnut": 1.0,
            "Oak": 1.0,
            "Trim": 1.2,
        }.get(k[2], 0.52)
        off = rng.uniform(0, 4) if grain else 0
        uv_by_vertex = dict(zip(vv, uv)) if uv else {}
        for f in fs:
            f.tag = True
            f.normal_update()
            f.smooth = smooth and len(f.verts) == 4
            nx, ny, nz = map(abs, f.normal)
            for j, l in enumerate(f.loops):
                x, y, z = l.vert.co
                if nz >= max(nx, ny):
                    u, v = x, y
                elif nx > ny:
                    u, v = y, z
                else:
                    u, v = x, z
                if k[2] == "Boards":
                    u, v = (y, -x) if k[1] in ("Span0", "Span1", "Span2") else (x, y)
                if grain == "h":
                    u, v = v, -u
                vscale = 0.5 if k[2] in ("Walnut", "Oak") else 1
                l[tex].uv = uv_by_vertex[l.vert] if uv else (u / scale + off, v / (scale * vscale) + off)
    bmesh.ops.triangulate(bm, faces=list(bm.faces))
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    obj = bpy.data.objects.new(mesh.name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def mill(m, x, y, z, w, d, h, b=0.002, grain="v", omit=()):
    # Milled boards with selective open backs, not solid room primitives.
    vs = [(x + i * w / 2, y + j * d / 2, z + k * h / 2) for k in (-1, 1) for j in (-1, 1) for i in (-1, 1)]
    fs = [(0, 1, 5, 4), (3, 2, 6, 7), (2, 0, 4, 6), (1, 3, 7, 5), (4, 5, 7, 6), (0, 2, 3, 1)]
    part(
        m,
        vs,
        [f for i, f in enumerate(fs) if i not in omit],
        min(b, w * 0.36, d * 0.36, h * 0.36),
        grain=grain,
    )


def face(m, x, y, z, w, h, tile=None):
    uv = None
    if tile is not None:
        s = 1 if tile == -1 else 0.5
        u, v = (0, 0) if tile == -1 else (s * (tile % 2), s * (1 - tile // 2))
        uv = [
            (u + 0.003, v + 0.003),
            (u + s - 0.003, v + 0.003),
            (u + s - 0.003, v + s - 0.003),
            (u + 0.003, v + s - 0.003),
        ]
    part(
        m,
        [
            (x - w / 2, y, z - h / 2),
            (x + w / 2, y, z - h / 2),
            (x + w / 2, y, z + h / 2),
            (x - w / 2, y, z + h / 2),
        ],
        [(0, 1, 2, 3)],
        uv=uv,
    )


def turn(m, x, y, z, profile, n=16, axis="z", flute=0):
    # Profile samples are (axial distance, radius). Rings double as turned mouldings.
    vs = []
    for a, r in profile:
        for j in range(n):
            R = r * (1 + flute * (-1) ** j)
            u, v = R * cos(2 * pi * j / n), R * sin(2 * pi * j / n)
            q = (u, v, a) if axis == "z" else ((u, -a, v) if axis == "front" else (a, u, v))
            vs.append((x + q[0], y + q[1], z + q[2]))
    fs = [
        (i + j, i + (j + 1) % n, i + (j + 1) % n + n, i + j + n)
        for i in range(0, len(vs) - n, n)
        for j in range(n)
    ]
    fs.extend([tuple(reversed(range(n))), tuple(range(len(vs) - n, len(vs)))])
    part(m, vs, fs, smooth=not flute)


def sweep(m, path, r, n=8):
    vs = []
    P = list(map(Vector, path))
    old = Vector((1, 0, 0))
    for i, p in enumerate(P):
        t = (P[min(len(P) - 1, i + 1)] - P[max(i - 1, 0)]).normalized()
        if abs(old.dot(t)) > 0.99:
            old = t.orthogonal()
        w = t.cross(old).normalized()
        old = w.cross(t)
        vs.extend([p + r * (old * cos(2 * pi * j / n) + w * sin(2 * pi * j / n)) for j in range(n)])
    part(
        m,
        vs,
        [
            (i + j, i + (j + 1) % n, i + (j + 1) % n + n, i + j + n)
            for i in range(0, len(vs) - n, n)
            for j in range(n)
        ],
        smooth=True,
    )


def mould(m, a, b, section):
    # Open profile against wall, no hidden back or end caps.
    vs = [(x, -d, z) for z, d in section for x in (a, b)]
    part(m, vs, [(i, i + 1, i + 3, i + 2) for i in range(0, len(vs) - 2, 2)], grain="h")


def run(a, b):
    x = (a + b) / 2
    face("Lime", x, 0, (H + 0.87) / 2, b - a, H - 0.87)
    face("Damask", x, 0, 0.435, b - a, 0.87)
    mould(
        "Trim",
        a,
        b,
        [
            (0, 0.035),
            (0.023, 0.035),
            (0.032, 0.024),
            (0.134, 0.024),
            (0.14, 0.03),
            (0.15, 0.03),
            (0.156, 0.018),
            (0.169, 0.014),
            (0.174, 0),
        ],
    )
    mould(
        "Trim",
        a,
        b,
        [
            (0.811, 0),
            (0.811, 0.018),
            (0.827, 0.018),
            (0.833, 0.027),
            (0.854, 0.027),
            (0.862, 0.039),
            (0.88, 0.039),
            (0.886, 0.027),
            (0.893, 0),
        ],
    )
    mould("Stucco", a, b, [(0.844, 0.0273), (0.851, 0.0273)])
    mould("Trim", a, b, [(0.176, 0), (0.179, 0.009), (0.184, 0.01), (0.188, 0.007), (0.19, 0)])
    # Fielded panels, inset between the skirting and the narrow chair rail.
    n = max(1, round((b - a) / 0.89))
    span = (b - a) / n
    if span > 0.54:
        for i in range(n):
            rail("Trim", a + span * (i + 0.5), -0.008, 0.5, span - 0.162, 0.49, 0.018, 0.017, 0.004)


def wall(tag, x, y, angle, length, door=None, window=None):
    place("House", tag, x, y, angle)
    if door is not None:
        run(0, door - 0.46)
        run(door + 0.46, length)
        face("Lime", door, 0, (H + 2.11) / 2, 0.92, H - 2.11)
    elif window is not None:
        run(0, window - 0.5)
        run(window + 0.5, length)
        face("Lime", window, 0, (H + 2.29) / 2, 1, H - 2.29)
        face("Damask", window, 0, 0.45, 1, 0.90)
        mould(
            "Trim",
            window - 0.5,
            window + 0.5,
            [(0, 0.035), (0.03, 0.035), (0.04, 0.024), (0.15, 0.024), (0.17, 0)],
        )
    else:
        run(0, length)
    mould(
        "Stucco",
        0,
        length,
        [
            (2.46, 0),
            (2.46, 0.018),
            (2.48, 0.018),
            (2.488, 0.029),
            (2.5, 0.029),
            (2.514, 0.047),
            (2.538, 0.06),
            (2.548, 0.083),
            (2.56, 0.083),
            (2.56, 0.11),
            (H, 0.11),
        ],
    )


def rail(m, x, y, z, w, h, t, depth, b=0.003):
    for i in (-1, 1):
        mill(m, x + i * (w - t) / 2, y, z, t, depth, h, b, omit=(1,))
        mill(m, x, y, z + i * (h - t) / 2, w - 2 * t, depth, t, b, "h", (1, 2, 3))


def door(tag, x, y, angle):
    place("Door", tag, x, y, angle)
    # Profiled jamb edge, latch plate, countersunk screws, thumb turn.
    for side in (-1, 1):
        mill("Stucco", side * 0.46, -0.071, 1.152, 0.019, 0.019, 1.89, 0.003, omit=(1,))
        mill("Bronze", side * 0.532, -0.065, 1.168, 0.006, 0.018, 1.908, 0.001)
    mill("Brass", 0.439, -0.041, 1.039, 0.015, 0.018, 0.078, 0.002)
    for h in (0.934, 1.093):
        turn("Bronze", 0.389, -0.045, h, [(0, 0.0045), (0.003, 0.0045)], 12, "front")
        mill("Ink", 0.389, -0.049, h, 0.006, 0.001, 0.001, 0.0002)
    turn("Bronze", 0.389, -0.043, 0.96, [(0, 0.017), (0.004, 0.016), (0.007, 0.012)], 16, "front")
    face("Ink", 0, 0.012, 1.06, 0.94, 2.12)
    for i in (-1, 1):
        mill("Trim", i * 0.491, -0.031, 1.06, 0.097, 0.072, 2.12, 0.006, omit=(1, 5))
        mill("Oak", i * 0.516, -0.069, 1.065, 0.018, 0.019, 2.13, 0.004, omit=(1,))
        mill("Walnut", i * 0.396, -0.009, 1.05, 0.09, 0.042, 2.09, 0.004, omit=(1,))
        mill("Trim", i * 0.492, -0.042, 0.108, 0.113, 0.086, 0.216, 0.004, omit=(1, 5))
    mill("Trim", 0, -0.035, 2.164, 1.095, 0.079, 0.098, 0.006, "h", (1,))
    mill("Oak", 0, -0.068, 2.199, 1.126, 0.054, 0.026, 0.005, "h", (1,))
    mill("Walnut", 0, -0.009, 1.05, 0.055, 0.042, 2.09, 0.003, omit=(1,))
    for h, z in [(0.138, 0.074), (0.144, 0.95), (0.099, 2.046)]:
        mill("Walnut", 0, -0.009, z, 0.704, 0.042, h, 0.004, "h", (1,))
    for i in (-1, 1):
        for z, h in [(0.51, 0.738), (1.51, 0.979)]:
            x = i * 0.189
            face("Walnut", x, -0.005, z, 0.328, h)
            rail("Oak", x, -0.017, z, 0.325, h, 0.029, 0.033, 0.005)
            rail("Walnut", x, -0.015, z, 0.256, h - 0.07, 0.023, 0.022, 0.004)
            mill("Walnut", x, -0.011, z, 0.212, 0.024, h - 0.114, 0.005, omit=(1,))
    mill("Brass", 0.389, -0.037, 1.014, 0.065, 0.014, 0.197, 0.006, omit=(1,))
    turn(
        "Brass",
        0.389,
        -0.043,
        1.047,
        [
            (0, 0.036),
            (0.008, 0.036),
            (0.012, 0.025),
            (0.017, 0.016),
            (0.044, 0.014),
            (0.05, 0.025),
            (0.067, 0.034),
            (0.082, 0.035),
            (0.094, 0.024),
            (0.096, 0.012),
        ],
        40,
        "front",
    )
    turn("Ink", 0.389, -0.051, 0.96, [(0, 0.006), (0.002, 0.006)], 12, "front")
    mill("Ink", 0.389, -0.052, 0.952, 0.005, 0.002, 0.014, 0.0004)
    for z in (0.23, 1.06, 1.88):
        turn(
            "Brass",
            -0.443,
            -0.04,
            z,
            [(-0.047, 0.009), (-0.04, 0.011), (0.04, 0.011), (0.047, 0.009)],
            10,
        )
    mill("Oak", 0, -0.06, 0.007, 0.89, 0.12, 0.014, 0.004, "h", (5,))


def picture(tag, x, y, a, z, w, h, index):
    place("Frame", tag, x, y, a)
    rail("Oak", 0, -0.035, z, w, h, 0.044, 0.06, 0.006)
    rail("Brass", 0, -0.061, z, w - 0.072, h - 0.072, 0.009, 0.012, 0.002)
    rail("Paper", 0, -0.036, z, w - 0.09, h - 0.09, 0.033, 0.012, 0.001)
    rail("Bronze", 0, -0.064, z, w - 0.022, h - 0.022, 0.006, 0.009, 0.001)
    rail("Walnut", 0, -0.048, z, w - 0.094, h - 0.094, 0.012, 0.016, 0.002)
    face("Prints", 0, -0.044, z, w - 0.152, h - 0.152, index)


def window():
    place("Window", "Bay", 0, 9.32)
    # Deep reveal, two overlapping sashes, counterweights and a half-moon catch.
    face("Night", 0, 0.19, 1.595, 1.01, 1.42, 3)
    rail("Trim", 0, 0.07, 1.595, 1.108, 1.515, 0.092, 0.239, 0.005)
    rail("Stucco", 0, -0.017, 1.595, 1.17, 1.57, 0.069, 0.076, 0.004)
    rail("Trim", 0, -0.051, 1.595, 1.125, 1.523, 0.019, 0.031)
    for z, y in [(1.27, 0.028), (1.93, 0.09)]:
        rail("Trim", 0, y, z, 0.94, 0.715, 0.049, 0.06, 0.004)
        mill("Trim", 0, y, z, 0.022, 0.051, 0.63, 0.002)
        mill("Trim", 0, y, z, 0.854, 0.052, 0.023, 0.002, "h")
        rail("Stucco", 0, y - 0.018, z, 0.857, 0.63, 0.012, 0.027)
    mill("Stucco", 0, -0.071, 0.902, 1.226, 0.223, 0.061, 0.008, "h", (1,))
    mill("Trim", 0, -0.027, 0.836, 1.077, 0.072, 0.079, 0.004, "h", (1,))
    mill("Brass", 0, 0.018, 1.632, 0.102, 0.046, 0.012, 0.003)
    turn("Brass", 0, 0.018, 1.638, [(0, 0.025), (0.01, 0.023), (0.018, 0.013)], 20)
    sweep("Brass", [(0, 0.018, 1.65), (-0.012, 0.01, 1.662), (-0.06, -0.007, 1.661)], 0.006)
    for i in (-1, 1):
        sweep(
            "Brass",
            [
                (i * 0.23, 0.005, 0.957),
                (i * 0.23, -0.021, 0.96),
                (i * 0.24, -0.029, 0.978),
                (i * 0.306, -0.029, 0.978),
                (i * 0.32, -0.021, 0.96),
                (i * 0.32, 0.005, 0.957),
            ],
            0.006,
        )
    # Trim returns at the inside of the reveal.
    for i in (-1, 1):
        mill("Trim", i * 0.45, 0.139, 1.59, 0.02, 0.102, 1.36, 0.003)


def lamp(tag, x, y, angle):
    place("Sconce", tag, x, y, angle)
    # Stepped escutcheon, swan-neck support and etched cylinder in a bronze cage.
    turn(
        "Bronze",
        0,
        0,
        1.87,
        [
            (0, 0.108),
            (0.009, 0.108),
            (0.013, 0.101),
            (0.019, 0.096),
            (0.023, 0.073),
            (0.032, 0.058),
            (0.036, 0.032),
        ],
        40,
        "front",
    )
    turn("Brass", 0, -0.009, 1.87, [(0, 0.104), (0.004, 0.104), (0.007, 0.101)], 40, "front")
    for i in (-1, 1):
        turn("Brass", i * 0.081, -0.018, 1.87, [(0, 0.007), (0.006, 0.006), (0.01, 0.003)], 10, "front")
    sweep(
        "Bronze",
        [
            (0, -0.025, 1.87),
            (0, -0.076, 1.87),
            (0, -0.108, 1.828),
            (0, -0.142, 1.796),
            (0, -0.168, 1.788),
            (0, -0.196, 1.791),
            (0, -0.222, 1.813),
            (0, -0.235, 1.847),
            (0, -0.235, 1.913),
        ],
        0.014,
        16,
    )
    turn(
        "Brass",
        0,
        -0.235,
        1.876,
        [(-0.032, 0.017), (-0.025, 0.021), (-0.022, 0.028), (-0.009, 0.028), (0, 0.021), (0.032, 0.022)],
        24,
    )
    turn(
        "Bronze",
        0,
        -0.235,
        1.905,
        [(-0.01, 0.026), (0.001, 0.044), (0.018, 0.07), (0.027, 0.095), (0.043, 0.096), (0.048, 0.089)],
        36,
    )
    turn(
        "Opal",
        0,
        -0.235,
        1.948,
        [(0, 0.077), (0.014, 0.085), (0.03, 0.087), (0.243, 0.087), (0.258, 0.085), (0.267, 0.076)],
        64,
        flute=0.022,
    )
    # Hollow trim rings. Solid discs above the shade blocked all uplight.
    for h, radius, metal in [(1.955, 0.089, "Brass"), (2.208, 0.089, "Brass"), (2.219, 0.093, "Bronze")]:
        sweep(
            metal,
            [(radius * cos(i * pi / 20), -0.235 + radius * sin(i * pi / 20), h) for i in range(41)],
            0.0065,
            8,
        )
    for i in range(5):
        a = i * 2 * pi / 5 + 0.2
        sweep(
            "Bronze",
            [
                (r * cos(a), -0.235 + r * sin(a), z)
                for r, z in [(0.092, 1.943), (0.092, 2.218), (0.078, 2.234), (0.05, 2.254), (0.015, 2.269)]
            ],
            0.0042,
            8,
        )
    turn("Brass", 0, -0.235, 2.268, [(0, 0.019), (0.014, 0.018), (0.018, 0.011), (0.028, 0.008)], 20)


def landing():
    # Slight change in ceiling level at the turn, with a moulded opening.
    place("House", "Header", 0, 7.294)
    mill("Stucco", 0, 0, 2.433, 1.92, 0.18, 0.294, 0.007, omit=(2, 3, 4))
    for i in (-1, 1):
        mill("Trim", 0, i * 0.093, 2.322, 1.92, 0.036, 0.073, 0.005, "h")
        mill("Stucco", 0, i * 0.116, 2.349, 1.92, 0.02, 0.021, 0.003, "h")
        mill("Trim", i * 0.92, 0, 1.14, 0.08, 0.208, 2.28, 0.005)
        mill("Stucco", i * 0.91, 0, 2.23, 0.1, 0.252, 0.11, 0.006)
        mill("Stucco", i * 0.91, 0, 0.108, 0.1, 0.252, 0.216, 0.005)
        mill("Trim", i * 0.914, 0, 2.145, 0.092, 0.225, 0.058, 0.004)
    place("Sconce", "Pendant", 0, 8.41)
    turn("Stucco", 0, 0, 2.58, [(-0.035, 0.104), (-0.024, 0.142), (-0.014, 0.156), (0, 0.157)], 32)
    turn(
        "Bronze",
        0,
        0,
        2.558,
        [
            (-0.173, 0.014),
            (-0.097, 0.011),
            (-0.095, 0.022),
            (-0.074, 0.019),
            (-0.059, 0.046),
            (-0.028, 0.069),
            (0, 0.071),
        ],
        24,
    )
    turn(
        "Silk",
        0,
        0,
        2.225,
        [(0, 0.055), (0.009, 0.088), (0.044, 0.128), (0.093, 0.138), (0.144, 0.118), (0.184, 0.071)],
        64,
        flute=0.024,
    )
    turn("Brass", 0, 0, 2.408, [(-0.009, 0.083), (0.002, 0.081), (0.017, 0.044), (0.024, 0.018)], 24)
    turn("Bronze", 0, 0, 2.225, [(-0.026, 0.015), (-0.009, 0.031), (0, 0.072), (0.009, 0.085)], 24)


def reading_lamp():
    # Cast base, adjustable brass stem and green glass library shade.
    place("Sconce", "Reading", -0.96, 5.93, 90)
    x = -0.482
    turn(
        "Bronze",
        x,
        -0.149,
        0.876,
        [
            (0, 0.081),
            (0.009, 0.081),
            (0.015, 0.072),
            (0.02, 0.068),
            (0.028, 0.04),
            (0.038, 0.022),
            (0.041, 0.018),
        ],
        32,
    )
    turn(
        "Brass",
        x,
        -0.149,
        0.916,
        [(0, 0.018), (0.013, 0.019), (0.021, 0.012), (0.207, 0.009), (0.219, 0.015), (0.23, 0.014)],
        20,
    )
    sweep(
        "Brass",
        [
            (x, -0.149, 1.143),
            (x, -0.149, 1.181),
            (x, -0.16, 1.215),
            (x, -0.193, 1.244),
            (x, -0.268, 1.245),
            (x, -0.301, 1.223),
            (x, -0.31, 1.211),
        ],
        0.008,
        12,
    )
    turn("Brass", x, -0.31, 1.199, [(0, 0.024), (0.014, 0.023), (0.021, 0.012)], 18)
    # Elliptical shade, open lip with a separate diffuser below.
    vs = []
    for h, r in [(1.105, 1), (1.138, 1), (1.178, 0.89), (1.197, 0.63), (1.204, 0.25)]:
        vs.extend(
            [(x + 0.106 * r * cos(i * pi / 20), -0.31 + 0.077 * r * sin(i * pi / 20), h) for i in range(40)]
        )
    part(
        "Emerald",
        vs,
        [
            (j + i, j + (i + 1) % 40, j + 40 + (i + 1) % 40, j + i + 40)
            for j in range(0, 160, 40)
            for i in range(40)
        ]
        + [tuple(range(160, 200))],
        smooth=True,
    )
    sweep("Brass", vs[:40] + [vs[0]], 0.003, 6)
    turn("Silk", x, -0.31, 1.1, [(-0.017, 0.032), (-0.011, 0.058), (0.01, 0.061), (0.03, 0.053)], 24)
    sweep("Brass", [(x - 0.074, -0.328, 1.117), (x - 0.074, -0.328, 1.018)], 0.0015)
    turn("Brass", x - 0.074, -0.328, 1.009, [(-0.006, 0.004), (0, 0.008), (0.009, 0.004)], 10)


def lived_in():
    # Stationery, a small saucer and a ring of keys at the edge of the console.
    place("Cabinet", "Mail", -0.96, 5.93, 90)
    for j in range(3):
        x, y, z = -0.477 + 0.012 * j, -0.29 + 0.023 * j, 0.876 + j * 0.0015
        a = 0.15 - j * 0.11

        def paper(u, v, h):
            return (x + u * cos(a) - v * sin(a), y + v * cos(a) + u * sin(a), z + h)

        q = [
            paper(-0.078, -0.117, 0),
            paper(0.078, -0.117, 0),
            paper(0.078, 0.117, 0),
            paper(-0.078, 0.117, 0.003),
        ]
        part("Paper", q, [(0, 1, 2, 3)])
        part(
            "Flap",
            [paper(-0.077, -0.116, 0.001), paper(0.077, -0.116, 0.001), paper(0, -0.055, 0.004)],
            [(0, 1, 2)],
        )
    turn(
        "Porcelain",
        -0.474,
        -0.334,
        0.882,
        [
            (0, 0.044),
            (0.006, 0.049),
            (0.018, 0.074),
            (0.024, 0.079),
            (0.026, 0.077),
            (0.014, 0.055),
            (0.011, 0.039),
        ],
        28,
    )
    sweep(
        "Brass",
        [(-0.488 + 0.018 * cos(i * pi / 12), -0.34 + 0.018 * sin(i * pi / 12), 0.897) for i in range(25)],
        0.0018,
    )
    for j in range(2):
        mill("Brass", -0.46, -0.344 + j * 0.015, 0.897, 0.052, 0.007, 0.004, 0.0008)
        mill("Brass", -0.441, -0.348 + j * 0.015, 0.897, 0.01, 0.011, 0.004, 0.0008)
    # Patinated wall plate and the end of the radio cord.
    mill("Stucco", -0.714, -0.028, 0.268, 0.089, 0.035, 0.144, 0.004)
    for z in (0.24, 0.294):
        turn("Ink", -0.714, -0.046, z, [(0, 0.021), (0.002, 0.021)], 14, "front")
    sweep(
        "Ink",
        [
            (-0.71, -0.081, 0.019),
            (-0.79, -0.098, 0.018),
            (-0.829, -0.11, 0.04),
            (-0.825, -0.122, 0.093),
            (-0.766, -0.138, 0.164),
            (-0.714, -0.124, 0.205),
            (-0.714, -0.087, 0.24),
        ],
        0.004,
    )
    turn("Ink", -0.714, -0.05, 0.24, [(0, 0.019), (0.026, 0.018), (0.04, 0.006)], 12, "front")
    # Narrow shoulder moulding and a run of inset panelling on the cabinet side.
    for s in (-1, 1):
        for h in (0.267, 0.733):
            mill("Oak", s * 0.554, -0.268, h, 0.017, 0.344, 0.026, 0.003)
        for y in (-0.112, -0.425):
            mill("Oak", s * 0.554, y, 0.5, 0.017, 0.028, 0.45, 0.003)
    for j in range(4):
        z = 0.893 + j * 0.036
        for d in (-0.078, 0.078):
            mill("Brass", 0.345 + j * 0.004 + d, -0.412, z, 0.005, 0.003, 0.027, 0.0005)
    # An inlaid maker's badge and fine horizontal speaker ribs.
    for i in range(7):
        mill("Oak", -0.124, -0.372, 1.02 + i * 0.018, 0.467, 0.006, 0.003, 0.0006, "h")
    mill("Brass", 0.048, -0.377, 1.046, 0.077, 0.005, 0.019, 0.001)
    for j in range(4):
        mill("Ink", 0.028 + j * 0.012, -0.38, 1.046, 0.004, 0.003, 0.011, 0.0004)


def cabinet():
    place("Cabinet", "Desk", -0.96, 5.93, 90)
    for i in (-1, 1):
        for y in (-0.103, -0.439):
            turn(
                "Oak",
                i * 0.504,
                y,
                0,
                [
                    (0, 0.032),
                    (0.018, 0.038),
                    (0.029, 0.033),
                    (0.043, 0.023),
                    (0.13, 0.039),
                    (0.15, 0.036),
                    (0.17, 0.047),
                    (0.205, 0.047),
                ],
                12,
            )
    mill("Walnut", 0, -0.268, 0.514, 1.103, 0.413, 0.641, 0.008, omit=(1, 4))
    for z in (0.205, 0.8):
        mill("Oak", 0, -0.263, z, 1.16, 0.462, 0.059, 0.008, "h", (1,))
    mill("Walnut", 0, -0.267, 0.85, 1.208, 0.487, 0.05, 0.009, "h", (1, 5))
    for j in range(3):
        z = 0.324 + j * 0.18
        mill("Walnut", 0, -0.486, z, 1.016, 0.044, 0.166, 0.005, "h", (1,))
        rail("Oak", 0, -0.508, z, 0.976, 0.138, 0.012, 0.013)
        for x in (-0.28, 0.28):
            for i in (-1, 1):
                turn(
                    "Brass",
                    x + i * 0.05,
                    -0.508,
                    z,
                    [(0, 0.019), (0.006, 0.018), (0.013, 0.011), (0.02, 0.009)],
                    12,
                    "front",
                )
            sweep(
                "Brass",
                [
                    (x - 0.05, -0.527, z),
                    (x - 0.047, -0.548, z - 0.019),
                    (x - 0.031, -0.551, z - 0.027),
                    (x + 0.031, -0.551, z - 0.027),
                    (x + 0.047, -0.548, z - 0.019),
                    (x + 0.05, -0.527, z),
                ],
                0.005,
            )
    # Bakelite receiver, routed surround, silk-screen frequency scale, knurled knobs.
    mill("Ink", -0.124, -0.248, 0.89, 0.462, 0.21, 0.03, 0.006)
    mill("Walnut", -0.124, -0.25, 1.034, 0.527, 0.234, 0.279, 0.018)
    rail("Brass", -0.124, -0.373, 1.034, 0.496, 0.249, 0.011, 0.014)
    face("Grille", -0.124, -0.37, 1.075, 0.468, 0.141, -1)
    mill("Ink", -0.124, -0.372, 0.962, 0.472, 0.013, 0.081, 0.003)
    face("Dial", -0.124, -0.38, 0.964, 0.296, 0.047, -1)
    for x in (-0.32, 0.072):
        turn("Brass", x, -0.373, 0.96, [(0, 0.033), (0.011, 0.032), (0.014, 0.029)], 24, "front")
        turn("Ink", x, -0.385, 0.96, [(0, 0.025), (0.026, 0.025), (0.028, 0.022)], 32, "front", 0.045)
        turn("Brass", x, -0.413, 0.96, [(0, 0.016), (0.002, 0.015)], 20, "front")
    for i in range(6):
        mill("Brass", -0.28 + 0.028 * i, -0.282, 1.182, 0.021, 0.05, 0.023, 0.003)
    sweep(
        "Ink",
        [
            (-0.33, -0.144, 0.976),
            (-0.42, -0.108, 0.907),
            (-0.502, -0.132, 0.883),
            (-0.58, -0.225, 0.883),
            (-0.613, -0.237, 0.858),
            (-0.63, -0.21, 0.629),
            (-0.672, -0.132, 0.075),
            (-0.71, -0.081, 0.019),
        ],
        0.004,
    )
    for i in range(4):
        mill(
            "Paper" if i % 2 else "Oak",
            0.345 + i * 0.004,
            -0.281,
            0.893 + i * 0.036,
            0.214,
            0.254,
            0.034,
            0.002,
        )
        mill("Paper", 0.345 + i * 0.004, -0.409, 0.893 + i * 0.036, 0.193, 0.004, 0.022, 0.001)
    turn(
        "Jade",
        0.338,
        -0.256,
        1.02,
        [
            (0, 0.041),
            (0.012, 0.047),
            (0.064, 0.069),
            (0.092, 0.067),
            (0.118, 0.041),
            (0.151, 0.024),
            (0.18, 0.025),
            (0.184, 0.031),
            (0.194, 0.031),
            (0.195, 0.02),
        ],
        24,
    )
    for j in range(7):
        a = rng.random() * 2 * pi
        p = Vector((0.338, -0.256, 1.21))
        end = p + Vector((0.132 * cos(a), 0.117 * sin(a), rng.uniform(0.15, 0.32)))
        sweep("Oak", [p, p.lerp(end, 0.45) + Vector((0.017, 0, 0)), end], 0.002, 5)
        for i in range(1, 5):
            q = p.lerp(end, i / 5)
            v = Vector((cos(a + i), sin(a + i), 0.6))
            u = Vector((-v.y, v.x, 0.3)) * 0.015
            mid = q + v * 0.036
            leaf = [q, mid - u, q + v * 0.086, mid + u, mid + Vector((0, 0, 0.009))]
            part("Leaf", leaf, [(k, (k + 1) % 4, 4) for k in range(4)])


def radiator():
    place("Cabinet", "Heat", 4.26, 7.4, 180)
    for z in (0.18, 0.644):
        turn("Trim", 0, -0.138, z, [(-0.594, 0.024), (0.594, 0.024)], 14, "x")
    for i in range(13):
        x = (i - 6) * 0.078
        mill("Trim", x, -0.141, 0.414, 0.055, 0.162, 0.553, 0.023)
        mill("Trim", x, -0.219, 0.415, 0.022, 0.016, 0.478, 0.006)
    for i in (-1, 1):
        sweep(
            "Brass",
            [
                (i * 0.587, -0.138, 0.18),
                (i * 0.62, -0.138, 0.17),
                (i * 0.63, -0.138, 0.14),
                (i * 0.63, -0.138, 0),
            ],
            0.015,
        )
        turn("Brass", i * 0.571, -0.138, 0.644, [(-0.033, 0.028), (0, 0.035), (0.033, 0.028)], 12)
        turn(
            "Ink",
            i * 0.571,
            -0.138,
            0.66,
            [(0, 0.009), (0.041, 0.009), (0.045, 0.044), (0.057, 0.044)],
            16,
            flute=0.09,
        )


def curtains():
    # Cotton casements, slightly different fullness and drop on either side.
    place("Window", "Casement", 0, 9.32)
    turn("Bronze", 0, -0.16, 2.424, [(-0.71, 0.012), (0.71, 0.012)], 16, "x")
    for side in (-1, 1):
        sweep(
            "Brass",
            [(side * 0.684, 0, 2.398), (side * 0.684, -0.16, 2.398), (side * 0.684, -0.16, 2.423)],
            0.011,
        )
        turn(
            "Brass",
            side * 0.72,
            -0.16,
            2.424,
            [(-0.023, 0.013), (-0.012, 0.022), (0, 0.026), (0.012, 0.022), (0.023, 0.013)],
            16,
            "x",
        )
        vs, fs, coords = [], [], []
        cols, rows = 32, 14
        for j in range(rows + 1):
            t = j / rows
            for i in range(cols + 1):
                s = i / cols
                pleat = 8 * pi * s + 0.38 * sin(7 * s + side) * t + 0.22 * sin(6 * t + side)
                width = 0.365 + 0.036 * side + 0.03 * t - 0.102 * sin(t * pi * 0.93) ** 3
                x = side * (0.65 + 0.015 * t - s * width)
                y = -0.164 + (0.029 + 0.006 * t) * cos(pleat) + 0.006 * cos(2 * pleat) - 0.03 * t * t
                z = (
                    2.397
                    - t * (1.436 + side * 0.012)
                    - 0.008 * (1 - cos(pleat))
                    - 0.01 * t * sin(5 * s + side)
                )
                vs.append((x, y, z))
                coords.append((s * 1.42, 3.15 * (1 - t)))
                if i and j:
                    a = j * (cols + 1) + i
                    f = (a - cols - 2, a - cols - 1, a, a - 1)
                    fs.append(f if side > 0 else f[::-1])
        part("Linen", vs, fs, uv=coords, smooth=True)
        for i in range(5):
            x = side * (0.65 - (0.365 + 0.036 * side) * i / 4)
            sweep(
                "Brass",
                [(x, -0.16 + 0.029 * cos(k * pi / 8), 2.419 + 0.029 * sin(k * pi / 8)) for k in range(17)],
                0.003,
                6,
            )
            sweep("Brass", [(x, -0.16, 2.39), (x, -0.134, 2.393)], 0.0035, 6)


def clock():
    # Turned rim and cantilevered hands cast their own shadows over the printed dial.
    place("Frame", "Regulator", 4.21, 7.4, 180)
    z = 1.719
    turn(
        "Oak",
        0,
        0,
        z,
        [
            (0, 0.201),
            (0.011, 0.216),
            (0.022, 0.218),
            (0.033, 0.211),
            (0.064, 0.209),
            (0.078, 0.202),
            (0.081, 0.19),
        ],
        64,
        "front",
    )
    turn("Brass", 0, -0.081, z, [(0, 0.19), (0.003, 0.188), (0.006, 0.181)], 64, "front")
    ring = [(cos(i * pi / 32), sin(i * pi / 32)) for i in range(64)]
    part(
        "Clock",
        [(0.178 * x, -0.0875, z + 0.178 * y) for x, y in ring],
        [tuple(range(64))],
        uv=[(0.5 + 0.5 * x, 0.5 + 0.5 * y) for x, y in ring],
    )
    sweep("Bronze", [(0.18 * x, -0.09, z + 0.18 * y) for x, y in ring + [ring[0]]], 0.005, 8)
    for angle, length, w, d in [(radians(-44), 0.104, 0.009, 0.093), (radians(192), 0.146, 0.006, 0.098)]:
        points = [
            (0, -0.027),
            (w, -0.015),
            (0.53 * w, 0.04),
            (w, 0.58 * length),
            (0, length),
            (-w, 0.58 * length),
            (-0.53 * w, 0.04),
            (-w, -0.015),
        ]
        part(
            "Ink",
            [(u * cos(angle) + v * sin(angle), -d, z + v * cos(angle) - u * sin(angle)) for u, v in points],
            [tuple(range(8))],
        )
    turn("Brass", 0, -0.087, z, [(0, 0.009), (0.012, 0.012), (0.015, 0.01), (0.018, 0.005)], 18, "front")


def build():
    for i, (x0, y0, x1, y1) in enumerate(
        [
            (-0.96, 0, 0.96, 3.78),
            (-0.96, 3.78, 0.96, 7.4),
            (-0.96, 7.4, 0.96, 9.32),
            (0.96, 7.4, 3.65, 9.32),
            (3.65, 7.4, 6.6, 9.32),
        ]
    ):
        place("House", "Span" + str(i), 0, 0)
        for z, m in [(0, "Boards"), (H, "Stucco")]:
            pts = [(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)]
            part(m, pts, [(0, 1, 2, 3) if not z else (3, 2, 1, 0)])
    wall("In", 0.96, 0, 180, 1.92, 0.96)
    wall("Left", -0.96, 0, 90, 4.25)
    wall("Desk", -0.96, 4.25, 90, 5.07)
    wall("Side", 0.96, 7.4, -90, 7.4, 2.7)
    wall("Turn", -0.96, 9.32, 0, 2.74, window=0.96)
    wall("Gallery", 1.78, 9.32, 0, 4.82)
    wall("Heat", 6.6, 7.4, 180, 5.64)
    wall("End", 6.6, 9.32, -90, 1.92, 0.96)
    door("In", 0, 0, 180)
    door("Side", 0.96, 4.7, -90)
    door("End", 6.6, 8.36, -90)
    window()
    curtains()
    clock()
    picture("Marsh", -0.96, 1.901, 90, 1.54, 0.58, 0.71, 1)
    picture("Coast", 0.96, 2.29, -90, 1.543, 0.742, 0.635, 0)
    picture("Woods", -0.96, 3.9, 90, 1.552, 0.573, 0.694, 2)
    picture("Peak", -0.96, 5.91, 90, 1.714, 0.837, 0.531, 1)
    picture("Pier", 2.18, 9.32, 0, 1.55, 0.57, 0.68, 0)
    picture("Trees", 5.14, 9.32, 0, 1.562, 0.483, 0.528, 2)
    cabinet()
    lived_in()
    reading_lamp()
    landing()
    radiator()
    lamp("Entry", -0.96, 2.65, 90)
    lamp("Desk", -0.96, 6.87, 90)
    lamp("End", 3.49, 9.32, 0)
    for tag, x, y, a in [("Power", 0.96, 4.024, -90), ("Plate", 6.6, 7.64, -90)]:
        place("Sconce", tag, x, y, a)
        mill("Stucco", 0, -0.01, 1.163, 0.087, 0.021, 0.142, 0.005, omit=(1,))
        mill("Ink", 0, -0.022, 1.163, 0.025, 0.012, 0.05, 0.002)
        mill("Trim", 0, -0.033, 1.155, 0.012, 0.02, 0.024, 0.003)
        for z in (1.108, 1.218):
            turn("Brass", 0, -0.021, z, [(0, 0.004), (0.002, 0.003)], 8, "front")
    return [join_parts(k, v) for k, v in pools.items()]
