---
title: "FourBar v2: Technical Report and Numerical Verification"
subtitle: "Computational Mechanism Analysis & Constrained Design Synthesis of Planar Four-Bar Linkages"
author: "Chih-Chun Tsai — Department of Mechanical Engineering, National Cheng Kung University"
date: "2026-12-04 · FourBar v2.0.0 · source and data: github.com/0Smallcat0/fourbar"
---

<!-- Template: fill.py fills the double-brace placeholders from the --bench files and writes report-filled.md; build.sh turns that into the PDF. -->

<div class="abstract">

**Abstract.** FourBar is a Windows desktop tool for the analysis and design of planar four-bar linkages. It combines closed-form position analysis with velocity and acceleration coefficients, Newton–Euler inverse dynamics with a point payload, a motor-driven forward-dynamics simulation integrated with fourth-order Runge–Kutta, requirement checking, and path synthesis by differential evolution with feasibility-first constraint handling. This report states the model, the numerical methods and how the results were verified: thirteen cross-checks that recompute every result by an independent route, analytic and published reference cases, a time-step and angular-sampling convergence study, and a 20-seed repeatability study of the synthesis. A straight-line feeder (60 mm stroke within 1 mm, 40° minimum transmission angle, 0.5 kg payload at 60 rpm) is designed three ways — a scaled Hoeken linkage, a path-only synthesis and a constrained synthesis — and the designs are compared on path accuracy, transmission angle, input torque, joint reactions and motor speed fluctuation. All 13 cross-checks pass; all 160 analytic and hand-derived reference values and 28 of 30 values printed in Norton's worked examples agree within their tolerances, the other two exceed the tolerance by at most 0.00012°, consistent with the book rounding a three-decimal value a second time. The time integration converges at fourth order, and 20 of 20 synthesis seeds return a feasible design. Of the three feeder designs, only the constrained synthesis meets every requirement. All numbers in this report are produced by one command, `FourBar.exe --bench`, from the released source.

</div>

# 1. Introduction

A crank-driven four-bar linkage is the simplest closed-loop mechanism that can trace a useful coupler curve, which is why it appears in feeders, walking machines, wipers and pick-and-place transfers. Choosing its five shape parameters is a design problem with competing goals: the coupler point must follow the required path, the transmission angle must stay large enough for the rocker to be driven efficiently, the crank must turn fully, and the drive must deliver the torque the moving masses and the payload demand. Textbook graphical methods handle one goal at a time; general multibody packages answer "what happens" for a given design but not "which design".

FourBar addresses the full loop for this one mechanism class: analyse a design, state the requirements, synthesise a design that meets them, check its dynamics and motor, and compare candidates. The emphasis of version 2 is that every computed quantity can be checked. The tool started as a term project in a Windows programming course and was then extended into the analysis and synthesis tool described here. Mechanism type is fixed (planar four-bar, revolute joints); the scope is stated in Section 7.

**Contributions.** The author set the requirements and the scope, chose the model and the numerical methods, designed the verification and benchmark cases, read the reference values from the book, and ran and interpreted the case study. The tool provides (i) a single model, from position to motor speed, with sign conventions and units stated once (Section 2). (ii) Constrained path synthesis in which assembly, full crank rotation, transmission angle, link-length ratio and size limits are part of the search rather than checked afterwards (Section 3). (iii) A verification layer that recomputes each result by a different method, plus reference cases, convergence and repeatability studies (Section 4). (iv) A worked design study comparing a classical solution with two synthesised ones under identical loads (Section 5).

# 2. Model

## 2.1 Geometry and position analysis

The ground link $O_2O_4$ (length $d$) lies on the local $x$ axis; the crank $r_2$, coupler $r_3$ and rocker $r_4$ make angles $\theta_2,\theta_3,\theta_4$ with it. The coupler point $P$ lies at distance $p$ from joint $A$ and angle $\delta$ from line $AB$. Loop closure gives

$$
r_2 e^{i\theta_2} + r_3 e^{i\theta_3} - r_4 e^{i\theta_4} - d = 0 .
$$

For a given $\theta_2$, joint $B$ is the intersection of the circles of radius $r_3$ about $A$ and $r_4$ about $O_4$; the sign of the square root selects the open or crossed assembly branch, and the position is unassemblable when $|r_3-r_4| \le |O_4A| \le r_3+r_4$ fails. The closed-form solution is polished by Newton–Raphson on the two scalar loop equations until the sum of their absolute residuals is below $10^{-12}$ mm (at most six iterations). The linkage is classified by the Grashof condition $s+\ell \le p+q$, and the crank can turn fully when $d+r_2 \le r_3+r_4$ and $|d-r_2| \ge |r_3-r_4|$.

## 2.2 Velocity and acceleration

