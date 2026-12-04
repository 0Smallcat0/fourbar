# Fill report.md from the --bench output: figures, tables, text values, and a numbers-check list.
# Usage: python fill.py <bench folder> <selftest.txt>
import csv, json, math, os, re, statistics, sys
from collections import OrderedDict

import numpy as np
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib import font_manager

HERE = os.path.dirname(os.path.abspath(__file__))
BENCH = sys.argv[1]
SELFTEST = sys.argv[2]
FIG = os.path.join(HERE, "fig")
os.makedirs(FIG, exist_ok=True)

for f in ["C:/Windows/Fonts/cambria.ttc", "C:/Windows/Fonts/cambriai.ttf", "C:/Windows/Fonts/cambriab.ttf"]:
    if os.path.exists(f):
        font_manager.fontManager.addfont(f)
plt.rcParams.update({
    "font.family": "serif", "font.serif": ["Cambria", "DejaVu Serif"], "mathtext.fontset": "dejavuserif",
    "font.size": 8.5, "axes.titlesize": 9, "axes.labelsize": 8.5, "legend.fontsize": 7.5,
    "xtick.labelsize": 7.5, "ytick.labelsize": 7.5, "axes.linewidth": 0.6, "lines.linewidth": 1.1,
    "svg.fonttype": "path", "axes.grid": True, "grid.linewidth": 0.3, "grid.alpha": 0.5,
})
COL = {"A": "#1f77b4", "B": "#d62728", "C": "#2ca02c"}

checks = []  # (placeholder or place, value as written, file:row, raw value)
def note(where, written, src, raw):
    checks.append((where, written, src, raw))

def rows(name):
    with open(os.path.join(BENCH, name), newline="", encoding="utf-8") as fh:
        return list(csv.reader(fh))

def sci(x, digits=1):
    """x as a x 10^n in plain text for tables (unicode superscripts)."""
    if x == 0:
        return "0"
    e = int(math.floor(math.log10(abs(x))))
    m = x / 10 ** e
    s = f"{m:.{digits}f}"
    if s.lstrip("-").startswith("10"):
        e += 1; s = f"{m/10:.{digits}f}"
    s = s.replace("-", "−")
    sup = str(e).translate(str.maketrans("-0123456789", "⁻⁰¹²³⁴⁵⁶⁷⁸⁹"))
    return f"{s}×10{sup}"

# ------------------------------------------------------------------ verification
ver = rows("verification.csv")
vh = ver[0]
vrows = [r for r in ver[1:] if r[0] and r[0] != "overall"]
overall = [r for r in ver[1:] if r[0] == "overall"][0]
assert len(vrows) == 13 and all(r[9] == "PASS" for r in vrows), "verification rows"
max_ratio_v = max(abs(float(r[7])) / float(r[8]) for r in vrows)
t = ["| # | Quantity checked | Second method | Largest residual | Tolerance | Samples | Result |",
     "|---|---|---|---|---|---|---|"]
for i, r in enumerate(vrows, 1):
    unit = r[4]
    u = f" {unit}" if unit else ""
    res = sci(abs(float(r[7])))
    tol = sci(float(r[8]))
    t.append(f"| {i} | {r[0].replace(' O2', ' O~2~')} | {r[1].replace('2x2', '2×2').replace(' - ', ' − ')} | {res}{u} | {tol}{u} | {r[11]} | {r[9]} |")
    note(f"Table 1 row {i}", f"{res} / {tol} / {r[9]}", f"docs/bench/verification.csv:{ver.index(r)+1}", f"{r[7]} / {r[8]}")
table_verification = "\n".join(t) + "\n\nTable: Independent cross-checks of design C over one crank cycle (360 crank positions; the two time-simulation checks use the simulated samples). Residual = |value − second value| at the worst sample, in the unit of the quantity; tolerances are set by the method before the run. Output of `--bench`, file `verification.csv`."
note("Sec 4.1 text: 13 of 13 checks pass", "13 of 13 PASS", f"docs/bench/verification.csv:{len(ver)}", overall[9])
note("Sec 4.1 text: largest residual / tolerance", f"{max_ratio_v:.0e}", "docs/bench/verification.csv:2-14 (col 8/col 9)", max_ratio_v)

# ------------------------------------------------------------------ benchmarks
bm = rows("benchmarks.csv")
bh = bm[0]
groups = OrderedDict([("par", []), ("static", []), ("norton", []), ("hoeken", [])])
for i, r in enumerate(bm[1:], 2):
    if r[0].startswith("norton6"):
        groups["norton"].append((i, r))
    elif r[0].startswith("Hoeken"):
        groups["hoeken"].append((i, r))
    elif r[1] == "static input torque":
        groups["static"].append((i, r))
    elif r[0].startswith("parallelogram"):
        groups["par"].append((i, r))
    else:
        raise SystemExit("unclassified benchmark row %d" % i)
def gstat(g):
    n = len(g); p = sum(1 for _, r in g if r[7] == "PASS")
    ratio = max(abs(float(r[5])) / float(r[6]) for _, r in g)
    return n, p, ratio
par = gstat(groups["par"]); sta = gstat(groups["static"]); nor = gstat(groups["norton"])
assert par[:2] == (144, 144) and sta[:2] == (16, 16) and nor[:2] == (30, 28), (par, sta, nor)
par_angles = sorted({re.search(r"theta2 = (\d+) deg", r[0]).group(1) for _, r in groups["par"]}, key=int)
nfail = [(i, r) for i, r in groups["norton"] if r[7] != "PASS"]
note("Table 2 parallelogram", f"{par[0]} values, {par[1]} pass, max |res|/tol {sci(par[2])}", f"docs/bench/benchmarks.csv:{groups['par'][0][0]}-{groups['par'][-1][0]}", par)
note("Table 2 static torque", f"{sta[0]} values, {sta[1]} pass, max |res|/tol {sci(sta[2])}", f"docs/bench/benchmarks.csv:{groups['static'][0][0]}-{groups['static'][-1][0]}", sta)
note("Table 2 Norton", f"{nor[0]} values, {nor[1]} pass", f"docs/bench/benchmarks.csv:{groups['norton'][0][0]}-{groups['norton'][-1][0]}", nor)

hk = {r[1]: (i, float(r[4])) for i, r in groups["hoeken"]}
hk_stroke = hk["straight stroke length"]; hk_ratio = hk["straight stroke / crank length"]; hk_range = hk["crank-angle range of the stroke"]
hk_dev = hk["maximum deviation from the line"]; hk_rms = hk["RMS deviation from the line"]
for k, (i, v) in hk.items():
    note(f"Sec 4.2 Hoeken: {k}", f"{v:.4g}", f"docs/bench/benchmarks.csv:{i}", v)

open_t4 = [r for i, r in groups["norton"] if r[0] == "norton6-ex4-1-open" and r[1] == "theta4_deg"][0]
cross_t4 = [r for i, r in groups["norton"] if r[0] == "norton6-ex4-1-crossed" and r[1] == "theta4_deg"][0]
ex67_t4 = [r for i, r in groups["norton"] if r[0] == "norton6-ex6-7" and r[1] == "theta4_deg"][0]
for lab, r in [("Ex 4-1 open theta4", open_t4), ("Ex 4-1 crossed theta4", cross_t4), ("Ex 6-7 theta4", ex67_t4)]:
    note(f"Sec 4.2 text: {lab}", f"{float(r[4]):.5f} vs {r[3]} (res {float(r[5]):.5f}, tol {r[6]})", f"docs/bench/benchmarks.csv:{bm.index(r)+1}", r[4])

