# One-Way Wheel: Roller-Clutch Freewheel Design and Lock-Load FEA (SolidWorks)

A wheel that rolls freely in one direction and locks in the other, with no gears or ratchet teeth. Rollers wedge between flat ramps on a fixed hub and the wheel's bore. Two scripts drive SOLIDWORKS through its COM API:
- One builds every part and the assembly from a table of design parameters.
- The other sets up and runs a SOLIDWORKS Simulation study of the wheel locked under torque.

The goal was a one-way wheel that is **easy to manufacture** and **locks with as little reverse rotation as possible**. A roller clutch fits both:
- **Easy to manufacture:** the hub is a turned disc with six straight flats, and the rollers are off-the-shelf dowel pins.
- **Small lock angle:** springs keep every roller touching both surfaces, so the wheel locks after only elastic deflection instead of a full ratchet tooth.

**Current status:** the CAD and the hand calculation are done. The design carries about **24 N·m** before the 4340-normalized races first yield, and about **240 N·m** with hardened (≥ 58 HRC) races. It locks after roughly **0.1°** of reverse rotation. The SOLIDWORKS Simulation lock study with frictional roller contact does **not converge yet** in a linear static study. See [Results](#results) and [Next steps](#next-steps).

**Contents:** [Overview](#overview) Â· [How it works](#how-it-works) Â· [Design](#design) Â· [Load case](#load-case) Â· [Method](#method) Â· [Results](#results) Â· [Why a roller clutch](#why-a-roller-clutch-and-not-a-ratchet) Â· [Next steps](#next-steps) Â· [How to run](#how-to-run) Â· [Limitations](#assumptions-and-limitations) Â· [Roadmap](#roadmap)

## Overview

| | |
|---|---|
| Tool | SOLIDWORKS 2026 + SOLIDWORKS Simulation (COM API, scripted from PowerShell / C#) |
| Mechanism | 6-roller ramp-type roller clutch (freewheel) |
| Wheel | Ã˜100 mm OD Ã— 20.4 mm wide, Ã˜50 mm bore (outer race) |
| Hub | Ã˜49.8 mm lands Ã— 20.6 mm wide, 6 ramp flats, Ã˜12 D-bore |
| Rollers | 6 Ã— Ã˜6 Ã— 20 mm hardened dowel pins (ISO 8734) |
| Wedge angle | 7.0Â° between ramp and bore at the roller |
| Material (model) | AISI 4340 steel, normalized (E = 205 GPa, Î½ = 0.32, Sy = 710 MPa) |
| Analysis | Linear-elastic static, no-penetration contact with friction Î¼ = 0.10 |
| Units | mm, N, MPa |

<p align="center"><img src="docs/img/freewheel_iso.png" width="45%"> <img src="docs/img/freewheel_front_section.png" width="45%"></p>
<p align="center"><em>Left: assembled wheel. Right: front view with the near side plate hidden, showing the six rollers in their ramp pockets.</em></p>

## How it works

The hub is held still on its shaft. Each roller sits on a flat ramp, and the gap between that flat and the wheel bore narrows in one direction. A small spring behind each roller pushes it toward the narrow end, so the roller always touches both surfaces.

- **Wheel turns clockwise** (viewed from the front): friction rolls each roller toward the wide end of its wedge. The rollers unload and the wheel spins freely.
- **Wheel turns counter-clockwise:** friction drags each roller into the narrow end of the wedge. The rollers jam between ramp and bore and the wheel locks.

The lock is self-energizing as long as the wedge angle Î± satisfies tan(Î±/2) < Î¼. With Î± = 7Â°, tan(3.5Â°) = 0.061, which is below Î¼ â‰ˆ 0.08â€“0.10 for oiled steel on steel. More torque pushes the rollers harder into the wedge, and the wedge does not slip.

## Design

All geometry comes from the parameter block at the top of [`solidworks/build_freewheel.ps1`](solidworks/build_freewheel.ps1).

| Item | Value | Why |
|---|---|---|
| Ramp distance from centre, d | (R_race âˆ’ r)Â·cos Î± âˆ’ r = 18.836 mm | Places the roller's lock point at exactly Î± = 7Â° |
| Roller lock position along ramp | (R_race âˆ’ r)Â·sin Î± = 2.68 mm | |
| Radial gap with the roller in its free position | 0.16 mm | Lets the roller unload in the free direction |
| Spring pocket | 4.4 mm between roller and pocket wall | Fits a ~Ã˜3 Ã— 6 mm compression spring or a 4 mm silicone cord |
| Hub lands | Ã˜49.8 mm (0.1 mm radial clearance) | The lands double as a plain bushing that centres the wheel |
| Side plates | Ã˜60 Ã— 2 mm, 3 Ã— M4 on a Ã˜30 PCD | Keep the rollers and springs in axially |

**Tolerance sensitivity.** An error of Â±0.05 mm in the ramp distance changes Î± by about Â±0.9Â°. Hold the ramp flats and the wheel bore to about Â±0.02 mm to keep Î± between 6Â° and 8Â°.

**Manufacturing.**
- Hub: turn it, then mill or wire-EDM the six straight flats.
- Wheel: a turned ring, with a ground or honed bore.
- Rollers: bought as standard dowel pins.
- Side plates: laser-cut or waterjet-cut sheet.
- No gear cutting anywhere.

## Load case

| | |
|---|---|
| Design torque | **20 N·m** on the wheel in the locking direction (400 N at the 50 mm rim) |
| Hub | Fixed on the D-bore (cylinder + flat) |
| Wheel | Turned about its axis through a cylindrical-face fixture on the OD. Radial is free so the wheel centres itself on the rollers; axial is fixed |
| Contact | Each roller has a no-penetration contact set against the six ramp flats and the wheel bore, with friction μ (0.10 nominal) |
| Side plates | Suppressed (they carry no lock load) |

The wheel is driven by a set rotation rather than a torque. A torque on a wheel held only by rollers is unstable until the rollers engage. The torque the rollers carry is then read back from the nodal reactions on the OD and the hub bore.

## Method

1. **Parametric CAD.** `build_freewheel.ps1` computes the ramp geometry from the wedge angle and roller size, then sketches and extrudes every part through the SOLIDWORKS API. It places the rollers at their lock position in the assembly.
2. **Hand calculation.** The roller is a two-force member: the force on it acts along the line through its two contact points, which lies 3.5° off each contact normal. That fixes the normal force for a given torque. Hertz line-contact theory then gives the contact pressure, the contact width and the subsurface stress. Details are in [`results/handcalc.md`](results/handcalc.md).
3. **FEA.** `run_fea.ps1` and `FwFea.cs` create the study and the contact sets, apply the fixtures, mesh with blended curvature-based elements, run the solver, and post-process:
   - Torque = Σ (x·F_y − y·F_x) over the reaction nodes on the OD and on the hub bore. The two must balance.
   - Peak von Mises and minimum principal stress, sorted by part using node coordinates.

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

Contact pressure scales with √T, so the allowable torque scales with the square of the allowable pressure.

| Race material | Allowable p₀ | Static torque limit | FOS at 20 N·m |
|---|---|---|---|
| AISI 4340 normalized (Sy = 710 MPa). First subsurface yield at p₀ = Sy / 0.557 | 1,275 MPa | **≈ 24 N·m** | 1.2 (on torque) |
| Hardened, ≥ 58 HRC (ISO 76 static line-contact limit) | 4,000 MPa | **≈ 240 N·m** | 12 |

### FEA status

| Study | Contact | Input | Outcome |
|---|---|---|---|
| Drive_plus | Global "no penetration" (API) | 0.15 rad | Out of memory: 5.2 M DOF with a 0.3 mm roller mesh |
| Lock_A / Lock_B / Free_B | Global "no penetration" (API) | ±0.15 and ±0.002 rad | **Invalid.** The same torque came back in both directions, so the rollers were silently **bonded**. The global-contact API call did not take effect |
| Lock_D | Local no-penetration sets, μ = 0.10 | 0.002 rad | Stopped after 51 contact iterations (30 min): *slow convergence in equilibrium satisfaction* |
| Lock_E | Local no-penetration sets, μ = 0.15, coarser mesh | 0.0005 rad | Same convergence error (9 min) |

### What the results mean

**Locking is not the risk; contact stress is.** The wedge needs only μ > tan 3.5° = 0.061 to hold, and oiled steel gives 0.08–0.10. So the clutch locks with margin, and more torque only seats the rollers harder. What limits torque is the 0.12 mm-wide contact patch under each roller.
- At 20 N·m, the peak contact pressure of 1,155 MPa is just under first yield for **normalized** 4340. With soft races the design works for about 20 N·m with almost no margin.
- **Hardening the hub flats and the wheel bore** raises the static limit about 10×. Hardening also matters for fatigue, because every lock cycles the same contact lines.

**The lock angle is tiny.** About 0.1° of reverse rotation, compared with 7.5° on average (15° worst case) for a 24-tooth ratchet. That meets the design goal of resisting reverse motion "with as little angle as possible".

**Why the FEA does not converge yet.** The lock depends entirely on friction holding the roller in the wedge. In a linear static study, SOLIDWORKS solves stick and slip with an iterative contact algorithm. Each roller has two line contacts, and with these only a fraction of an element wide, the contact status keeps flipping between iterations. The solver message recommends lowering μ, but that only moves the rollers closer to slipping. A **nonlinear** study, which ramps the load in increments, or a fine-meshed **2D plane-strain slice** of one roller are the standard fixes (see Next steps). The bonded runs are still useful as a lesson: always run the reverse direction. A one-way clutch that carries the same torque both ways is not modelled as a clutch.

## Why a roller clutch and not a ratchet

| | Pawl and ratchet | Ramp roller clutch (this design) |
|---|---|---|
| Rotation before locking | Up to one tooth pitch (15Â° for a 24-tooth wheel) | Only elastic deflection (see results) |
| Parts | Toothed wheel, pawl, pivot, spring | Hub with flats, dowel pins, springs |
| Manufacturing | Gear-like tooth profile | Turned diameters and straight flats |
| Noise and wear when freewheeling | Clicks; the pawl tip wears | Silent; the rollers roll |
| Failure mode | Tooth or pawl shear | Contact fatigue or brinelling of the races |

The cost of the roller clutch is that it depends on friction and on tight radial tolerances. If the wedge angle drifts above about 2Â·atan(Î¼), or the races get polished and oily enough to drop Î¼, the rollers slip instead of locking. A ratchet locks positively no matter what.

## Next steps

1. **Harden the races.** At â‰¥ 58 HRC the static contact capacity rises about 10Ã— (see results). Then pick the design torque from the application.
2. **Get the frictional lock study to converge.** Switch to a nonlinear static study with the rotation ramped in 10–20 steps, or model a 2D plane-strain slice of one roller with a 0.01 mm contact mesh. Then compare the lock stiffness and the ring and hub stresses with the hand calc.
3. **Check the free direction under spring preload**, using the real spring force, to confirm the drag torque and that the rollers release.
4. **Build a prototype.** Measure the lock angle with a dial indicator and the slip torque with a torque wrench, then compare to the FEA.
5. **Fatigue check.** Repeated locking is contact fatigue on the hub flats, so size it with a Lundbergâ€“Palmgren / ISO 281-style life estimate once the duty cycle is known.

## How to run

You need SOLIDWORKS 2026 with SOLIDWORKS Simulation (Professional or Premium for contact with friction) on Windows.

1. **Build the CAD:**
   ```powershell
   powershell -ExecutionPolicy Bypass -File solidworks\build_freewheel.ps1 -OutDir "$env:TEMP\OneWayWheel"
   ```
   This writes `FW_Hub`, `FW_Wheel`, `FW_Roller_6x20`, `FW_SidePlate` and `FW_Freewheel_Assembly`. Use a short output path, and a new folder each time: SOLIDWORKS won't overwrite a file it still has loaded.
2. **Run the lock study:**
   ```powershell
   powershell -ExecutionPolicy Bypass -File solidworks\run_fea.ps1 -Step prepare -Dir "$env:TEMP\OneWayWheel"
   powershell -ExecutionPolicy Bypass -File solidworks\run_fea.ps1 -Step run -Study Lock -U 0.0005 -Dir "$env:TEMP\OneWayWheel"
   ```
   `-U` is the wheel rotation in **radians**: SOLIDWORKS reads the circumferential component of a cylindrical-face fixture as an angle. Positive `-U` is the locking direction. The script prints the torque reaction and the peak stresses by part.

### Scripting notes (SOLIDWORKS COM from PowerShell)
- Plain late binding (`$sw.Method()`) fails with `TYPE_E_ELEMENTNOTFOUND`. Use `[System.__ComObject].InvokeMember`, or compile a small C# helper against the interop DLLs in `api\redist` (that is what `run_fea.ps1` does).
- To pass a null object argument (for example the `Callout` in `SelectByID2`), use `[Runtime.InteropServices.DispatchWrapper]::new([object]$null)`.
- In SOLIDWORKS 2026, `ContactManager.SetGlobalContact` and editing the global interaction **leave it bonded**. Define explicit no-penetration contact sets for each contacting pair instead.
  The giveaway was a lock study that carried the same torque in both directions.

## Repository structure
```
one-way-wheel-fea/
â”œâ”€â”€ solidworks/
â”‚   â”œâ”€â”€ build_freewheel.ps1   # parametric CAD build (parts + assembly)
â”‚   â”œâ”€â”€ run_fea.ps1           # Simulation study driver
â”‚   â””â”€â”€ FwFea.cs              # C# helper: study setup, contact sets, torque and stress extraction
â”œâ”€â”€ cad/                      # SOLIDWORKS parts and assembly
â”œâ”€â”€ docs/img/                 # model images and result plots
â”œâ”€â”€ results/                  # hand calculation and study summaries
â””â”€â”€ README.md
```

## Assumptions and limitations
- Linear elastic, small displacement. No plasticity, so stresses above yield are not physical.
- Rigid-body motion of the rollers is stabilised with soft springs. The spring preload on the rollers is not modelled.
- Element size at the contacts (0.6 mm on the rollers) is about 5Ã— the Hertz contact width. **The FEA does not resolve the contact peak.** That number comes from the Hertz hand calculation; the FEA gives the load sharing, lock stiffness and ring and hub stresses.
- One friction coefficient (Î¼ = 0.10) everywhere. Lubrication and surface finish change it, and the lock margin depends on it.
- Side plates were left out (suppressed) because they carry no lock load.

## Coordinate system
+Z is the wheel axis; the front view looks down âˆ’Z. The hub starts at Z = 0. Roller 1 is at the top (+Y). The wheel turning counter-clockwise about +Z, viewed from the front, is the locking direction.

## Roadmap
- [x] Parametric CAD of hub, wheel, rollers, side plates and assembly, scripted
- [x] Hertz contact hand calculation and torque capacity
- [x] Lock-load FEA setup scripted (study, contact sets, fixtures, mesh, torque extraction)
- [ ] Converged frictional lock study (nonlinear static, incremental load)
- [ ] Free-direction study to confirm one-way behaviour
- [ ] Spring model and drag torque in the free direction
- [ ] Hardened-race material and design torque from the application
- [ ] Fine-mesh 2D contact slice to confirm the Hertz peak
- [ ] Prototype and lock-angle test

## Author
Thomas Dean, Mechanical Engineering, Loyola Marymount University