Differentiating the loop equation once and twice gives linear systems in $(\dot\theta_3,\dot\theta_4)$ and $(\ddot\theta_3,\ddot\theta_4)$. FourBar stores the velocity coefficients $K_3=\partial\theta_3/\partial\theta_2$, $K_4=\partial\theta_4/\partial\theta_2$ and their derivatives $L_3, L_4$ for $\omega_2 = 1$ rad/s, so that for any crank motion

$$
\omega_j = K_j\,\omega_2, \qquad \alpha_j = L_j\,\omega_2^2 + K_j\,\alpha_2 \qquad (j = 3,4),
$$

and likewise for the velocity and acceleration of $P$ and of each link centre of mass. The transmission angle $\mu$ is the angle between coupler and rocker, reported as $\min(\mu, 180^\circ-\mu)$.

## 2.3 Inverse dynamics

Each link $j$ has mass $m_j$, centre of mass at distance $r_{Gj}$ and angular offset from its joint, and centroidal moment of inertia $I_{Gj}$ (default: a uniform slender bar of 1 kg, centre of mass at mid-length, $I_G = m\ell^2/12$). The payload is a point mass $m_P$ carried at $P$; optional external force $\mathbf F_P$, load torque on the rocker $T_4$, gravity, and an active crank-angle window for the loads. For a prescribed crank motion $(\theta_2,\omega_2,\alpha_2)$, Newton–Euler equations for the three moving links give nine linear equations in the eight joint-force components at $O_2, A, B, O_4$ and the input torque $T_{12}$:

$$
\sum \mathbf F = m_j \mathbf a_{Gj}, \qquad \sum M_{G_j} = I_{Gj}\,\alpha_j \qquad (j = 2,3,4),
$$

with the payload entering the coupler equations as the effective force $\mathbf F_P - m_P(\mathbf a_P + \mathbf g)$ at $P$. The $9\times 9$ system is solved by Gaussian elimination with partial pivoting. Counter-clockwise torques are positive. The shaking force is the negative sum of the frame-pin forces, and the shaking moment is taken about $O_2$.

## 2.4 Motor-driven forward dynamics

Inverse dynamics answers "what torque keeps the crank at constant speed". A real drive is a motor whose speed falls under load. With one degree of freedom $q=\theta_2$, the kinetic energy is $\tfrac12 J(q)\dot q^2$ with the equivalent inertia

$$
J(q) = J_f + \sum_j \Big[ m_j \left|\frac{\partial \mathbf r_{Gj}}{\partial q}\right|^2 + I_{Gj} K_j^2 \Big] + m_P \left|\frac{\partial \mathbf r_P}{\partial q}\right|^2 ,
$$

where $J_f$ is a flywheel on the crank. Lagrange's equation gives

$$
J(q)\,\ddot q + \tfrac12 \frac{dJ}{dq}\,\dot q^2 = T_m(\dot q) - c\,\dot q - Q(q),
$$

where $T_m = T_s\,(1-\dot q/\omega_0)$ is a linear DC-motor torque–speed line (stall torque $T_s$, no-load speed $\omega_0$), $c$ is viscous friction, and $Q(q)$ is the input torque that the position-dependent loads (gravity, payload weight, external force, load torque) require, computed by the inverse-dynamics solver at zero speed. $dJ/dq$ is evaluated analytically from the acceleration coefficients. The equation is integrated with classical fourth-order Runge–Kutta at a fixed step; every step is repeated as two half steps, and the run stops with an error when the two results differ by more than $10^{-5}$ (relative), so a step that is too large is reported instead of silently accepted. The case study of Section 5 reruns such a run with the step divided by 4 (at most three times) and reports the step used. From the last full revolution the tool reports the mean speed $\bar\omega$, the coefficient of speed fluctuation $C_s=(\omega_{\max}-\omega_{\min})/\bar\omega$, whether the speed is steady (consecutive cycles within 1 %), and stall.

The two analyses answer different questions and are kept apart in the results: *prescribed-speed* inverse dynamics (constant 60 rpm) gives joint reactions and the required torque; the *motor-driven* simulation gives the speed fluctuation and whether a given motor and flywheel can drive the load.

# 3. Requirements and constrained synthesis

## 3.1 Requirements

A design is checked against a list of requirements, each with a value, a limit, a verdict (pass, fail, not checked) and the method used: full crank rotation, minimum transmission angle, path error to a target curve, straight-stroke length and deviation, peak input torque, joint reactions, speed fluctuation, and no dead points in the working range. The straight stroke is the longest contiguous arc of the sampled coupler curve whose maximum orthogonal deviation from its own least-squares line stays within the allowed deviation; its length is the extent of the arc projected on that line.

## 3.2 Path synthesis

