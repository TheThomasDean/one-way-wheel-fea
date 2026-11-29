# One-Way Wheel: Roller-Clutch Freewheel Design and Lock-Load FEA (SolidWorks)

A wheel that rolls freely one way and locks the other way, with no gears and no ratchet teeth. Six rollers wedge between flat ramps on a fixed hub and the bore of the wheel. Scripts drive SOLIDWORKS through its COM API to:
- build every part and the assembly from a table of design parameters
- set up, mesh, run and post-process a SOLIDWORKS Simulation study of the wheel locked under torque

There were two design goals:
- **Easy to manufacture.** The hub is a turned disc with six straight flats, and the rollers are off-the-shelf dowel pins.
- **Lock with as little reverse rotation as possible.** Springs keep every roller touching both races, so the wheel locks after only elastic deflection, not a full ratchet tooth.

**Current status: Rev B (durability update).**
- **Changes from Rev A:** the bore grows from Ø50 to Ø60 and the rollers from Ø6 to Ø8. Contact pressure at 20 N·m drops 21%, from 1,151 to 910 MPa.
- **Rating with hardened races:** **54 N·m** for unlimited contact-fatigue life, which is a safety factor of 2.7 at 20 N·m.
- **Peak torque:** about 300 N·m before the races or ring yield.
- **Lock angle:** about **0.20°**.
- **FEA:** the locked-state study matches the Hertz hand calc within 1% and solves in 5 s on a 67k-node slice.
- **Uses:** concept models of a hill-holder caster, a winch backstop and a gearless ratchet, each checked against the rating.

