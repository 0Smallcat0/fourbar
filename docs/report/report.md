---
title: "FourBar v2: Technical Report and Numerical Verification"
subtitle: "Computational Mechanism Analysis & Constrained Design Synthesis of Planar Four-Bar Linkages"
author: "Chih-Chun Tsai — Department of Mechanical Engineering, National Cheng Kung University"
date: "{{date}} · FourBar {{version}} · source and data: github.com/0Smallcat0/fourbar"
---

<!-- Template: fill.py fills the double-brace placeholders from the --bench files and writes report-filled.md; build.sh turns that into the PDF. -->

<div class="abstract">

**Abstract.** FourBar is a Windows desktop tool for the analysis and design of planar four-bar linkages. It combines closed-form position analysis with velocity and acceleration coefficients, Newton–Euler inverse dynamics with a point payload, a motor-driven forward-dynamics simulation integrated with fourth-order Runge–Kutta, requirement checking, and path synthesis by differential evolution with feasibility-first constraint handling. This report states the model, the numerical methods and how the results were verified: thirteen cross-checks that recompute every result by an independent route, analytic and published reference cases, a time-step and angular-sampling convergence study, and a 20-seed repeatability study of the synthesis. A straight-line feeder (60 mm stroke within 1 mm, 40° minimum transmission angle, 0.5 kg payload at 60 rpm) is designed three ways — a scaled Hoeken linkage, a path-only synthesis and a constrained synthesis — and the designs are compared on path accuracy, transmission angle, input torque, joint reactions and motor speed fluctuation. {{abstract_result}} All numbers in this report are produced by one command, `FourBar.exe --bench`, from the released source.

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

For a given $\theta_2$, joint $B$ is the intersection of the circles of radius $r_3$ about $A$ and $r_4$ about $O_4$; the sign of the square root selects the open or crossed assembly branch, and the position is unassemblable when $|r_3-r_4| \le \overline{O_4A} \le r_3+r_4$ fails. The closed-form solution is polished by Newton–Raphson on the two scalar loop equations to a residual below $10^{-12}$ of the link size. The linkage is classified by the Grashof condition $s+\ell \le p+q$, and the crank turns fully without passing a singular position when $d+r_2 < r_3+r_4$ and $|d-r_2| > |r_3-r_4|$.

## 2.2 Velocity and acceleration

Differentiating the loop equation once and twice gives linear systems in $(\dot\theta_3,\dot\theta_4)$ and $(\ddot\theta_3,\ddot\theta_4)$. FourBar stores the velocity coefficients $K_3=\partial\theta_3/\partial\theta_2$, $K_4=\partial\theta_4/\partial\theta_2$ and their derivatives $L_3, L_4$ for $\omega_2 = 1$ rad/s, so that for any crank motion

$$
\omega_j = K_j\,\omega_2, \qquad \alpha_j = L_j\,\omega_2^2 + K_j\,\alpha_2 \qquad (j = 3,4),
$$

and likewise for the velocity and acceleration of $P$ and of each link centre of mass. The transmission angle $\mu$ is the angle between coupler and rocker, reported as $\min(\mu, 180^\circ-\mu)$.

## 2.3 Inverse dynamics

Each link $j$ has mass $m_j$, centre of mass at distance $r_{Gj}$ and angular offset from its joint, and centroidal moment of inertia $I_{Gj}$ (default: uniform slender bar, $I_G = m\ell^2/12$). The payload is a point mass $m_P$ carried at $P$; optional external force $\mathbf F_P$, load torque on the rocker $T_4$, gravity, and an active crank-angle window for the loads. For a prescribed crank motion $(\theta_2,\omega_2,\alpha_2)$, Newton–Euler equations for the three moving links give nine linear equations in the eight joint-force components at $O_2, A, B, O_4$ and the input torque $T_{12}$:

$$
\sum \mathbf F = m_j \mathbf a_{Gj}, \qquad \sum M_{G_j} = I_{Gj}\,\alpha_j \qquad (j = 2,3,4),
$$

with the payload entering the coupler equations as the effective force $\mathbf F_P - m_P(\mathbf a_P + \mathbf g)$ at $P$. The $9\times 9$ system is solved by Gaussian elimination with partial pivoting. Counter-clockwise torques are positive. The shaking force is the negative sum of the frame-pin forces, and the shaking moment is taken about $O_2$.