def printed(src):
    m = re.search(r"printed (-?[0-9.]+ [^;\"]+?)(?:;|$)", src)
    return re.sub(r"^-", "−", m.group(1)).replace(" lb-in", " lbf·in").replace(" lb", " lbf").replace("lbff", "lbf").replace("^2", "²").replace("rad/s²", "rad/s²").replace(" deg", "°") if m else ""
EXNAME = {"norton6-ex4-1-open": "4-1 open", "norton6-ex4-1-crossed": "4-1 crossed", "norton6-ex6-7": "6-7",
          "norton6-ex7-2": "7-2", "norton6-ex11-3": "11-3", "norton6-ex11-4": "11-4"}
QN = {"theta3_deg": "θ₃", "theta4_deg": "θ₄", "omega3": "ω₃", "omega4": "ω₄", "alpha3": "α₃", "alpha4": "α₄",
      "VB_x": "V~B,x~", "VB_y": "V~B,y~", "AB_x": "A~B,x~", "AB_y": "A~B,y~", "T12": "T₁₂"}
def qname(q):
    if q in QN: return QN[q]
    m = re.match(r"F(\d)(\d)_(x|y)", q)
    if m: return f"F~{m.group(1)}{m.group(2)},{m.group(3)}~"
    return q
UNIT = {"deg": "°", "rad/s^2": "rad/s²", "mm/s^2": "mm/s²", "N*m": "N·m"}
def fmt(v, ref):
    return _fmt(v, ref).replace("-", "−")
def _fmt(v, ref):
    v = float(v)
    if abs(v) >= 1000: return f"{v:.1f}"
    if abs(v) >= 100: return f"{v:.3f}"
    if abs(v) >= 1: return f"{v:.4f}"
    return f"{v:.5f}"
t = ["| Ex. | Qty | Printed | Reference (SI) | FourBar | Residual | Tolerance | Result |",
     "|---|---|---|---|---|---|---|---|"]
for i, r in groups["norton"]:
    u = UNIT.get(r[2], r[2])
    res = float(r[5]); tol = float(r[6])
    rs = f"{res:+.2e}".replace("e-0", "e-").replace("e+0", "e")
    rs = (("+" if res > 0 else "") + sci(res, 1)) if abs(res) < 1e-3 else f"{res:+.{5 if r[7] != 'PASS' else 4}f}".replace("-", "−")
    tl = f"{tol:.4g}"
    verdict = r[7] if r[7] == "PASS" else "**FAIL**"
    t.append(f"| {EXNAME[r[0]]} | {qname(r[1])} | {printed(r[8])} | {fmt(r[3], r[3])}{u if u == "°" else " " + u} | {fmt(r[4], r[3])} | {rs} | {tl} | {verdict} |")
    note(f"Table 3 row {EXNAME[r[0]]} {r[1]}", f"ref {fmt(r[3], r[3])}, FourBar {fmt(r[4], r[3])}, res {rs}, tol {tl}, {r[7]}", f"docs/bench/benchmarks.csv:{i}", (r[3], r[4], r[5], r[6]))
table_norton = "\n".join(t) + "\n\nTable: Comparison with the worked examples of Norton [1] (6th ed.: Ex. 4-1 pp. 194–195, Ex. 6-7 pp. 323–324, Ex. 7-2 pp. 368–369, Ex. 11-3 pp. 602–605, Ex. 11-4 pp. 614–615). Printed values are converted to SI (1 lbf = 4.44822 N, 1 lbf·in = 0.112985 N·m); the tolerance is half a unit of the last printed digit, converted the same way. Ex. 11-3 and 11-4 use the masses as printed in the book (in blobs, to three decimals), not recomputed from the weights; their T₁₂ is in lbf·in, the unit implied by the inputs (the book prints no unit next to it). F~ij~ is the force of link i on link j, as in the book. File `benchmarks.csv`, rows 168–197."

t = ["| Group | Reference | Values | Pass | Largest residual / tolerance |", "|---|---|---|---|---|",
     f"| Parallelogram 100/50/100/50 mm: θ₂ = {', '.join(par_angles)}°, α₂ = 0 and 25 rad/s², 9 quantities each | analytic: the coupler translates, P moves on a circle | {par[0]} | {par[1]} | {sci(par[2])} |",
     f"| Static input torque: 4 load cases (payload, rocker torque, force at P, crank weight) × 4 crank angles | hand derivation by virtual work | {sta[0]} | {sta[1]} | {sci(sta[2])} |",
     f"| Norton worked examples 4-1, 6-7, 7-2, 11-3, 11-4 | printed values [1] | {nor[0]} | {nor[1]} | {max(abs(float(r[5]))/float(r[6]) for _, r in groups['norton']):.2f} |",
     f"| Hoeken 80/40/100/100 mm, P 200 mm from A | none (computed values only) | {len(groups['hoeken'])} | – | – |"]
table_groups = "\n".join(t) + "\n\nTable: Reference cases. Tolerances: 10⁻⁹ relative for the analytic and hand-derived values; half a unit of the last printed digit for Norton. File `benchmarks.csv`."
nor_max = max(abs(float(r[5]))/float(r[6]) for _, r in groups['norton'])
note("Table 2 Norton max ratio", f"{nor_max:.2f}", "docs/bench/benchmarks.csv:168-197", nor_max)

def pnum(x, d=4):
    return f"{x:.{d}f}"
open_res = float(open_t4[5]); cross_res = float(cross_t4[5])
benchmarks_text = f"""Three groups of reference values have a known answer that does not come from FourBar (Table 2). In a parallelogram linkage (ground = coupler, crank = rocker) the coupler translates, so $\\theta_3 = 0$, $\\omega_3=\\alpha_3=0$, $\\omega_4=\\omega_2$, $\\alpha_4 = \\alpha_2$, and every coupler point moves on a circle of the crank radius; this is checked at eight crank angles with and without crank acceleration. The static input torque for four load cases follows from virtual work by hand (the derivations are in the source, `Benchmarks.StaticTorque`). All {par[0] + sta[0]} of these values agree to about {sci(max(par[2], sta[2]))} of their tolerance or better, i.e. to round-off.

The third group is every numerical result printed in five worked examples of Norton's *Design of Machinery* [1], read from the book pages: position (Ex. 4-1, both circuits), velocity (Ex. 6-7), acceleration (Ex. 7-2), the full dynamic force analysis with its nine unknowns (Ex. 11-3) and the input torque by virtual work (Ex. 11-4). The tolerance is half a unit of the last printed digit. {nor[1]} of {nor[0]} values pass (Table 3). The two exceptions are $\\theta_4$ of Ex. 4-1: FourBar gives {float(open_t4[4]):.5f}° (open) and −{abs(float(cross_t4[4])):.5f}° (crossed) against the printed 57.33° and −98.01°, residuals of {abs(open_res):.5f}° and {abs(cross_res):.5f}° against a tolerance of 0.005°, i.e. {abs(open_res) - 0.005:.5f}° and {abs(cross_res) - 0.005:.5f}° beyond it. For the open circuit the book also prints the angle to three decimals, in Ex. 6-7, as 57.325°, which FourBar matches within {abs(float(ex67_t4[5])):.5f}°; the two-decimal 57.33 is consistent with that three-decimal value rounded a second time (57.32488 → 57.325 → 57.33). The crossed value is consistent with the same pattern (−98.00496 → −98.005 → −98.01), but the book prints no three-decimal crossed value, so for that row this explanation is an inference. The tolerance rule was kept and both rows are reported as failures. Two printing errors in Ex. 7-2 were found while reading the page: $\\alpha_3$ is printed as 296.089 rad/s² in eq. (b) and substituted as 269.089 in eq. (e), and the components of $A_{{BA}}$ carry the label m/s² while their size is that of mm/s². FourBar is compared with eq. (b) and with $A_B$, whose label and size agree.

The Hoeken linkage with proportions 2 : 1 : 2.5 : 2.5 and P on the coupler line 5 crank lengths from A has no published reference value for these exact proportions, so its row group is reported as computed only: at 720 crank positions the coupler point stays within 1 mm of a straight line for {hk_stroke[1]:.1f} mm ({hk_ratio[1]:.2f} crank lengths) over {hk_range[1]:.1f}° of crank rotation, with a maximum deviation of {hk_dev[1]:.3f} mm and an RMS deviation of {hk_rms[1]:.3f} mm."""

