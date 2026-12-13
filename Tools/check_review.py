"""Measure matched corridor stills without storing any user screenshots.
The wall ROI avoids the picture, the sconce and the joystick. The floor ROI
stays within the central walking path even in a 16:9 comparison image.
"""

from pathlib import Path
from PIL import Image, ImageFilter
import numpy as np
import argparse


def inspect(path):
    im = Image.open(path).convert("RGB")
    if im.width < 640 or im.height < 320:
        raise ValueError(f"Image too small for matched ROIs: {path}")
    # Preserve vertical scale across phone and desktop captures.
    im = im.resize((round(710 * im.width / im.height), 710), Image.Resampling.LANCZOS)
    rgb = np.float32(im)
    lum = np.float32(im.convert("L"))
    if np.mean((rgb[:, :, 0] > 220) & (rgb[:, :, 2] > 220) & (rgb[:, :, 1] < 40)) > 0.025:
        raise ValueError(f"Possible failed shader: {path}")
    if np.percentile(lum, 95) < 16 or np.ptp(lum) < 20:
        raise ValueError(f"Blank or underexposed frame: {path}")
    smooth = np.float32(im.convert("L").filter(ImageFilter.GaussianBlur(2)))

    # Pixel offsets from the optical axis, in 710-pixel-high frames.
    def region(arr, x0, y0, x1, y1):
        return arr[y0:y1, im.width // 2 + x0 : im.width // 2 + x1]

    floor = region(lum, -54, 528, 54, 688)
    wall = region(lum - smooth, 150, 197, 190, 326)
    end = region(lum, -53, 278, 53, 396)
    print(
        f"{Path(path).name:22} {np.median(floor):7.1f} {np.mean(floor < 8)*100:7.1f}%"
        f" {np.std(wall):8.2f} {np.median(end):7.1f} {np.mean(lum >= 250)*100:8.3f}%"
    )


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("paths", type=Path, nargs="+")
    args = parser.parse_args()
    print("Image                  floor Y  Y < 8    wall SD  bend Y    white")
    for p in args.paths:
        inspect(p)
