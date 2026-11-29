"""Crop the plain grey SOLIDWORKS background off rendered PNGs.

Usage:  python crop_images.py <src.png> <dst.png> [<src.png> <dst.png> ...]
Keeps every pixel that is coloured, dark, or an edge line, plus a small margin.
"""
import sys

import numpy as np
from PIL import Image

MARGIN = 24

args = sys.argv[1:]
for src, dst in zip(args[0::2], args[1::2]):
    im = Image.open(src).convert("RGB")
    a = np.asarray(im).astype(int)
    sat = a.max(axis=2) - a.min(axis=2)
    lum = a.mean(axis=2)
    keep = (sat > 25) | (lum < 175)
    keep[-40:, :] = False if keep.shape[0] > 80 else keep[-40:, :]   # ignore any footer text band
    ys, xs = np.nonzero(keep)
    x0, x1 = max(xs.min() - MARGIN, 0), min(xs.max() + MARGIN, a.shape[1])
    y0, y1 = max(ys.min() - MARGIN, 0), min(ys.max() + MARGIN, a.shape[0])
    im.crop((x0, y0, x1, y1)).save(dst)
    print(f"{dst}: {x1 - x0} x {y1 - y0}")