# ------------------------------------------------------------------ convergence
cv = rows("convergence.csv")
rk = [r for r in cv[1:] if r[0] == "time step (RK4)" and r[2] == "ms" and r[3] and r[5]]
def rkget(q, step):
    for r in rk:
        if r[3] == q and float(r[1]) == step: return float(r[7]), cv.index(r) + 1
    raise KeyError((q, step))
steps = sorted({float(r[1]) for r in rk}, reverse=True)
ang = [abs(rkget("crank angle at t = 2 s", s)[0]) for s in steps]
spd = [abs(rkget("crank speed at t = 2 s", s)[0]) for s in steps]
msp = [abs(rkget("steady mean speed (last turn, 20 s run)", s)[0]) for s in steps]
csf = [abs(rkget("speed fluctuation (max - min) / mean, last turn", s)[0]) for s in steps]
ed = [(float(r[1]), abs(float(r[5])), cv.index(r) + 1) for r in cv[1:] if r[0].startswith("energy drift")]
refrow = [r for r in cv[1:] if r[3].startswith("reference run")][0]
ratio_ang = [ang[i] / ang[i + 1] for i in range(2)]
ratio_spd = [spd[i] / spd[i + 1] for i in range(2)]
ratio_e = [ed[i][1] / ed[i + 1][1] for i in range(3)]
order_ang = math.log2(ang[0] / ang[2]) / 2
order_e = math.log2(ed[0][1] / ed[3][1]) / 3
for s in steps:
    for q in ["crank angle at t = 2 s", "crank speed at t = 2 s", "steady mean speed (last turn, 20 s run)", "speed fluctuation (max - min) / mean, last turn"]:
        v, ln = rkget(q, s)
        note(f"Fig 1 / Sec 4.3: {q} at {s:g} ms", sci(abs(v)), f"docs/bench/convergence.csv:{ln}", v)
for s, v, ln in ed:
    note(f"Fig 1 / Sec 4.3: energy drift at {s:g} ms", sci(v), f"docs/bench/convergence.csv:{ln}", v)
note("Sec 4.3: reference step", "0.0625 ms", f"docs/bench/convergence.csv:{cv.index(refrow)+1}", refrow[3])

samp = [r for r in cv[1:] if r[0].startswith("angular sampling")]
NS = sorted({int(r[1]) for r in samp})
def sget(q, n):
    for r in samp:
        if r[3] == q and int(r[1]) == n: return float(r[5]), float(r[7]), cv.index(r) + 1
sq = [("peak |input torque| at the design speed", "Peak \\|input torque\\| (N·m)", 5),
      ("peak joint reaction", "Peak joint reaction (N)", 4),
      ("minimum transmission angle", "Min. transmission angle (°)", 3),
      ("longest straight stroke (1 mm)", "Straight stroke (mm)", 3)]
t = ["| Crank positions per turn | " + " | ".join(h for _, h, _ in sq) + " |", "|---" * (len(sq) + 1) + "|"]
for n in NS:
    cells = []
    for q, h, d in sq:
        v, e, ln = sget(q, n)
        cells.append(f"{v:.{d}f}")
        note(f"Table 4 N={n} {q}", f"{v:.{d}f}", f"docs/bench/convergence.csv:{ln}", v)
    t.append(f"| {n} | " + " | ".join(cells) + " |")
table_sampling = "\n".join(t) + "\n\nTable: Effect of the number of crank positions on the sampled extrema of design C (reference N = 1440). The case study uses 360 positions. File `convergence.csv`."
st360, st360e, _ = sget("longest straight stroke (1 mm)", 360)
st1440, _, _ = sget("longest straight stroke (1 mm)", 1440)
st90, st90e, _ = sget("longest straight stroke (1 mm)", 90)
rc360, rc360e, _ = sget("peak joint reaction", 360)

convergence_text = f"""The motor simulation of design C (with flywheel, Section 5) was repeated with time steps from 4 ms to 0.25 ms and compared with a reference run at 0.0625 ms (Fig. 1). The crank angle and speed at $t = 2$ s converge at fourth order, as expected of RK4: halving the step from 4 to 2 to 1 ms divides the angle error by {ratio_ang[0]:.1f} and {ratio_ang[1]:.1f} (observed order {order_ang:.1f}); the error is {sci(ang[0])} rad at 4 ms and {sci(ang[2])} rad at the 1 ms step used in Section 5. Below 1 ms the errors reach round-off. The mean speed and the speed fluctuation of the last turn of a 20 s run converge more slowly, because they are evaluated from the discrete samples of that turn; at 1 ms their errors are {sci(msp[2])} rad/s and {sci(csf[2])}, five orders below the differences between the designs. With motor, loads, gravity, friction and flywheel switched off, the kinetic energy must stay constant; its relative drift over 2 s falls from {sci(ed[0][1])} at 4 ms to {sci(ed[2][1])} at 1 ms (observed order {order_e:.1f}).

Extreme values over the cycle (peak torque, peak reaction, minimum transmission angle, stroke length) are taken from sampled crank positions, so they depend on the sampling density (Table 4). The minimum transmission angle does not change: in this design it is found where the crank is in line with the ground ($\\theta_2 = 0°$, where the distance $|O_4A|$ is extreme), a position that every even sampling contains. The peak torque at 360 positions equals the 1440-position value to the printed digits and the peak reaction differs by {sci(abs(rc360e))} N. The stroke length is limited by the sampling resolution: an end of the straight arc is located only to within one sample spacing, so the stroke at 360 positions, {st360:.2f} mm, is {abs(st360e):.2f} mm shorter than at 1440 positions ({st1440:.2f} mm). The feeder stroke values of Section 5 (Table 6, Fig. 2) are at 360 positions and are therefore slightly conservative; the Hoeken reference of Section 4.2 is evaluated at 720 positions."""
note("Sec 4.3: stroke 360 vs 1440", f"{st360:.2f} / {st1440:.2f} / diff {abs(st360e):.2f}", "docs/bench/convergence.csv:45,48", (st360, st1440))
note("Sec 4.3: angle error ratios", f"{ratio_ang[0]:.1f}, {ratio_ang[1]:.1f}; order {order_ang:.1f}", "derived from convergence.csv:2,6,10", ratio_ang)
note("Sec 4.3: energy drift order", f"{order_e:.1f}", "derived from convergence.csv:23-26", order_e)

