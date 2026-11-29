"""Lock-load hand calculation for the roller-clutch freewheel, for any set of design parameters.

Usage:  python handcalc.py            # prints Rev A vs Rev B and a few candidate variants
Two-force roller at lock -> normal force; Hertz line contact -> pressure, half-width, subsurface stress.
"""
import math
from dataclasses import dataclass

E, NU = 210e3, 0.29                     # steel (MPa)
E_STAR = E / (2 * (1 - NU ** 2))        # plane-strain contact modulus, both bodies steel
P_YIELD_NORMALIZED = 710 / 0.557        # first subsurface yield, 4340 normalized (MPa)
P_FATIGUE_HARD = 1500.0                 # hardened bearing-steel contact fatigue limit (ISO 281 reference, MPa)
P_STATIC_HARD = 4000.0                  # hardened line-contact static limit (ISO 76, MPa)


@dataclass
class Design:
    name: str
    R: float          # wheel bore radius (mm)
    r: float          # roller radius (mm)
    L: float          # roller contact length (mm)
    n: int            # number of rollers
    alpha: float      # wedge angle (deg)
    R_land: float     # hub land radius (mm)
    spring_gap: float = 4.4   # roller-to-wall space for the spring (mm)

    def calc(self, T=20.0):
        a = math.radians(self.alpha)
        d = (self.R - self.r) * math.cos(a) - self.r
        s = (self.R - self.r) * math.sin(a)
        s_wall = s - self.r - self.spring_gap
        s_min = s_wall + self.r                                          # roller pushed against the wall
        # largest radial play the roller can reach: at the deepest point of the ramp (s = 0) if the wall allows it
        free_gap = (self.R - self.r) - math.hypot(d + self.r, max(s_min, 0.0))
        se = math.sqrt(self.R_land ** 2 - d ** 2)                        # ramp runs out at the land circle
        wall_top = math.sqrt(self.R_land ** 2 - s_wall ** 2)
        pocket_span = math.degrees(math.atan2(se, d) - math.atan2(s_wall, wall_top))
        land = 360 / self.n - pocket_span
        Ft = T * 1000 / (self.n * self.R)
        N = Ft / math.tan(a / 2)
        q = N / self.L
        R_bore = 1 / (1 / self.r - 1 / self.R)
        p_flat = math.sqrt(q * E_STAR / (math.pi * self.r))
        p_bore = math.sqrt(q * E_STAR / (math.pi * R_bore))
        b = math.sqrt(4 * q * self.r / (math.pi * E_STAR))
        delta_roller = 2 * q * (1 - NU ** 2) / (math.pi * E) * (2 * math.log(4 * self.r / b) - 1) * 1000   # um
        T_at = lambda p: T * (p / p_flat) ** 2
        return dict(d=d, s=s, s_wall=s_wall, free_gap=free_gap, land_deg=land, Ft=Ft, N=N, q=q,
                    p_flat=p_flat, p_bore=p_bore, b=b, vm_sub=0.557 * p_flat, delta_roller=delta_roller,
                    slip_ratio=math.tan(a / 2), T_yield_norm=T_at(P_YIELD_NORMALIZED),
                    T_fatigue=T_at(P_FATIGUE_HARD), T_static_hard=T_at(P_STATIC_HARD))


REV_A = Design("Rev A", R=25, r=3, L=20, n=6, alpha=7, R_land=24.9)
REV_B = Design("Rev B", R=30, r=4, L=20, n=6, alpha=7, R_land=29.9)

if __name__ == "__main__":
    cands = [REV_A,
             Design("A + Ø8 rollers", 25, 4, 20, 6, 7, 24.9),
             Design("A + Ø60 bore", 30, 3, 20, 6, 7, 29.9),
             Design("A + 8° wedge", 25, 3, 20, 6, 8, 24.9),
             Design("A + 8 rollers", 25, 3, 20, 8, 7, 24.9),
             REV_B]
    keys = ["d", "s", "s_wall", "free_gap", "land_deg", "N", "q", "p_flat", "p_bore", "b", "vm_sub",
            "delta_roller", "slip_ratio", "T_yield_norm", "T_fatigue", "T_static_hard"]
    print(f"{'':16}" + "".join(f"{c.name:>16}" for c in cands))
    res = [c.calc() for c in cands]
    for k in keys:
        print(f"{k:16}" + "".join(f"{r[k]:16.4g}" for r in res))
