"""Hand-calc figures for the README: wedge geometry of one roller pocket, and contact pressure vs torque.

Usage:  python make_figures.py [--out ../docs/img]
"""
import argparse
import math
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import Arc, Circle, FancyArrowPatch, Polygon

# design parameters (mm, deg) - same as solidworks/build_freewheel.ps1
R_RACE, R_ROLL, ALPHA, S_WALL, R_LAND = 25.0, 3.0, 7.0, -4.7, 24.9
P0_20NM = 1155.0          # peak Hertz pressure at 20 N.m, roller on flat (MPa), from results/handcalc.md
BLUE, ORANGE, GREY, RED = "#2b6cb0", "#dd6b20", "#4a5568", "#c53030"


def wedge_figure(path: Path):
    a = math.radians(ALPHA)
    d = (R_RACE - R_ROLL) * math.cos(a) - R_ROLL       # ramp flat height
    s = (R_RACE - R_ROLL) * math.sin(a)                # roller centre along ramp at lock
    fig, ax = plt.subplots(figsize=(7.2, 4.6), dpi=160)

    # wheel bore (outer race) arc and ring shading
    th = [math.radians(t) for t in range(40, 141)]
    bx = [R_RACE * math.cos(t) for t in th]
    by = [R_RACE * math.sin(t) for t in th]
    ox = [29 * math.cos(t) for t in reversed(th)]
    oy = [29 * math.sin(t) for t in reversed(th)]
    ax.add_patch(Polygon(list(zip(bx + ox, by + oy)), closed=True, fc="#e2e8f0", ec="none"))
    ax.plot(bx, by, color=GREY, lw=1.5)
    ax.text(-8.5, 26.6, "Wheel (outer race)", color=GREY, fontsize=9)

    # hub: ramp flat at y = d (local frame: pocket at the top, x along ramp)
    xe = math.sqrt(R_LAND ** 2 - d ** 2)
    hub = [(S_WALL, d), (xe, d)]
    hub += [(R_LAND * math.cos(t), R_LAND * math.sin(t))
            for t in [math.atan2(d, xe) + i * 0.01 for i in range(0)]]
    land_r = [(R_LAND * math.cos(math.radians(t)), R_LAND * math.sin(math.radians(t))) for t in range(int(math.degrees(math.atan2(d, xe))), 46, -1)]
    wall_top = math.sqrt(R_LAND ** 2 - S_WALL ** 2)
    land_l = [(R_LAND * math.cos(math.radians(t)), R_LAND * math.sin(math.radians(t))) for t in range(135, int(math.degrees(math.atan2(wall_top, S_WALL))) - 1, -1)]
    poly = [(S_WALL, wall_top)] + land_l[::-1][:0] + [(S_WALL, d), (xe, d)] + land_r + [(18, 14), (-18, 14)] + land_l + [(S_WALL, wall_top)]
    ax.add_patch(Polygon(poly, closed=True, fc="#cbd5e0", ec=GREY, lw=1.2))
    ax.text(-15, 15.5, "Hub (fixed)", color=GREY, fontsize=9)

    # roller and spring
    ax.add_patch(Circle((s, d + R_ROLL), R_ROLL, fc="#bee3f8", ec=BLUE, lw=1.5))
    ax.plot([s], [d + R_ROLL], "+", color=BLUE)
    for i in range(6):
        x0 = S_WALL + i * (s - R_ROLL - S_WALL) / 6
        x1 = x0 + (s - R_ROLL - S_WALL) / 12
        ax.plot([x0, x1, x0 + (s - R_ROLL - S_WALL) / 6], [d + 2.2, d + 3.8, d + 2.2], color=ORANGE, lw=1)
    ax.text(S_WALL + 0.2, d + 4.6, "spring", color=ORANGE, fontsize=8)

    # contact points and the two-force line
    c1 = (s, d)                                         # on the flat
    ang = math.atan2(d + R_ROLL, s)                     # radial line through roller centre
    c2 = (R_RACE * math.cos(ang), R_RACE * math.sin(ang))
    ax.plot(*zip(c1, c2), color=RED, lw=1.2, ls="--")
    for c in (c1, c2):
        ax.plot(*c, "o", color=RED, ms=4)
    ax.annotate("contact force line\n(roller = two-force member)", xy=((c1[0] + c2[0]) / 2 + 0.1, (c1[1] + c2[1]) / 2),
                xytext=(6.5, 21.2), fontsize=8, color=RED, arrowprops=dict(arrowstyle="-", color=RED, lw=0.8))

    # wedge angle annotation: tangent to bore at c2 vs flat
    tx, ty = -math.sin(ang), math.cos(ang)
    ax.plot([c2[0] + 5 * tx * -1, c2[0]], [c2[1] + 5 * ty * -1, c2[1]], color=GREY, lw=0.8, ls=":")
    ax.text(7.2, 19.2, f"α = {ALPHA:.0f}° wedge", fontsize=9)

    # lock direction arrow on the wheel
    ax.add_patch(FancyArrowPatch((9, 27.9), (-3, 28.6), connectionstyle="arc3,rad=0.08",
                                 arrowstyle="-|>", mutation_scale=12, color=BLUE, lw=1.4))
    ax.text(-2.5, 29.4, "wheel turns CCW → rollers wedge → lock", fontsize=8.5, color=BLUE)

    ax.set_xlim(-16, 16)
    ax.set_ylim(13.5, 31)
    ax.set_aspect("equal")
    ax.axis("off")
    ax.set_title(f"One roller pocket at lock (R = {R_RACE:.0f} mm bore, Ø{2 * R_ROLL:.0f} mm roller, ramp at d = {d:.3f} mm)", fontsize=9.5)
    fig.tight_layout()
    fig.savefig(path)
    plt.close(fig)