# Figure 1
fig, ax = plt.subplots(1, 2, figsize=(6.6, 2.5), constrained_layout=True)
ax[0].loglog(steps, ang, "o-", ms=3, label="crank angle at t = 2 s (rad)")
ax[0].loglog(steps, spd, "s-", ms=3, label="crank speed at t = 2 s (rad/s)")
ax[0].loglog(steps, msp, "^--", ms=3, label="mean speed, last turn (rad/s)")
ax[0].loglog(steps, csf, "v--", ms=3, label="speed fluctuation, last turn (–)")
g = np.array([4, 1]); ax[0].loglog(g, ang[0] * (g / 4) ** 4 * 3, "k:", lw=0.8, label="slope 4")
ax[0].set_xlabel("time step (ms)"); ax[0].set_ylabel("|error| vs. 0.0625 ms run")
ax[0].set_title("(a) motor simulation of design C"); ax[0].legend(loc="center left", bbox_to_anchor=(1.0, 0.5), frameon=False, fontsize=6.5)
es = [e[0] for e in ed]; ev = [e[1] for e in ed]
ax[1].loglog(es, ev, "o-", ms=3, color="#9467bd", label="max |E(t) − E(0)| / E(0)")
g = np.array([4, 0.5]); ax[1].loglog(g, ev[0] * (g / 4) ** 4 * 3, "k:", lw=0.8, label="slope 4")
ax[1].set_xlabel("time step (ms)"); ax[1].set_ylabel("relative energy drift over 2 s")
ax[1].set_title("(b) free motion, no losses"); ax[1].legend(loc="upper right", frameon=False)
from matplotlib.ticker import FixedLocator, FixedFormatter, NullLocator
for a, xs in ((ax[0], steps), (ax[1], es)):
    a.xaxis.set_minor_locator(NullLocator()); a.xaxis.set_major_locator(FixedLocator(xs))
    a.xaxis.set_major_formatter(FixedFormatter([f"{x:g}" for x in xs])); a.invert_xaxis()
fig.set_size_inches(6.6, 2.1)
fig.savefig(os.path.join(FIG, "fig1-convergence.svg")); plt.close(fig)
fig_convergence = "![Convergence of the motor simulation with the time step. (a) Errors of design C relative to a 0.0625 ms reference run; the crank angle and speed at t = 2 s follow the fourth-order slope until round-off. (b) Energy drift of the free, loss-free motion. File `convergence.csv`.](fig/fig1-convergence.svg){width=100%}"

# ------------------------------------------------------------------ seeds
sd = rows("seeds.csv")
srows = [r for r in sd[1:] if r[0].isdigit()]
summ = [r for r in sd[1:] if r[0].startswith("summary")][0]
assert len(srows) == 20 and all(r[1] == "yes" for r in srows)
rms = [float(r[2]) for r in srows]
wall = [float(r[14]) for r in srows]
best = min(rms)
clusters = OrderedDict()
for r in srows:
    key = round(float(r[2]), 6)
    clusters.setdefault(key, []).append(r)
def shape(r):
    c = float(r[7]); return tuple(float(r[k]) / c for k in (6, 8, 9, 10))
t = ["| Result | Seeds | RMS error (mm) | Max. error (mm) | Stroke (mm) | Min. μ (°) | d : r₂ : r₃ : r₄ : p (crank = 1) | Branch |", "|---|---|---|---|---|---|---|---|"]
labels = []
for k, rs in sorted(clusters.items()):
    sub = OrderedDict()
    for r in rs:
        sh = tuple(round(x, 3) for x in shape(r))
        sub.setdefault((sh, r[12]), []).append(r)
    for (sh, br), rr in sub.items():
        seeds = ", ".join(r[0] for r in rr)
        e = [float(r[2]) for r in rr]; mx = [float(r[3]) for r in rr]; s = [float(r[5]) for r in rr]; mu = [float(r[4]) for r in rr]
        spread = max(e) - min(e)
        t.append(f"| {'S1' if k == round(best, 6) else 'S2'} | {seeds} | {statistics.median(e):.4f} | {statistics.median(mx):.3f} | {statistics.median(s):.2f} | {min(mu):.2f} | {sh[0]:.3f} : 1 : {sh[1]:.3f} : {sh[2]:.3f} : {sh[3]:.3f} | {'+1' if br == '1' else '−1'} |")
        note(f"Table 5 group seeds {seeds}", f"rms {statistics.median(e):.4f}, max {statistics.median(mx):.3f}, stroke {statistics.median(s):.2f}, spread {spread:.1e}", "docs/bench/seeds.csv:" + ",".join(str(sd.index(r) + 1) for r in rr), e)
table_seeds = "\n".join(t) + "\n\nTable: Results of the constrained synthesis (design C settings) for seeds 1–20; values are medians within a group. d, r₂, r₃, r₄: ground, crank, coupler, rocker; p: distance of P from A. Branch +1 = crossed, −1 = open circuit (Norton's definition). File `seeds.csv`."
c1 = clusters[round(best, 6)]; c2 = [v for k, v in clusters.items() if k != round(best, 6)][0]
k2 = float(c2[0][2])
spread1 = max(float(r[2]) for r in c1) - min(float(r[2]) for r in c1)
spread2 = max(float(r[2]) for r in c2) - min(float(r[2]) for r in c2)
med_wall = statistics.median(wall)
evals = int(summ[13]) if summ[13] else None
seeds_text = f"""Differential evolution is stochastic, so one run with one seed says little about the method. The constrained synthesis of Section 5 (design C settings, budget per seed: 3 runs × 400 generations × population 80, plus Nelder–Mead polishing, median {evals:,} evaluations) was therefore repeated with seeds 1 to 20 (Table 5). All 20 seeds returned a feasible design. They fall into two results: {len(c1)} seeds reach an RMS path error of {best:.4f} mm and {len(c2)} seeds reach {k2:.4f} mm, {100 * (k2 - best) / best:.1f} % more; within each group the RMS error differs by at most about {sci(max(spread1, spread2), 1)} mm. In the first group, seed 4 found a different linkage with the same coupler curve fit (coupler and rocker exchanged relative to the crank, other branch). Every result sits exactly at the 40° transmission-angle bound, which shows that this constraint is active at the optimum. The median wall time was {med_wall:.2f} s per seed on the machine used; the timing is machine dependent and is the only column of the file that changes between runs."""
note("Sec 4.4: seeds feasible", "20 of 20", f"docs/bench/seeds.csv:{sd.index(summ)+1}", summ[1])
note("Sec 4.4: group sizes and errors", f"{len(c1)} @ {best:.4f}, {len(c2)} @ {k2:.4f}, +{100*(k2-best)/best:.1f}%", "docs/bench/seeds.csv:2-21", (len(c1), len(c2)))
note("Sec 4.4: median wall time", f"{med_wall:.2f} s", "docs/bench/seeds.csv:2-21 col wall_time_s (median computed)", med_wall)
note("Sec 4.4: median evaluations", f"{evals:,}", f"docs/bench/seeds.csv:{sd.index(summ)+1}", summ[13])
note("Sec 4.4: spread within groups", sci(max(spread1, spread2), 0), "docs/bench/seeds.csv:2-21 (computed)", (spread1, spread2))