Given a closed target curve $w_k$ ($k=1..N$, resampled to equal arc length), the coupler curve $z_k$ of a candidate keeps its shape under translation, rotation and uniform scaling. The search therefore covers only the shape — $r_2 = 1$, $d$, $r_3$, $r_4$, $p$, $\delta$ and the branch — and the best similarity transform follows in closed form. Writing both curves as complex numbers centred on their means, the least-squares similarity is

$$
a = \frac{\sum_k \overline{z_k}\, w_k}{\sum_k |z_k|^2}, \qquad
E = \sum_k |w_k|^2 - \frac{\big|\sum_k \overline{z_k}\,w_k\big|^2}{\sum_k |z_k|^2},
$$

with $|a|$ the scale and $\arg(a)$ the rotation. Because the correspondence between curve and target points is unknown, every cyclic shift is tried, and both running directions unless the direction of the target is required. The shape parameters are searched by differential evolution [2] and the best candidate is refined with the Nelder–Mead simplex [3]; the random generator is seeded, so a run is reproducible.

## 3.3 Constraint handling

Constraints are part of the objective with a feasibility-first rule. A feasible shape has cost equal to its relative RMS path error (RMS error divided by the RMS radius of the target, a number between 0 and about 1). An infeasible shape has cost $2 + \sum_i v_i + 0.01\,E_{\text{rel}}$, where $v_i$ are normalised violations of: traversal direction, minimum transmission angle, maximum link-length ratio, maximum link length and the editor's size limits. When full rotation is required, a shape whose crank cannot turn fully is not traced at all; it receives the cost $1000 - s$, where $s<0$ is the slack of the rotation condition of Section 2.1. Every infeasible shape therefore ranks behind every feasible one, and among infeasible shapes the search moves toward smaller violations. Torque, reaction and speed limits are *not* in the synthesis objective: they are screened after synthesis by the requirement check of Section 3.1.

# 4. Verification

## 4.1 Independent cross-checks

Every quantity the tool reports is recomputed by a second method that shares as little code as possible with the first, over the whole crank cycle. Table 1 lists the checks and their result for the constrained feeder design (design C of Section 5). All thirteen pass; the largest residual is 7×10⁻⁴ of its tolerance.

| # | Quantity checked | Second method | Largest residual | Tolerance | Samples | Result |
|---|---|---|---|---|---|---|
| 1 | Loop closure and link lengths | loop equation and circle intersection from the lengths only | 1.4×10⁻¹³ mm | 1.0×10⁻⁹ mm | 360 | PASS |
| 2 | Angular velocity ratios | central difference of the link angles over the crank angle | 2.6×10⁻¹⁰ | 1.0×10⁻⁶ | 360 | PASS |
| 3 | Angular acceleration ratios | second central difference of the link angles | 9.7×10⁻¹⁰ | 1.4×10⁻⁶ | 360 | PASS |
| 4 | Velocity of point P | central difference of the position of P | 1.1×10⁻⁸ mm/rad | 2.6×10⁻⁵ mm/rad | 360 | PASS |
| 5 | Acceleration of point P | second central difference of the position of P | 2.5×10⁻⁸ mm/rad² | 3.6×10⁻⁵ mm/rad² | 360 | PASS |
| 6 | Joint forces and input torque (constant speed) | dyad solution: moments about the joints, 2×2 system | 2.0×10⁻⁹ N | 3.9×10⁻⁶ N | 360 | PASS |
| 7 | Joint forces and input torque (crank accelerating) | dyad solution with a crank angular acceleration | 3.2×10⁻⁹ N | 5.7×10⁻⁶ N | 360 | PASS |
| 8 | Power balance | input power + load power = d(kinetic + potential energy)/dt from positions | 7.0×10⁻¹⁰ W | 2.7×10⁻⁶ W | 360 | PASS |
| 9 | Shaking force | gravity + external force − d(linear momentum)/dt from positions | 1.3×10⁻⁹ N | 1.7×10⁻⁶ N | 360 | PASS |
| 10 | Shaking moment about O~2~ | moments of gravity and loads − d(angular momentum)/dt from positions | 1.1×10⁻¹⁰ N·m | 8.2×10⁻⁷ N·m | 360 | PASS |
| 11 | Static input torque | virtual work from finite differences of positions | 2.6×10⁻¹¹ N·m | 4.3×10⁻⁷ N·m | 360 | PASS |
| 12 | Time simulation: energy conservation | kinetic energy from finite differences of positions; motor, loads and friction off | 7.8×10⁻¹² J | 3.0×10⁻⁶ J | 301 | PASS |
| 13 | Time simulation: motor torque from inverse dynamics | inverse dynamics of the simulated speed and acceleration + flywheel and friction torque | 4.4×10⁻¹⁶ N·m | 1.5×10⁻⁶ N·m | 1001 | PASS |

