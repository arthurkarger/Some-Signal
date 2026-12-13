"""Audit the shipped linear transport basis using the original FBX UVs.
Run from the repository root with python Tools/measure_light.py.
"""

from pathlib import Path
import json, sys, tempfile, subprocess
import numpy as np
from PIL import Image

tools = Path(__file__).resolve().parent
art = tools.parent / "Assets/Art/Lighting"
field = json.loads((art / "Irradiance.json").read_text())
lum = np.array([0.2126, 0.7152, 0.0722])
sources = np.array([[s["color"][c] for c in "xyz"] for s in field["sources"]])


def read(name):
    return np.asarray(Image.open(art / (name + ".png")))[::-1]


def uv_at(x, y, z):
    p = np.array([x, y, z])
    # Find a containing triangle, taking the front face if two pieces touch.
    a = vertices[:, 0, :3]
    b = vertices[:, 1, :3]
    c = vertices[:, 2, :3]
    matches = np.all(
        (p >= np.minimum(np.minimum(a, b), c) - 0.0001) & (p <= np.maximum(np.maximum(a, b), c) + 0.0001),
        axis=1,
    )
    for face in vertices[matches]:
        t = face[:, :3]
        uv = face[:, 5:7]
        f = np.linalg.lstsq(np.vstack([t.T, np.ones(3)]), np.append(p, 1), rcond=None)[0]
        if np.linalg.norm(f @ t - p) < 0.0001 and np.min(f) >= -1e-5:
            return f @ uv
    raise ValueError(p)


def sample(img, uv):
    x, y = (np.array(img.shape[:2])[::-1] * uv).astype(int)
    return img[y, x].astype(float) / 255


def measure(label, p):
    uv = uv_at(*p)
    direct = (np.exp2(10 * np.r_[sample(first, uv), sample(last, uv)[:2]]) - 1) / 32
    indirect = np.array([2 * sample(layer, uv) ** 2 for layer in layers])
    # Decode E/pi, with 1 linear unit equal to 40 cd/m² at unit reflectance.
    e_d = 40 * np.pi * (sources @ lum) * direct
    e_i = 40 * np.pi * (indirect @ lum)
    nominal = e_d + e_i
    print(
        f"{label:23} {sum(e_d):7.2f} {sum(e_i):7.2f} {sum(nominal):7.2f} "
        f"{sum(nominal[1:]):7.2f} {nominal[-1]:7.2f}"
    )
    assert np.all(nominal >= 0) and sum(nominal) > 0
    return nominal


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as tmp:
        subprocess.run(
            [
                "blender",
                "-b",
                "--python-exit-code",
                "1",
                "--python",
                str(tools / "export_transport.py"),
                "--",
                tmp,
            ],
            check=True,
            stdout=subprocess.DEVNULL,
        )
        vertices = np.fromfile(Path(tmp) / "mesh.bin", np.float32).reshape(-1, 28)[:, 7:].reshape(-1, 3, 7)
    first, last = read("Transport"), read("Secondary")
    layers = [part for i in range(3) for part in np.split(read("Bounce" + str(i)), 2, axis=0)]
    combined = read("Combined").astype("f") / 255
    residual = np.abs(2 * combined**2 - sum(2 * (m.astype("f") / 255) ** 2 for m in layers))
    print("RGB basis vs fast path |error| 99th percentile", np.percentile(residual, 99))
    assert np.percentile(residual, 99) < 0.005
    print("Receiver (lux)           Direct  Bounce   Total  NoEntry  Window")
    measure("Floor, camera", (0, 1, 0))
    measure("Floor, sconce", (0, 2.65, 0))
    measure("Floor, door", (0, 4.7, 0))
    measure("Floor, radio", (0, 5.93, 0))
    measure("Floor, corner", (0, 8.41, 0))
    measure("Floor, clock", (4.21, 8.36, 0))
    measure("Ceiling, sconce", (-0.725, 2.65, 2.58))
    measure("Ceiling, centre", (0, 2.65, 2.58))
    assert len(field["samples"]) == 192
    for s in field["samples"]:
        for name in ["dc", "x", "y", "z"]:
            for c in "xyz":
                assert abs(sum(b[name][c] for b in s["basis"]) - s[name][c]) < 5e-6
    print("Probe basis sums agree with nominal field")