# ------------------------------------------------------------------ feeder
fd = rows("feeder.csv")
F = OrderedDict((r[0], (r, i + 1)) for i, r in enumerate(fd))
def fv(metric, d):
    r, ln = F[metric]; return r[2:5], ln
def num(s): return float(s.split()[0])
A = json.load(open(os.path.join(BENCH, "design_A.json"), encoding="utf-8"))
C = json.load(open(os.path.join(BENCH, "design_C.json"), encoding="utf-8"))
mot = A["motor"]; req = A["requirements"]
assert C["motor"] == mot and json.load(open(os.path.join(BENCH, "design_B.json"), encoding="utf-8"))["motor"] == mot
subs = {"stroke": f"{req['min_stroke_mm']:g}", "dev": f"{req['stroke_deviation_mm']:g}", "mu": f"{req['min_transmission_deg']:g}",
        "tmax": f"{req['max_input_torque_Nm']:g}", "cs": f"{req['max_speed_fluctuation']:g}", "ts": f"{mot['stall_torque_Nm']:g}",
        "n0": f"{mot['no_load_speed_rpm']:g}", "c": f"{mot['viscous_friction_Nm_s']:g}", "jf": f"{mot['flywheel_kg_m2']:g}",
        "rmax": f"{req['max_joint_reaction_N']:g}"}
for k, v in subs.items():
    note("{{" + k + "}}", v, "docs/bench/design_A.json (requirements / motor), same in design_B.json, design_C.json", v)

def row(label, metric, fmtf, limit="", ok=None):
    r, ln = F[metric]
    cells = [fmtf(x) for x in r[2:5]]
    if ok is not None:
        cells = [c if ok(x) else f"**{c}**" for c, x in zip(cells, r[2:5])]
    note(f"Table 6: {label}", " / ".join(cells), f"docs/bench/feeder.csv:{ln}", r[2:5])
    return f"| {label} | {limit} | " + " | ".join(cells) + " |"
def f3(x): return f"{float(x):.3f}"
def f2(x): return f"{float(x):.2f}"
def f1(x): return f"{float(x):.1f}"
def nofly(x):
    m = re.match(r"([0-9.eE+-]+) \(time step ([0-9.]+) ms\)", x); return f"{float(m.group(1)):.3f} ({m.group(2)} ms)"
def verdict(x):
    v = x.split()[0]; return v if v == "PASS" else "**FAIL**"
lk = F["link lengths ground / crank / coupler / rocker"][0]
t = ["| Quantity | Requirement | A: Hoeken | B: path only | C: constrained |", "|---|---|---|---|---|",
     f"| Ground / crank / coupler / rocker (mm) | | {lk[2]} | {lk[3]} | {lk[4]} |",
     row("Straight working stroke within 1 mm (mm)", "straight working stroke (within 1 mm of a line; 360 positions)", f2, "≥ 60", lambda x: num(x) >= 60),
     row("Max. deviation of the stroke from its line (mm)", "maximum deviation of the working stroke from its least-squares line", f3, "≤ 1", lambda x: num(x) <= 1),
     row("RMS deviation of the stroke (mm)", "RMS deviation of the working stroke from its least-squares line", f3),
     row("Min. transmission angle (°)", "minimum transmission angle (720 positions)", f2, "≥ 40", lambda x: num(x) >= 40 - 1e-9),
     row("Full crank rotation", "full crank rotation", lambda x: x, "yes", lambda x: x == "yes"),
     row("Peak \\|input torque\\| at 60 rpm (N·m)", "peak |input torque| at 60 rpm", f3, "≤ 0.6", lambda x: num(x) <= 0.6),
     row("RMS input torque at 60 rpm (N·m)", "RMS input torque at 60 rpm", f3),
     row("Peak joint reaction (N)", "peak joint reaction", f1, "≤ 100", lambda x: num(x) <= 100),
     row("Peak shaking force (N)", "peak shaking force", f1),
     row("Speed fluctuation C~s~, flywheel 0.15 kg·m²", "speed fluctuation with flywheel (0.15 kg m^2)", f3, "≤ 0.2", lambda x: num(x) <= 0.2),
     row("Speed fluctuation C~s~, no flywheel (time step)", "speed fluctuation without flywheel", nofly),
     row("Mean speed, last turn, with flywheel (rad/s)", "mean speed with flywheel, last turn", f3),
     row("**All requirements**", "requirements overall", verdict)]
table_feeder = "\n".join(t) + "\n\nTable: The three feeder designs under the same payload, mass model and motor. Torques and reactions: prescribed constant speed of 60 rpm, 360 crank positions; speed fluctuation: motor-driven simulation, last full turn of a 20 s run. Bold: the value misses its requirement. File `feeder.csv`."
for d in "ABC":
    pass

# straight stroke recomputed from the path files (same rule as the program) for the figure
def longest_stroke(P, dev):
    n = len(P); best = (0.0, 0, 0)
    for s in range(n):
        idx = (s + np.arange(n)) % n
        Q = P[idx] - P[s]
        cs = np.cumsum(Q, axis=0); css = np.cumsum(Q * Q, axis=0); cxy = np.cumsum(Q[:, 0] * Q[:, 1])
        for cnt in range(2, n + 1):
            mx, my = cs[cnt - 1] / cnt
            xx = css[cnt - 1, 0] / cnt - mx * mx; yy = css[cnt - 1, 1] / cnt - my * my; xy = cxy[cnt - 1] / cnt - mx * my
            a = 0.5 * math.atan2(2 * xy, xx - yy); c, si = math.cos(a), math.sin(a)
            dx = Q[:cnt, 0] - mx; dy = Q[:cnt, 1] - my
            if np.max(np.abs(-si * dx + c * dy)) > dev + 1e-9:
                continue  # same rule as Requirements.LongestStroke: every arc length is tried, no early stop
            al = c * dx + si * dy
            L = al.max() - al.min()
            if L > best[0]: best = (L, s, cnt)
    return best

paths = {}
for d in "ABC":
    pr = rows(f"path_{d}.csv")
    paths[d] = np.array([[float(r[1]), float(r[2])] for r in pr[1:361]])
tg = rows("target.csv"); TG = np.array([[float(r[1]), float(r[2])] for r in tg[1:]])

