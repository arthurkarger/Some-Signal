"""Measure unedited Unity editor stills at the 1536 x 710 review projection."""

from pathlib import Path
import argparse
import numpy as np
from PIL import Image


def load(folder, name):
    rgb = np.asarray(Image.open(folder / (name + ".png")).convert("RGB"), dtype=np.float32)
    if rgb.shape != (710, 1536, 3):
        raise ValueError(f"Projection mismatch in {folder}/{name}")
    failed = (rgb[:, :, 0] > 220) & (rgb[:, :, 1] < 32) & (rgb[:, :, 2] > 220)
    if failed.mean() > 0.001:
        raise ValueError(f"Possible error shader in {name}")
    return rgb


def metrics(folder):
    for name in ("Entry", "Radio", "Clock", "Sconce", "Door", "Window", "Reverse", "Entry68"):
        rgb = load(folder, name)
        y = rgb @ np.array([0.2126, 0.7152, 0.0722])
        p = np.percentile(y, [1, 50, 99])
        print(
            f"{name:10} {p[0]:6.1f} {p[1]:6.1f} {p[2]:6.1f}  {100*np.mean(y<8):6.3f}%  {100*np.mean(np.min(rgb,2)>=250):6.3f}%"
        )
        if p[2] - p[0] < 12:
            raise ValueError("Flat render " + name)
    rgb = load(folder, "Entry")
    for name, x0, y0, x1, y1 in [
        ("Wall", 980, 228, 1080, 415),
        ("Ceiling", 670, 50, 839, 172),
        ("Floor", 734, 510, 840, 690),
    ]:
        region = rgb[y0:y1, x0:x1]
        median = np.median(region, axis=(0, 1))
        print(f"{name:10} median RGB {median} median luma {np.median(region @ [.2126,.7152,.0722]):.1f}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("captures", nargs="+", type=Path)
    for folder in parser.parse_args().captures:
        print(folder)
        print("View          Y01    Y50    Y99    Y'<8   RGB>=250")
        metrics(folder)
        if (folder / "AllOff.png").is_file():
            for label in [
                "DirectDiffuse",
                "IndirectDiffuse",
                "DirectSpecular",
                "IndirectSpecular",
                "Emission",
                "Visibility",
                "Density",
                "EntryOff",
                "WindowOnly",
                "AllOff",
            ]:
                a = load(folder, label)
                print(f"{label:18} mean {a.mean():7.3f} max {a.max():3.0f}")
            # A dithered SDR capture can have a one-code-value pedestal.
            if a.max() > 3:
                raise ValueError("Check linear off-state readback")
