# Locked-state FEA summary (study `Final20`)

1 mm plane-strain slice of hub and wheel. The roller forces at lock (two-force member: 2,180 N normal and 133 N tangential per roller at 20 N·m, scaled to the slice) are applied on 0.12 mm (2b) strips. The hub is fixed on the D-bore, and the wheel OD is held from turning. AISI 4340 normalized, linear static, quadratic tets.

Full log: [`locked_20Nm_log.txt`](locked_20Nm_log.txt). Nodal results: [`locked_20Nm_nodes.csv`](locked_20Nm_nodes.csv) (front-face plots: `python/plot_fea.py`).

## Results at 20 N·m

| Quantity | FEA | Hand calc |
|---|---|---|
| Torque reaction, wheel OD / hub bore | +20.0 / −20.0 N·m (balanced) | 20 N·m |
| Peak von Mises at the contacts | 640 MPa (hub), 659 MPa (wheel) | 645 MPa (Hertz, subsurface) |
| Peak compressive principal at the contacts | −1,178 MPa (hub), −1,152 MPa (wheel) | p₀ = 1,155 / 1,083 MPa |
| Bulk peak von Mises (> 1 mm from contacts) | 65 MPa (hub), 70 MPa (wheel) | — |
| Race opening per roller (wheel bore + hub flat) | 2.52 + 1.68 = 4.20 µm | not in hand calc |
| Roller compression | — | 2.9 µm (Johnson, cylinder between two line loads) |
| Wheel rotation to lock | **0.0046 rad = 0.27°** (races + roller) | 0.002 rad = 0.1° (roller only) |

Lock angle θ = 2·δ / (R_race · tan α), δ = 4.2 + 2.9 = 7.1 µm.

## Mesh study (element size on the 0.12 mm contact strips, 2 mm global)

| Strip mesh | Nodes | Solve | Peak vM hub / wheel | Peak P3 hub / wheel | Race opening |
|---|---|---|---|---|---|
| 0.08 mm | 35,241 | 3 s | 656 / 699 MPa | −1,224 / −1,218 MPa | 4.142 µm |
| **0.04 mm** (used) | **67,903** | **5 s** | **640 / 659 MPa** | **−1,178 / −1,152 MPa** | **4.200 µm** |
| 0.02 mm | 134,992 | 10 s | 660 / 692 MPa | −1,136 / −1,151 MPa | 4.217 µm |

The race opening changes 0.4% from 0.04 to 0.02 mm. The contact peaks move ±5% because they sit at the edge of a uniform strip load. That is a known artifact: a real Hertz pressure is elliptical and goes to zero at the strip edges.