fig, ax = plt.subplots(1, 3, figsize=(6.6, 2.05), constrained_layout=True)
names = {"A": "A: Hoeken, scaled 0.32", "B": "B: path-only synthesis", "C": "C: constrained synthesis"}
strokes = {}
for k, d in enumerate("ABC"):
    a = ax[k]
    P = paths[d]
    if d != "A":
        a.plot(np.r_[TG[:, 0], TG[0, 0]], np.r_[TG[:, 1], TG[0, 1]], "--", color="0.5", lw=0.9, label="target")
    a.plot(np.r_[P[:, 0], P[0, 0]], np.r_[P[:, 1], P[0, 1]], color=COL[d], lw=1.0, label="coupler curve")
    L, s, cnt = longest_stroke(P, 1.0)
    strokes[d] = L
    idx = (s + np.arange(cnt)) % len(P)
    a.plot(P[idx, 0], P[idx, 1], color="k", lw=2.2, alpha=0.55, label="straight stroke")
    a.set_aspect("equal", adjustable="datalim"); a.set_title(names[d]); a.set_xlabel("x (mm)")
    if k == 0: a.set_ylabel("y (mm)")
    a.text(0.5, 0.04 if d == "A" else 0.5, f"straight stroke {L:.1f} mm", transform=a.transAxes, ha="center", fontsize=7)
h1, l1 = ax[1].get_legend_handles_labels()
fig.legend(h1, ["target", "coupler curve", "straight stroke (within 1 mm)"], loc="outside lower center", ncol=3, frameon=False, fontsize=7)
fig.savefig(os.path.join(FIG, "fig2-paths.svg")); plt.close(fig)
fig_paths = "![Coupler curves of the three designs (360 crank positions). The dark segment is the longest arc that stays within 1 mm of a straight line. B and C are drawn with the synthesis target (dashed): an 80 mm straight bottom with a 35 mm high return. Files `path_A.csv`–`path_C.csv`, `target.csv`.](fig/fig2-paths.svg){width=100%}"

ang = {d: rows(f"angle_{d}.csv") for d in "ABC"}
fig, ax = plt.subplots(1, 2, figsize=(6.6, 2.15), constrained_layout=True)
for d in "ABC":
    r = ang[d][1:]
    x = [float(v[0]) for v in r]
    ax[0].plot(x, [float(v[2]) for v in r], color=COL[d], label=d)
    ax[1].plot(x, [float(v[1]) for v in r], color=COL[d], label=d)
for y in (0.6, -0.6): ax[0].axhline(y, color="k", ls=":", lw=0.8)
ax[0].set_xlabel("crank angle (°)"); ax[0].set_ylabel("input torque (N·m)"); ax[0].set_title("(a) input torque at 60 rpm (limit ±0.6 N·m dotted)")
ax[1].axhline(40, color="k", ls=":", lw=0.8)
ax[1].set_xlabel("crank angle (°)"); ax[1].set_ylabel("transmission angle μ (°)"); ax[1].set_title("(b) transmission angle (limit 40° dotted)")
for a in ax: a.set_xlim(0, 360); a.set_xticks(range(0, 361, 60))
fig.legend(*ax[0].get_legend_handles_labels(), loc="outside lower center", ncol=3, frameon=False)
fig.savefig(os.path.join(FIG, "fig3-torque.svg")); plt.close(fig)
fig_torque = "![Prescribed-speed inverse dynamics at 60 rpm with the 0.5 kg payload: (a) input torque and (b) transmission angle over one crank turn. Files `angle_A.csv`–`angle_C.csv`.](fig/fig3-torque.svg){width=100%}"

fig, ax = plt.subplots(1, 2, figsize=(6.6, 2.15), constrained_layout=True)
for d in "ABC":
    r = rows(f"speed_{d}.csv")[1:]
    tw = [(float(v[0]), float(v[1])) for v in r if v[1] != ""]
    # speed_X.csv writes every 10th sample of both runs on one row and labels the row with the time of the flywheel run;
    # the run without flywheel used a smaller step for B and C, so its true time is (row index) x 10 x its own step.
    dtn = float(re.search(r"time step ([0-9.]+) ms", F["speed fluctuation without flywheel"][0][2 + "ABC".index(d)]).group(1)) / 1000
    vn = [float(v[2]) for v in r if v[2] != ""]
    tn = [(k * 10 * dtn, x) for k, x in enumerate(vn) if k * 10 * dtn >= 18 - 1e-9]
    ax[0].plot(*zip(*tw), color=COL[d], label=d, lw=0.9)
    ax[1].plot(*zip(*tn), color=COL[d], label=d, lw=0.9)
for a in ax: a.axhline(2 * math.pi, color="k", ls=":", lw=0.8)
ax[0].set_xlabel("time (s)"); ax[0].set_ylabel("crank speed (rad/s)"); ax[0].set_title("(a) with flywheel 0.15 kg·m², 0–20 s")
ax[1].set_xlabel("time (s)"); ax[1].set_ylabel("crank speed (rad/s)"); ax[1].set_title("(b) without flywheel, last 2 s")
fig.legend(*ax[0].get_legend_handles_labels(), loc="outside lower center", ncol=3, frameon=False)
fig.savefig(os.path.join(FIG, "fig4-motor.svg")); plt.close(fig)
fig_motor = "![Motor-driven simulation (stall torque 1.5 N·m, no-load speed 66 rpm, viscous friction 0.02 N·m·s) from rest: (a) start-up with the flywheel; (b) the last two seconds without the flywheel. Dotted: 60 rpm. Files `speed_A.csv`–`speed_C.csv`.](fig/fig4-motor.svg){width=100%}"

# check the recomputed strokes against feeder.csv (path files are stored in single precision)
fs = F["straight working stroke (within 1 mm of a line; 360 positions)"][0][2:5]
stroke_check = {d: (strokes[d], float(fs[i])) for i, d in enumerate("ABC")}

# ------------------------------------------------------------------ numbers used in text
def fnum(metric, i): return num(F[metric][0][2 + i])
mA, mB, mC = (fnum("minimum transmission angle (720 positions)", i) for i in range(3))
tA, tB, tC = (fnum("peak |input torque| at 60 rpm", i) for i in range(3))
rA, rB, rC = (fnum("peak joint reaction", i) for i in range(3))
sA, sB, sC = (fnum("straight working stroke (within 1 mm of a line; 360 positions)", i) for i in range(3))
cA, cB, cC = (fnum("speed fluctuation with flywheel (0.15 kg m^2)", i) for i in range(3))
nA, nB, nC = (fnum("speed fluctuation without flywheel", i) for i in range(3))
for lab, v in [("mu A", mA), ("mu B", mB), ("torque A", tA), ("torque B", tB), ("torque C", tC), ("reaction B", rB), ("reaction C", rC), ("stroke A", sA), ("stroke B", sB), ("stroke C", sC), ("Cs A", cA), ("Cs B", cB), ("Cs C", cC), ("Cs no flywheel A", nA), ("Cs no flywheel B", nB), ("Cs no flywheel C", nC)]:
    note(f"Sec 5.3 / abstract: {lab}", f"{v:.4g}", "docs/bench/feeder.csv (row of that metric)", v)

