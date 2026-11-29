"""Compose the application concept renders into README panels on a clean white background.

Usage:  python compose_apps.py [--img ../docs/img]

Inputs (cropped SOLIDWORKS renders, made by crop_images.py):
    app_hillholder_3d.png, app_hillholder_front.png, app_winch_3d.png, app_winch_front.png,
    app_ratchet_3d.png, app_ratchet_front.png
Outputs:
    app_overview.png          all three concepts side by side
    app_hillholder_panel.png  3D + front view on the ramp
    app_winch_panel.png       3D + front view
    app_ratchet_panel.png     3D + front view of the see-through head
"""
import argparse
from collections import deque
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
from PIL import Image

INK, MUTED = "#1a202c", "#4a5568"


def whiten(path: Path) -> np.ndarray:
    """Replace the SOLIDWORKS gradient background (and its soft shadows) with white.

    Flood-fills from the image border through pixels that change smoothly from their neighbour;
    the black silhouette edges SOLIDWORKS draws around every part stop the fill.
    """
    a = np.asarray(Image.open(path).convert("RGB")).astype(np.int16)
    h, w, _ = a.shape
    lum = a.mean(axis=2)
    sat = a.max(axis=2) - a.min(axis=2)
    bg = np.zeros((h, w), bool)
    q = deque()
    for x in range(w):
        q.append((0, x)); q.append((h - 1, x))
    for y in range(h):
        q.append((y, 0)); q.append((y, w - 1))
    for y, x in q:
        bg[y, x] = True
    while q:
        y, x = q.popleft()
        for ny, nx in ((y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1)):
            if 0 <= ny < h and 0 <= nx < w and not bg[ny, nx]:
                if abs(lum[ny, nx] - lum[y, x]) < 12 and sat[ny, nx] < 22 and lum[ny, nx] > 80:
                    bg[ny, nx] = True
                    q.append((ny, nx))
    out = a.astype(np.uint8).copy()
    out[bg] = 255
    return out


def panel(images, titles, out, layout="row", height=3.2, suptitle=None, wspace=0.06):
    aspects = [im.shape[1] / im.shape[0] for im in images]
    if layout == "row":
        fig_w = height * sum(aspects) * (1 + wspace) + 0.3 * (len(images) - 1)
        fig, axes = plt.subplots(1, len(images), figsize=(fig_w, height + (0.75 if suptitle else 0.45)),
                                 gridspec_kw=dict(width_ratios=aspects, wspace=wspace), dpi=170)
    else:   # column: stack wide images
        width = 7.0
        fig, axes = plt.subplots(len(images), 1, figsize=(width, sum(width / a for a in aspects) + 0.45 * len(images)),
                                 gridspec_kw=dict(height_ratios=[1 / a for a in aspects], hspace=0.18), dpi=170)
    axes = np.atleast_1d(axes)
    for ax, im, t in zip(axes, images, titles):
        ax.imshow(im)
        ax.set_axis_off()
        ax.set_title(t, fontsize=9.5, color=MUTED, pad=4)
    if suptitle:
        fig.suptitle(suptitle, fontsize=12, color=INK, fontweight="bold", y=0.99)
    fig.patch.set_facecolor("white")
    fig.savefig(out, bbox_inches="tight", pad_inches=0.12, facecolor="white")
    plt.close(fig)
    print("wrote", out)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--img", type=Path, default=Path(__file__).resolve().parent.parent / "docs" / "img")
    d = ap.parse_args().img
    im = {k: whiten(d / f"app_{k}.png") for k in
          ("hillholder_3d", "hillholder_front", "winch_3d", "winch_front", "ratchet_3d", "ratchet_front")}

    panel([im["hillholder_3d"], im["winch_3d"], im["ratchet_3d"]],
          ["Hill-holder caster", "Winch / hoist backstop", "Gearless ¼\" ratchet (scaled)"],
          d / "app_overview.png", height=3.0,
          suptitle="Where the clutch could go: concept models")
    panel([im["hillholder_3d"], im["hillholder_front"]],
          ["Caster with the clutch as its hub", "On a 6° ramp: free uphill, locks rolling back"],
          d / "app_hillholder_panel.png", height=3.0)
    panel([im["winch_3d"], im["winch_front"]],
          ["Rope drum on\nthe wheel OD", "Load pulls\ncounter-clockwise: held"],
          d / "app_winch_panel.png", height=4.2, wspace=0.35)
    panel([im["ratchet_3d"], im["ratchet_front"]],
          ["See-through head: hexagonal race and six Ø5 rollers", "Plan view: rollers wedge between flats and bore"],
          d / "app_ratchet_panel.png", layout="column")


if __name__ == "__main__":
    main()