See [Design changes for durability](#design-changes-for-durability-rev-b), [Results](#results) and [Applications](#applications).

<p align="center"><img src="docs/img/revB_freewheel_iso.png" width="80%" alt="Assembled one-way wheel, Rev B"></p>

**Contents:** [Overview](#overview) · [Workflow](#workflow) · [How it works](#how-it-works) · [Durability changes](#design-changes-for-durability-rev-b) · [Design](#design) · [Load case](#load-case) · [Method](#method) · [Results](#results) · [Why a roller clutch](#why-a-roller-clutch-and-not-a-ratchet) · [Next steps](#next-steps) · [How to run](#how-to-run) · [Limitations](#assumptions-and-limitations) · [Roadmap](#roadmap) · [Applications](#applications)

## Overview

| | |
|---|---|
| **Tool** | SOLIDWORKS 2026 + SOLIDWORKS Simulation (COM API, scripted from PowerShell / C#), Python for the hand calc and plots |
| **Mechanism** | 6-roller ramp-type roller clutch (freewheel) |
| **Wheel** | Ø100 mm OD × 20.4 mm wide, **Ø60 mm bore** (outer race) |
| **Hub** | Ø59.8 mm lands × 20.6 mm wide, 6 ramp flats with R0.5 pocket fillets, Ø12 D-bore |
| **Rollers** | 6 × **Ø8 × 20 mm** hardened dowel pins (ISO 8734) |
| **Wedge angle** | 7.0° between ramp and bore at the roller |
| **Races (spec)** | 4340 quenched and tempered core, bore and flats induction-hardened to 58–62 HRC |
| **FEA model** | 1 mm axial slice of hub and wheel, plane strain, quadratic tets, 67,463 nodes |
| **Analysis** | Linear static, locked state, roller forces applied on 0.13 mm contact strips |
| **Units** | mm, N, MPa |

## Workflow

```mermaid
flowchart LR
    A["Design parameters<br/>bore, roller, α, n"] --> B["handcalc.py<br/>two-force roller + Hertz"]
    B --> C{"Pockets fit?<br/>p₀ below limit?"}
    C -- No --> A
    C -- Yes --> D["build_freewheel.ps1<br/>parts + assembly"]
    B --> E["Roller forces at lock"]
    D --> F["Locked-state slice<br/>1 mm, plane strain"]
    E --> F
    F --> G["Linear static study<br/>mesh study 0.08 → 0.02 mm"]
    G --> H["Stress, race opening,<br/>torque balance"]
    H --> I{"Matches hand calc?<br/>Bulk below yield?"}
    I -- Yes --> J["Torque rating<br/>and lock angle"]
    I -- No --> A
    J --> K["Application concepts<br/>caster, winch, ratchet"]
```

## How it works

The hub is held still on its shaft. Each roller sits on a flat ramp, and the gap between that flat and the wheel bore narrows in one direction. A small spring behind each roller pushes it toward the narrow end, so the roller always touches both surfaces.

- **Wheel turns clockwise** (viewed from the front): friction rolls each roller toward the wide end of its wedge. The rollers unload and the wheel spins freely.
- **Wheel turns counter-clockwise:** friction drags each roller into the narrow end of the wedge. The rollers jam between ramp and bore and the wheel locks.

The lock holds itself (self-energizing) as long as the wedge angle α satisfies tan(α/2) < μ.
- With α = 7°, tan(3.5°) = 0.061.
- That is below μ ≈ 0.08–0.10 for oiled steel on steel.
- More torque pushes the rollers harder into the wedge, and the wedge does not slip.

**The spring is necessary.** The bore can only drag a roller into the wedge if the roller already presses on it. Without springs, gravity decides where each roller sits. Rollers in the upper pockets fall away from the bore and never engage. The rest engage after up to about 20° of rotation, and the few that do carry the whole load. A 2–5 N spring or a loop of 4 mm silicone cord per pocket is enough. The first contact FEA run showed the same thing: rollers with zero contact pressure carried zero torque.

<table>
<tr>
<td width="50%"><img src="docs/img/wedge_geometry.png" alt="Roller pocket geometry"><br><sub><b>One Rev B roller pocket at lock.</b> The roller touches the ramp flat and the bore. Its contact force acts along the dashed line through both contact points, 3.5° off each contact normal.</sub></td>
<td width="50%"><img src="docs/img/revB_freewheel_front_section.png" alt="Front view, side plate hidden"><br><sub><b>Rev B front view, near side plate hidden.</b> Six Ø8 rollers at the narrow ends of their wedges, with the spring pockets behind them.</sub></td>
</tr>
</table>

## Design changes for durability (Rev B)

The Rev A analysis showed where the clutch would wear out:
- **The limit is the 0.12 mm-wide contact line under each roller.** The ring and hub bodies run at only 70 MPa.
- **At 20 N·m, Rev A's contact pressure (1,151 MPa) sat just under first yield** for normalized 4340.
- **Every lock cycles the same lines.** The failure to design against is contact fatigue (pitting) and brinelling, not breakage.

Rev B attacks contact pressure first, then everything that shortens contact-fatigue life.

| Change | Rev A | Rev B | Why |
|---|---|---|---|
| Wheel bore | Ø50 | **Ø60** | A longer lever arm lowers the roller force from 2,180 to 1,817 N at 20 N·m |
| Rollers | Ø6 × 20 | **Ø8 × 20** | A larger contact radius spreads the load. Contact pressure falls with 1/√r |
| Race material (spec) | 4340 normalized | **4340 quenched and tempered (~30 HRC core), bore and flats induction-hardened 58–62 HRC, 0.8–1.0 mm case** | The hard surface raises the allowable contact pressure (1,275 → 1,500 MPa for unlimited fatigue life, 4,000 MPa static). The tough core carries the ring and hub stress |
| Race finish (spec) | not specified | **Ground bore and flats, Ra ≤ 0.4 µm, ramp distance ±0.02 mm** | A smooth finish delays pitting. The tolerance keeps α at 6–8°, so all six rollers share the load |
| Pocket corner | sharp | **R0.5 fillet** | Removes the stress raiser at the root of each spring wall |
| Side plates | Ø60 (hub only) | **Ø70, overlapping the wheel face by 5 mm** with a 0.1 mm running gap | Works as a labyrinth dirt shield. Grit in the contact is the fastest way to kill a roller clutch |
| Lubricant (spec) | not specified | **Light oil or soft grease, no friction-reducing (moly / PTFE) additives** | Keeps μ ≥ 0.08 so the wedge always locks; thick grease can stop the rollers from following |
| Springs (spec) | not specified | **2–5 N per roller, stainless spring or silicone cord** | Every roller engages at the same moment, so the load is shared six ways |

Options that were checked and **rejected**, using [`python/handcalc.py`](python/handcalc.py):
- **Ø8 rollers in the old Ø50 bore:** the pockets overlap.
- **8 rollers:** the pockets overlap.
- **8° wedge:** lowers the roller force, but tan 4° = 0.070 leaves almost no margin to μ ≈ 0.08. A clutch that slips is worse than one that wears.

| At 20 N·m | Rev A | **Rev B** | Change |
|---|---|---|---|
| Normal force per roller | 2,180 N | **1,817 N** | −17% |
| Peak contact pressure (hand calc) | 1,151 MPa | **910 MPa** | −21% |
| Peak von Mises at contacts (FEA) | 640–659 MPa | **505–508 MPa** | −22% |
| Bulk ring / hub stress (FEA) | 70 / 65 MPa | **58 / 53 MPa** | −17% |
| Lock angle | 0.27° | **0.20°** | −26% |
| Torque for unlimited contact-fatigue life (hardened) | 34 N·m | **54 N·m** | +60% |
| Static torque limit | ~200 N·m (bulk, normalized core) | **~300 N·m** (bulk, quenched and tempered core) | +50% |

## Design

All geometry comes from the parameter block at the top of [`solidworks/build_freewheel.ps1`](solidworks/build_freewheel.ps1); Rev A values are noted in brackets there.

| Item | Rev B value | Why |
|---|---|---|
| Ramp distance from centre, d | (R_race − r)·cos α − r = 21.806 mm | Places the roller's lock point at exactly α = 7° |
| Roller lock position along ramp | (R_race − r)·sin α = 3.17 mm | |
| Radial play with the roller at the deepest point | 0.19 mm | Lets the roller unload in the free direction |
| Spring pocket | 4.4 mm between roller and pocket wall | Fits a ~Ø3 × 6 mm compression spring or a 4 mm silicone cord |
| Hub lands | Ø59.8 mm (0.1 mm radial clearance), 6.8° wide | The lands double as a plain bushing that centres the wheel |
| Side plates | Ø70 × 2 mm, 3 × M4 on a Ø30 PCD | Retain the rollers and springs, and shield the contacts from dirt |

**Tolerance sensitivity.** An error of ±0.05 mm in the ramp distance changes α by about ±0.9°. Hold the ramp flats and the wheel bore to about ±0.02 mm to keep α between 6° and 8°.

**Manufacturing.**
- **Hub:** turned from 4340 quenched and tempered bar, flats milled, then induction-hardened and ground.
- **Wheel:** turned ring, bore induction-hardened and ground or honed.
- **Rollers:** standard hardened dowel pins, bought in.
- **Side plates:** laser-cut or waterjet-cut sheet.
- **No gear cutting** anywhere.

## Load case

| | |
|---|---|
| **Design torque** | 20 N·m on the wheel in the locking direction |
| **Hub** | Fixed on the D-bore (cylinder + flat) |
| **Wheel** | OD held from turning by a cylindrical-face fixture (radial free) |
| **Roller loads** | Per roller, from the two-force-member hand calc. Rev B: 1,817 N normal + 111 N tangential over 20 mm. Applied on the slice on a 2b-wide strip of the wheel bore, and the equal and opposite vector on a strip of the hub flat |
| **Slice** | Roller/slider fixtures on both flat faces of the 1 mm slice give plane strain. Results are per mm of roller, so the 20 N·m load becomes 1 N·m on the slice |
| **Rollers, side plates, M4 holes, pocket fillets** | Not modelled. The rollers are replaced by their forces; the rest sit away from the load path |

**Why the rollers are replaced by forces.** The lock depends on friction holding each roller in its wedge. Modelling that directly in SOLIDWORKS (frictional contact, rollers free to move) failed in every form tried; see [FEA history](#fea-history). At lock, though, every roller sticks, so it is a two-force member. The force it carries then follows from geometry and torque alone: it acts along the line through its two contact points, 3.5° off each contact normal. Applying that known force on the Hertz contact strip gives the race stresses and deflections without any contact iteration.

## Method

1. **Hand calculation.** [`python/handcalc.py`](python/handcalc.py) takes the bore, roller size, wedge angle and roller count. For each set it checks:
   - whether the pockets fit (land width) and how much radial play the roller has;
   - the roller forces, Hertz pressure and contact width;
   - the roller compression;
   - the torque limits for yield, contact fatigue and static load.

   That is how Rev B was chosen. The results are in [`results/handcalc.md`](results/handcalc.md).
2. **Parametric CAD.** `build_freewheel.ps1` computes the ramp geometry, then sketches and extrudes every part through the SOLIDWORKS API: the hub with its fillets, the wheel, the rollers and the side plates. It also places the rollers at their lock position in the assembly.
3. **Locked-state slice model.** `FwFea.BuildLocked` rebuilds hub and wheel as a 1 mm slice. Each 2b contact strip is its own face:
   - **Hub flats:** a 0.5 µm kink in the flat, because SOLIDWORKS merges collinear sketch segments back into one face.
   - **Wheel bore:** a straight chord, under 0.1 µm off the circle.
4. **Study.** `FwFea.RunLocked` sets the material, fixtures, plane-strain restraints and the 12 strip forces (in cylindrical components about the wheel axis). It then meshes with a strip control and solves.
5. **Post-processing.**
   - **Torque:** Σ (x·F_y − y·F_x) over the reaction nodes on the OD and on the hub bore. The two must balance.
   - **Stresses:** peak von Mises and minimum principal stress, at the contacts and in the bulk (more than 1 mm from any contact).
   - **Race opening:** mean normal displacement of each contact strip.
   - **Plots:** nodal results go to CSV, and `python/plot_fea.py` draws the contours.
6. **Mesh study.** Strip element size 0.08, 0.04 and 0.02 mm, with a 2 mm global size. Tets are expensive, so only the strips are refined; 0.04 mm is used.

## Results

All FEA numbers are at 20 N·m. The model is linear, so every stress and displacement scales directly with torque. Full output: [`results/fea/summary.md`](results/fea/summary.md).

### FEA vs hand calculation (Rev B)

| Quantity | FEA | Hand calc |
|---|---|---|
| Torque reaction, wheel OD / hub bore | +20.0 / −20.0 N·m | 20 N·m |
| Peak von Mises at the contacts (hub / wheel) | 505 / 508 MPa | 507 MPa (Hertz, subsurface) |
| Peak compressive stress at the contacts (hub / wheel) | −897 / −891 MPa | p₀ = 910 / 847 MPa |
| Bulk peak von Mises, > 1 mm from contacts (hub / wheel) | **53 / 58 MPa** | — |
| Race opening per roller (wheel bore + hub flat) | 2.32 + 1.46 = **3.78 µm** | — |
| Roller compression | — | 2.5 µm |
| Wheel rotation to lock | **0.0034 rad = 0.20°** | — |
| Lock stiffness | **5.8 kN·m/rad** | — |

Lock angle θ = 2δ / (R_race · tan α), with δ = 3.78 µm (races, FEA) + 2.54 µm (roller, hand calc). The roller rolls on the hub flat, so the bore must turn twice the roller-centre travel.

<table>
<tr>
<td width="50%"><img src="docs/img/revB_fea_vm_overall.png" alt="Rev B von Mises, whole slice"><br><sub><b>Rev B von Mises, whole slice (scale capped at 100 MPa).</b> Stress stays local to the 12 contact lines. The ring and hub sit below 60 MPa.</sub></td>
<td width="50%"><img src="docs/img/revB_fea_displacement.png" alt="Rev B displacement"><br><sub><b>Rev B in-plane displacement (µm).</b> Under 2.4 µm everywhere. Race opening plus roller compression gives the 0.20° lock angle.</sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/img/revA_fea_vm_contact_zoom.png" alt="Rev A contact zoom"><br><sub><b>Rev A, roller 1 contacts (0–700 MPa).</b> Ø6 roller in the Ø50 bore: 640–659 MPa peak.</sub></td>
<td width="50%"><img src="docs/img/revB_fea_vm_contact_zoom.png" alt="Rev B contact zoom"><br><sub><b>Rev B, roller 1 contacts (same scale).</b> Ø8 roller in the Ø60 bore: 505–508 MPa peak, 22% lower.</sub></td>
</tr>
</table>

### Torque rating (Rev B)

| Limit | Rev B | Source |
|---|---|---|
| Unlimited contact-fatigue life, hardened races (p₀ ≤ 1,500 MPa) | **54 N·m** | Hand calc |
| Contact static limit, hardened races (p₀ = 4,000 MPa, ISO 76) | 386 N·m | Hand calc |
| Ring / hub bulk yield, 4340 quenched and tempered core (Sy ≈ 860 MPa) | 20 × 860 / 58 ≈ **300 N·m** | FEA (scales with T) |
| Same races left normalized (first subsurface yield) | 39 N·m | Hand calc |
| **Rating** | **54 N·m for repeated locking; ~300 N·m occasional peak** | |

**The Ø12 D-shaft becomes the next weak link.** For a solid Ø12 shaft, τ = 16T / (πd³) = 177 MPa at 60 N·m, before the D-flat's stress concentration. If the application sees peaks above about 60 N·m, use a Ø16 shaft with a key. That shaft is part of the application, so it is not changed here.

<p align="center"><img src="docs/img/torque_capacity.png" width="72%" alt="Contact pressure vs torque, Rev A and Rev B"></p>
<p align="center"><sub><b>Peak contact pressure vs wheel torque.</b> Rev B sits about 21% lower at every torque, so it reaches each limit (yield, fatigue, static) at about 60% more torque.</sub></p>

### Mesh study

| Rev | Strip mesh | Nodes | Solve time | Peak vM hub / wheel | Race opening |
|---|---|---|---|---|---|
| B | 0.08 mm | 35,706 | 3 s | 515 / 525 MPa | 3.73 µm |
| B | **0.04 mm (used)** | **67,463** | **5 s** | **505 / 508 MPa** | **3.78 µm** |
| B | 0.02 mm | 132,121 | 10 s | 524 / 526 MPa | 3.79 µm |
| A | 0.04 mm (used) | 67,903 | 5 s | 640 / 659 MPa | 4.20 µm |

The race opening is converged: it changes 0.3% between the two finest meshes. The contact peaks move by about ±4%, because they sit at the edge of a uniform strip load. A real Hertz pressure is elliptical and falls to zero at the strip edge, so the hand calc stays the reference for the exact contact peak.

### What the results mean

**The hand calc and the FEA agree.** Rev B's FEA contact stress is within 1% of Hertz, and the torque balances exactly. So the hand-calc script is reliable enough to screen design changes before any CAD is built, which is how Rev B was chosen.

**Durability is a contact-fatigue problem, and Rev B buys margin there.**
- At 20 N·m with hardened races, the contacts run at 910 MPa, against a 1,500 MPa limit for unlimited life. That is a factor of 2.7 on torque.
- Rev A in normalized steel would have yielded under the contacts at 24 N·m.
- Rev B's bigger roller and longer lever arm cut the contact pressure 21%. Hardening does the rest.

**The body of the parts is never the problem.** Away from the contacts the ring and hub see at most 58 MPa at 20 N·m. A quenched-and-tempered core yields only at about 300 N·m, so the hard case only has to be deep enough for the contact stresses. Their peak shear is about 0.05 mm below the surface, and the 0.8–1.0 mm case is ample.

**Rev B also locks tighter.** The lock angle drops from 0.27° to 0.20°, because the races open less and the Ø8 roller compresses less. That is still about 37× smaller than a 24-tooth ratchet (7.5° average).

**The lock itself is guaranteed by geometry, not by FEA.** The wedge needs only μ > tan 3.5° = 0.061, and oiled steel gives 0.08–0.10. That is why the lubricant spec excludes friction modifiers. This model assumes the rollers stick, which that condition guarantees. It does not simulate the roller rolling into the wedge or releasing in the free direction.

### FEA history

Before the locked-state model, the lock was attempted as a full contact simulation (rollers free, frictional contact) on Rev A. Each attempt taught something:

| Attempt | Mesh | Outcome | Lesson |
|---|---|---|---|
| Full 3D assembly, global contact | 0.3 mm rollers, 5.2 M DOF | Out of memory | Tets are expensive. Cut the model down before refining the mesh |
| Full 3D, global contact (API) | 163k nodes | **Same torque in both directions** | `SetGlobalContact` left the rollers **bonded**. Always run the reverse direction |
| Full 3D, local frictional contact sets | 163k–356k nodes | *Slow convergence* (9–30 min) | Linear static cannot settle the stick/slip state of a wedge |
| 1 mm slice, rollers exactly tangent | 58k nodes | Solved in 26 s, **zero torque** | No starting contact pressure means no friction. The spring is part of the mechanism |
| Slice + roller spring forces | 58k nodes | Rollers ejected from the wedges; slow convergence | Faceted tets overlap at an exact-tangent start, and spring force directions depend on face orientation |
| Nonlinear study through the API | 58k nodes | Created as a *dynamic* study, 0% after 30 min | Not usable from the API as set up |
| **Locked state, forces on contact strips** | **~67k nodes** | **Converged, 5 s** | Use what the physics guarantees (sticking roller = two-force member) instead of simulating friction |

## Why a roller clutch and not a ratchet

| | Pawl and ratchet | Ramp roller clutch (this design) |
|---|---|---|
| Rotation before locking | Up to one tooth pitch (15° for a 24-tooth wheel) | Only elastic deflection (≈ 0.20°) |
| Parts | Toothed wheel, pawl, pivot, spring | Hub with flats, dowel pins, springs |
| Manufacturing | Gear-like tooth profile | Turned diameters and straight flats |
| Noise and wear when freewheeling | Clicks; the pawl tip wears | Silent; the rollers roll |
| Failure mode | Tooth or pawl shear | Contact fatigue or brinelling of the races |

The roller clutch has two costs: it depends on friction, and it needs tight radial tolerances. If the wedge angle drifts above about 2·atan(μ), or the races get polished and oily enough to drop μ, the rollers slip instead of locking. A ratchet locks positively no matter what.

## Next steps

1. **Set the duty cycle.** Confirm the real peak and repeated torques against the 54 N·m and ~300 N·m ratings. Size the shaft (Ø12 D vs Ø16 keyed) to match.
2. **Build a Rev B prototype.** Measure the lock angle with a dial indicator (predicted 0.20°) and the slip torque with a torque wrench, then check for brinelling marks after a proof load.
3. **Fatigue life above 54 N·m.** If the repeated torque must go higher, estimate finite life with an ISO 281-style contact-fatigue calculation.
4. **Simulate the engagement itself** (optional). Doing it in an explicit or nonlinear contact solver outside the SOLIDWORKS API, for example Abaqus, would show the rollers rolling in and releasing.

## How to run

You need SOLIDWORKS 2026 with SOLIDWORKS Simulation on Windows, and Python 3 with matplotlib and numpy.

1. **Screen a design in the hand calc** (edit `REV_B`, or add a candidate):
   ```powershell
   python python\handcalc.py
   ```
2. **Build the CAD:**
   ```powershell
   powershell -ExecutionPolicy Bypass -File solidworks\build_freewheel.ps1 -OutDir "$env:TEMP\OneWayWheel"
   ```
   This writes `FW_Hub`, `FW_Wheel`, `FW_Roller_8x20`, `FW_SidePlate` and `FW_Freewheel_Assembly`. Use a short output path, and a new folder each time: SOLIDWORKS won't overwrite a file it still has loaded.
3. **Build and run the locked-state study** (`-Rev A` or `-Rev B`):
   ```powershell
   powershell -ExecutionPolicy Bypass -File solidworks\run_fea.ps1 -Step buildlocked -Rev B
   powershell -ExecutionPolicy Bypass -File solidworks\run_fea.ps1 -Step runlocked -Rev B -Study FinalB20 -Torque 20 -StripMm 0.04 -Csv "$PWD\results\fea\revB_locked_20Nm_nodes.csv"
   ```
   - The script prints the per-roller forces, torque balance, peak and bulk stresses, and the race opening at every contact. It then writes the nodal CSV.
   - Each study name can only be used once per assembly.
4. **Draw the plots:**
   ```powershell
   python python\plot_fea.py results\fea\revB_locked_20Nm_nodes.csv --rev B
   python python\make_figures.py
   ```
5. **Build the application concepts and their README panels:**
   ```powershell
   powershell -ExecutionPolicy Bypass -File solidworks\run_fea.ps1 -Step concepts -Asm "$env:TEMP\OneWayWheel\FW_Freewheel_Assembly.sldasm" -Dir "$env:TEMP\OneWayApps"
   python python\crop_images.py "$env:TEMP\OneWayApps\App1_HillHolderWheel_trimetric.png" docs\img\app_hillholder_3d.png
   python python\compose_apps.py
   ```
   - `concepts` writes a trimetric and a front render of each concept to the output folder.
   - `crop_images.py` takes source/destination pairs, so repeat the pair for each render. The six `docs/img/app_*_3d.png` / `app_*_front.png` files are the inputs.
   - `compose_apps.py` whitens the background and builds the overview and per-application panels.

### Scripting notes (SOLIDWORKS COM)
- **Late binding from PowerShell.** Plain `$sw.Method()` calls fail with `TYPE_E_ELEMENTNOTFOUND`. Compile a small C# helper against the interop DLLs in `api\redist` (that is what `run_fea.ps1` does), or use `[System.__ComObject].InvokeMember`.
- **Case-insensitive names.** PowerShell can't reach C# static fields whose names differ only in case (`Rr` and `rr`), so give them distinct names.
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
│   ├── build_freewheel.ps1   # parametric CAD build (Rev B parameters, Rev A in brackets)
│   ├── run_fea.ps1           # launcher: build, run, analyze, export (-Rev A | B)
│   ├── FwFea.cs              # C# helper: slice models, studies, loads, results, CSV export, images
│   └── Concepts.cs           # C# helper: application concept assemblies around Rev B
├── python/
│   ├── handcalc.py           # two-force roller + Hertz hand calc, design screening
│   ├── make_figures.py       # wedge geometry and torque-capacity figures
│   ├── plot_fea.py           # FEA contour plots from the nodal CSV
│   ├── crop_images.py        # trims the SOLIDWORKS background off rendered images
│   └── compose_apps.py       # white-background application panels for the README
├── cad/
│   ├── FW_*.SLDPRT / .SLDASM # Rev B: hub, wheel, Ø8 roller, side plate, assembly
│   ├── fea_locked/           # Rev B locked-state FEA slice (hub, wheel, assembly with studies)
│   ├── applications/         # concept assemblies: hill-holder wheel, winch drum, gearless ratchet
│   └── revA/                 # Rev A design, its FEA slice and the contact-slice parts
├── docs/img/                 # model images and plots (revA_ / revB_ prefixes)
├── results/
│   ├── handcalc.md           # hand calculation, Rev A vs Rev B, candidates
│   └── fea/                  # FEA summary, logs and nodal CSVs for both revisions
└── README.md
```

## Assumptions and limitations
- **Linear elastic, no plasticity.** Stresses above yield are not physical.
- **Plane strain.** The load is taken as uniform along the roller. Roller end effects, crowning and misalignment are left out. Real dowel pins have chamfered ends, which avoids the worst edge loading.
- **Rollers are not modelled.** Their forces come from the two-force-member hand calc, which assumes the rollers stick. That holds while μ > tan(α/2) = 0.061.
- **Uniform strip loads.** The contact load is uniform over the 2b strip, not the elliptical Hertz distribution. Peak contact stresses are therefore within about ±4%, and the hand calc is the reference for them.
- **Six equal rollers.** Load sharing assumes perfect geometry, which is why the ±0.02 mm tolerance matters.
- **Materials are a specification.** The hardened-race values (fatigue limit 1,500 MPa, static limit 4,000 MPa, core Sy ≈ 860 MPa) are typical published values, not tested ones. The FEA itself uses only E and ν.
- **Lock angle.** It uses a linearised contact compliance at 20 N·m. Hertz contact stiffens slightly with load.
- **Not modelled:** side plates, M4 holes and pocket fillets. They sit away from the load path.

## Coordinate system
+Z is the wheel axis; the front view looks down −Z. The hub starts at Z = 0. Roller 1 is at the top (+Y). The wheel turning counter-clockwise about +Z, viewed from the front, is the locking direction.

## Roadmap
- [x] Parametric CAD of hub, wheel, rollers, side plates and assembly, scripted
- [x] Hertz contact hand calculation and torque capacity
- [x] Lock-load FEA scripted end to end (model, study, loads, mesh, results, CSV)
- [x] Locked-state FEA with mesh study and agreement with the hand calc
- [x] Bulk stress limit and lock angle including race compliance
- [x] Rev B durability update: Ø60 bore, Ø8 rollers, hardened-race spec, fillets, dirt shield, verified by FEA
- [x] Application concept models (hill-holder wheel, winch drum, gearless ratchet)
- [ ] Application duty cycle and shaft size
- [ ] Rev B prototype, lock-angle and proof-load test
- [ ] Engagement and release simulation in a full contact solver

## Applications

Concept models showing where the Rev B clutch could be used. They are built in SOLIDWORKS by [`solidworks/Concepts.cs`](solidworks/Concepts.cs) around the Rev B assembly and saved in [`cad/applications/`](cad/applications/). Each one is checked against the Rev B rating of **54 N·m for repeated locking**. They are sketch-level: brackets, tires and handles are placeholders, not designed parts.

<p align="center"><img src="docs/img/app_overview.png" width="100%" alt="Application concept models"></p>

| Application | Load at the clutch | Margin vs 54 N·m | Still needed for a real product |
|---|---|---|---|
| [Hill-holder caster](#hill-holder-caster) | ≈ 3 N·m per wheel (100 kg cart, 6° ramp, 2 locked Ø126 wheels) | ≈ 18× | A release lever for deliberate rolling back |
| [Winch / hoist backstop](#winch--hoist-backstop) | ≈ 26 N·m (50 kg on the Ø108 drum) | ≈ 2× | A lowering brake: the clutch holds the load but cannot let it down |
| [Gearless ¼" ratchet](#gearless-quarter-inch-ratchet-scaled-concept) | 5–30 N·m by hand | Separate, smaller clutch: ≈ 10 N·m unlimited life, ≈ 75 N·m static | A reversing cage, and shorter pockets with wire springs |

### Hill-holder caster

<p align="center"><img src="docs/img/app_hillholder_panel.png" width="95%" alt="Hill-holder caster concept"></p>

- **Setup:** the clutch is the wheel hub, fixed to the fork on a Ø12 axle, with a tire pressed over the wheel.
- **Behaviour:** pushing the cart up the ramp turns the wheel clockwise, so it freewheels silently. Rolling back turns it counter-clockwise, so it locks within about 0.2°.
- **Also fits:** wheelchair hill-holders, which see about 15 N·m on a Ø600 wheel, and hand trucks and carts on loading ramps.

### Winch / hoist backstop

<p align="center"><img src="docs/img/app_winch_panel.png" width="60%" alt="Winch backstop concept"></p>

- **Setup:** the wheel's outer surface becomes the rope drum between two flanges, and the hub is bolted to the frame.
- **Behaviour:** the hanging load pulls the drum counter-clockwise, the locking direction, so it holds with no power and no pawl to engage.
- **Also fits:** robot climbers and anti-backdrive (≈ 13.5 N·m for a 55 kg robot on a Ø50 spool), boat-trailer winches and conveyor backstops.

### Gearless quarter-inch ratchet (scaled concept)

<p align="center"><img src="docs/img/app_ratchet_panel.png" width="75%" alt="Gearless ratchet concept"></p>

- **Setup:** a scaled-down clutch, not Rev B. A hexagonal inner race (the compact form of the six ramp flats) carries six Ø5 rollers inside a Ø26 bore and drives the ¼" square drive.
- **Behaviour:** it locks with almost no handle swing, against 5° for a 72-tooth ratchet, which helps in tight spaces.
- **Limits:** about 10 N·m for unlimited contact life and 75 N·m static (from `handcalc.py`). That suits ¼" drives and ratcheting screwdrivers, not ½" work.

**Other fits for the current size:**
- lever-driven indexing feeds (paper, wire, film);
- quiet freewheels for kids' bikes, scooters and exercise flywheels;
- overrunning clutches that let a hand crank and a motor share one shaft.

## Author
Thomas Dean, Mechanical Engineering, Loyola Marymount University