def capacity_figure(path: Path):
    T = [0.5 * i for i in range(1, 601)]                 # 0.5 .. 300 N.m
    p0 = [P0_20NM * math.sqrt(t / 20.0) for t in T]
    fig, ax = plt.subplots(figsize=(6.4, 4.0), dpi=160)
    ax.plot(T, p0, color=BLUE, lw=2, label="Peak Hertz pressure, roller on ramp flat")
    for p, lab, col in ((1275, "4340 normalized: first subsurface yield (1,275 MPa)", ORANGE),
                        (4000, "Hardened ≥ 58 HRC: ISO 76 static limit (4,000 MPa)", RED)):
        tl = 20.0 * (p / P0_20NM) ** 2
        ax.axhline(p, color=col, lw=1, ls="--")
        ax.plot([tl], [p], "o", color=col)
        ax.annotate(f"{tl:.0f} N·m", (tl, p), xytext=(6, -14), textcoords="offset points", color=col, fontsize=9)
        ax.text(3, p + 70, lab, color=col, fontsize=8)
    ax.axvline(20, color=GREY, lw=0.8, ls=":")
    ax.text(21, 300, "design torque\n20 N·m", fontsize=8, color=GREY)
    ax.set_xscale("log")
    ax.set_xlim(1, 300)
    ax.set_ylim(0, 4600)
    ax.set_xlabel("Torque on the wheel (N·m, log scale)")
    ax.set_ylabel("Peak contact pressure p₀ (MPa)")
    ax.set_title("Torque capacity: contact pressure grows with √T", fontsize=10)
    ax.grid(alpha=0.3, which="both")
    ax.legend(fontsize=8, loc="upper left", bbox_to_anchor=(0, 0.72))
    fig.tight_layout()
    fig.savefig(path)
    plt.close(fig)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", type=Path, default=Path(__file__).resolve().parent.parent / "docs" / "img")
    out = ap.parse_args().out
    out.mkdir(parents=True, exist_ok=True)
    wedge_figure(out / "wedge_geometry.png")
    capacity_figure(out / "torque_capacity.png")
    print("wrote", out / "wedge_geometry.png", "and", out / "torque_capacity.png")
