from pathlib import Path
import numpy as np
from collections import defaultdict

ROOT = Path(__file__).resolve().parents[2]
D = ROOT / "build/actor"
OUT = ROOT / "Assets/Art/Protagonist"
OUT.mkdir(parents=True, exist_ok=True)
G = defaultdict(list)
v = []
vt = []
for line in open(D / "base.obj"):
    a = line.split()
    if not a or a[0] == "material":
        continue
    if a[0] == "g":
        g = a[1]
    if a[0] == "v":
        v.append(list(map(float, a[1:4])))
    if a[0] == "vt":
        vt.append(list(map(float, a[1:3])))
    if a[0] == "f":
        G[g].append([tuple(int(j) - 1 for j in x.split("/")[:2]) for x in a[1:]])
v = np.array(v)
vt = np.array(vt)


def target(s, w):
    t = np.loadtxt(D / (s + ".target"))
    v[t[:, 0].astype(int)] += t[:, 1:4] * w


for n, w in [
    ("caucasian-male-young", 0.84),
    ("caucasian-male-old", 0.16),
    ("universal-male-young-maxmuscle-averageweight", 0.28),
    ("chin-width-incr", 0.34),
    ("chin-prominent-incr", 0.14),
    ("nose-hump-incr", 0.22),
    ("nose-point-down", 0.13),
    ("l-eye-bag-incr", 0.18),
    ("r-eye-bag-incr", 0.18),
    ("forehead-temple-decr", 0.20),
    ("head-age-incr", 0.08),
]:
    target(n, w)


def ids(g):
    return sorted(set(t[0] for f in G[g] for t in f))


def joint(key):
    return v[ids("joint-" + key)].mean(0)


v = v[:, [0, 2, 1]] * [1, -1, 1]
v[:, 2] -= v[ids("body"), 2].min()
scale = 1.65 / joint("l-eye")[2]
v *= scale
v[:, 2] += 0.01


def fit(folder):
    d = D / folder
    bind = next(d.glob("*.mhclo")).read_text().splitlines()
    offset = np.full(3, scale)
    for row in bind:
        a = row.split()
        if a and a[0].endswith("_scale"):
            i = "xzy".index(a[0][0])
            offset[i] = abs(v[int(a[1]), i] - v[int(a[2]), i]) / float(a[3])
        if a and a[0] == "verts":
            start = bind.index(row) + 1
            break
    verts = []
    tex = []
    faces = []
    for row in bind[start:]:
        a = row.split()
        if not a or a[0] == "material":
            continue
        if a[0].isnumeric():
            if len(a) == 1:
                verts.append(v[int(a[0])])
                continue
            p = v[list(map(int, a[:3]))]
            w = np.array(a[3:6], float)
            shift = np.array(a[6:], float)
            verts.append(p.T @ w / w.sum() + shift[[0, 2, 1]] * offset * [1, -1, 1])
        else:
            break
    for row in next(d.glob("*.obj")).read_text().splitlines():
        a = row.split()
        if not a or a[0] == "material":
            continue
        if a[0] == "vt":
            tex.append(list(map(float, a[1:3])))
        if a[0] == "f":
            faces.append([tuple(int(j) - 1 for j in x.split("/")[:2]) for x in a[1:]])
    return np.array(verts), np.array(tex), faces


# Keep only the parts exposed beyond the collar and the two cuffs.
# The separate cranial UV island gets almost half of the texture budget.
def skin():
    faces = []
    for face in G["body"]:
        x, y, z = v[[i for i, k in face]].mean(0)
        if (z > 1.428 and abs(x) < 0.136) or (
            abs(x) > 0.423 and y < -0.15 and z < 1.16
        ):
            faces.append(face)
    # Flood through UV indices, not the anatomical edges at the neck seam.
    from collections import deque

    edges = defaultdict(list)
    for f in faces:
        for _, i in f:
            edges[i].extend(k for _, k in f)
    seed = next(i for i in edges if vt[i, 0] > 0.95 and 0.4 < vt[i, 1] < 0.6)
    visited = {seed}
    queue = deque([seed])
    while queue:
        for k in edges[queue.popleft()]:
            if k not in visited:
                visited.add(k)
                queue.append(k)
    atlas = vt * 0.46
    atlas[list(visited)] = (vt[list(visited)] - [0.64, 0.145]) * 1.46 + [0.476, 0.006]
    return v, atlas, faces
