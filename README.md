# FourBar

A Windows Forms app (C#, .NET 10) for planar four-bar linkages: drag a mechanism and watch it move, draw a path and let the program find a linkage that follows it, or solve gate puzzles by shaping the coupler curve.

![Main window](docs/img/main.png)

## Features

| Feature | What it does |
| --- | --- |
| Live analysis | Grashof type, rocker range, dead points, transmission angle, velocity and acceleration charts, updated while you drag |
| Direct editing | Drag joint B, the coupler point P or the pivot O4 on the drawing; zoom, pan and step the crank |
| Path synthesis | Draw a closed loop with the mouse; a background search returns a four-bar whose coupler point traces it |
| Function synthesis | Three input/output angle pairs to link lengths (Freudenstein), with branch-defect detection |
| Gate challenge | Numbered puzzles: shape the linkage until its coupler curve passes through five gates |
| Design library | Save, preview, rename, import and compare designs stored as small text files |
| Output | One-page printed report with preview, 360-step CSV table, PNG picture |

### Path synthesis

![Path synthesis](docs/img/path-synthesis.png)

### Gate challenge

![Gate challenge](docs/img/challenge.png)

### Function synthesis, design library, comparison

![Function synthesis](docs/img/function-synthesis.png)

![Design library](docs/img/library.png)

![Comparison](docs/img/compare.png)

### Printed report

<img src="docs/img/report.png" alt="One-page report" width="560">

## Build and run

Requires Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or newer.

```powershell
dotnet run --project src/FourBar -c Release
```

Two command-line modes:

```powershell
# run all checks and write the result to a file (exit code 0 = all passed)
dotnet run --project src/FourBar -c Release -- --selftest "$PWD\selftest.txt"

# open every window with real data and save the pictures used in this page
dotnet run --project src/FourBar -c Release -- --shot "$PWD\docs\img"
```

## User guide

### Main window

Set the link lengths with the number boxes or sliders (ground `d`, crank `r2`, coupler `r3`, rocker `r4`), and the coupler point by its distance from joint A and its angle from the coupler. "Crossed assembly" switches to the other way the same four links can be put together. The analysis panel and the three chart tabs follow every change. Clicking a chart moves the crank to that angle.

| Mouse or key | Action |
| --- | --- |
| Left-drag empty space or joint A | Turn the crank |
| Left-drag joint B | Change coupler and rocker length |
| Left-drag point P | Move the coupler point |
| Left-drag pivot O4 | Change the ground link |
| Wheel / right-drag / Home | Zoom / pan / reset the view |
| Arrow keys (with Shift) | Step the crank by 1° (10°) |
| Space | Play or pause |
| F1 | Help |

Keys act on the drawing after you click it. The colour of the coupler shows the transmission angle: green at 40° or more, orange from 30°, red below 30°.

### Menus

| Command | Keys |
| --- | --- |
| New, open, save design | Ctrl+N, Ctrl+O, Ctrl+S |
| Design library | Ctrl+L |
| Export CSV, export PNG | Ctrl+E, Ctrl+G |
| Print report, print preview | Ctrl+P, Ctrl+Shift+P |
| Path synthesis | Ctrl+D |
| Function synthesis | Ctrl+M |
| Compare with a design file | Ctrl+K |
| Gate challenge | Ctrl+J |

The **Examples** menu loads classic mechanisms, including the Hoeken and Chebyshev straight-line linkages.

### Finding a mechanism for a path

1. Draw a closed loop, pick a built-in shape, or copy the coupler curve of the current design.
2. Choose the smallest acceptable transmission angle and the search effort.
3. Press **Find mechanism**. The best design so far is animated while the search runs; **Stop** keeps it.
4. **Use this mechanism** loads it into the main window with your path shown dashed.

### Gate challenge

Each puzzle number always gives the same five gates. Drag joint B, point P and pivot O4, and set the crank length, until the coupler curve goes through every gate. A gate passed counts fully, a near miss counts in part, and 100 means all five. **Show a solution** displays the hidden linkage the gates were taken from.

## How it works

### Position, velocity, acceleration

With the crank angle θ2 given, the loop closure

```
r2·e^(iθ2) + r3·e^(iθ3) = d + r4·e^(iθ4)
```

is solved by intersecting two circles (which selects the assembly branch) and then polished with Newton-Raphson. Differentiating the two scalar equations once gives a 2×2 linear system for ω3 and ω4; differentiating twice gives the same matrix with a new right-hand side for α3 and α4.

### Function synthesis

Freudenstein's equation `-K1·cos φ + K2·cos ψ + K3 = cos(φ - ψ)` with `K1 = d/r4`, `K2 = d/r2` is linear in the three unknowns, so three angle pairs give a 3×3 system. The solved lengths are then tested on both assembly branches; if no single branch reaches all three pairs, the window reports the branch defect.

### Path synthesis

A coupler curve keeps its shape when the mechanism is moved, rotated or scaled, so only five numbers (ground, coupler, rocker and the coupler point, with the crank fixed at 1) and the branch are searched. For each candidate the best position, rotation and scale have a closed form: with both curves as centred complex sequences `z` (candidate) and `w` (target), the least-squares similarity is `a = Σ conj(z)·w / Σ|z|²`, tried for every cyclic shift and both directions. The shape is searched with differential evolution (evaluated in parallel) and refined with Nelder-Mead; poor transmission angles are penalised.

## Project layout

| File in `src/FourBar` | Content |
| --- | --- |
| `Kinematics.cs` | Linkage model, solver, analysis, Freudenstein synthesis |
| `PathSynthesis.cs` | Curve resampling, fitting and the search |
| `Challenge.cs` | Puzzle generation and scoring |
| `DesignStore.cs` | Design files and the library folder |
| `MechanismView.cs`, `ChartRenderer.cs` | Drawing, shared by screen, picture export and printer |
| `MainForm.cs`, `PathForm.cs`, `SynthesisForm.cs`, `LibraryForm.cs`, `CompareForm.cs`, `ChallengeForm.cs` | Windows |
| `CanvasPanel.cs`, `PlotPanel.cs`, `PreviewPanel.cs`, `Motion.cs` | Interactive controls and animation |
| `ReportPrinter.cs` | The printed report |
| `SelfTest.cs`, `InteractionTest.cs`, `ScreenShots.cs` | Checks and documentation pictures |

The windows are built in code (no designer files).

## Tests

The self test covers loop closure on random linkages, velocity and acceleration against numerical derivatives, Grashof classification, dead points, both synthesis methods, the design file format, the printed page, the puzzle rules, and mouse and keyboard handling on the real controls. Latest result: [docs/selftest-result-2026-11-27.txt](docs/selftest-result-2026-11-27.txt) (50 checks passed).