Table: Independent cross-checks of design C over one crank cycle (360 crank positions; the two time-simulation checks use the simulated samples). Residual = |value − second value| at the worst sample, in the unit of the quantity; tolerances are set by the method before the run. Output of `--bench`, file `verification.csv`.

The tolerances follow from the method, not from the result: the finite differences use a five-point stencil with a step of 0.004 rad of crank angle, whose truncation error is of order $h^4$ and far below the tolerance of $10^{-6}$ of the largest value in the cycle; geometric identities are held to $10^{-9}$ mm. A finite difference that does not converge near a dead point is counted as skipped, not compared; for design C no position was skipped.

## 4.2 Reference cases

Three groups of reference values have a known answer that does not come from FourBar (Table 2). In a parallelogram linkage (ground = coupler, crank = rocker) the coupler translates, so $\theta_3 = 0$, $\omega_3=\alpha_3=0$, $\omega_4=\omega_2$, $\alpha_4 = \alpha_2$, and every coupler point moves on a circle of the crank radius; this is checked at eight crank angles with and without crank acceleration. The static input torque for four load cases follows from virtual work by hand (the derivations are in the source, `Benchmarks.StaticTorque`). All 160 of these values agree to about 3.8×10⁻⁵ of their tolerance or better, i.e. to round-off.

The third group is every numerical result printed in five worked examples of Norton's *Design of Machinery* [1], read from the book pages: position (Ex. 4-1, both circuits), velocity (Ex. 6-7), acceleration (Ex. 7-2), the full dynamic force analysis with its nine unknowns (Ex. 11-3) and the input torque by virtual work (Ex. 11-4). The tolerance is half a unit of the last printed digit. 28 of 30 values pass (Table 3). The two exceptions are $\theta_4$ of Ex. 4-1: FourBar gives 57.32488° (open) and −98.00496° (crossed) against the printed 57.33° and −98.01°, residuals of 0.00512° and 0.00504° against a tolerance of 0.005°, i.e. 0.00012° and 0.00004° beyond it. For the open circuit the book also prints the angle to three decimals, in Ex. 6-7, as 57.325°, which FourBar matches within 0.00012°; the two-decimal 57.33 is consistent with that three-decimal value rounded a second time (57.32488 → 57.325 → 57.33). The crossed value is consistent with the same pattern (−98.00496 → −98.005 → −98.01), but the book prints no three-decimal crossed value, so for that row this explanation is an inference. The tolerance rule was kept and both rows are reported as failures. Two printing errors in Ex. 7-2 were found while reading the page: $\alpha_3$ is printed as 296.089 rad/s² in eq. (b) and substituted as 269.089 in eq. (e), and the components of $A_{BA}$ carry the label m/s² while their size is that of mm/s². FourBar is compared with eq. (b) and with $A_B$, whose label and size agree.

The Hoeken linkage with proportions 2 : 1 : 2.5 : 2.5 and P on the coupler line 5 crank lengths from A has no published reference value for these exact proportions, so its row group is reported as computed only: at 720 crank positions the coupler point stays within 1 mm of a straight line for 184.4 mm (4.61 crank lengths) over 226.5° of crank rotation, with a maximum deviation of 0.996 mm and an RMS deviation of 0.216 mm.

| Group | Reference | Values | Pass | Largest residual / tolerance |
|---|---|---|---|---|
| Parallelogram 100/50/100/50 mm: θ₂ = 30, 75, 120, 165, 210, 255, 300, 345°, α₂ = 0 and 25 rad/s², 9 quantities each | analytic: the coupler translates, P moves on a circle | 144 | 144 | 3.8×10⁻⁵ |
| Static input torque: 4 load cases (payload, rocker torque, force at P, crank weight) × 4 crank angles | hand derivation by virtual work | 16 | 16 | 1.0×10⁻⁶ |
| Norton worked examples 4-1, 6-7, 7-2, 11-3, 11-4 | printed values [1] | 30 | 28 | 1.02 |
| Hoeken 80/40/100/100 mm, P 200 mm from A | none (computed values only) | 6 | – | – |

Table: Reference cases. Tolerances: 10⁻⁹ relative for the analytic and hand-derived values; half a unit of the last printed digit for Norton. File `benchmarks.csv`.

