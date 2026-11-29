# One-Way Wheel: Roller-Clutch Freewheel Design and Lock-Load FEA (SolidWorks)

A wheel that rolls freely one way and locks the other way, with no gears and no ratchet teeth. Six rollers wedge between flat ramps on a fixed hub and the bore of the wheel. Scripts drive SOLIDWORKS through its COM API to:
- build every part and the assembly from a table of design parameters
- set up and run a SOLIDWORKS Simulation study of the wheel locked under torque

There were two design goals:
- **Easy to manufacture.** The hub is a turned disc with six straight flats, and the rollers are off-the-shelf dowel pins.
- **Lock with as little reverse rotation as possible.** Springs keep every roller touching both races, so the wheel locks after only elastic deflection, not a full ratchet tooth.

**Current status:**
- **CAD and hand calculation: done.** The design carries about **24 N·m** before the normalized 4340 races first yield, and about **240 N·m** with hardened races. It locks after about **0.1°** of reverse rotation.
- **FEA: no converged lock torque yet.** The model was cut down to a 1 mm plane-strain slice to keep the tet mesh small (58k nodes, 26 s per linear solve). See [FEA status](#fea-status) and [Next steps](#next-steps).

<p align="center"><img src="docs/img/freewheel_iso.png" width="80%" alt="Assembled one-way wheel"></p>

**Contents:** [Overview](#overview) · [Workflow](#workflow) · [How it works](#how-it-works) · [Design](#design) · [Load case](#load-case) · [Method](#method) · [Results](#results) · [Why a roller clutch](#why-a-roller-clutch-and-not-a-ratchet) · [Next steps](#next-steps) · [How to run](#how-to-run) · [Limitations](#assumptions-and-limitations) · [Roadmap](#roadmap)

## Overview

| | |
|---|---|
| **Tool** | SOLIDWORKS 2026 + SOLIDWORKS Simulation (COM API, scripted from PowerShell / C#), Python for figures |
| **Mechanism** | 6-roller ramp-type roller clutch (freewheel) |
| **Wheel** | Ø100 mm OD × 20.4 mm wide, Ø50 mm bore (outer race) |
| **Hub** | Ø49.8 mm lands × 20.6 mm wide, 6 ramp flats, Ø12 D-bore |
| **Rollers** | 6 × Ø6 × 20 mm hardened dowel pins (ISO 8734) |
| **Wedge angle** | 7.0° between ramp and bore at the roller |
| **Material (model)** | AISI 4340 steel, normalized (E = 205 GPa, ν = 0.32, Sy = 710 MPa) |
| **FEA model** | 1 mm axial slice of the cross-section, plane strain, quadratic tets |
| **Analysis** | Static, no-penetration contact with friction μ = 0.10, roller spring preload |
| **Units** | mm, N, MPa |

## Workflow

```mermaid
flowchart LR
    A["Design parameters<br/>α = 7°, Ø50 bore, Ø6 rollers"] --> B["build_freewheel.ps1<br/>parts + assembly"]
    A --> C["Hand calc<br/>two-force roller + Hertz"]
    B --> D["Slice model<br/>1 mm, plane strain"]
    D --> E["Simulation study<br/>contact sets, spring preload,<br/>OD rotation"]
    E --> F["Torque from reactions<br/>stress by part"]
    C --> G{"Locks one way only,<br/>and matches hand calc?"}
    F --> G
    G -- Yes --> H["Harden races,<br/>prototype"]
    G -- No --> I["Fix model<br/>or geometry"]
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
| **Wheel** | Turned about its axis by a cylindrical-face fixture on the OD. Radial is free, so the wheel centres itself on the rollers |
| **Rollers** | Each roller has a no-penetration contact set against the ramp flats and the wheel bore, friction μ = 0.10. A spring force pushes it toward the narrow end of its wedge |
| **Slice** | Roller/slider fixtures on every flat face of the 1 mm slice give plane strain. Torque is scaled ×20 to the full 20 mm roller length |
| **Side plates** | Left out (they carry no lock load) |

The wheel is driven by a set rotation, not a torque. A torque on a wheel held only by rollers is unstable until the rollers engage. The torque the rollers carry is read back from the nodal reactions on the OD and the hub bore.

## Method

1. **Parametric CAD.** `build_freewheel.ps1` computes the ramp geometry from the wedge angle and roller size. It then sketches and extrudes every part through the SOLIDWORKS API and places the rollers at their lock position in the assembly.
2. **Hand calculation.**
   - The roller is a two-force member. The force on it acts along the line through its two contact points, which is 3.5° off each contact normal. That fixes the normal force for a given torque.
   - Hertz line-contact theory then gives the contact pressure, the contact width and the subsurface stress.
   - Details are in [`results/handcalc.md`](results/handcalc.md).
3. **Slice model.** The lock problem is the same at every point along the axle, so `FwFea.BuildSlice` rebuilds the hub, wheel and rollers as a 1 mm thick slice. Roller/slider fixtures on both faces turn it into a plane-strain model. Tet elements are expensive, and this cuts the mesh by roughly 3–6× compared with the full 3D assembly (see [Mesh](#mesh)).
4. **Simulation study.** `run_fea.ps1` and `FwFea.cs` create the study, contact sets, fixtures, roller spring forces and mesh controls. They then run the solver and post-process:
   - Torque = Σ (x·F_y − y·F_x) over the reaction nodes on the OD and on the hub bore. The two must balance.
   - Peak von Mises and minimum principal stress, sorted by part using node coordinates.
   - In a nonlinear study, torque at every load step, which gives a torque-vs-rotation curve (`python/plot_results.py`).

## Results

### Hand calculation at 20 N·m

| Quantity | Value |
|---|---|
| Tangential force per roller at the race | 133 N |
| Normal force per roller | **2,180 N** (109 N/mm of roller length) |
| Peak Hertz contact pressure, roller on flat (R = 3.00 mm) | **1,155 MPa** |
| Peak Hertz contact pressure, roller on bore (R_eff = 3.41 mm) | 1,083 MPa |
| Contact half-width | 0.060 mm |
| Peak subsurface von Mises (0.557 p₀ at 0.047 mm depth) | 645 MPa |
| Roller compression (both contacts) | ≈ 3 µm |
| Reverse rotation to lock (contact deflection only) | ≈ 2 × 10⁻³ rad (**0.1°**) |

### Torque capacity

Contact pressure grows with √T, so the allowable torque grows with the square of the allowable pressure.

| Race material | Allowable p₀ | Static torque limit | FOS at 20 N·m |
|---|---|---|---|
| AISI 4340 normalized (Sy = 710 MPa), first subsurface yield at p₀ = Sy / 0.557 | 1,275 MPa | **≈ 24 N·m** | 1.2 (on torque) |
| Hardened, ≥ 58 HRC (ISO 76 static line-contact limit) | 4,000 MPa | **≈ 240 N·m** | 12 |

<p align="center"><img src="docs/img/torque_capacity.png" width="70%" alt="Contact pressure vs torque"></p>
<p align="center"><sub><b>Peak contact pressure vs wheel torque.</b> The normalized races reach first subsurface yield just above the 20 N·m design torque. Hardened races raise the limit about 10×.</sub></p>

### FEA status

| Study | Model | Contact / loading | Mesh | Outcome |
|---|---|---|---|---|
| Drive_plus | Full 3D assembly | Global "no penetration" (API) | 0.3 mm on rollers | Out of memory: 5.2 M DOF |
| Lock_A / Lock_B / Free_B | Full 3D | Global "no penetration" (API) | 3 / 0.6 / 1.0 mm | **Invalid.** The same torque came back in both directions, so the rollers were silently **bonded** |
| Lock_D | Full 3D | Local sets, μ = 0.10, 0.002 rad | 356k nodes | *Slow convergence in equilibrium* after 30 min |
| Lock_E | Full 3D | Local sets, μ = 0.15, 0.0005 rad | 163k nodes | Same error (9 min) |
| Lock_S1 | **1 mm slice** | Local sets, μ = 0.10, 0.0015 rad | **58k nodes** | Solved in **26 s**, but **zero torque**: the rollers start with no contact pressure, so friction has nothing to grip |
| Lock_S2 | 1 mm slice | As S1 + 0.25 N spring per roller (5 N full length) | 58k nodes | Linear solver: slow-convergence error (346 s) |
| Lock_NL1 | 1 mm slice | As S2, nonlinear static, rotation in 10 steps | 58k nodes | Running |

#### Mesh

Every element here is a quadratic tet, so the model geometry is what controls the cost:

| Model | Nodes | Solve time |
|---|---|---|
| Full 3D, 0.3 mm rollers | ~1.7 M (5.2 M DOF) | Out of memory |
| Full 3D, 3 mm global / 0.6 mm rollers / 1.0 mm races | 163k | 9 min (no convergence) |
| **1 mm slice, 2 mm global / 0.4 mm rollers / 0.5 mm races** | **58k** | **26 s** (linear) |

The Hertz contact half-width is 0.06 mm, so neither model resolves the contact peak. That would need about 0.02 mm elements. For the contact peak the hand calc is the reference. The FEA's job is the lock behaviour (one-way torque, load sharing between rollers, lock stiffness) and the bulk ring and hub stresses.

### What the results mean

**Locking is not the risk; contact stress is.**
- The wedge needs only μ > tan 3.5° = 0.061 to hold, and oiled steel gives 0.08–0.10. So the clutch locks with margin, and more torque only seats the rollers harder.
- What limits torque is the 0.12 mm-wide contact patch under each roller. At 20 N·m, the 1,155 MPa peak pressure is just under first yield for **normalized** 4340.
- **Hardening the hub flats and the wheel bore** raises the static limit about 10×. It also matters for fatigue, because every lock cycles the same contact lines.

**The lock angle is tiny.** About 0.1° of reverse rotation, compared with 7.5° on average (15° worst case) for a 24-tooth ratchet. That meets the design goal of resisting reverse motion with as little angle as possible.

**What the FEA has shown so far.**
- **The spring is part of the mechanism, not a detail.** With the rollers placed exactly touching both races and no preload, the converged slice study carried zero torque. Coulomb friction is μ times the normal force, and the normal force starts at zero. A real clutch has the same need: the spring keeps the rollers in contact, and that first bit of contact pressure lets friction drag them into the wedge.
- **Frictional wedging is hard for a linear static solver.** Once the preload is in, the stick/slip state of each roller contact keeps flipping between iterations. A nonlinear study that ramps the rotation in steps is the standard fix, and that run is in progress.
- **Always run the reverse direction.** The early bonded runs carried the same torque both ways. A one-way clutch that locks both ways is not modelled as a clutch.

## Why a roller clutch and not a ratchet

| | Pawl and ratchet | Ramp roller clutch (this design) |
|---|---|---|
| Rotation before locking | Up to one tooth pitch (15° for a 24-tooth wheel) | Only elastic deflection (~0.1°) |
| Parts | Toothed wheel, pawl, pivot, spring | Hub with flats, dowel pins, springs |
| Manufacturing | Gear-like tooth profile | Turned diameters and straight flats |
| Noise and wear when freewheeling | Clicks; the pawl tip wears | Silent; the rollers roll |
| Failure mode | Tooth or pawl shear | Contact fatigue or brinelling of the races |

The roller clutch has two costs: it depends on friction, and it needs tight radial tolerances. If the wedge angle drifts above about 2·atan(μ), or the races get polished and oily enough to drop μ, the rollers slip instead of locking. A ratchet locks positively no matter what.

## Next steps

1. **Finish the nonlinear lock study** on the slice. Report the torque-vs-rotation curve, lock stiffness, load sharing between the six rollers, and ring and hub stresses, and compare with the hand calc.
2. **Run the free direction** (negative rotation) with the same spring preload. It should show near-zero drag torque and the rollers releasing.
3. **Harden the races.** At ≥ 58 HRC the static contact capacity rises about 10×. Then pick the design torque from the application.
4. **Build a prototype.** Measure the lock angle with a dial indicator and the slip torque with a torque wrench, then compare with the FEA.
5. **Fatigue check.** Repeated locking means contact fatigue on the hub flats. Size it with an ISO 281-style life estimate once the duty cycle is known.

## How to run

You need SOLIDWORKS 2026 with SOLIDWORKS Simulation (Professional or Premium for contact with friction) on Windows. Python 3 with matplotlib is used for the figures.

1. **Build the full CAD:**
   ```powershell
   powershell -ExecutionPolicy Bypass -File solidworks\build_freewheel.ps1 -OutDir "$env:TEMP\OneWayWheel"
   ```
   This writes `FW_Hub`, `FW_Wheel`, `FW_Roller_6x20`, `FW_SidePlate` and `FW_Freewheel_Assembly`. Use a short output path, and a new folder each time: SOLIDWORKS won't overwrite a file it still has loaded.
2. **Build the FEA slice and run the lock study:**
   ```powershell
   powershell -ExecutionPolicy Bypass -File solidworks\run_fea.ps1 -Step build
   powershell -ExecutionPolicy Bypass -File solidworks\run_fea.ps1 -Step run -Study Lock -U 0.0015 -Nonlinear -Steps 10
   ```
   - `-U` is the wheel rotation in **radians**: SOLIDWORKS reads the circumferential component of a cylindrical-face fixture as an angle. Positive is the locking direction.
   - `-Spring` sets the roller spring force on the slice (default 0.25 N, which is 5 N on a full roller).
   - Mesh sizes are set with `-GlobalMm`, `-RollerMm` and `-RaceMm`.
   - The script prints the torque at each step and the peak stresses by part.
3. **Plot torque vs rotation and redraw the hand-calc figures:**
   ```powershell
   python python\plot_results.py lock_log.txt --rot 0.0015 --out docs\img
   python python\make_figures.py
   ```

### Scripting notes (SOLIDWORKS COM)
- Plain late binding from PowerShell (`$sw.Method()`) fails with `TYPE_E_ELEMENTNOTFOUND`. Use `[System.__ComObject].InvokeMember`, or compile a small C# helper against the interop DLLs in `api\redist` (that is what `run_fea.ps1` does).
- To pass a null object argument from PowerShell (for example the `Callout` in `SelectByID2`), use `[Runtime.InteropServices.DispatchWrapper]::new([object]$null)`.
- In SOLIDWORKS 2026, `ContactManager.SetGlobalContact` and editing the global interaction **leave it bonded**. Define explicit no-penetration contact sets for each contacting pair instead.
- The Simulation API cannot create a 2D simplification study, so the slice is a thin 3D solid with roller/slider fixtures on its flat faces.
- The circumferential value of a cylindrical-face fixture is an **angle in radians**, even when the fixture's unit is mm.

## Repository structure

```
one-way-wheel-fea/
├── solidworks/
│   ├── build_freewheel.ps1   # parametric CAD build (parts + assembly)
│   ├── run_fea.ps1           # launcher: build slice, run, analyze, export plots
│   └── FwFea.cs              # C# helper: slice model, study setup, contact sets, springs, results
├── python/
│   ├── make_figures.py       # hand-calc figures (wedge geometry, torque capacity)
│   └── plot_results.py       # torque-vs-rotation plot from the study log
├── cad/
│   ├── FW_*.SLDPRT / .SLDASM # full design: hub, wheel, roller, side plate, assembly
│   └── slice/                # 1 mm FEA slice parts
├── docs/img/                 # model images and plots
├── results/                  # hand calculation
└── README.md
```

## Assumptions and limitations
- Linear elastic material, no plasticity, so stresses above yield are not physical.
- Plane strain: the slice assumes the load is the same along the roller, so roller end effects and crowning are left out.
- Element size at the contacts (0.4 mm) is about 3× the Hertz contact width. **The FEA does not resolve the contact peak.** That number comes from the Hertz hand calculation.
- One friction coefficient (μ = 0.10) everywhere. Lubrication and surface finish change it, and the lock margin depends on it.
- The spring is modelled as a constant force on each roller, not a spring stiffness.
- Side plates and the M4 holes are left out of the FEA (they carry no lock load).

## Coordinate system
+Z is the wheel axis; the front view looks down −Z. The hub starts at Z = 0. Roller 1 is at the top (+Y). The wheel turning counter-clockwise about +Z, viewed from the front, is the locking direction.

## Roadmap
- [x] Parametric CAD of hub, wheel, rollers, side plates and assembly, scripted
- [x] Hertz contact hand calculation and torque capacity
- [x] Lock-load FEA setup scripted (study, contact sets, fixtures, mesh, torque extraction)
- [x] Plane-strain slice model: mesh cut to 58k nodes, linear solve in 26 s
- [x] Roller spring preload in the FEA
- [ ] Converged frictional lock study (nonlinear static, torque vs rotation)
- [ ] Free-direction study to confirm one-way behaviour
- [ ] Hardened-race material and design torque from the application
- [ ] Fine-mesh contact model to confirm the Hertz peak
- [ ] Prototype and lock-angle test

## Author
Thomas Dean, Mechanical Engineering, Loyola Marymount University
