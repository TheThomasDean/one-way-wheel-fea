# One-Way Wheel: Roller-Clutch Freewheel Design and Lock-Load FEA (SolidWorks)

A wheel that rolls freely one way and locks the other way, with no gears and no ratchet teeth. Six rollers wedge between flat ramps on a fixed hub and the bore of the wheel. Scripts drive SOLIDWORKS through its COM API to:
- build every part and the assembly from a table of design parameters
- set up, mesh, run and post-process a SOLIDWORKS Simulation study of the wheel locked under torque

There were two design goals:
- **Easy to manufacture.** The hub is a turned disc with six straight flats, and the rollers are off-the-shelf dowel pins.
- **Lock with as little reverse rotation as possible.** Springs keep every roller touching both races, so the wheel locks after only elastic deflection, not a full ratchet tooth.

**Current status:** the design works at the 20 N·m design torque.
- **FEA:** the locked-state study converges in 5 s on a 68k-node plane-strain slice. Its peak contact stress (640–659 MPa) matches the Hertz hand calc (645 MPa) within about 2%.
- **Limit:** contact stress at the rollers. Normalized 4340 races carry about **24 N·m**, and hardened races about **200 N·m**.
- **Lock angle:** about **0.27°** of reverse rotation, more than 25× smaller than a 24-tooth ratchet.

