# Lock-load hand calculation: roller-clutch freewheel

Design torque **T = 20 N·m**, which is 400 N at the 50 mm wheel radius. 6 rollers, Ø6 × 20 mm. Wedge angle α = 7° (3.5° at each contact).
Steel: E = 205–210 GPa, ν = 0.29, so E* = E / (2(1−ν²)) ≈ 115 GPa.

| Quantity | Formula | Value |
|---|---|---|
| Tangential force per roller at the race | T / (6 · 25 mm) | 133 N |
| Normal force per roller | F_t / tan(α/2) | **2,180 N** (109 N/mm) |
| Effective radius at the flat | R = r_roller | 3.00 mm |
| Effective radius at the bore | 1/(1/3 − 1/25) | 3.41 mm |
| Hertz peak contact pressure at the flat | √(N·E* / (π·L·R)) | **1,155 MPa** |
| Hertz peak contact pressure at the bore | same, R = 3.41 | 1,083 MPa |
| Contact half-width at the flat | √(4·N·R / (π·L·E*)) | 0.060 mm |
| Peak subsurface von Mises | 0.557 p₀ at depth 0.79 b | 645 MPa at 0.047 mm |
| Roller compression (both contacts) | line-contact approach | ≈ 3 µm |
| Wheel rotation to take up that compression (contact only) | δ / tan α, doubled for rolling, divided by R_race | ≈ 2 × 10⁻³ rad (0.1°) |

## Torque capacity (static, from contact stress)
Peak contact pressure p₀ scales with √T, so T scales with p².

| Material for the races | Allowable p₀ | Torque at that limit |
|---|---|---|
| AISI 4340 normalized (Sy ≈ 710 MPa): first subsurface yield at p₀ = Sy / 0.557 | 1,275 MPa | ≈ 24 N·m |
| Through-hardened or case-hardened races, ≥ 58 HRC (ISO 76 static line-contact limit) | 4,000 MPa | ≈ 240 N·m |

**Takeaway:** soft (normalized) races barely carry 20 N·m: the safety factor is about 1.2 on torque. Harden the wheel bore and the hub flats to get about 10× the capacity.