## 2.4 Motor-driven forward dynamics

Inverse dynamics answers "what torque keeps the crank at constant speed". A real drive is a motor whose speed falls under load. With one degree of freedom $q=\theta_2$, the kinetic energy is $\tfrac12 J(q)\dot q^2$ with the equivalent inertia

$$
J(q) = J_f + \sum_j \Big[ m_j \Big|\frac{\partial \mathbf r_{Gj}}{\partial q}\Big|^2 + I_{Gj} K_j^2 \Big] + m_P \Big|\frac{\partial \mathbf r_P}{\partial q}\Big|^2 ,
$$

where $J_f$ is a flywheel on the crank. Lagrange's equation gives

$$
J(q)\,\ddot q + \tfrac12 J'(q)\,\dot q^2 = T_m(\dot q) - c\,\dot q - Q(q),
$$

where $T_m = T_s\,(1-\dot q/\omega_0)$ is a linear DC-motor torque–speed line (stall torque $T_s$, no-load speed $\omega_0$), $c$ is viscous friction, and $Q(q)$ is the input torque that the position-dependent loads (gravity, payload weight, external force, load torque) require, computed by the inverse-dynamics solver at zero speed. $J'(q)$ is evaluated analytically from the acceleration coefficients. The equation is integrated with classical fourth-order Runge–Kutta at a fixed step; every step is repeated as two half steps and rejected when the two results differ by more than $10^{-5}$ (relative), so a step that is too large is reported instead of silently accepted. From the last full revolution the tool reports the mean speed $\bar\omega$, the coefficient of speed fluctuation $C_s=(\omega_{\max}-\omega_{\min})/\bar\omega$, whether the speed is steady (consecutive cycles within 1 %), and stall.

The two analyses answer different questions and are kept apart in the results: *prescribed-speed* inverse dynamics (constant 60 rpm) gives joint reactions and the required torque; the *motor-driven* simulation gives the speed fluctuation and whether a given motor and flywheel can drive the load.

# 3. Requirements and constrained synthesis

## 3.1 Requirements

A design is checked against a list of requirements, each with a value, a limit, a verdict (pass, fail, not checked) and the method used: full crank rotation, minimum transmission angle, path error to a target curve, straight-stroke length and deviation, peak input torque, joint reactions, speed fluctuation, and no dead points in the working range. The straight stroke is the longest contiguous arc of the sampled coupler curve whose maximum orthogonal deviation from its own least-squares line stays within the allowed deviation; its length is the extent of the arc projected on that line.

## 3.2 Path synthesis

Given a closed target curve $w_k$ ($k=1..N$, resampled to equal arc length), the coupler curve $z_k$ of a candidate keeps its shape under translation, rotation and uniform scaling. The search therefore covers only the shape — crank $=1$, $d$, $r_3$, $r_4$, $p$, $\delta$ and the branch — and the best similarity transform follows in closed form. Writing both curves as complex numbers centred on their means, the least-squares similarity is

$$
a = \frac{\sum_k \overline{z_k}\, w_k}{\sum_k |z_k|^2}, \qquad
E = \sum_k |w_k|^2 - \frac{\big|\sum_k \overline{z_k}\,w_k\big|^2}{\sum_k |z_k|^2},
$$

with $|a|$ the scale and $\arg a$ the rotation. Because the correspondence between curve and target points is unknown, every cyclic shift and both running directions are tried. The shape parameters are searched by differential evolution [3] and the best candidate is refined with the Nelder–Mead simplex [4]; the random generator is seeded, so a run is reproducible.

## 3.3 Constraint handling

Constraints are part of the objective with a feasibility-first rule. A feasible shape has cost equal to its relative RMS path error (RMS error divided by the RMS radius of the target, a number between 0 and about 1). An infeasible shape has cost $2 + \sum_i v_i + 0.01\,E_{\text{rel}}$, where $v_i$ are normalised violations of: full crank rotation, traversal direction, minimum transmission angle, maximum link-length ratio, maximum link length and the editor's size limits. Every infeasible shape therefore ranks behind every feasible one, and among infeasible shapes the search moves toward smaller violations. Torque, reaction and speed limits are *not* in the synthesis objective: they are screened after synthesis by the requirement check of Section 3.1.

# 4. Verification