discussion = f"""**Design A** is the classical answer. Scaled to the stroke, it meets the stroke ({sA:.1f} mm), torque ({tA:.3f} N·m), reaction and speed-fluctuation requirements, with the smallest torque and fluctuation of the three. It fails one requirement: its transmission angle falls to {mA:.1f}° (Fig. 3b), well below 40°. A straight-line linkage chosen from a catalogue is therefore not enough when the drive quality is specified as well.

**Design B** follows the shape of the target, but the search was free to use any proportions, and it chose a linkage whose transmission angle drops to {mB:.1f}°, close to a dead point. The consequences appear only in the dynamics: the peak input torque is {tB:.2f} N·m, {tB / tC:.1f} times that of C, the peak joint reaction is {rB:.0f} N against {rC:.0f} N for C, and the speed fluctuation with the same flywheel is {cB:.2f}, above the 0.2 limit. Its straight stroke, {sB:.1f} mm, is also shorter than required. A good path fit alone says little about whether a linkage can be driven.

**Design C** meets every requirement. The transmission-angle constraint is active ({mC:.1f}°), the stroke is {sC:.1f} mm, and the torque ({tC:.3f} N·m) and reaction ({rC:.1f} N) are close to those of the small Hoeken linkage although C is about four times longer in the ground link. Torque, reaction and speed fluctuation were not part of the synthesis objective; they were screened afterwards against the requirement list, and C passed. Without the flywheel, its speed fluctuation would be {nC:.2f} instead of {cC:.3f}, so the flywheel is a necessary part of this design; for B the fluctuation without flywheel is {nB:.2f}, i.e. the crank speed varies by more than its mean value (Fig. 4b). The B and C runs without flywheel needed a 0.25 ms time step: the 1 ms run stopped at the half-step check, and the case study reran it with a quarter of the step (Table 6).

The study shows the trade-off the tool is built to expose: the design with the best kinematic fit is not the best machine, and the classical design meets every requirement except the transmission angle. Only the synthesis that carries the transmission-angle and rotation constraints inside the search produced a design that meets the whole specification."""

abstract_result = f"All 13 cross-checks pass; all 160 analytic and hand-derived reference values and 28 of 30 values printed in Norton's worked examples agree within their tolerances, the other two exceed the tolerance by at most {max(abs(open_res), abs(cross_res)) - 0.005:.5f}°, consistent with the book rounding a three-decimal value a second time. The time integration converges at fourth order, and 20 of 20 synthesis seeds return a feasible design. Of the three feeder designs, only the constrained synthesis meets every requirement."

conclusion = f"""FourBar v2 covers the analysis-to-design loop for planar four-bar linkages in one model, from position to motor speed, and every result it reports can be recomputed: by thirteen independent cross-checks inside the program, by {par[0] + sta[0]} analytic and hand-derived values, by {nor[0]} values printed in Norton's worked examples ({nor[1]} within half a unit of the last printed digit, the other two at most {max(abs(open_res), abs(cross_res)) - 0.005:.5f}° beyond it), and by convergence and repeatability studies. The feeder study shows why the requirements belong inside the synthesis: a path-only synthesis matched the shape but produced a near-dead-point linkage with {tB / tC:.1f} times the torque of the constrained design, the classical Hoeken linkage missed the transmission-angle requirement, and only the constrained synthesis met the full specification. All numbers are regenerated by `FourBar.exe --bench`. The results are numerically verified; they have not been validated against a physical linkage."""

# ------------------------------------------------------------------ selftest
st = open(SELFTEST, encoding="utf-8", errors="replace").read()
m = re.search(r"ALL PASSED\s*\(?(\d+)", st) or re.search(r"(\d+)\s*(?:checks|tests)?[^\n]*ALL PASSED", st)
passed_line = [l for l in st.splitlines() if "PASS" in l.upper() and ("ALL" in l.upper() or "FAIL" in l.upper())]
selftest_count = None; selftest_result = None
mm = re.search(r"ALL PASSED[^\d]*(\d+)", st)
if mm:
    selftest_count = mm.group(1); selftest_result = "all passed"
note("{{selftest_count}} / {{selftest_result}}", f"{selftest_count} / {selftest_result}", f"selftest output ({os.path.basename(SELFTEST)}): '{passed_line[-1] if passed_line else ''}'", st[-200:])

# ------------------------------------------------------------------ fill
src = open(os.path.join(HERE, "report.md"), encoding="utf-8").read()
fills = {
    "date": "2026-12-04", "version": "v2.0.0", "abstract_result": abstract_result,
    "table_verification": table_verification, "benchmarks_text": benchmarks_text,
    "table_benchmarks": table_groups + "\n\n" + table_norton,
    "convergence_text": convergence_text, "fig_convergence": fig_convergence, "table_sampling": table_sampling,
    "seeds_text": seeds_text, "table_seeds": table_seeds, "fig_paths": fig_paths, "table_feeder": table_feeder,
    "fig_torque": fig_torque, "fig_motor": fig_motor, "discussion": discussion, "conclusion": conclusion,
    "selftest_count": selftest_count, "selftest_result": selftest_result, "extra_refs": "",
}
fills.update(subs)

