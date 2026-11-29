"""Turn FwFea.Analyze() logs into the repo's torque-vs-rotation plot and a results CSV.

Usage:
    python plot_results.py <lock_log.txt> [<free_log.txt>] --rot <final rotation rad> --out <dir>

Each log is the text printed by run_fea.ps1 -Step run/analyze. The lines
"step, wheel_torque_Nm, hub_torque_Nm, full_length_torque_Nm" are parsed; step k of n
corresponds to rotation k/n * final rotation (linear ramp of the prescribed OD rotation).
"""
import argparse
import csv
import math
import re
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt

ROW = re.compile(r"^\s*(\d+),\s*([-\d.Ee+]+),\s*([-\d.Ee+]+),\s*([-\d.Ee+]+)\s*$")
HAND_T, HAND_ANGLE_DEG = 20.0, 0.10   # hand-calc design point (N.m, deg)


def read_steps(path: Path):
    rows = [tuple(float(g) for g in m.groups()) for line in path.read_text(errors="ignore").splitlines()
            if (m := ROW.match(line))]
    return rows


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("logs", nargs="+", type=Path)
    ap.add_argument("--rot", type=float, nargs="+", required=True, help="final OD rotation (rad) for each log")
    ap.add_argument("--labels", nargs="+", default=None)
    ap.add_argument("--out", type=Path, default=Path("."))
    a = ap.parse_args()
    a.out.mkdir(parents=True, exist_ok=True)
    labels = a.labels or [p.stem for p in a.logs]

    fig, ax = plt.subplots(figsize=(6.4, 4.2), dpi=150)
    with open(a.out / "torque_vs_rotation.csv", "w", newline="") as fh:
        w = csv.writer(fh)
        w.writerow(["case", "step", "rotation_deg", "slice_torque_Nm", "full_length_torque_Nm"])
        for log, rot, lab in zip(a.logs, a.rot, labels):
            rows = read_steps(log)
            n = len(rows)
            xs, ys = [0.0], [0.0]
            for step, tw, th, tf in rows:
                ang = math.degrees(rot * step / n)
                w.writerow([lab, int(step), f"{ang:.5f}", f"{tw:.4f}", f"{tf:.3f}"])
                xs.append(ang)
                ys.append(abs(tf) * (1 if rot > 0 else -1))
            ax.plot(xs, ys, marker="o", ms=3, label=lab)
    ax.axhline(0, color="0.6", lw=0.8)
    ax.axvline(0, color="0.6", lw=0.8)
    ax.plot([HAND_ANGLE_DEG], [HAND_T], "k*", ms=10, label="Hand calc design point (20 N·m @ ~0.1°)")
    ax.set_xlabel("Wheel rotation relative to hub (deg)  [+ = locking direction]")
    ax.set_ylabel("Torque carried, full 20 mm rollers (N·m)")
    ax.set_title("Freewheel lock FEA: torque vs rotation")
    ax.grid(alpha=0.3)
    ax.legend(fontsize=8)
    fig.tight_layout()
    fig.savefig(a.out / "torque_vs_rotation.png")
    print("wrote", a.out / "torque_vs_rotation.png")


if __name__ == "__main__":
    main()
