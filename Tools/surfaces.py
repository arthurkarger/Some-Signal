"""Prepare measured CC0 surfaces. Python 3, Pillow and NumPy. Source cache outside Assets."""

import hashlib, json, subprocess, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageOps, ImageDraw, ImageFont, ImageFilter

Image.MAX_IMAGE_PIXELS = None
raw = Path(sys.argv[1])
raw.mkdir(exist_ok=True)
out = Path("Assets/Art/Surfaces")
out.mkdir(exist_ok=True, parents=True)


def fetch(url, path):
    if not path.exists():
        subprocess.run(["curl", "--retry", "3", "-fLsS", url, "-o", str(path)], check=True)
    return path


def scan(asset, k, size):
    meta = fetch("https://api.polyhaven.com/files/" + asset, raw / (asset + ".json"))
    spec = json.loads(meta.read_text())[k][size]["jpg"]
    f = fetch(spec["url"], raw / (asset + "_" + size + "_" + k + ".jpg"))
    assert hashlib.md5(f.read_bytes()).hexdigest() == spec["md5"]
    return np.asarray(Image.open(f).convert("RGB"), dtype=np.float32)


def save(name, rgb, packed):
    for suffix, arr in [("_Base.jpg", rgb), ("_Surface.png", packed)]:
        Image.fromarray(np.clip(arr, 0, 255).astype("uint8")).save(
            out / (name + suffix), quality=94, subsampling=0
        )


def surface(name, asset, size):
    base = scan(asset, "Diffuse", size)
    n = scan(asset, "nor_gl", size)
    mask = scan(asset, "arm", size)
    if name == "Lime":
        # Keep the measured fine plaster relief under a low-contrast coat of emulsion.
        coat = scan("white_stucco", "Diffuse", "2k")
        import cv2

        scan_mix = coat * 0.49 + base * 0.51
        # A roller coat fills the small pits, preserving the larger plaster undulations.
        base = 0.18 * scan_mix + 0.82 * cv2.GaussianBlur(scan_mix, (0, 0), 3.2)
        n[:, :, :2] = 127.5 + (n[:, :, :2] - 127.5) * 0.30
        mask[:, :, 0] = 0.23 * mask[:, :, 0] + 196
        mask[:, :, 1] = 0.64 * mask[:, :, 1] + 30
    if name == "Boards":
        # A less saturated oiled finish. Preserve plank boundaries in every channel.
        base = base * 0.36 + base.mean(axis=2, keepdims=True) * 0.64 + 9
        mask[:, :, 1] = mask[:, :, 1] * 0.82 + 14
        mask[:, :, 0] = mask[:, :, 0] * 0.69 + 79
    if name == "Walnut":
        base = base * 0.67 + base.mean(axis=2, keepdims=True) * 0.33 + 12
        mask[:, :, 1] = mask[:, :, 1] * 0.73
    packed = np.dstack([n[:, :, :2], mask[:, :, :2]])
    # Quantise microvariation below the useful range of the final block compression.
    packed = np.rint(packed / 3) * 3
    if name == "Boards":
        # Resolve the four channels independently. Normal/AO data is not premultiplied.
        import cv2

        packed = cv2.resize(packed, (2048, 2048), interpolation=cv2.INTER_AREA)
    save(name, base, packed)


surface("Lime", "plastered_wall_02", "2k")
surface("Walnut", "wood_cabinet_worn_long", "2k")
surface("Boards", "old_wooden_floor_01", "4k")

from zipfile import ZipFile

archive = fetch("https://ambientcg.com/get?file=Metal032_1K-JPG.zip", raw / "metal.zip")
with ZipFile(archive) as z:

    def metal(k):
        with z.open("Metal032_1K-JPG_" + k + ".jpg") as f:
            return np.array(Image.open(f), dtype=np.float32)

    base = metal("Color").mean(axis=2, keepdims=True) * np.array([1.59, 1.59, 1.55])
    metallic = metal("Metalness")
    assert metallic.min() == 255
    mask = np.dstack([metal("NormalGL")[:, :, :2], metallic, metal("Roughness")])
    save("Alloy", base, mask)


