"""Cutout locks following the skull, and brass / leather hardware attached to the coat."""

import numpy as np
from math import sin, cos, pi
from mathutils import Vector


def locks(mesh, mat, rng):
    points = []
    faces = []
    uv = []

    def ribbon(ctrl, width, side, offset):
        base = len(points)
        skew = rng.normal(0, 0.13)
        for i, t in enumerate(np.linspace(0, 1, 10)):
            a, b, c, d = ctrl
            q = (
                (1 - t) ** 3 * a
                + 3 * t * (1 - t) ** 2 * b
                + 3 * t * t * (1 - t) * c
                + t**3 * d
            )
            v = (
                3 * (b - a) * (1 - t) ** 2
                + 6 * t * (1 - t) * (c - b)
                + 3 * t * t * (d - c)
            )
            axis = np.cross(v, np.array([side, -1.0, skew - 0.7 * t + 0.95]))
            axis /= max(0.0001, np.linalg.norm(axis))
            q += offset * np.sin(t * pi)
            for s in [-1, 1]:
                points.append(q + axis * width * (1.2 - 0.85 * t) * s)
                uv.append((0.875 + 0.121 * s, 0.992 - 0.731 * t))
            if i:
                j = base + i * 2
                faces.append([(k, k) for k in (j - 2, j - 1, j + 1, j)])

    for s, count in [(1, 34), (-1, 15)]:
        for _ in range(count):
            k = rng.random()
            depth = rng.uniform(-0.004, 0.005)
            spread = s * (0.027 + k * 0.046)
            ctrl = np.array(
                [
                    [-0.029, -0.086, 1.782],
                    [-0.034 + 0.016 * s, -0.141, 1.803],
                    [spread * 0.99, -0.165 + k * 0.026, 1.775],
                    [spread, -0.163 + k * 0.037, 1.700 + k * 0.043],
                ]
            )
            if s < 0:
                ctrl[:, 0] += 0.011
            ctrl[-1, 2] += rng.normal(0, 0.008) + (0.017 if s < 0 else 0)
            ctrl[-1, 0] -= s * rng.uniform(0.003, 0.021)
            ctrl[:, 1] += depth
            ctrl[1:3, 2] += rng.normal(0, 0.006)
            ribbon(ctrl, rng.uniform(0.0025, 0.009), s * k, rng.normal(0, 0.003, 3))
    for s in [-1, 1]:
        for _ in range(24):
            k = rng.random()
            y = -0.099 + 0.073 * k
            ctrl = np.array(
                [
                    [s * 0.026, y + 0.036, 1.768],
                    [s * 0.073, y - 0.021, 1.787],
                    [s * 0.082, y - 0.005, 1.734],
                    [s * 0.074, y + 0.016, 1.691],
                ]
            )
            ctrl[-1, 2] += rng.normal(0, 0.009)
            ctrl[:, 0] *= rng.uniform(0.92, 1.03)
            ribbon(ctrl, rng.uniform(0.002, 0.007), s, rng.normal(0, 0.002, 3))
    return mesh("Loose", points, uv, faces, mat)


def hardware(mesh, coat, alloy, welt):
    groups = {alloy: ([], [], []), welt: ([], [], [])}

    def fitted(x, z):
        ok, p, n, _ = coat.ray_cast(Vector((x, -0.34, z)), Vector((0, 1, 0)))
        assert ok, (x, z)
        return np.array(p)

    def tube(mat, p, q, r, end=None, n=8):
        pts, uv, fs = groups[mat]
        p = np.array(p)
        q = np.array(q)
        axis = q - p
        axis /= np.linalg.norm(axis)
        u = np.cross(axis, [0, 0, 1] if abs(axis[2]) < 0.87 else [0, 1, 0])
        u /= np.linalg.norm(u)
        v = np.cross(axis, u)
        k = len(pts)
        for i, o in enumerate([p, q]):
            for j in range(n):
                a = 2 * pi * j / n
                pts.append(
                    o
                    + ((end if end is not None else r) if i else r)
                    * (u * cos(a) + v * sin(a))
                )
                uv.append((j / n, i))
        for j in range(n):
            l = (j + 1) % n
            fs.append([(i, i) for i in [k + j, k + l, k + l + n, k + j + n]])
        fs.append([(i, i) for i in range(k + n, k + n * 2)])
        fs.append([(i, i) for i in reversed(range(k, k + n))])

    def snap(x, z, r=0.006):
        o = fitted(x, z)
        d = np.array([0, -r * 0.43, 0])
        tube(welt, o - d, o + d, r * 1.22, n=16)
        tube(alloy, o + d * 0.8, o + d * 1.51, r, r * 0.84, 16)
        tube(welt, o + d * 1.49, o + d * 1.56, r * 0.45, n=12)

    for s in [-1, 1]:
        snap(0.11 * s, 1.251)
        snap(0.12 * s, 1.052)
        for z in [1.286, 1.075]:
            for j in range(13):
                x = s * (0.066 + 0.0071 * j)
                a = fitted(x, z)
                b = fitted(x + 0.004 * s, z)
                if abs(a[1] - b[1]) < 0.008:
                    tube(welt, a, b, 0.00073, n=4)
    for z in [1.366, 1.258, 1.15, 1.041, 0.935]:
        snap(0.004, z, 0.0058)
    # Three etched signal bars on a dark enamel lapel pin.
    o = fitted(0.066, 1.391)
    tube(alloy, o + [0, 0.002, 0], o + [0, -0.003, 0], 0.013, 0.012, 24)
    tube(welt, o + [0, -0.003, 0], o + [0, -0.0036, 0], 0.0105, n=24)
    for i, h in enumerate([0.0018, 0.004, 0.0068, 0.0035, 0.0016]):
        p = o + [(i - 2) * 0.0031, -0.0038, 0]
        tube(alloy, p - [0, 0, h], p + [0, 0, h], 0.00076, n=6)
    # Clip of a battered pocket pen.
    o = fitted(-0.146, 1.264)
    tube(welt, o - [0, 0, 0.01], o + [0, -0.001, 0.048], 0.0048, n=12)
    tube(alloy, o + [0, -0.001, 0.039], o + [0, -0.001, 0.042], 0.005, n=12)
    tube(alloy, o + [0, -0.006, 0.041], o + [0, -0.008, 0.009], 0.00125, n=6)
    for mat, (pts, uv, fs) in groups.items():
        mesh(mat.name, pts, uv, fs, mat)


def lashes(mesh, mat, face):
    p = []
    t = []
    f = []
    lid = np.array(
        [
            [0.016, 1.6575],
            [0.020, 1.6605],
            [0.025, 1.6620],
            [0.03, 1.6627],
            [0.034, 1.6625],
            [0.038, 1.6618],
            [0.042, 1.6604],
            [0.046, 1.6580],
        ]
    )
    for s in [-1, 1]:
        for i, x in enumerate(np.linspace(0.016, 0.046, 28)):
            z = np.interp(x, *lid.T) + 0.015
            ok, o, _, _ = face.ray_cast(Vector((s * x, -0.204, z)), Vector((0, 1, 0)))
            if not ok:
                continue
            k = len(p)
            for j in range(2):
                p.append((s * x, o.y - 0.00046 - 0.00044 * j, z + j * 0.00075))
                t.append((0.864 + 0.026 * j, 0.548 + 0.007 * i))
            if i and k >= 2:
                f.append([(j, j) for j in (k - 2, k - 1, k + 1, k)])
    mesh("Lids", p, t, f, mat)
