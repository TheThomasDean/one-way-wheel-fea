# Locked-state FEA summary

**Model.** 1 mm plane-strain slice of hub and wheel. The roller forces at lock (from the two-force member) are applied on 2b-wide contact strips.
- **Fixtures:** the hub is fixed on the D-bore, and the wheel OD is held from turning.
- **Analysis:** linear static, quadratic tets.
- **Material in the model:** AISI 4340 (only E and ν matter for a linear run).

**Files.**
- Logs: [`revA_locked_20Nm_log.txt`](revA_locked_20Nm_log.txt), [`revB_locked_20Nm_log.txt`](revB_locked_20Nm_log.txt).
- Nodal results: the matching `*_nodes.csv`. `python/plot_fea.py` draws the plots from them.

## Results at 20 N·m

| Quantity | Rev A FEA | **Rev B FEA** | Rev B hand calc |
|---|---|---|---|
| Roller force on the slice (normal / tangential) | 109.0 / 6.67 N | 90.8 / 5.56 N | 1,817 / 111 N over 20 mm |
| Torque reaction, wheel OD / hub bore | +20 / −20 N·m | +20 / −20 N·m | 20 N·m |
| Peak von Mises at the contacts (hub / wheel) | 640 / 659 MPa | **505 / 508 MPa** | 507 MPa |
| Peak compressive principal at the contacts (hub / wheel) | −1,178 / −1,152 MPa | **−897 / −891 MPa** | p₀ = 910 / 847 MPa |
| Bulk peak von Mises, > 1 mm from contacts (hub / wheel) | 65 / 70 MPa | **53 / 58 MPa** | — |
| Race opening per roller (wheel + hub) | 2.52 + 1.68 = 4.20 µm | **2.32 + 1.46 = 3.78 µm** | — |
| Roller compression (hand calc) | 2.9 µm | 2.5 µm | — |
| Lock angle 2δ / (R_race · tan α) | 0.0046 rad = 0.27° | **0.0034 rad = 0.20°** | — |
| Lock stiffness | 4.3 kN·m/rad | **5.8 kN·m/rad** | — |

## Mesh study (2 mm global, strip element size varied)

| Rev | Strip mesh | Nodes | Solve | Peak vM hub / wheel | Race opening |
|---|---|---|---|---|---|
| A | 0.08 mm | 35,241 | 3 s | 656 / 699 MPa | 4.142 µm |
| A | **0.04 mm** | **67,903** | **5 s** | **640 / 659 MPa** | **4.200 µm** |
| A | 0.02 mm | 134,992 | 10 s | 660 / 692 MPa | 4.217 µm |
| B | 0.08 mm | 35,706 | 3 s | 515 / 525 MPa | 3.729 µm |
| B | **0.04 mm** | **67,463** | **5 s** | **505 / 508 MPa** | **3.778 µm** |
| B | 0.02 mm | 132,121 | 10 s | 524 / 526 MPa | 3.788 µm |

The race opening changes 0.3–0.4% from 0.04 to 0.02 mm. The contact peaks move ±4% because they sit at the edge of a uniform strip load.