def crop(asset, u, v, w, h):
    f = fetch(
        "https://dl.polyhaven.org/file/ph-assets/HDRIs/extra/Tonemapped%20JPG/" + asset + ".jpg",
        raw / (asset + ".jpg"),
    )
    im = Image.open(f)
    im.draft("RGB", (4096, 2048))
    x, y = im.size
    return im.crop(
        (int(x * (u - w / 2)), int(y * (v - h / 2)), int(x * (u + w / 2)), int(y * (v + h / 2)))
    ).resize((1024, 1024), Image.Resampling.LANCZOS)


sheet = Image.new("RGB", (2048, 2048))
for i, region in enumerate(
    [
        ("lake_pier", 0.48, 0.49, 0.242, 0.278),
        ("drakensberg_solitary_mountain", 0.35, 0.51, 0.25, 0.25),
        ("autumn_forest_01", 0.28, 0.49, 0.14, 0.32),
    ]
):
    img = ImageOps.grayscale(crop(*region))
    sheet.paste(ImageOps.colorize(img, "#231f19", "#c8b999"), (i % 2 * 1024, i // 2 * 1024))
night = crop("lakeside_night", 0.68, 0.435, 0.155, 0.39).filter(ImageFilter.GaussianBlur(4))
sheet.paste(ImageOps.colorize(ImageOps.grayscale(night), "#060d13", "#48627c"), (1024, 1024))
sheet.save(out / "Prints_Base.jpg", quality=94)
dial = Image.new("RGB", (1024, 128), "#191914")
d = ImageDraw.Draw(dial)


def label(x, y, txt, size):
    d.text((x, y), txt, font=ImageFont.truetype("DejaVuSans.ttf", size), fill="#d9be88")


for i in range(101):
    x = 37 + 9.5 * i
    d.line((x, 56, x, 56 - (29 if i % 5 == 0 else 14)), fill="#cfb689", width=2)
    if i % 10 == 0:
        label(x - 12, 4, str(88 + i // 5), 17)
for i, place in enumerate(["GELO", "NORTE", "COSTA", "VALE", "PORTO", "SERRA", "FAROL", "LAGO"]):
    label(25 + 125 * i, 69, place, 17)
label(372, 98, "S  I  N  A  L    /    R X   4 7", 19)
d.line((644, 1, 644, 97), fill="#ed5834", width=6)
dial.save(out / "Dial_Base.jpg", quality=98)


# Separate the yarn from the charcoal dye on the Fabric030 scan.
archive = fetch("https://ambientcg.com/get?file=Fabric030_1K-JPG.zip", raw / "Fabric030.zip")
assert (
    hashlib.sha256(archive.read_bytes()).hexdigest()
    == "82d4d00ccf901cf4707c5489005945ab8574933fc60437e26c6737f0436699e0"
)
with ZipFile(archive) as z:

    def cloth(k):
        with z.open("Fabric030_1K-JPG_" + k + ".jpg") as f:
            return np.asarray(Image.open(f).convert("RGB"), dtype=np.float32)

    linen = cloth("Color")
    linen += 186 - linen.mean()
    mask = np.dstack(
        [cloth("NormalGL")[:, :, :2], cloth("AmbientOcclusion")[:, :, 0], cloth("Roughness")[:, :, 0]]
    )
    save("Linen", linen, np.rint(mask / 3) * 3)

# Screen-printed enamel clock. Hands, pins, bezel and case are modelled separately.
from math import sin, cos, pi

clock = Image.open(out / "Lime_Base.jpg").resize((1024, 1024)).convert("L")
clock = ImageOps.colorize(clock, "#8a7351", "#fff6df")
draw = ImageDraw.Draw(clock)


def radial(angle, r):
    return 512 + sin(angle) * r, 512 - cos(angle) * r


for r in (344, 461, 467):
    draw.ellipse((512 - r, 512 - r, 512 + r, 512 + r), outline="#614c36", width=2)
for i in range(60):
    a = i * pi / 30
    draw.line([radial(a, 450), radial(a, 411 if i % 5 else 392)], fill="#292522", width=4 if i % 5 else 13)
    if i % 5 == 0:
        draw.text(
            radial(a, 304),
            str(i // 5 or 12),
            font=ImageFont.truetype("DejaVuSerif.ttf", 95),
            fill="#292522",
            anchor="mm",
        )
draw.text(
    (512, 385), "S E R R A", font=ImageFont.truetype("DejaVuSerif.ttf", 32), fill="#614c36", anchor="mm"
)
clock.save(out / "Clock_Base.jpg", quality=96)
