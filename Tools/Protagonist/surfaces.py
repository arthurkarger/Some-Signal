"""Bake colour and linear N.xy / occlusion / perceptual roughness maps."""

from anatomy import *
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter, maximum_filter

rng = np.random.default_rng(873)


def read(path, size=1024, alpha=False):
    im = Image.open(next(D.glob(path))).convert("RGBA" if alpha else "RGB")
    return np.array(im.resize((size, size), Image.Resampling.LANCZOS), dtype=np.float32)


def image(a):
    return Image.fromarray(np.clip(a, 0, 255).astype("uint8"))


def noise(n, blur=0):
    a = rng.standard_normal((n, n)).astype("f")
    return gaussian_filter(a, blur) * blur * 3.4 if blur else a


def save(name, col, normal=None, rough=0.5, ao=1):
    image(col).save(OUT / (name + "_Base.jpg"), quality=96, subsampling=0)
    if normal is None:
        return
    r, g = normal
    pix = np.stack(np.broadcast_arrays(r, g, ao * 255, rough * 255), axis=2)
    image(pix).resize((1024, 1024), Image.Resampling.LANCZOS).save(
        OUT / (name + "_Surface.png")
    )
    # Tangent-space normals and glTF metallic-roughness for the independent rig.
    q = np.array(Image.open(OUT / (name + "_Surface.png")), float)
    z = np.sqrt(np.maximum(0, 1 - np.sum((q[:, :, :2] / 127.5 - 1) ** 2, axis=2)))
    image(np.dstack((q[:, :, :2], 127.5 * (1 + z)))).save(D / (name + "_N.png"))
    image(np.dstack((q[:, :, 2], q[:, :, 3], z * 0))).save(D / (name + "_ORM.png"))


def face():
    n = 2048
    s = read("skins/jartur69_middle*/*png", n)
    fine = s - s.mean(2)[:, :, None]
    s = s * 0.966 + fine * 0.31
    # Local contrast in hair follicles, eye sockets and nose. Keep natural skin variation.
    a = s.mean(2)
    detail = a - gaussian_filter(a, 3.4)
    s += detail[:, :, None] * 0.64
    y, x = np.mgrid[0:n, 0:n].astype("f") / n
    u = x  # The facial midline runs along the U direction.
    d = np.abs(1 - y - 0.483)
    eyes = np.exp(-(((d - 0.031) / 0.024) ** 2 + ((u - 0.849) / 0.012) ** 2))
    lips = np.exp(-((d / 0.024) ** 2 + ((u - 0.900) / 0.006) ** 2))
    jaw = np.exp(-((d / 0.094) ** 4 + ((u - 0.92) / 0.051) ** 4))
    # Temple-to-chin density, soft jaw shadow, a gap below the lip.
    beard = (
        np.clip((u - 0.915 + d * 0.755) * 68, 0, 1)
        * np.clip((0.146 - d) * 34, 0, 1)
        * np.clip((0.969 - u) * 61, 0, 1)
    )
    beard += 0.95 * np.exp(-(((u - 0.891 - d * 0.13) / 0.0067) ** 2) - (d / 0.024) ** 4)
    beard += 0.60 * np.exp(-(((u - 0.911) / 0.0061) ** 2) - (d / 0.011) ** 2)
    beard = np.clip(beard - lips * 0.78, 0, 1)
    s *= 1 - (eyes * 0.34 + jaw * 0.137 - lips * 0.063)[:, :, None]
    s *= 1 - beard[:, :, None] * (
        0.224 + np.clip((noise(n) + 0.09) * 0.18, -0.19, 0.4)[:, :, None]
    )
    # Asymmetric tiny sunspots on the exposed cheek.
    for _ in range(82):
        px = rng.normal(0.86, 0.0085)
        py = rng.choice([0.435, 0.527]) + rng.normal(0, 0.0093)
        row = int(n * py)
        col = int(n * px)
        s[row : row + 2, col : col + 2] *= rng.uniform(0.75, 0.98)
    s[:, :, 0] += lips * 8 + eyes * 5
    _, atlas, faces = skin()
    # Crop out unused texture regions, padding seams before filtering mip levels.
    mask = Image.new("L", (n, n))
    pen = ImageDraw.Draw(mask)
    for f in faces:
        pen.polygon([(int(n * vt[j, 0]), int(n * (1 - vt[j, 1]))) for i, j in f], 255)
    a = image(s)
    a.paste(
        (116, 78, 60),
        mask=Image.fromarray(255 - maximum_filter(np.asarray(mask), size=21)),
    )

    # Remap both islands by sampling the same input coordinates as the mesh.
    def sample(x0, y0, k):
        return a.transform(
            (n, n),
            Image.Transform.AFFINE,
            (1 / k, 0, -n * x0 / k, 0, 1 / k, n * (1 - (1 - y0) / k)),
            Image.Resampling.BICUBIC,
            fillcolor=(116, 78, 60),
        )

    atlas = sample(0, 0, 0.46)
    right = sample(0.476 - 0.64 * 1.46, 0.006 - 0.145 * 1.46, 1.46)
    atlas.paste(right.crop((953, 0, n, n)), (953, 0))
    c = np.array(atlas, dtype="f")
    l = c.mean(2)
    grain = noise(n)
    surface = gaussian_filter(l, 0.9) + grain * 3.5
    dy, dx = np.gradient(surface)
    save(
        "Skin",
        c + grain[:, :, None] * 1.8,
        (128 - dx * 1.6, 128 + dy * 1.6),
        np.clip(0.545 + (0.52 - l / 255) * 0.15 + grain * 0.031, 0.36, 0.68),
        np.clip(0.72 + l / 610, 0.78, 1),
    )


