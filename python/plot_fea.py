"""Contour plots of the locked-state FEA from the nodal CSV written by FwFea.ExportCsv.

Usage:  python plot_fea.py ../results/fea/revB_locked_20Nm_nodes.csv --rev B [--out ../docs/img]

Plots the front face of the 1 mm slice (one node layer), triangulated per part, with pockets masked.
Output files are prefixed with the revision, e.g. revB_fea_vm_overall.png.
"""
import argparse
import csv
import math
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
import matplotlib.tri as mtri
import numpy as np

REVS = {  # bore radius, roller radius, spring-wall position, hub land radius (mm)
    "A": dict(R_RACE=25.0, R_ROLL=3.0, S_WALL=-4.7, R_LAND=24.9),
    "B": dict(R_RACE=30.0, R_ROLL=4.0, S_WALL=-5.231, R_LAND=29.9),
}
ALPHA, R_WHEEL = 7.0, 50.0
A = math.radians(ALPHA)
PHIS = [math.radians(90 + 60 * k) for k in range(6)]
R_RACE = R_ROLL = S_WALL = R_LAND = D_FLAT = S_LOCK = 0.0


def set_rev(rev):
    global R_RACE, R_ROLL, S_WALL, R_LAND, D_FLAT, S_LOCK
    g = REVS[rev]
    R_RACE, R_ROLL, S_WALL, R_LAND = g["R_RACE"], g["R_ROLL"], g["S_WALL"], g["R_LAND"]
    D_FLAT = (R_RACE - R_ROLL) * math.cos(A) - R_ROLL
    S_LOCK = (R_RACE - R_ROLL) * math.sin(A)


def load(path):
    with open(path, newline="") as fh:
        rows = list(csv.DictReader(fh))
    cols = {k: np.array([float(r[k]) for r in rows]) for k in rows[0] if k != "node"}
    return cols


def in_pocket(x, y):
    """True where a point lies in one of the hub's roller pockets (empty space)."""
    out = np.zeros_like(x, dtype=bool)
    for phi in PHIS:
        n = x * math.cos(phi) + y * math.sin(phi)
        t = -x * math.sin(phi) + y * math.cos(phi)
        out |= (n > D_FLAT) & (t > S_WALL)
    return out


def part_tri(c, hub):
    r = np.hypot(c["x_mm"], c["y_mm"])
    sel = r < R_LAND + 0.05 if hub else r > R_RACE - 0.05
    z = c["z_mm"][sel]
    face = sel.copy()
    face[sel] = np.abs(z - z.min()) < 1e-3          # one node layer: the slice's front face
    x, y = c["x_mm"][face], c["y_mm"][face]
    tri = mtri.Triangulation(x, y)
    cx, cy = x[tri.triangles].mean(axis=1), y[tri.triangles].mean(axis=1)
    cr = np.hypot(cx, cy)
    if hub:
        mask = ((cr < 6.0) & (cy > -5.0)) | in_pocket(cx, cy) | (cr > R_LAND)   # D-bore hole: circle above the flat
    else:
        mask = cr < R_RACE
    tri.set_mask(mask)
    return tri, face


def contour(ax, c, field, vmax, cmap, levels=24):
    for hub in (True, False):
        tri, face = part_tri(c, hub)
        v = np.clip(c[field][face], 0, vmax)
        cs = ax.tricontourf(tri, v, levels=np.linspace(0, vmax, levels + 1), cmap=cmap, extend="max")
    ax.set_aspect("equal")
    ax.axis("off")
    return cs


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("csv", type=Path)
    ap.add_argument("--rev", choices=sorted(REVS), default="B")
    ap.add_argument("--out", type=Path, default=Path(__file__).resolve().parent.parent / "docs" / "img")
    a = ap.parse_args()
    a.out.mkdir(parents=True, exist_ok=True)
    set_rev(a.rev)
    pre = f"rev{a.rev}_"
    c = load(a.csv)
    c["u_um"] = np.hypot(c["ux_um"], c["uy_um"])

    # 1) von Mises, whole slice, scale capped to show the bulk ring and hub stress
    fig, ax = plt.subplots(figsize=(6.4, 5.6), dpi=160)
    cs = contour(ax, c, "vm_MPa", 100, "turbo", levels=20)
    cb = fig.colorbar(cs, ax=ax, shrink=0.8, ticks=range(0, 101, 20))
    cb.set_label(f"von Mises (MPa), capped at 100 (contact peaks ≈ {c['vm_MPa'].max():.0f})")
    ax.set_title(f"Rev {a.rev}, locked at 20 N·m: von Mises, whole slice", fontsize=10)
    fig.tight_layout()
    fig.savefig(a.out / (pre + "fea_vm_overall.png"))
    plt.close(fig)

    # 2) von Mises, zoom on the top roller pocket, full range
    phi = PHIS[0]
    px = D_FLAT * math.cos(phi) - S_LOCK * math.sin(phi)
    py = D_FLAT * math.sin(phi) + S_LOCK * math.cos(phi)
    fig, ax = plt.subplots(figsize=(6.4, 5.0), dpi=160)
    cs = contour(ax, c, "vm_MPa", 700, "turbo", levels=28)
    ax.set_xlim(px - 1.5 * R_ROLL, px + 1.5 * R_ROLL)
    ax.set_ylim(py - 2.0, py + 2 * R_ROLL + 1.5)
    ax.add_patch(plt.Circle((px, py + R_ROLL), R_ROLL, fill=False, ls="--", lw=0.8, color="0.3"))
    ax.text(px, py + R_ROLL, "roller\n(load applied\nas strip forces)", ha="center", va="center", fontsize=7, color="0.3")
    cb = fig.colorbar(cs, ax=ax, shrink=0.85, ticks=range(0, 701, 100))
    cb.set_label("von Mises (MPa)")
    ax.set_title(f"Rev {a.rev}, locked at 20 N·m: roller 1 contacts (same scale for both revisions)", fontsize=9)
    fig.tight_layout()
    fig.savefig(a.out / (pre + "fea_vm_contact_zoom.png"))
    plt.close(fig)

    # 3) displacement magnitude
    fig, ax = plt.subplots(figsize=(6.4, 5.6), dpi=160)
    umax = float(np.ceil(c["u_um"].max() * 10) / 10)
    cs = contour(ax, c, "u_um", umax, "viridis")
    cb = fig.colorbar(cs, ax=ax, shrink=0.8)
    cb.set_label("In-plane displacement (µm)")
    ax.set_title(f"Rev {a.rev}, locked at 20 N·m: displacement (hub bore fixed, wheel OD held)", fontsize=9.5)
    fig.tight_layout()
    fig.savefig(a.out / (pre + "fea_displacement.png"))
    plt.close(fig)
    print("wrote", pre + "fea_*.png to", a.out)


if __name__ == "__main__":
    main()