| Ex. | Qty | Printed | Reference (SI) | FourBar | Residual | Tolerance | Result |
|---|---|---|---|---|---|---|---|
| 4-1 open | θ₃ | 20.30° | 20.3000° | 20.2979 | −0.0021 | 0.005 | PASS |
| 4-1 open | θ₄ | 57.33° | 57.3300° | 57.3249 | −0.00512 | 0.005 | **FAIL** |
| 4-1 crossed | θ₃ | −60.98° | −60.9800° | −60.9780 | +0.0020 | 0.005 | PASS |
| 4-1 crossed | θ₄ | −98.01° | −98.0100° | −98.0050 | +0.00504 | 0.005 | **FAIL** |
| 6-7 | θ₃ | 20.298° | 20.2980° | 20.2979 | −1.2×10⁻⁴ | 0.0005 | PASS |
| 6-7 | θ₄ | 57.325° | 57.3250° | 57.3249 | −1.2×10⁻⁴ | 0.0005 | PASS |
| 6-7 | ω₃ | −4.121 rad/s | −4.1210 rad/s | −4.1209 | +8.6×10⁻⁵ | 0.0005 | PASS |
| 6-7 | ω₄ | 6.998 rad/s | 6.9980 rad/s | 6.9980 | −1.5×10⁻⁵ | 0.0005 | PASS |
| 6-7 | V~B,x~ | −471.242 mm/s | −471.242 mm/s | −471.242 | +3.1×10⁻⁴ | 0.0005 | PASS |
| 6-7 | V~B,y~ | 302.243 mm/s | 302.243 mm/s | 302.243 | −1.0×10⁻⁴ | 0.0005 | PASS |
| 7-2 | α₃ | 296.089 rad/s² | 296.089 rad/s² | 296.089 | +1.9×10⁻⁴ | 0.0005 | PASS |
| 7-2 | α₄ | 470.134 rad/s² | 470.134 rad/s² | 470.134 | −4.7×10⁻⁴ | 0.0005 | PASS |
| 7-2 | A~B,x~ | −33.774 m/s² | −33774.0 mm/s² | −33773.7 | +0.2936 | 0.5 | PASS |
| 7-2 | A~B,y~ | 17.007 m/s² | 17007.0 mm/s² | 17007.3 | +0.3192 | 0.5 | PASS |
| 11-3 | θ₃ | 20.92° | 20.9200° | 20.9172 | −0.0028 | 0.005 | PASS |
| 11-3 | θ₄ | 104.41° | 104.410° | 104.410 | −2.8×10⁻⁴ | 0.005 | PASS |
| 11-3 | ω₃ | −5.87 rad/s | −5.8700 rad/s | −5.8694 | +6.5×10⁻⁴ | 0.005 | PASS |
| 11-3 | ω₄ | 7.93 rad/s | 7.9300 rad/s | 7.9316 | +0.0016 | 0.005 | PASS |
| 11-3 | α₃ | 120.9 rad/s² | 120.900 rad/s² | 120.897 | −0.0032 | 0.05 | PASS |
| 11-3 | α₄ | 276.29 rad/s² | 276.290 rad/s² | 276.289 | −9.0×10⁻⁴ | 0.005 | PASS |
| 11-3 | F~12,x~ | −117.65 lbf | −523.333 N | −523.332 | +0.0015 | 0.02224 | PASS |
| 11-3 | F~12,y~ | −107.84 lbf | −479.696 N | −479.694 | +0.0018 | 0.02224 | PASS |
| 11-3 | F~32,x~ | 118.13 lbf | 525.468 N | 525.467 | −0.0015 | 0.02224 | PASS |
| 11-3 | F~32,y~ | 100.34 lbf | 446.335 N | 446.333 | −0.0018 | 0.02224 | PASS |
| 11-3 | F~43,x~ | −1.34 lbf | −5.9606 N | −5.9420 | +0.0186 | 0.02224 | PASS |
| 11-3 | F~43,y~ | 87.43 lbf | 388.908 N | 388.916 | +0.0079 | 0.02224 | PASS |
| 11-3 | F~14,x~ | −20.23 lbf | −89.9875 N | −89.9939 | −0.0064 | 0.02224 | PASS |
| 11-3 | F~14,y~ | 77.71 lbf | 345.671 N | 345.650 | −0.0213 | 0.02224 | PASS |
| 11-3 | T₁₂ | 243.23 lbf·in | 27.4813 N·m | 27.4810 | −2.9×10⁻⁴ | 0.0005649 | PASS |
| 11-4 | T₁₂ | 243.2 lbf·in | 27.4779 N·m | 27.4810 | +0.0031 | 0.005649 | PASS |

Table: Comparison with the worked examples of Norton [1] (6th ed.: Ex. 4-1 pp. 194–195, Ex. 6-7 pp. 323–324, Ex. 7-2 pp. 368–369, Ex. 11-3 pp. 602–605, Ex. 11-4 pp. 614–615). Printed values are converted to SI (1 lbf = 4.44822 N, 1 lbf·in = 0.112985 N·m); the tolerance is half a unit of the last printed digit, converted the same way. Ex. 11-3 and 11-4 use the masses as printed in the book (in blobs, to three decimals), not recomputed from the weights; their T₁₂ is in lbf·in, the unit implied by the inputs (the book prints no unit next to it). F~ij~ is the force of link i on link j, as in the book. File `benchmarks.csv`, rows 168–197.

## 4.3 Convergence

