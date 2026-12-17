"""Optional source fetch for remodelling. GameCI only reads the exported FBX and textures."""

import hashlib
from pathlib import Path
from urllib.request import urlopen
from zipfile import ZipFile

D = Path(__file__).resolve().parents[2] / "build/actor"
D.mkdir(parents=True, exist_ok=True)
RAW = "https://raw.githubusercontent.com/makehumancommunity/makehuman/a8bc2d54ff0ac92e78ff71431b1023eda42bf482/makehuman/data/"
PACKS = "https://files.makehumancommunity.org/asset_packs/"


def download(url, out, checksum=""):
    if not out.exists():
        with urlopen(url, timeout=180) as stream:
            data = stream.read()
        if checksum and hashlib.sha256(data).hexdigest() != checksum:
            raise ValueError(url)
        out.write_bytes(data)
    if checksum and hashlib.sha256(out.read_bytes()).hexdigest() != checksum:
        raise ValueError(out)


download(RAW + "3dobjs/base.obj", D / "base.obj")
for group in [
    "macrodetails/caucasian-male-young",
    "macrodetails/caucasian-male-old",
    "macrodetails/universal-male-young-maxmuscle-averageweight",
    "chin/chin-width-incr",
    "chin/chin-prominent-incr",
    "nose/nose-hump-incr",
    "nose/nose-point-down",
    "eyes/l-eye-bag-incr",
    "eyes/r-eye-bag-incr",
    "forehead/forehead-temple-decr",
    "head/head-age-incr",
]:
    target = group + ".target"
    download(RAW + "targets/" + target, D / Path(target).name)


def unpack(pack, name, sha, prefix):
    path = D / name
    download(PACKS + pack + "/" + pack + "_cc0.zip", path, sha)
    with ZipFile(path) as archive:
        for f in archive.namelist():
            if f.startswith(prefix) and f.endswith((".obj", ".png", ".mhclo")):
                archive.extract(f, D)


unpack(
    "makehuman_system_assets",
    "sys.zip",
    "b542127a8e25547c7c29c19f2d1d2adb9a664c80396ecd694095dbc8028a0107",
    (
        "clothes/male_casualsuit05/",
        "clothes/shoes03/",
        "eyes/high-poly/",
        "eyes/materials/",
        "hair/short01/",
        "eyebrows/eyebrow009/",
    ),
)
unpack(
    "skins02",
    "skins2.zip",
    "1613f1ef3afca53094511d26620ed7cf1d2dedc29ed3d384d60bdebe250698ae",
    ("skins/jartur69_middleage_slavic_",),
)
