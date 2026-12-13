"""Edge-aware denoising, per-source radiometry, irradiance probes and BRDF integration."""

import OpenEXR
import cv2
import numpy as np
import json, sys
from pathlib import Path
from emitters import records, vec

raw = Path(sys.argv[1])
out = Path(__file__).resolve().parents[1] / "Assets/Art/Lighting"
cv2.setNumThreads(6)


def load(name, *shape):
    return np.memmap(raw / (name + ".bin"), dtype=np.float32, mode="r", shape=shape)


def write(name, img):
    order = [2, 1, 0, 3][: img.shape[2]]
    assert cv2.imwrite(
        str(out / (name + ".png")), cv2.flip(img, 0)[:, :, order], [cv2.IMWRITE_PNG_COMPRESSION, 6]
    )
    print(name, img.shape, (out / (name + ".png")).stat().st_size, flush=True)


def gutters(valid, pad):
    # Nearest valid pixel within the bake margin. Never mix charts during dilation.
    dist, labels = cv2.distanceTransformWithLabels(
        (~valid).astype("uint8"), cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL
    )
    near = (~valid) & (dist <= pad)
    ids = np.flatnonzero(valid)[labels[near] - 1]

    def extend(img):
        img[near] = img.reshape(-1, img.shape[2])[ids]
        return img

    return extend


def direct(n, k, channels, name):
    data = load("direct" + str(k), n, n, channels + 1)
    valid = data[:, :, -1] > 0
    pad = gutters(valid, 7 if n == 4096 else 4)
    light = np.clip(np.log2(1 + 32 * data[:, :, :channels]) * 25.5 + 0.5, 0, 255).astype("uint8")
    light = pad(light)
    for j in range(channels):
        light[:, :, j] = cv2.bilateralFilter(light[:, :, j], 5, 14, 1.03)
    if channels == 2:
        light = np.dstack((light, np.zeros((n, n), np.uint8)))
    write(name, light)


def indirect():
    n = 2048
    b = load("bent", n, n, 4)
    mask = np.linalg.norm(b[:, :, :3], axis=2) > 0.5
    pad = gutters(mask, 4)
    field = np.uint8(np.clip((b * 0.5 + 0.5) * 255 + 0.5, 0, 255))
    field[:, :, 3] = np.uint8(np.clip(b[:, :, 3] * 255 + 0.5, 0, 255))
    field = pad(field)
    field[~field[:, :, :3].any(axis=2)] = [128, 255, 128, 255]
    write("Direction", field)
    ind = load("indirect", n, n, 6, 3)
    print("GI max", ind.max(), flush=True)
    total = np.zeros((n, n, 3), np.float32)
    for i in range(6):
        # Square root encodes a larger fraction of the dark tones. Filter after
        # padding so an empty gutter cannot remove energy at a chart boundary.
        data = pad(np.uint8(np.clip(np.sqrt(ind[:, :, i] * 0.5) * 255 + 0.5, 0, 255)))
        data = cv2.bilateralFilter(data, 7, 27, 1.55)
        total += np.float32(data) ** 2
        if i % 2 == 0:
            low = data
        else:
            write("Bounce" + str(i // 2), np.concatenate([low, data], axis=0))
    write("Combined", np.uint8(np.clip(np.sqrt(total) + 0.5, 0, 255)))


def probes():
    probes = np.fromfile(raw / "probes.bin", np.float32).reshape(-1, 76)
    data = []

    def harmonics(arr):
        return {
            key: vec(np.round(values.astype(float), 6)) for key, values in zip(("dc", "x", "y", "z"), arr)
        }

    for row in probes:
        s = row[4:].reshape(4, 6, 3)
        data.append(
            dict(
                position=vec(row[[0, 2, 1]].round(4).astype(float).round(4)),
                validity=round(float(row[3]), 5),
                basis=[harmonics(l) for l in s.transpose(1, 0, 2)],
                **harmonics(s.sum(axis=1)),
            )
        )
    print("Probes", len(data), "validity", probes[:, 3].min())
    assert probes[:, 3].min() > 0.90
    (out / "Irradiance.json").write_text(
        json.dumps(dict(sources=list(records()), samples=data), separators=(",", ":")) + "\n"
    )
    for name in ["Entry", "Bend", "Gallery"]:
        pano = load(name, 512, 1024, 6, 3).sum(axis=2)
        OpenEXR.File({}, {"RGB": np.ascontiguousarray(pano, dtype=np.float16)}).write(
            str(out / (name + ".exr"))
        )


def integrate():
    # Split sum A/B. Importance-sample GGX and use the same correlated
    # Smith visibility as the runtime direct lobe.
    count = 1024
    i = np.arange(count)
    phi = 2 * np.pi * i / count
    xi = np.array([int(f"{v:010b}"[::-1], 2) for v in i]) / count
    nv = (np.arange(128).reshape(-1, 1) + 0.5) / 128
    lut = []
    for row in range(128):
        a2 = ((row + 0.5) / 128) ** 4
        nh = np.sqrt((1 - xi) / (1 + (a2 - 1) * xi))
        vh = np.maximum(0, np.sqrt(1 - nv**2) * np.sqrt(1 - nh**2) * np.cos(phi) + nv * nh)
        nl = np.maximum(0, 2 * vh * nh - nv)
        vis = 0.5 / (nl * np.sqrt(nv * nv * (1 - a2) + a2) + nv * np.sqrt(nl * nl * (1 - a2) + a2))
        weight = 4 * vis * nl * vh / nh
        fc = (1 - vh) ** 5
        lut.append(np.stack([(weight * (1 - fc)).mean(1), (weight * fc).mean(1), np.zeros(128)], axis=1))
    write("SplitSum", np.uint8(np.clip(np.array(lut) * 255 + 0.5, 0, 255)))


if __name__ == "__main__":
    direct(4096, 0, 4, "Transport")
    direct(2048, 4, 2, "Secondary")
    indirect()
    probes()
    integrate()