## 4.1 Independent cross-checks

Every quantity the tool reports is recomputed by a second method that shares as little code as possible with the first, over the whole crank cycle. Table 1 lists the checks and their result for the constrained feeder design (design C of Section 5).

{{table_verification}}

The tolerances follow from the method, not from the result: central differences with step $h$ have a truncation error of order $h^4$ (five-point stencil), about $10^{-9}$ relative at the step used, so $10^{-6}$ leaves three orders of margin for round-off; linear-algebra identities are held to $10^{-9}$ of the link size.

## 4.2 Reference cases

{{benchmarks_text}}

{{table_benchmarks}}

## 4.3 Convergence

{{convergence_text}}

{{fig_convergence}}

{{table_sampling}}

## 4.4 Repeatability of the synthesis

{{seeds_text}}

{{table_seeds}}

# 5. Case study: a straight-line feeder

## 5.1 Problem statement

A feeder pushes parts along a straight guide with a crank-driven coupler point. Requirements: straight working stroke at least {{stroke}} mm long with at most {{dev}} mm deviation from a straight line; the crank turns fully; minimum transmission angle {{mu}}°; 0.5 kg payload carried at $P$; crank speed 60 rpm; peak input torque at most {{tmax}} N·m and speed fluctuation at most {{cs}} under the drive motor (stall torque {{ts}} N·m, no-load speed {{n0}} rpm, viscous friction {{c}} N·m·s, flywheel {{jf}} kg·m²). Links are uniform steel-like bars with the tool's default mass model, identical for all designs. The target path for synthesis is a D-shaped closed curve: a 60 mm straight working stroke and a curved return.

Three designs are compared under the same loads and motor:

* **A — classical baseline.** The Hoeken straight-line linkage (ground 2, crank 1, coupler 2.5, rocker 2.5, $P$ on the coupler line extended to 5 from $A$), scaled uniformly to the smallest size whose straight stroke reaches the required length.
* **B — path-only synthesis.** The synthesis of Section 3.2 to the D-shaped target with only assembly required: no full-rotation, transmission-angle or link-ratio constraint.
* **C — constrained synthesis.** The same target and budget with full rotation, $\mu_{\min} \ge 40^\circ$, link-ratio and length limits, one assembly branch and the traversal direction of the target.

{{fig_paths}}

## 5.2 Results

{{table_feeder}}

{{fig_torque}}

{{fig_motor}}

## 5.3 Discussion

{{discussion}}

# 6. Software and reproducibility

FourBar is a C# / .NET 10 Windows Forms application with no third-party numerical library; the numerical core (kinematics, dynamics, motor simulation, synthesis, requirements, verification) is separate from the windows. Designs, their loads, motor and requirements are stored in a local SQLite library and can be exported. Three headless commands make the results reproducible: `--selftest` runs {{selftest_count}} automated checks including known-answer tests (last run: {{selftest_result}}); `--export <design> <folder>` writes a full cycle table, the motor simulation and every parameter with its sign convention; `--bench <folder>` regenerates every table and figure input of this report. Synthesis seeds are fixed, so two runs give identical files.

# 7. Scope and limitations

The model assumes rigid links, ideal planar revolute joints without clearance or friction (only a viscous term on the crank), and a point payload. It computes no stresses, deflections or vibration, and the motor model is a steady-state torque–speed line without electrical dynamics, control or thermal limits. Results are numerically verified and benchmarked against analytic and published cases; they are not validated against measurements of a physical linkage. Extrema are found by sampling the crank angle; Section 4.3 shows how they change with sampling density. The synthesis is a stochastic global search: Section 4.4 reports its spread over seeds, and no claim of global optimality is made.

# 8. Conclusion

{{conclusion}}

# References

1. R. L. Norton, *Design of Machinery*, 6th ed., McGraw-Hill Education, 2020.
2. J. M. McCarthy and G. S. Soh, *Geometric Design of Linkages*, 2nd ed., Springer, 2011.
3. R. Storn and K. Price, "Differential evolution — a simple and efficient heuristic for global optimization over continuous spaces," *Journal of Global Optimization*, 11(4), 341–359, 1997.
4. J. A. Nelder and R. Mead, "A simplex method for function minimization," *The Computer Journal*, 7(4), 308–313, 1965.
{{extra_refs}}
