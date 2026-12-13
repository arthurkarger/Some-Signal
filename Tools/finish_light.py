"""Filter sampling noise in encoded irradiance. Preserve high contrast island boundaries."""

import cv2, sys
import numpy as np

cv2.setNumThreads(6)
f = sys.argv[1]
data = cv2.imread(f, cv2.IMREAD_COLOR)
assert data.shape == (4096, 4096, 3)
clean = cv2.medianBlur(data, 3)
mask = cv2.absdiff(clean, data).max(axis=2) > 29
data[mask] = clean[mask]
data = cv2.bilateralFilter(data, 7, 34, 1.45)
assert cv2.imwrite(f, data, [cv2.IMWRITE_PNG_COMPRESSION, 6])