The motor simulation of design C (with flywheel, Section 5) was repeated with time steps from 4 ms to 0.25 ms and compared with a reference run at 0.0625 ms (Fig. 1). The crank angle and speed at $t = 2$ s converge at fourth order, as expected of RK4: halving the step from 4 to 2 to 1 ms divides the angle error by 15.8 and 17.2 (observed order 4.0); the error is 2.7×10⁻¹¹ rad at 4 ms and 9.9×10⁻¹⁴ rad at the 1 ms step used in Section 5. Below 1 ms the errors reach round-off. The mean speed and the speed fluctuation of the last turn of a 20 s run converge more slowly, because they are evaluated from the discrete samples of that turn; at 1 ms their errors are 7.3×10⁻⁸ rad/s and 4.2×10⁻⁷, five orders below the differences between the designs. With motor, loads, gravity, friction and flywheel switched off, the kinetic energy must stay constant; its relative drift over 2 s falls from 5.5×10⁻⁸ at 4 ms to 2.2×10⁻¹⁰ at 1 ms (observed order 4.0).

Extreme values over the cycle (peak torque, peak reaction, minimum transmission angle, stroke length) are taken from sampled crank positions, so they depend on the sampling density (Table 4). The minimum transmission angle does not change: in this design it is found where the crank is in line with the ground ($\theta_2 = 0°$, where the distance $|O_4A|$ is extreme), a position that every even sampling contains. The peak torque at 360 positions equals the 1440-position value to the printed digits and the peak reaction differs by 5.6×10⁻⁵ N. The stroke length is limited by the sampling resolution: an end of the straight arc is located only to within one sample spacing, so the stroke at 360 positions, 72.49 mm, is 0.07 mm shorter than at 1440 positions (72.56 mm). The feeder stroke values of Section 5 (Table 6, Fig. 2) are at 360 positions and are therefore slightly conservative; the Hoeken reference of Section 4.2 is evaluated at 720 positions.

![Convergence of the motor simulation with the time step. (a) Errors of design C relative to a 0.0625 ms reference run; the crank angle and speed at t = 2 s follow the fourth-order slope until round-off. (b) Energy drift of the free, loss-free motion. File `convergence.csv`.](fig/fig1-convergence.svg){width=100%}

| Crank positions per turn | Peak \|input torque\| (N·m) | Peak joint reaction (N) | Min. transmission angle (°) | Straight stroke (mm) |
|---|---|---|---|---|
| 90 | 0.42592 | 31.4105 | 40.000 | 71.892 |
| 180 | 0.42592 | 31.4118 | 40.000 | 72.490 |
| 360 | 0.42599 | 31.4118 | 40.000 | 72.490 |
| 720 | 0.42599 | 31.4119 | 40.000 | 72.490 |
| 1440 | 0.42599 | 31.4119 | 40.000 | 72.561 |

Table: Effect of the number of crank positions on the sampled extrema of design C (reference N = 1440). The case study uses 360 positions. File `convergence.csv`.

## 4.4 Repeatability of the synthesis

Differential evolution is stochastic, so one run with one seed says little about the method. The constrained synthesis of Section 5 (design C settings, budget per seed: 3 runs × 400 generations × population 80, plus Nelder–Mead polishing, median 97,235 evaluations) was therefore repeated with seeds 1 to 20 (Table 5). All 20 seeds returned a feasible design. They fall into two results: 12 seeds reach an RMS path error of 0.9466 mm and 8 seeds reach 0.9547 mm, 0.9 % more; within each group the RMS error differs by at most about 3.0×10⁻¹³ mm. In the first group, seed 4 found a different linkage with the same coupler curve fit (coupler and rocker exchanged relative to the crank, other branch). Every result sits exactly at the 40° transmission-angle bound, which shows that this constraint is active at the optimum. The median wall time was 1.28 s per seed on the machine used; the timing is machine dependent and is the only column of the file that changes between runs.

| Result | Seeds | RMS error (mm) | Max. error (mm) | Stroke (mm) | Min. μ (°) | d : r₂ : r₃ : r₄ : p (crank = 1) | Branch |
|---|---|---|---|---|---|---|---|
| S1 | 1, 5, 7, 8, 9, 10, 13, 14, 15, 16, 19 | 0.9466 | 2.530 | 72.49 | 40.00 | 5.861 : 1 : 1.320 : 5.797 : 1.802 | +1 |
| S1 | 4 | 0.9466 | 2.530 | 72.49 | 40.00 | 5.861 : 1 : 5.797 : 1.320 : 3.386 | −1 |
| S2 | 2, 3, 6, 11, 12, 17, 18, 20 | 0.9547 | 2.332 | 72.27 | 40.00 | 5.352 : 1 : 1.323 : 5.281 : 1.803 | −1 |

