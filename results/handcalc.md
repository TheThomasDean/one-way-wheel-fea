# Lock-load hand calculation: roller-clutch freewheel

All numbers come from [`python/handcalc.py`](../python/handcalc.py), which runs any set of design parameters.
- **Design torque:** T = 20 N·m on the wheel.
- **Wedge angle:** α = 7°, so 3.5° at each contact.
- **Steel:** E = 210 GPa, ν = 0.29, so E* = E / (2(1 − ν²)) = 115 GPa.

| Quantity | Formula | Rev A (Ø50 bore, 6 × Ø6) | **Rev B (Ø60 bore, 6 × Ø8)** |
|---|---|---|---|
| Tangential force per roller at the race | T / (n · R_race) | 133 N | **111 N** |
| Normal force per roller | F_t / tan(α/2) | 2,180 N (109 N/mm) | **1,817 N (91 N/mm)** |
| Peak Hertz pressure, roller on flat | √(q·E* / (π·r)) | 1,151 MPa | **910 MPa** |
| Peak Hertz pressure, roller on bore | same, 1/R = 1/r − 1/R_race | 1,080 MPa | **847 MPa** |
| Contact half-width b | √(4·q·r / (π·E*)) | 0.060 mm | **0.064 mm** |
| Peak subsurface von Mises | 0.557 p₀ at 0.79 b depth | 641 MPa | **507 MPa** |
| Roller compression (Johnson, two line loads) | 2q(1−ν²)/(πE) · (2 ln(4r/b) − 1) | 2.9 µm | **2.5 µm** |
| Self-locking requirement | μ > tan(α/2) | 0.061 | 0.061 |
| Radial play at the free end | (R_race − r) − (d + r) | 0.16 mm | 0.19 mm |
| Hub land width between pockets | 60° − pocket span | 8.2° | 6.8° |

## Torque limits (p₀ scales with √T, so T scales with p²)

| Limit | Allowable p₀ | Rev A | **Rev B** |
|---|---|---|---|
| Normalized 4340 races, first subsurface yield (Sy / 0.557) | 1,275 MPa | 24 N·m | **39 N·m** |
| Hardened races, contact fatigue limit (unlimited life) | 1,500 MPa | 34 N·m | **54 N·m** |
| Hardened races, static limit (ISO 76) | 4,000 MPa | 241 N·m | **386 N·m** |

## Candidate changes considered for Rev B

| Change from Rev A | p₀ at 20 N·m | Fits? |
|---|---|---|
| Ø8 rollers in the Ø50 bore | 997 MPa | **No.** The pockets overlap (land −1°) |
| 8 rollers | 997 MPa | **No.** The pockets overlap (land −7°) |
| 8° wedge | 1,077 MPa | Yes, but tan 4° = 0.070 leaves almost no margin to μ ≈ 0.08 |
| Ø60 bore | 1,051 MPa | Yes |
| **Ø60 bore + Ø8 rollers (Rev B)** | **910 MPa** | **Yes** (6.8° lands, 0.19 mm play) |