def fabric():
    folder = "clothes/male_casualsuit05/*"
    n = 2048
    raw = read(folder + "diffuse.png", n)
    norm = read(folder + "normal.png", n)
    occl = read(folder + "ao.png", n)[:, :, 0] / 255
    y, x = np.mgrid[0:n, 0:n].astype("f") / n
    pants = (y > 0.556) & (x < 0.606)
    shirt = (
        ((x > 0.57) & (x < 0.699) & (y < 0.30))
        | ((x > 0.84) & (y > 0.248) & (y < 0.551))
        | ((y > 0.549) & (y < 0.644) & (x > 0.602) & (x < 0.802))
        | ((x < 0.207) & (y > 0.184) & (y < 0.219))
    )
    collar = ((x > 0.308) & (x < 0.406) & (y < 0.276)) | (
        (x > 0.704) & (x < 0.802) & (y < 0.298)
    )
    # Faded waxed twill, gunmetal denim, burgundy thermal and saddle collar.
    base = raw.mean(2)
    fiber = noise(n)
    fleck = noise(n, 3.5)
    wear = noise(n, 17)
    grain = fiber * 4 + fleck * 1.4 + wear * 2.1
    color = base[:, :, None] * np.array([1.21, 1.24, 1.1], dtype="f")
    color[pants] = base[pants, None] * [0.43, 0.472, 0.524]
    color[shirt] = np.maximum(26, base[shirt, None] * 0.21 + 32) * [1.57, 0.722, 0.595]
    color[collar] = base[collar, None] * [1.43, 1.23, 1.03]
    color += grain[:, :, None]
    color *= 0.36 + 0.64 * occl[:, :, None]
    r, g = norm[:, :, 0], norm[:, :, 1]
    r += fiber * 7 + np.sin((x + y) * 4096) * 4
    g += noise(n) * 6
    save(
        "Canvas",
        color,
        (r, g),
        0.68 + 0.095 * pants + 0.035 * shirt + grain * 0.012,
        0.6 + 0.4 * occl,
    )


def detail():
    boot = read("clothes/shoes03/*diffuse.png", 512)
    save("Boot", boot * [1.65, 1.21, 1.06] + [12, 8, 6] + noise(512)[:, :, None] * 2)
    eyes = (
        read("eyes/materials/brownlight_eye.png", 512) * 0.66
        + read("eyes/materials/grey_eye.png", 512) * 0.34
    )
    save("Eye", eyes * 0.9)
    # One cutout sheet for brows, tapered wisps and the base hairstyle.
    tex = np.zeros((1024, 1024, 4), "f")
    a = read("hair/short01/*diffuse.png", 768, True)
    tex[:768, :768] = a
    tex[768:, :256] = read("eyebrows/eyebrow009/*png", 256, True)
    strands = Image.new("L", (256, 768))
    draw = ImageDraw.Draw(strands)
    for i in range(320):
        x = rng.normal(128, 45)
        t0 = rng.uniform(-0.05, 0.16)
        t1 = rng.uniform(0.71, 1.06)
        freq = rng.uniform(-7, 8)
        b = rng.normal(0, 15)
        pts = [
            (
                x * (1 - 0.75 * t**2)
                + 0.75 * 128 * t**2
                + freq * np.sin(t * 8)
                + b * t,
                t * 768,
            )
            for t in np.linspace(t0, t1, 20)
        ]
        draw.line(pts, int(rng.uniform(115, 255)), int(rng.choice([1, 2])))
    tex[:768, 768:, 3] = np.array(strands)
    tex[:768, 768:, :3] = (25 + np.array(strands, dtype="f") * 0.091)[:, :, None]
    tex[:, :, :3] = tex[:, :, :3] * [1.03, 0.813, 0.668] + [6, 5, 4]
    tex[:, :, 3] = np.minimum(tex[:, :, 3] * 1.35, 255)
    image(tex).save(OUT / "Groom.png")


if __name__ == "__main__":
    face()
    fabric()
    detail()
