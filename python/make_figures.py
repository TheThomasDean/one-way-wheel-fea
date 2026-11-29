"""Hand-calc figures for the README: wedge geometry of one Rev B roller pocket, and contact
pressure vs torque for Rev A and Rev B against the yield, fatigue and static limits.

Usage:  python make_figures.py [--out ../docs/img]
"""
import argparse
import math
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import Circle, FancyArrowPatch, Polygon

from handcalc import P_FATIGUE_HARD, P_STATIC_HARD, P_YIELD_NORMALIZED, REV_A, REV_B

BLUE, ORANGE, GREY, RED, GREEN = "#2b6cb0", "#dd6b20", "#4a5568", "#c53030", "#2f855a"


def wedge_figure(path: Path, dz=REV_B):
    R, r, a = dz.R, dz.r, math.radians(dz.alpha)
    res = dz.calc()
    d, s, s_wall = res["d"], res["s"], res["s_wall"]
    fig, ax = plt.subplots(figsize=(7.2, 4.6), dpi=160)

    th = [math.radians(t) for t in range(40, 141)]
    bx, by = [R * math.cos(t) for t in th], [R * math.sin(t) for t in th]
    ox, oy = [(R + 4) * math.cos(t) for t in reversed(th)], [(R + 4) * math.sin(t) for t in reversed(th)]
    ax.add_patch(Polygon(list(zip(bx + ox, by + oy)), closed=True, fc="#e2e8f0", ec="none"))
    ax.plot(bx, by, color=GREY, lw=1.5)
    ax.text(-0.35 * R, R + 1.6, "Wheel (outer race)", color=GREY, fontsize=9)

    xe = math.sqrt(dz.R_land ** 2 - d ** 2)
    wall_top = math.sqrt(dz.R_land ** 2 - s_wall ** 2)
    land_r = [(dz.R_land * math.cos(math.radians(t)), dz.R_land * math.sin(math.radians(t)))
              for t in range(int(math.degrees(math.atan2(d, xe))), 46, -1)]
    land_l = [(dz.R_land * math.cos(math.radians(t)), dz.R_land * math.sin(math.radians(t)))
              for t in range(135, int(math.degrees(math.atan2(wall_top, s_wall))) - 1, -1)]
    poly = [(s_wall, wall_top), (s_wall, d), (xe, d)] + land_r + [(0.75 * R, d - 5), (-0.75 * R, d - 5)] + land_l
    ax.add_patch(Polygon(poly, closed=True, fc="#cbd5e0", ec=GREY, lw=1.2))
    ax.text(-0.6 * R, d - 3.5, "Hub (fixed)", color=GREY, fontsize=9)

    ax.add_patch(Circle((s, d + r), r, fc="#bee3f8", ec=BLUE, lw=1.5))
    ax.plot([s], [d + r], "+", color=BLUE)
    span = s - r - s_wall
    for i in range(6):
        x0 = s_wall + i * span / 6
        ax.plot([x0, x0 + span / 12, x0 + span / 6], [d + 0.7 * r, d + 1.3 * r, d + 0.7 * r], color=ORANGE, lw=1)
    ax.text(s_wall + 0.2, d + 1.6 * r, "spring", color=ORANGE, fontsize=8)

    c1 = (s, d)
    ang = math.atan2(d + r, s)
    c2 = (R * math.cos(ang), R * math.sin(ang))
    ax.plot(*zip(c1, c2), color=RED, lw=1.2, ls="--")
    for c in (c1, c2):
        ax.plot(*c, "o", color=RED, ms=4)
    ax.annotate("contact force line\n(roller = two-force member)", xy=((c1[0] + c2[0]) / 2 + 0.1, (c1[1] + c2[1]) / 2),
                xytext=(s + r + 2.5, d + 1.6 * r), fontsize=8, color=RED, arrowprops=dict(arrowstyle="-", color=RED, lw=0.8))
    ax.text(s + r + 2.5, d + 0.4, f"α = {dz.alpha:.0f}° wedge", fontsize=9)

    ax.add_patch(FancyArrowPatch((0.35 * R, R + 2.9), (-0.1 * R, R + 3.6), connectionstyle="arc3,rad=0.08",
                                 arrowstyle="-|>", mutation_scale=12, color=BLUE, lw=1.4))
    ax.text(-0.1 * R, R + 4.4, "wheel turns CCW → rollers wedge → lock", fontsize=8.5, color=BLUE)

    ax.set_xlim(-0.65 * R, 0.65 * R)
    ax.set_ylim(d - 5.5, R + 6)
    ax.set_aspect("equal")
    ax.axis("off")
    ax.set_title(f"{dz.name} roller pocket at lock (Ø{2 * R:.0f} bore, Ø{2 * r:.0f} roller, ramp at d = {d:.3f} mm)", fontsize=9.5)
    fig.tight_layout()
    fig.savefig(path)
    plt.close(fig)


def capacity_figure(path: Path):
    T = [0.5 * i for i in range(1, 1001)]
    fig, ax = plt.subplots(figsize=(6.6, 4.2), dpi=160)
    for dz, col, ls in ((REV_A, GREY, "--"), (REV_B, BLUE, "-")):
        p20 = dz.calc()["p_flat"]
        ax.plot(T, [p20 * math.sqrt(t / 20) for t in T], color=col, ls=ls, lw=2,
                label=f"{dz.name}: Ø{2 * dz.R:.0f} bore, Ø{2 * dz.r:.0f} rollers")
    for p, lab, col in ((P_YIELD_NORMALIZED, "Normalized 4340: first subsurface yield", ORANGE),
                        (P_FATIGUE_HARD, "Hardened: contact fatigue limit (unlimited life)", GREEN),
                        (P_STATIC_HARD, "Hardened: static limit (ISO 76)", RED)):
        ax.axhline(p, color=col, lw=1, ls=":")
        ax.text(1.1, p + 60, f"{lab} ({p:,.0f} MPa)", color=col, fontsize=7.5)
        for dz, mk in ((REV_A, "o"), (REV_B, "s")):
            tl = 20 * (p / dz.calc()["p_flat"]) ** 2
            if tl < 500:
                ax.plot([tl], [p], mk, color=col, ms=5)
                ax.annotate(f"{tl:.0f}", (tl, p), xytext=(4, 4 if mk == "o" else -12), textcoords="offset points",
                            color=col, fontsize=7.5, fontweight="bold")
    ax.axvline(20, color=GREY, lw=0.8, ls=":")
    ax.text(21, 250, "20 N·m", fontsize=8, color=GREY)
    ax.set_xscale("log")
    ax.set_xlim(1, 800)
    ax.set_ylim(0, 4600)
    ax.set_xlabel("Torque on the wheel (N·m, log scale)")
    ax.set_ylabel("Peak contact pressure p₀ (MPa)")
    ax.set_title("Torque capacity: Rev B carries ~60% more at every limit", fontsize=10)
    ax.grid(alpha=0.3, which="both")
    ax.legend(fontsize=8, loc="upper left", bbox_to_anchor=(0, 0.66))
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
