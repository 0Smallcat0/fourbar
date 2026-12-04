# `FourBar.exe --solve` — mechanism analysis for AI callers

```
FourBar.exe --solve problem.json result.json
```

Exit code 0 = solved, 2 = some pose did not converge, 1 = input error (message in `result.json` → `error`). No window opens. The problem is a set of planar **vector loops**, the same form the course solutions use (Σ ±r_i e^{iθ_i} = 0); each vector length or angle is a constant, the input, or an unknown. Any number of loops, revolute and prismatic joints, rolling contact and rigid angle offsets are covered. Solver: Newton–Raphson with an analytic Jacobian (the initial guess picks the assembly branch); first- and second-order kinematic coefficients from the Jacobian; every pose is cross-checked by central finite differences.

## Problem file

| key | meaning |
| --- | --- |
| `title` | free text |
| `length_unit` | `m`, `cm`, `mm` or `in` (default `m`); masses kg, inertias kg·m², forces N, torques N·m always SI |
| `vectors` | `{name: {"len": slot, "ang": slot}}`. A slot is a number (constant; angles in degrees) or a variable `"t3"`, `"-t3"`, `"t3+90"`, `"t3-20"` (offset in degrees for angles, length units for lengths). A variable used in an angle slot is an angle variable, in a length slot a length variable (not both). |
| `loops` | `["r2 - r4 - r1 - r3"]`: signed sums of vector names equal to zero (2 equations each) |
| `relations` | extra scalar equations, 1 each: `{"type":"linear","terms":{"t2":1,"t3":-2},"rhs":0}` (angles in rad); `{"type":"rolling","a":"t2","ra":5,"a0":0,"b":"t3","rb":3,"b0":0,"sign":-1}` meaning ra(a−a0) = sign·rb(b−b0) (a length variable with rb=1 gives a rack); `{"type":"angle_offset","a":"t4","b":"t5","offset":30}` meaning b = a + 30°. |
| `input` | `{"var": "t2"}` — the input variable (angle or length). All other variables are unknowns; 2·loops + relations must equal the number of unknowns. |
| `guess` | `{"t3": 168, "r4": 46}` initial values (degrees / length units) — pick from the figure to choose the branch |
| `points` | `{"G3": "r4 + r1 + g3"}` named points as vector sums from the origin; a centre of gravity off a link line is an extra vector sharing the link's angle variable, e.g. `"g3": {"len": 5, "ang": "t3+20"}` |
| `angles_between` | `{"mu": ["r3", "r4"]}` angle between two vectors (e.g. transmission angle) |
| `masses` | `[{"name":"link3","point":"G3","mass":3,"angle":"t3","inertia":0.06}]` |
| `gravity` | g in m/s² acting in −y (default 0) |
| `loads` | `{"force":[fx,fy],"at":"G4"}`, `{"torque":T,"on":"t4"}`, `{"axial_force":F,"on":"r4"}`; optional `"when":{"var":"r4","rate":"<=0"}` = acts only while that variable's rate has that sign |
| `motor` | `{"ratio":10,"inertia":0.008,"T0":5,"slope":-0.0265}`: motor speed ω_m = ratio·ω_input, Tm = T0 + slope·ω_m (or `"table":[[ω,T],...]`), input torque = ratio·Tm, motor inertia adds inertia·ratio² to A. A negative ratio expresses T_input = −k·Tm. |

Tasks (any combination):

- `"poses": {"at":[60,75], "speed":ω, "accel":α}` (or `"rpm"`): values at given input values.
- `"sweep": {"from":0,"to":360,"step":1, "speed"|"rpm", "accel", "table":true}`: continuation over the range; extremes of every output, limit positions (an unknown's h changes sign, refined by bisection), dead positions (det J changes sign), and for a full turn with two limits of one unknown the `time_ratio` (larger/smaller input interval) and `stroke`.
- `"fdp": {"q0":0,"w0":0,"dt":0.005,"t_end":8,"steady_from":3,"sample_times":[0.5,1]}`: motor-driven forward dynamics of A q̈ + B q̇² = ratio·Tm + Q with the course Euler scheme (q̈ from the current state; q̇ += q̈ dt; q += q̇_old dt + ½ q̈ dt²) and RK4 as reference.

## Result file

Per pose: `variables.{v}.value` (deg 0–360 or length), `h`, `h_prime`, `velocity` = h·ω, `acceleration` = h′ω² + hα; `points.{P}` x, y, fx, fy, fx′, fy′, vx, vy, speed, ax, ay; `angles_between`; `dynamics` (per mass A and B in SI, sum_A, sum_B, generalised load Q, `required_input_torque` = ΣA·α + ΣB·ω² − Q); `cross_check` (h and h′ vs finite differences, `passed`), `det_J`, `condition_J`, `loop_residual`, `iterations`. Sweep: `extremes`, `limit_positions`, `dead_positions_input`, `time_ratio`, optional `rows`. FDP: `course_euler` and `rk4` each with speed max/min/mid, motor torque max/min/mid, average input step per dt, `samples`.

Example: `docs/bench/solve-examples/` holds two past-exam problem files with their official answers in the title.

## Limits

- Only converged solutions are returned; a single hand Newton–Raphson step (the intermediate values some exam solutions print) is not an output.
- A sweep follows the branch the guess starts on; limit and dead positions on the other assembly branch need a second sweep with a guess on that branch.
- `fdp` reports samples only at the listed `sample_times`; include `0` to get the initial acceleration and motor torque.
- The input variable must appear in some vector slot; a design parameter (for example the crank length that gives a stated time ratio) is found by calling `--solve` repeatedly from a small script.