# corrections of the draft text where it did not match the code or the data (each must match exactly once)
edits = [
 (r"m_j \Big|\frac{\partial \mathbf r_{Gj}}{\partial q}\Big|^2", r"m_j \left|\frac{\partial \mathbf r_{Gj}}{\partial q}\right|^2"),
 (r"m_P \Big|\frac{\partial \mathbf r_P}{\partial q}\Big|^2", r"m_P \left|\frac{\partial \mathbf r_P}{\partial q}\right|^2"),
 (r"\tfrac12 J'(q)\,\dot q^2", r"\tfrac12 \frac{dJ}{dq}\,\dot q^2"),
 (r"$J'(q)$ is evaluated", r"$dJ/dq$ is evaluated"),
 (r"$\arg a$ the rotation", r"$\arg(a)$ the rotation"),
 (r"crank $=1$,", r"$r_2 = 1$,"),
 (r"$|r_3-r_4| \le \overline{O_4A} \le r_3+r_4$", r"$|r_3-r_4| \le |O_4A| \le r_3+r_4$"),
 ("every cyclic shift and both running directions are tried.", "every cyclic shift is tried, and both running directions unless the direction of the target is required."),
 ("`--export <design> <folder>`", "`--export <design file> <folder>`"),
 ("The closed-form solution is polished by Newton–Raphson on the two scalar loop equations to a residual below $10^{-12}$ of the link size. The linkage is classified by the Grashof condition $s+\\ell \\le p+q$, and the crank turns fully without passing a singular position when $d+r_2 < r_3+r_4$ and $|d-r_2| > |r_3-r_4|$.",
  "The closed-form solution is polished by Newton–Raphson on the two scalar loop equations until the sum of their absolute residuals is below $10^{-12}$ mm (at most six iterations). The linkage is classified by the Grashof condition $s+\\ell \\le p+q$, and the crank can turn fully when $d+r_2 \\le r_3+r_4$ and $|d-r_2| \\ge |r_3-r_4|$."),
 ("default: uniform slender bar, $I_G = m\\ell^2/12$)", "default: a uniform slender bar of 1 kg, centre of mass at mid-length, $I_G = m\\ell^2/12$)"),
 ("every step is repeated as two half steps and rejected when the two results differ by more than $10^{-5}$ (relative), so a step that is too large is reported instead of silently accepted.",
  "every step is repeated as two half steps, and the run stops with an error when the two results differ by more than $10^{-5}$ (relative), so a step that is too large is reported instead of silently accepted. The case study of Section 5 reruns such a run with the step divided by 4 (at most three times) and reports the step used."),
 ("An infeasible shape has cost $2 + \\sum_i v_i + 0.01\\,E_{\\text{rel}}$, where $v_i$ are normalised violations of: full crank rotation, traversal direction, minimum transmission angle, maximum link-length ratio, maximum link length and the editor's size limits.",
  "An infeasible shape has cost $2 + \\sum_i v_i + 0.01\\,E_{\\text{rel}}$, where $v_i$ are normalised violations of: traversal direction, minimum transmission angle, maximum link-length ratio, maximum link length and the editor's size limits. When full rotation is required, a shape whose crank cannot turn fully is not traced at all; it receives the cost $1000 - s$, where $s<0$ is the slack of the rotation condition of Section 2.1."),
 ("Table 1 lists the checks and their result for the constrained feeder design (design C of Section 5).",
  "Table 1 lists the checks and their result for the constrained feeder design (design C of Section 5). All thirteen pass; the largest residual is %s of its tolerance." % sci(max_ratio_v, 0)),
 ("The tolerances follow from the method, not from the result: central differences with step $h$ have a truncation error of order $h^4$ (five-point stencil), about $10^{-9}$ relative at the step used, so $10^{-6}$ leaves three orders of margin for round-off; linear-algebra identities are held to $10^{-9}$ of the link size.",
  "The tolerances follow from the method, not from the result: the finite differences use a five-point stencil with a step of 0.004 rad of crank angle, whose truncation error is of order $h^4$ and far below the tolerance of $10^{-6}$ of the largest value in the cycle; geometric identities are held to $10^{-9}$ mm. A finite difference that does not converge near a dead point is counted as skipped, not compared; for design C no position was skipped."),
 ("Requirements: straight working stroke at least {{stroke}} mm long with at most {{dev}} mm deviation from a straight line; the crank turns fully; minimum transmission angle {{mu}}°; 0.5 kg payload carried at $P$; crank speed 60 rpm; peak input torque at most {{tmax}} N·m and speed fluctuation at most {{cs}} under the drive motor (stall torque {{ts}} N·m, no-load speed {{n0}} rpm, viscous friction {{c}} N·m·s, flywheel {{jf}} kg·m²). Links are uniform steel-like bars with the tool's default mass model, identical for all designs. The target path for synthesis is a D-shaped closed curve: a 60 mm straight working stroke and a curved return.",
  "Requirements: straight working stroke at least {{stroke}} mm long with at most {{dev}} mm deviation from a straight line; the crank turns fully without dead points; minimum transmission angle {{mu}}°; 0.5 kg payload carried at $P$; crank speed 60 rpm; peak input torque at most {{tmax}} N·m and peak joint reaction at most {{rmax}} N at that speed; speed fluctuation at most {{cs}} under the drive motor (stall torque {{ts}} N·m, no-load speed {{n0}} rpm, viscous friction {{c}} N·m·s, flywheel {{jf}} kg·m²), with gravity acting. Every link is a uniform slender bar of 1 kg (the tool's default mass model), identical for all designs. The target path for synthesis is a D-shaped closed curve: a straight bottom 80 mm long, run left to right, and a half-ellipse return 35 mm high, sampled at 64 points equally spaced along its length."),
 ("scaled uniformly to the smallest size whose straight stroke reaches the required length.",
  "scaled uniformly, in steps of 0.01, to the smallest size whose straight stroke reaches the required length: factor 0.32, crank 12.8 mm."),
 ("The synthesis of Section 3.2 to the D-shaped target with only assembly required: no full-rotation, transmission-angle or link-ratio constraint.",
  "The synthesis of Section 3.2 to the D-shaped target with only assembly and the editor's size limits required: no full-rotation, transmission-angle, link-ratio or direction constraint (seed 1)."),
 ("The same target and budget with full rotation, $\\mu_{\\min} \\ge 40^\\circ$, link-ratio and length limits, one assembly branch and the traversal direction of the target.",
  "The same target and budget with full rotation, $\\mu_{\\min} \\ge 40^\\circ$, link ratio at most 8, links at most 400 mm, one assembly branch and the traversal direction of the target (seed 1)."),
 ("`--bench <folder>` regenerates every table and figure input of this report. Synthesis seeds are fixed, so two runs give identical files.",
  "`--bench <folder>` regenerates every table and figure input of this report. Synthesis seeds are fixed, so two runs give identical files apart from the wall-time column of the seed study. The figures of this report are drawn from those files by a short Python script kept with the report source."),
 ("2. J. M. McCarthy and G. S. Soh, *Geometric Design of Linkages*, 2nd ed., Springer, 2011.\n3. R. Storn", "2. R. Storn"),
 ("4. J. A. Nelder and R. Mead", "3. J. A. Nelder and R. Mead"),
 ("searched by differential evolution [3] and the best candidate is refined with the Nelder–Mead simplex [4]", "searched by differential evolution [2] and the best candidate is refined with the Nelder–Mead simplex [3]"),
 ("1. R. L. Norton, *Design of Machinery*, 6th ed., McGraw-Hill Education, 2020.",
  "1. R. L. Norton, *Design of Machinery*, 6th ed., McGraw-Hill Education, 2020. Examples used: 4-1 (pp. 194–195), 6-7 (pp. 323–324), 7-2 (pp. 368–369), 11-3 (pp. 602–605), 11-4 (pp. 614–615)."),
 ("Results are numerically verified and benchmarked against analytic and published cases; they are not validated against measurements of a physical linkage. Extrema are found by sampling the crank angle; Section 4.3 shows how they change with sampling density.",
  "Results are numerically verified and benchmarked against analytic and published cases; they are not validated against measurements of a physical linkage. Torque, reaction and speed limits are screened after synthesis, not optimised. Extrema are found by sampling the crank angle; Section 4.3 shows how they change with sampling density."),
]
for a, b in edits:
    n = src.count(a)
    if n != 1:
        raise SystemExit(f"edit matched {n} times: {a[:80]}")
    src = src.replace(a, b)
for k, v in fills.items():
    if v is None:
        raise SystemExit(f"no value for {k}")
    src = src.replace("{{" + k + "}}", str(v))
left = re.findall(r"\{\{[^}]*\}\}", src)
if left:
    raise SystemExit(f"placeholders left: {left}")
src = src.replace("\n\n\n", "\n\n")
open(os.path.join(HERE, "report-filled.md"), "w", encoding="utf-8", newline="\n").write(src)

with open(os.path.join(HERE, "numbers-check.md"), "w", encoding="utf-8", newline="\n") as fh:
    fh.write("# Numbers check: report-filled.md -> --bench files\n\nGenerated by fill.py from D:/_ai/fourbar/docs/bench (FourBar --bench output, commit 78b37ab). Each line: place in the report -> value as written -> file:row -> raw value in the file.\n\n")
    fh.write("Stroke recomputed from path_*.csv with the program's rule (cross-check of feeder.csv; path files are single precision): " +
             ", ".join(f"{d}: {v[0]:.3f} vs {v[1]:.3f} mm" for d, v in stroke_check.items()) + "\n\n")
    fh.write("| Place | Written | Source | Raw |\n|---|---|---|---|\n")
    for w, v, s, r in checks:
        rr = str(r).replace("|", "/").replace("\n", " ")
        if len(rr) > 160: rr = rr[:160] + "..."
        fh.write(f"| {w.replace('|', '/')} | {str(v).replace('|', '/')} | {s} | {rr} |\n")
print("ok", len(checks), "numbers;", stroke_check)