See [Results](#results).

<p align="center"><img src="docs/img/freewheel_iso.png" width="80%" alt="Assembled one-way wheel"></p>

**Contents:** [Overview](#overview) · [Workflow](#workflow) · [How it works](#how-it-works) · [Design](#design) · [Load case](#load-case) · [Method](#method) · [Results](#results) · [Why a roller clutch](#why-a-roller-clutch-and-not-a-ratchet) · [Next steps](#next-steps) · [How to run](#how-to-run) · [Limitations](#assumptions-and-limitations) · [Roadmap](#roadmap)

## Overview

| | |
|---|---|
| **Tool** | SOLIDWORKS 2026 + SOLIDWORKS Simulation (COM API, scripted from PowerShell / C#), Python for plots |
| **Mechanism** | 6-roller ramp-type roller clutch (freewheel) |
| **Wheel** | Ø100 mm OD × 20.4 mm wide, Ø50 mm bore (outer race) |
| **Hub** | Ø49.8 mm lands × 20.6 mm wide, 6 ramp flats, Ø12 D-bore |
| **Rollers** | 6 × Ø6 × 20 mm hardened dowel pins (ISO 8734) |
| **Wedge angle** | 7.0° between ramp and bore at the roller |
| **Material (model)** | AISI 4340 steel, normalized (E = 205 GPa, ν = 0.32, Sy = 710 MPa) |
| **FEA model** | 1 mm axial slice of hub and wheel, plane strain, quadratic tets, 67,903 nodes |
| **Analysis** | Linear static, locked state, roller forces applied on 0.12 mm contact strips |
| **Units** | mm, N, MPa |

## Workflow

```mermaid
flowchart LR
    A["Design parameters<br/>α = 7°, Ø50 bore, Ø6 rollers"] --> B["build_freewheel.ps1<br/>parts + assembly"]
    A --> C["Hand calc<br/>two-force roller + Hertz"]
    C --> D["Roller forces at lock<br/>2,180 N normal, 133 N tangential"]
    B --> E["Locked-state slice<br/>1 mm, plane strain"]
    D --> E
    E --> F["Linear static study<br/>mesh study 0.08 → 0.02 mm"]
    F --> G["Stress, race opening,<br/>torque balance"]
    G --> H{"Matches hand calc?<br/>Below yield?"}
    H -- Yes --> I["Torque capacity<br/>and lock angle"]
    H -- No --> J["Fix model<br/>or geometry"]
```

## How it works

The hub is held still on its shaft. Each roller sits on a flat ramp, and the gap between that flat and the wheel bore narrows in one direction. A small spring behind each roller pushes it toward the narrow end, so the roller always touches both surfaces.

- **Wheel turns clockwise** (viewed from the front): friction rolls each roller toward the wide end of its wedge. The rollers unload and the wheel spins freely.
- **Wheel turns counter-clockwise:** friction drags each roller into the narrow end of the wedge. The rollers jam between ramp and bore and the wheel locks.

The lock holds itself (self-energizing) as long as the wedge angle α satisfies tan(α/2) < μ.
- With α = 7°, tan(3.5°) = 0.061.
- That is below μ ≈ 0.08–0.10 for oiled steel on steel.
- More torque pushes the rollers harder into the wedge, and the wedge does not slip.

<table>
<tr>
<td width="50%"><img src="docs/img/wedge_geometry.png" alt="Roller pocket geometry"><br><sub><b>One roller pocket at lock.</b> The roller touches the ramp flat and the bore. Its contact force acts along the dashed line through both contact points, 3.5° off each contact normal.</sub></td>
<td width="50%"><img src="docs/img/freewheel_front_section.png" alt="Front view, side plate hidden"><br><sub><b>Front view, near side plate hidden.</b> Six rollers in their ramp pockets. The spring pockets sit behind each roller.</sub></td>
</tr>
</table>

## Design

All geometry comes from the parameter block at the top of [`solidworks/build_freewheel.ps1`](solidworks/build_freewheel.ps1).

| Item | Value | Why |
|---|---|---|
| Ramp distance from centre, d | (R_race − r)·cos α − r = 18.836 mm | Places the roller's lock point at exactly α = 7° |
| Roller lock position along ramp | (R_race − r)·sin α = 2.68 mm | |
| Radial gap with the roller in its free position | 0.16 mm | Lets the roller unload in the free direction |
| Spring pocket | 4.4 mm between roller and pocket wall | Fits a ~Ø3 × 6 mm compression spring or a 4 mm silicone cord |
| Hub lands | Ø49.8 mm (0.1 mm radial clearance) | The lands double as a plain bushing that centres the wheel |
| Side plates | Ø60 × 2 mm, 3 × M4 on a Ø30 PCD | Keep the rollers and springs in axially |

**Tolerance sensitivity.** An error of ±0.05 mm in the ramp distance changes α by about ±0.9°. Hold the ramp flats and the wheel bore to about ±0.02 mm to keep α between 6° and 8°.

**Manufacturing.**
- **Hub:** turned, then the six straight flats milled or wire-EDM cut.
- **Wheel:** a turned ring with a ground or honed bore.
- **Rollers:** standard dowel pins, bought in.
- **Side plates:** laser-cut or waterjet-cut sheet.
- **No gear cutting** anywhere.

## Load case

| | |
|---|---|
| **Design torque** | 20 N·m on the wheel in the locking direction (400 N at the 50 mm rim) |
| **Hub** | Fixed on the D-bore (cylinder + flat) |
| **Wheel** | OD held from turning by a cylindrical-face fixture (radial free) |
| **Roller loads** | Per roller, from the two-force-member hand calc: 2,180 N normal + 133 N tangential (full 20 mm length). Applied on the slice as 109 N + 6.67 N on a 0.12 mm strip of the wheel bore, and the equal and opposite vector on a 0.12 mm strip of the hub flat |
| **Slice** | Roller/slider fixtures on both flat faces of the 1 mm slice give plane strain. Results are per mm of roller, so the 20 N·m load becomes 1 N·m on the slice |
| **Rollers, side plates, M4 holes** | Not modelled. The rollers are replaced by their forces; the plates and holes carry no lock load |

**Why the rollers are replaced by forces.** The lock depends on friction holding each roller in its wedge. Modelling that directly in SOLIDWORKS (frictional contact, rollers free to move) failed in every form tried; see [FEA history](#fea-history). At lock, though, every roller sticks, so it is a two-force member. The force it carries then follows from geometry and torque alone: it acts along the line through its two contact points, 3.5° off each contact normal. Applying that known force on the 2b-wide Hertz contact strip gives the race stresses and deflections without any contact iteration.

## Method

1. **Parametric CAD.** `build_freewheel.ps1` computes the ramp geometry from the wedge angle and roller size. It then sketches and extrudes every part through the SOLIDWORKS API and places the rollers at their lock position in the assembly.
2. **Hand calculation.**
   - Two-force-member roller forces, then Hertz line contact for the contact pressure, contact width and subsurface stress.
   - Details are in [`results/handcalc.md`](results/handcalc.md).
3. **Locked-state slice model.** `FwFea.BuildLocked` rebuilds hub and wheel as a 1 mm slice. Each 0.12 mm contact strip is its own face:
   - **Hub flats:** a 0.5 µm kink in the flat, because SOLIDWORKS merges collinear sketch segments back into one face.
   - **Wheel bore:** a straight chord, 0.07 µm off the circle.
4. **Study.** `FwFea.RunLocked` sets the material, fixtures, plane-strain restraints and the 12 strip forces (in cylindrical components about the wheel axis). It then meshes with a strip control and solves.
5. **Post-processing.**
   - **Torque:** Σ (x·F_y − y·F_x) over the reaction nodes on the OD and on the hub bore. The two must balance.
   - **Stresses:** peak von Mises and minimum principal stress per part, at the contacts and in the bulk (more than 1 mm from any contact).
   - **Race opening:** mean normal displacement of each contact strip.
   - **Plots:** nodal results go to CSV, and `python/plot_fea.py` draws the contours.
6. **Mesh study.** Strip element size 0.08, 0.04 and 0.02 mm, with a 2 mm global size. Tets are expensive, so only the strips are refined; the 0.04 mm mesh is used.

## Results

All FEA numbers are at 20 N·m. The model is linear, so every stress and displacement scales directly with torque. Full output: [`results/fea/summary.md`](results/fea/summary.md).

### FEA vs hand calculation

| Quantity | FEA | Hand calc |
|---|---|---|
| Torque reaction, wheel OD / hub bore | +20.0 / −20.0 N·m | 20 N·m |
| Peak von Mises at the contacts (hub / wheel) | 640 / 659 MPa | 645 MPa (Hertz, subsurface) |
| Peak compressive stress at the contacts (hub / wheel) | −1,178 / −1,152 MPa | p₀ = 1,155 / 1,083 MPa |
| Bulk peak von Mises, > 1 mm from contacts (hub / wheel) | **65 / 70 MPa** | — |
| Race opening per roller (wheel bore + hub flat) | 2.52 + 1.68 = **4.2 µm** | — |
| Roller compression | — | 2.9 µm |
| Wheel rotation to lock | **0.0046 rad = 0.27°** | 0.002 rad = 0.1° (roller only) |

Lock angle θ = 2δ / (R_race · tan α), with δ = 4.2 µm (races, FEA) + 2.9 µm (roller, hand calc). The roller rolls on the hub flat, so the bore must turn twice the roller-centre travel.

<table>
<tr>
<td width="50%"><img src="docs/img/fea_vm_overall.png" alt="von Mises, whole slice"><br><sub><b>von Mises, whole slice (scale capped at 100 MPa).</b> Stress stays local to the 12 contact lines. The ring and hub bodies sit below 70 MPa.</sub></td>
<td width="50%"><img src="docs/img/fea_vm_contact_zoom.png" alt="von Mises at roller 1 contacts"><br><sub><b>von Mises at roller 1 (full scale).</b> The peaks sit at the two contact strips: wheel bore (top) and hub flat (bottom). The dashed circle marks where the roller sits.</sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/img/fea_displacement.png" alt="Displacement"><br><sub><b>In-plane displacement (µm).</b> Under 3 µm everywhere. The race opening at the contacts adds about 0.16° to the lock angle on top of the roller's own compression.</sub></td>
<td width="50%"><img src="docs/img/torque_capacity.png" alt="Contact pressure vs torque"><br><sub><b>Contact pressure vs torque (hand calc).</b> Pressure grows with √T, so the allowable torque grows with the square of the allowable pressure.</sub></td>
</tr>
</table>

### Torque capacity

| Limit | Normalized 4340 races (Sy = 710 MPa) | Hardened races (≥ 58 HRC surface) |
|---|---|---|
| Contact (Hertz, first subsurface yield / ISO 76 static) | **≈ 24 N·m** (p₀ = 1,275 MPa) | ≈ 240 N·m (p₀ = 4,000 MPa) |
| Bulk ring and hub (FEA, scales with T) | 20 × 710 / 70 ≈ 200 N·m | ≈ 200 N·m with a normalized core; higher if through-hardened |
| **Governing** | **≈ 24 N·m (contact), FOS 1.2 at 20 N·m** | **≈ 200 N·m (bulk)** |

### Mesh study

| Strip mesh | Nodes | Solve time | Peak vM hub / wheel | Race opening |
|---|---|---|---|---|
| 0.08 mm | 35,241 | 3 s | 656 / 699 MPa | 4.14 µm |
| **0.04 mm (used)** | **67,903** | **5 s** | **640 / 659 MPa** | **4.20 µm** |
| 0.02 mm | 134,992 | 10 s | 660 / 692 MPa | 4.22 µm |

The race opening is converged: it changes 0.4% between the two finest meshes. The contact peaks move by ±5%, because they sit at the edge of a uniform strip load. A real Hertz pressure is elliptical and falls to zero at the strip edge, so the hand calc stays the reference for the exact contact peak.

### What the results mean

**The hand calc holds up.** The FEA reproduces the Hertz peak stress within about 2%, and the torque balances exactly between wheel and hub. The roller forces derived from the two-force member are consistent with a real stress field in the races.

**Contact stress is the only real limit for soft races.** Away from the contacts, the ring and hub see at most 70 MPa, a factor of 10 below yield. All of the risk sits in the 0.12 mm-wide contact lines.
- With normalized 4340, the clutch carries about 24 N·m, a safety factor of only 1.2 at 20 N·m.
- **Hardening the bore and the flats** lifts the contact limit about 10×. The FEA then shows the next limit, the bulk ring and hub at about 200 N·m with a normalized core. Case-hardened races (hard surface, tough core) therefore top out near 200 N·m. Through-hardened parts go further.

**The lock angle is about 0.27°, not 0.1°.** The hand calc counted only the roller's own compression (2.9 µm). The FEA adds the races giving way at the contacts (4.2 µm), which more than doubles the total. That is still more than 25× smaller than a 24-tooth ratchet (7.5° average), so the design goal holds. The lock stiffness is about 20 N·m / 0.0046 rad ≈ **4.3 kN·m/rad**.

**The lock itself is guaranteed by geometry, not by FEA.** The wedge needs only μ > tan 3.5° = 0.061, and oiled steel gives 0.08–0.10. This model assumes the rollers stick, which that condition guarantees. It does not simulate the roller rolling into the wedge or releasing in the free direction.

### FEA history

Before the locked-state model, the lock was attempted as a full contact simulation (rollers free, frictional contact). Each attempt taught something:

| Attempt | Mesh | Outcome | Lesson |
|---|---|---|---|
| Full 3D assembly, global contact | 0.3 mm rollers, 5.2 M DOF | Out of memory | Tets are expensive. Cut the model down before refining the mesh |
| Full 3D, global contact (API) | 163k nodes | **Same torque in both directions** | `SetGlobalContact` left the rollers **bonded**. Always run the reverse direction |
| Full 3D, local frictional contact sets | 163k–356k nodes | *Slow convergence* (9–30 min) | Linear static cannot settle the stick/slip state of a wedge |
| 1 mm slice, rollers exactly tangent | 58k nodes | Solved in 26 s, **zero torque** | No starting contact pressure means no friction. The spring is part of the mechanism |
| Slice + roller spring forces | 58k nodes | Rollers ejected from the wedges; slow convergence | Faceted tets overlap at an exact-tangent start, and spring force directions depend on face orientation |
| Nonlinear study through the API | 58k nodes | Created as a *dynamic* study, 0% after 30 min | Not usable from the API as set up |
| **Locked state, forces on contact strips** | **68k nodes** | **Converged, 5 s** | Use what the physics guarantees (sticking roller = two-force member) instead of simulating friction |

## Why a roller clutch and not a ratchet

| | Pawl and ratchet | Ramp roller clutch (this design) |
|---|---|---|
| Rotation before locking | Up to one tooth pitch (15° for a 24-tooth wheel) | Only elastic deflection (≈ 0.27°) |
| Parts | Toothed wheel, pawl, pivot, spring | Hub with flats, dowel pins, springs |
| Manufacturing | Gear-like tooth profile | Turned diameters and straight flats |
| Noise and wear when freewheeling | Clicks; the pawl tip wears | Silent; the rollers roll |
| Failure mode | Tooth or pawl shear | Contact fatigue or brinelling of the races |

The roller clutch has two costs: it depends on friction, and it needs tight radial tolerances. If the wedge angle drifts above about 2·atan(μ), or the races get polished and oily enough to drop μ, the rollers slip instead of locking. A ratchet locks positively no matter what.

## Next steps

1. **Harden the races** (bore and flats ≥ 58 HRC). Pick the design torque from the application, up to about 200 N·m with a normalized core.
2. **Check the roller itself.** The roller carries the same contact pressure. Hardened dowel pins (≥ 58 HRC) are fine to about 240 N·m by the same Hertz limit.
3. **Build a prototype.** Measure the lock angle with a dial indicator (predicted 0.27°) and the slip torque with a torque wrench.
4. **Fatigue check.** Repeated locking is contact fatigue on the hub flats. Size it with an ISO 281-style life estimate once the duty cycle is known.
5. **Simulate the engagement itself** (optional). Doing it in an explicit or nonlinear contact solver outside the SOLIDWORKS API, for example Abaqus, would show the rollers rolling in and releasing.

## How to run

You need SOLIDWORKS 2026 with SOLIDWORKS Simulation on Windows, and Python 3 with matplotlib and numpy.

1. **Build the full CAD:**
   ```powershell
   powershell -ExecutionPolicy Bypass -File solidworks\build_freewheel.ps1 -OutDir "$env:TEMP\OneWayWheel"
   ```
   This writes `FW_Hub`, `FW_Wheel`, `FW_Roller_6x20`, `FW_SidePlate` and `FW_Freewheel_Assembly`. Use a short output path, and a new folder each time: SOLIDWORKS won't overwrite a file it still has loaded.
2. **Build and run the locked-state study:**
   ```powershell
   powershell -ExecutionPolicy Bypass -File solidworks\run_fea.ps1 -Step buildlocked
   powershell -ExecutionPolicy Bypass -File solidworks\run_fea.ps1 -Step runlocked -Study Final20 -Torque 20 -StripMm 0.04 -Csv "$PWD\results\fea\locked_20Nm_nodes.csv"
   ```
   - The script prints the per-roller forces, torque balance, peak and bulk stresses, and the race opening at every contact. It then writes the nodal CSV.
   - Each study name can only be used once per assembly.
3. **Draw the plots:**
   ```powershell
   python python\plot_fea.py results\fea\locked_20Nm_nodes.csv
   python python\make_figures.py
   ```

### Scripting notes (SOLIDWORKS COM)
- **Late binding from PowerShell.** Plain `$sw.Method()` calls fail with `TYPE_E_ELEMENTNOTFOUND`. Compile a small C# helper against the interop DLLs in `api\redist` (that is what `run_fea.ps1` does), or use `[System.__ComObject].InvokeMember`.
- **`GetStress(0, step, null, 3)`** returns 12 values per node: [node, SX, SY, SZ, TXY, TXZ, TYZ, P1, P2, P3, VON, INT] in MPa. The first argument selects nodal (0) or elemental results, *not* the stress component.
- **Global contact.** `ContactManager.SetGlobalContact` in SOLIDWORKS 2026 **leaves the contact bonded**. Use explicit contact sets.
- **Cylindrical-face fixtures.** The circumferential value is an **angle in radians**. As a force reference, a cylindrical face's circumferential direction came out **clockwise** here, so check the reaction torque sign.
- **Nonlinear studies.** `CreateNewStudy3`'s third argument is the study sub-option, not the mesh type. Our nonlinear study was created as *dynamic*.
- **Face splitting.** Collinear sketch segments are merged into one face. Add a tiny kink to split a face.
- **No 2D study from the API.** The Simulation API cannot create a 2D simplification study, so the slice is a thin solid with roller/slider fixtures.

## Repository structure

```
one-way-wheel-fea/
├── solidworks/
│   ├── build_freewheel.ps1   # parametric CAD build (parts + assembly)
│   ├── run_fea.ps1           # launcher: build, run, analyze, export
│   └── FwFea.cs              # C# helper: slice models, studies, loads, results, CSV export
├── python/
│   ├── make_figures.py       # hand-calc figures (wedge geometry, torque capacity)
│   └── plot_fea.py           # FEA contour plots from the nodal CSV
├── cad/
│   ├── FW_*.SLDPRT / .SLDASM # full design: hub, wheel, roller, side plate, assembly
│   ├── fea_locked/           # locked-state FEA slice (hub, wheel, assembly with study)
│   └── slice/                # contact-slice parts from the earlier attempts
├── docs/img/                 # model images and plots
├── results/
│   ├── handcalc.md           # hand calculation
│   └── fea/                  # FEA summary, log and nodal CSV
└── README.md
```

## Assumptions and limitations
- **Linear elastic, no plasticity.** Stresses above yield are not physical.
- **Plane strain.** The load is taken as uniform along the roller. Roller end effects, crowning and misalignment are left out.
- **Rollers are not modelled.** Their forces come from the two-force-member hand calc, which assumes the rollers stick. That holds while μ > tan(α/2) = 0.061.
- **Uniform strip loads.** The contact load is uniform over the 2b strip, not the elliptical Hertz distribution. Peak contact stresses are therefore within ±5%, and the hand calc is the reference for them.
- **Six equal rollers.** Load sharing assumes perfect geometry, and a ±0.02 mm ramp error would unbalance it.
- **Lock angle.** It uses a linearised contact compliance at 20 N·m. Hertz contact stiffens slightly with load.
- **Not modelled:** side plates and the M4 holes. They carry no lock load.

## Coordinate system
+Z is the wheel axis; the front view looks down −Z. The hub starts at Z = 0. Roller 1 is at the top (+Y). The wheel turning counter-clockwise about +Z, viewed from the front, is the locking direction.

## Roadmap
- [x] Parametric CAD of hub, wheel, rollers, side plates and assembly, scripted
- [x] Hertz contact hand calculation and torque capacity
- [x] Lock-load FEA scripted end to end (model, study, loads, mesh, results, CSV)
- [x] Plane-strain slice model: under 70k nodes, 5 s solve
- [x] Locked-state FEA at 20 N·m, with mesh study and agreement with the hand calc
- [x] Bulk stress limit and lock angle including race compliance
- [ ] Hardened-race material and design torque from the application
- [ ] Prototype and lock-angle test
- [ ] Engagement and release simulation in a full contact solver

## Author
Thomas Dean, Mechanical Engineering, Loyola Marymount University