Table: Results of the constrained synthesis (design C settings) for seeds 1–20; values are medians within a group. d, r₂, r₃, r₄: ground, crank, coupler, rocker; p: distance of P from A. Branch +1 = crossed, −1 = open circuit (Norton's definition). File `seeds.csv`.

# 5. Case study: a straight-line feeder

## 5.1 Problem statement

A feeder pushes parts along a straight guide with a crank-driven coupler point. Requirements: straight working stroke at least 60 mm long with at most 1 mm deviation from a straight line; the crank turns fully without dead points; minimum transmission angle 40°; 0.5 kg payload carried at $P$; crank speed 60 rpm; peak input torque at most 0.6 N·m and peak joint reaction at most 100 N at that speed; speed fluctuation at most 0.2 under the drive motor (stall torque 1.5 N·m, no-load speed 66 rpm, viscous friction 0.02 N·m·s, flywheel 0.15 kg·m²), with gravity acting. Every link is a uniform slender bar of 1 kg (the tool's default mass model), identical for all designs. The target path for synthesis is a D-shaped closed curve: a straight bottom 80 mm long, run left to right, and a half-ellipse return 35 mm high, sampled at 64 points equally spaced along its length.

Three designs are compared under the same loads and motor:

* **A — classical baseline.** The Hoeken straight-line linkage (ground 2, crank 1, coupler 2.5, rocker 2.5, $P$ on the coupler line extended to 5 from $A$), scaled uniformly, in steps of 0.01, to the smallest size whose straight stroke reaches the required length: factor 0.32, crank 12.8 mm.
* **B — path-only synthesis.** The synthesis of Section 3.2 to the D-shaped target with only assembly and the editor's size limits required: no full-rotation, transmission-angle, link-ratio or direction constraint (seed 1).
* **C — constrained synthesis.** The same target and budget with full rotation, $\mu_{\min} \ge 40^\circ$, link ratio at most 8, links at most 400 mm, one assembly branch and the traversal direction of the target (seed 1).

![Coupler curves of the three designs (360 crank positions). The dark segment is the longest arc that stays within 1 mm of a straight line. B and C are drawn with the synthesis target (dashed): an 80 mm straight bottom with a 35 mm high return. Files `path_A.csv`–`path_C.csv`, `target.csv`.](fig/fig2-paths.svg){width=100%}

## 5.2 Results

| Quantity | Requirement | A: Hoeken | B: path only | C: constrained |
|---|---|---|---|---|
| Ground / crank / coupler / rocker (mm) | | 25.6 / 12.8 / 32.0 / 32.0 | 49.2 / 18.1 / 145.2 / 114.8 | 102.3 / 17.5 / 23.0 / 101.2 |
| Straight working stroke within 1 mm (mm) | ≥ 60 | 60.21 | **54.11** | 72.49 |
| Max. deviation of the stroke from its line (mm) | ≤ 1 | 0.982 | 0.945 | 0.979 |
| RMS deviation of the stroke (mm) |  | 0.212 | 0.410 | 0.295 |
| Min. transmission angle (°) | ≥ 40 | **23.07** | **2.80** | 40.00 |
| Full crank rotation | yes | yes | yes | yes |
| Peak \|input torque\| at 60 rpm (N·m) | ≤ 0.6 | 0.238 | **1.982** | 0.426 |
| RMS input torque at 60 rpm (N·m) |  | 0.137 | 0.601 | 0.299 |
| Peak joint reaction (N) | ≤ 100 | 30.1 | **460.5** | 31.4 |
| Peak shaking force (N) |  | 37.0 | 49.8 | 36.3 |
| Speed fluctuation C~s~, flywheel 0.15 kg·m² | ≤ 0.2 | 0.062 | **0.259** | 0.136 |
| Speed fluctuation C~s~, no flywheel (time step) |  | 0.301 (1 ms) | 3.765 (0.25 ms) | 0.582 (0.25 ms) |
| Mean speed, last turn, with flywheel (rad/s) |  | 6.325 | 6.290 | 6.314 |
| **All requirements** |  | **FAIL** | **FAIL** | PASS |

Table: The three feeder designs under the same payload, mass model and motor. Torques and reactions: prescribed constant speed of 60 rpm, 360 crank positions; speed fluctuation: motor-driven simulation, last full turn of a 20 s run. Bold: the value misses its requirement. File `feeder.csv`.

![Prescribed-speed inverse dynamics at 60 rpm with the 0.5 kg payload: (a) input torque and (b) transmission angle over one crank turn. Files `angle_A.csv`–`angle_C.csv`.](fig/fig3-torque.svg){width=100%}

![Motor-driven simulation (stall torque 1.5 N·m, no-load speed 66 rpm, viscous friction 0.02 N·m·s) from rest: (a) start-up with the flywheel; (b) the last two seconds without the flywheel. Dotted: 60 rpm. Files `speed_A.csv`–`speed_C.csv`.](fig/fig4-motor.svg){width=100%}

## 5.3 Discussion

**Design A** is the classical answer. Scaled to the stroke, it meets the stroke (60.2 mm), torque (0.238 N·m), reaction and speed-fluctuation requirements, with the smallest torque and fluctuation of the three. It fails one requirement: its transmission angle falls to 23.1° (Fig. 3b), well below 40°. A straight-line linkage chosen from a catalogue is therefore not enough when the drive quality is specified as well.

**Design B** follows the shape of the target, but the search was free to use any proportions, and it chose a linkage whose transmission angle drops to 2.8°, close to a dead point. The consequences appear only in the dynamics: the peak input torque is 1.98 N·m, 4.7 times that of C, the peak joint reaction is 460 N against 31 N for C, and the speed fluctuation with the same flywheel is 0.26, above the 0.2 limit. Its straight stroke, 54.1 mm, is also shorter than required. A good path fit alone says little about whether a linkage can be driven.

**Design C** meets every requirement. The transmission-angle constraint is active (40.0°), the stroke is 72.5 mm, and the torque (0.426 N·m) and reaction (31.4 N) are close to those of the small Hoeken linkage although C is about four times longer in the ground link. Torque, reaction and speed fluctuation were not part of the synthesis objective; they were screened afterwards against the requirement list, and C passed. Without the flywheel, its speed fluctuation would be 0.58 instead of 0.136, so the flywheel is a necessary part of this design; for B the fluctuation without flywheel is 3.76, i.e. the crank speed varies by more than its mean value (Fig. 4b). The B and C runs without flywheel needed a 0.25 ms time step: the 1 ms run stopped at the half-step check, and the case study reran it with a quarter of the step (Table 6).

The study shows the trade-off the tool is built to expose: the design with the best kinematic fit is not the best machine, and the classical design meets every requirement except the transmission angle. Only the synthesis that carries the transmission-angle and rotation constraints inside the search produced a design that meets the whole specification.

# 6. Software and reproducibility

FourBar is a C# / .NET 10 Windows Forms application with no third-party numerical library; the numerical core (kinematics, dynamics, motor simulation, synthesis, requirements, verification) is separate from the windows. Designs, their loads, motor and requirements are stored in a local SQLite library and can be exported. Three headless commands make the results reproducible: `--selftest` runs 209 automated checks including known-answer tests (last run: all passed); `--export <design file> <folder>` writes a full cycle table, the motor simulation and every parameter with its sign convention; `--bench <folder>` regenerates every table and figure input of this report. Synthesis seeds are fixed, so two runs give identical files apart from the wall-time column of the seed study. The figures of this report are drawn from those files by a short Python script kept with the report source.

# 7. Scope and limitations

The model assumes rigid links, ideal planar revolute joints without clearance or friction (only a viscous term on the crank), and a point payload. It computes no stresses, deflections or vibration, and the motor model is a steady-state torque–speed line without electrical dynamics, control or thermal limits. Results are numerically verified and benchmarked against analytic and published cases; they are not validated against measurements of a physical linkage. Torque, reaction and speed limits are screened after synthesis, not optimised. Extrema are found by sampling the crank angle; Section 4.3 shows how they change with sampling density. The synthesis is a stochastic global search: Section 4.4 reports its spread over seeds, and no claim of global optimality is made.

# 8. Conclusion

FourBar v2 covers the analysis-to-design loop for planar four-bar linkages in one model, from position to motor speed, and every result it reports can be recomputed: by thirteen independent cross-checks inside the program, by 160 analytic and hand-derived values, by 30 values printed in Norton's worked examples (28 within half a unit of the last printed digit, the other two at most 0.00012° beyond it), and by convergence and repeatability studies. The feeder study shows why the requirements belong inside the synthesis: a path-only synthesis matched the shape but produced a near-dead-point linkage with 4.7 times the torque of the constrained design, the classical Hoeken linkage missed the transmission-angle requirement, and only the constrained synthesis met the full specification. All numbers are regenerated by `FourBar.exe --bench`. The results are numerically verified; they have not been validated against a physical linkage.

# References

1. R. L. Norton, *Design of Machinery*, 6th ed., McGraw-Hill Education, 2020. Examples used: 4-1 (pp. 194–195), 6-7 (pp. 323–324), 7-2 (pp. 368–369), 11-3 (pp. 602–605), 11-4 (pp. 614–615).
2. R. Storn and K. Price, "Differential evolution — a simple and efficient heuristic for global optimization over continuous spaces," *Journal of Global Optimization*, 11(4), 341–359, 1997.
3. J. A. Nelder and R. Mead, "A simplex method for function minimization," *The Computer Journal*, 7(4), 308–313, 1965.

