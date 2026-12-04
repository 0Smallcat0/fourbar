# FourBar

**Computational Mechanism Analysis & Constrained Design Synthesis** of planar four-bar linkages

[English](#fourbar) | [繁體中文](#zh-tw)

FourBar is a Windows desktop tool (C#, .NET 10) that covers the whole design loop for one mechanism class: analyse a four-bar linkage, state the requirements, synthesise a linkage that meets them, check its dynamics and drive motor, and compare candidate designs. Every computed quantity can be checked: the program recomputes its results by independent methods and compares them with analytic cases and published textbook values.

**Technical report:** [FourBar v2: Technical Report and Numerical Verification (PDF, 9 pages)](docs/FourBar-v2-Technical-Report.pdf). It states the model, the numerical methods, the verification and a worked design study.

![Main window: feeder design C with its coupler curve, the D-shaped target and the transmission angle over the crank turn](docs/img/main.png)

## Features

| Area | What it does |
| --- | --- |
| Analysis | Position, velocity and acceleration of every link and of the coupler point; Grashof type, rocker range, dead points and transmission angle over the crank turn, updated while you drag a joint |
| Inverse dynamics | Link masses (uniform slender bars by default, or entered), a payload at the coupler point, external force, load torque and gravity, with an optional crank-angle window for the loads; gives the input torque, the joint reactions, the shaking force and the shaking moment at a prescribed crank speed |
| Motor simulation | Motor-driven forward dynamics from rest: linear DC-motor torque–speed line, flywheel and viscous friction, integrated with fourth-order Runge–Kutta and a step-doubling check; reports mean speed, speed fluctuation, steady state and stall, exports a CSV |
| Constrained synthesis | Draw a closed path or pick a shape; differential evolution plus Nelder–Mead finds a linkage whose coupler point follows it, with full crank rotation, minimum transmission angle, maximum link ratio, maximum link length and traversal direction inside the search (feasibility-first ranking, fixed random seed) |
| Requirements | A list of requirements, each with a limit, a verdict (pass, fail, not checked) and the method used: full rotation, dead points, minimum transmission angle, path RMS and maximum error, straight working stroke, peak input torque, peak joint reaction, speed fluctuation |
| Verification | Thirteen independent cross-checks of the current design (closed-form against finite differences, virtual work, energy and momentum balances, dyad solutions); each row shows both values, the residual and the tolerance |
| Comparison and report | Several designs side by side (coupler curves, transmission angle, input torque, a metrics table with the requirement verdicts); a four-page engineering report with print preview |
| Design library | Designs, loads, motor and requirements stored in a local SQLite library; import and export of `.fbar` text files; undo and redo |
| `--export` | `FourBar.exe --export <design.fbar> <folder>` writes `cycle.csv` (one crank turn), `sim.csv` (motor simulation) and `params.json` (every parameter with units and sign conventions) for an outside program to re-check |
| `--bench` | `FourBar.exe --bench <folder>` regenerates every table and figure input of the technical report (the files are in [docs/bench](docs/bench)) |
| `--selftest` | `FourBar.exe --selftest <file>` runs 209 automated checks, including known-answer tests; exit code 0 means all passed |

The interface starts in Traditional Chinese; the **Language** menu switches it to English.

| Inverse dynamics | Motor simulation |
| --- | --- |
| ![Inverse dynamics window](docs/img/dynamics.png) | ![Motor simulation window](docs/img/motor.png) |
| **Constrained path synthesis** | **Requirement check** |
| ![Path synthesis window](docs/img/path-synthesis.png) | ![Requirement check window](docs/img/requirements.png) |

![Verification window: thirteen independent checks of feeder design C, all PASS](docs/img/verification.png)

![Comparison of the three feeder designs](docs/img/compare.png)

*Compare window. Its last row counts the requirements without the motor simulation, so the speed-fluctuation requirement shows as not checked; with the simulation (`--bench`, report Table 6) design C passes every requirement and A and B fail.*

<img src="docs/img/report-preview.png" alt="Print preview of the four-page engineering report" width="560">

## Verification summary

All numbers come from `FourBar.exe --bench` (files in [docs/bench](docs/bench)); details in the [technical report](docs/FourBar-v2-Technical-Report.pdf), Section 4.

| Check | Result |
| --- | --- |
| Independent cross-checks of design C, 360 crank positions | 13 of 13 pass; largest residual 7×10⁻⁴ of its tolerance |
| Analytic cases (parallelogram linkage, 8 crank angles with and without crank acceleration, 9 quantities each) | 144 of 144 values pass |
| Static input torque against virtual work derived by hand | 16 of 16 values pass |
| Norton, *Design of Machinery* 6th ed., worked examples 4-1, 6-7, 7-2, 11-3, 11-4 | 28 of 30 printed values within half a unit of the last printed digit; the two exceptions are θ₄ of Ex. 4-1, open and crossed (residuals 0.00512° and 0.00504° against 0.005°), consistent with double rounding in the book |
| Time integration (RK4) | observed order 4.0; crank-angle error 2.7×10⁻¹¹ rad at a 4 ms step |
| Synthesis repeatability, seeds 1–20 | 20 of 20 return a feasible design; two result groups, RMS path error 0.9466 mm (12 seeds) and 0.9547 mm (8 seeds) |
| Self test | 209 automated checks pass |

The results are numerically verified; they have not been validated against measurements of a physical linkage.

### Case study: a straight-line feeder

Requirement: a straight working stroke of at least 60 mm within 1 mm, full crank rotation, minimum transmission angle 40°, a 0.5 kg payload at 60 rpm, peak input torque ≤ 0.6 N·m, peak joint reaction ≤ 100 N, speed fluctuation ≤ 0.2 under a given motor and flywheel. Torques and reactions are at a prescribed constant 60 rpm; the speed fluctuation is from the motor-driven simulation.

| | A: Hoeken, scaled | B: path-only synthesis | C: constrained synthesis |
| --- | --- | --- | --- |
| Straight stroke within 1 mm | 60.21 mm | 54.11 mm | 72.49 mm |
| Minimum transmission angle | 23.07° | 2.80° | 40.00° |
| Peak input torque | 0.238 N·m | 1.982 N·m | 0.426 N·m |
| Peak joint reaction | 30.1 N | 460.5 N | 31.4 N |
| Speed fluctuation (flywheel 0.15 kg·m²) | 0.062 | 0.259 | 0.136 |
| All requirements | fail | fail | **pass** |

Only the synthesis that carries the transmission-angle and rotation constraints inside the search meets the whole specification. The three designs are in the **Examples** menu.

## How to run

1. Download `FourBar-win-x64.zip` from the [Releases page](https://github.com/0Smallcat0/fourbar/releases/latest).
2. Unzip it to any folder. The folder is self-contained; no .NET installation is needed.
3. Run `FourBar.exe`. The program is not code-signed, so Windows SmartScreen may show "Windows protected your PC": click **More info → Run anyway**.

The design library is `%APPDATA%\FourBar\fourbar.db` (SQLite) and the language setting is `%APPDATA%\FourBar\settings.txt`; deleting both returns the program to its first-run state.

## Build from source

Requires Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet run --project src/FourBar -c Release

# headless modes (no window is shown)
dotnet run --project src/FourBar -c Release -- --selftest "$PWD\selftest.txt"
dotnet run --project src/FourBar -c Release -- --bench "$PWD\bench"
dotnet run --project src/FourBar -c Release -- --export "$PWD\design.fbar" "$PWD\export"
dotnet run --project src/FourBar -c Release -- --shot "$PWD\shots" en
dotnet run --project src/FourBar -c Release -- --solve problem.json result.json
```

The numerical core (`Kinematics.cs`, `Dynamics.cs`, `MotorSimulation.cs`, `PathSynthesis.cs`, `Requirements.cs`, `Verification.cs`, `Benchmarks.cs`) is separate from the windows and uses no third-party numerical library. The textbook reference values are in `benchmarks/textbook.json`; the report source, its figure script and the number-by-number source table are in [docs/report](docs/report).

## Headless mechanism solver for AI callers (`--solve`)

`FourBar.exe --solve problem.json result.json` analyses any planar mechanism written as vector loops, the form used in the course solutions: revolute and prismatic joints, several loops, rolling contact, offset centres of gravity. It returns positions, first- and second-order kinematic coefficients, point velocities and accelerations, A/B inertia coefficients, required input torque, limit and dead positions, time ratio, and motor-driven forward dynamics (course Euler scheme with an RK4 reference). Every pose is cross-checked by finite differences. The input and output format is in [docs/solve-cli.md](docs/solve-cli.md); two worked past-exam files are in [docs/bench/solve-examples](docs/bench/solve-examples). The self-test checks the solver against the closed-form four-bar on 300 random linkages, the closed-form offset slider-crank, and an official past-exam solution. The graphical program below is unchanged.

Benchmark (December 2026): 164 numeric sub-questions from earlier cohorts' 機動學 (kinematics and dynamics of machinery) exams that `--solve` covers, each scored by script against the official TA solution (pass = within 0.5 % or the last printed digit). FourBar with a reference set-up from the question and figure: 145 pass (88.4 %); Claude Sonnet calling `--solve` from the question text alone: 133 (81.1 %); the same model without tools: 124 (75.6 %). The gap is largest on motor-driven forward dynamics (23, 20 and 10 of 24). Most remaining reference misses are graph-read or single Newton–Raphson-step items and typos in the official solutions.

## Mouse and keys

| Mouse or key | Action |
| --- | --- |
| Left-drag empty space or joint A | Turn the crank |
| Left-drag joint B / point P / pivot O4 | Change coupler and rocker / move the coupler point / change the ground link |
| Wheel / right-drag / Home | Zoom / pan / reset the view |
| Arrow keys (with Shift) | Step the crank by 1° (10°) |
| Space | Play or pause |
| Ctrl+Z / Ctrl+Y | Undo / redo |
| Ctrl+D / Ctrl+K / Ctrl+L | Path synthesis / compare with a design file / design library |

The colour of the coupler shows the transmission angle (green at 40° or more, orange from 30°, red below 30°). In analysis the transmission angle is reported and flagged, not enforced; it is a constraint only inside the synthesis and a limit only in the requirement check.

## Scope and limits

The graphical program: planar four-bar linkages with revolute joints only (the headless `--solve` mode above covers general vector loops). Links are rigid, joints are ideal (no clearance or joint friction; only a viscous term on the crank), and the payload is a point mass. No stresses, deflections or vibration are computed; the motor is a steady-state torque–speed line without electrical dynamics, control or thermal limits. Torque, reaction and speed limits are screened by the requirement check after synthesis, not optimised. Extreme values are found by sampling the crank angle. The synthesis is a stochastic global search; no claim of global optimality is made.

## Author

Chih-Chun Tsai, Department of Mechanical Engineering, National Cheng Kung University. Started as a course project in Windows Programming, NCKU.

---

<a id="zh-tw"></a>

# FourBar（繁體中文）

**平面四連桿的計算機構分析與限制條件設計合成**

FourBar 是 Windows 桌面程式（C#、.NET 10），把一類機構的設計流程做完整：分析四連桿、寫下需求、合成出符合需求的機構、檢查它的動力學與驅動馬達，並比較不同設計。每個計算出的量都可以被檢查：程式用獨立的方法重算自己的結果，也和解析解與教科書上印出的數值比對。

**技術報告（英文）：**[FourBar v2: Technical Report and Numerical Verification（PDF，9 頁）](docs/FourBar-v2-Technical-Report.pdf)，內容是模型、數值方法、驗證與一個完整的設計案例。

## 功能

| 項目 | 內容 |
| --- | --- |
| 分析 | 各桿與連桿點的位置、速度、加速度；Grashof 類型、搖桿範圍、死點、整圈的傳動角，拖曳關節時即時更新 |
| 逆動力學 | 桿件質量（預設為均勻細長桿，也可自行輸入）、連桿點上的負載、外力、負載力矩與重力，負載可只作用在一段曲柄角；算出指定曲柄轉速下的輸入扭矩、各接頭反力、搖撼力與搖撼力矩 |
| 馬達模擬 | 由馬達驅動、從靜止起動的順向動力學：直流馬達的線性扭矩–轉速關係、飛輪、黏性摩擦，用四階 Runge–Kutta 積分並以步長減半檢查；給出平均轉速、轉速變動率、是否穩定與是否失速，可匯出 CSV |
| 限制條件合成 | 畫一條封閉軌跡或選內建形狀，用差分進化加 Nelder–Mead 找出連桿點走這條軌跡的機構；曲柄整圈轉動、最小傳動角、最大桿長比、最大桿長與行進方向都在搜尋之內（可行解優先排序、固定亂數種子） |
| 需求檢查 | 每項需求有上下限、判定（通過、不通過、未檢查）與所用方法：整圈轉動、死點、最小傳動角、軌跡 RMS 與最大誤差、直線工作行程、最大輸入扭矩、最大接頭反力、轉速變動率 |
| 驗證 | 對目前設計做 13 項獨立交叉檢查（封閉解對有限差分、虛功、能量與動量平衡、雙桿組解法），每列列出兩個值、殘差與容許值 |
| 比較與報告 | 多個設計並排比較（連桿點曲線、傳動角、輸入扭矩、含需求判定的指標表）；四頁工程報告，可預覽列印 |
| 設計資料庫 | 設計、負載、馬達與需求存在本機 SQLite 資料庫；可匯入匯出 `.fbar` 文字檔；可復原與重做 |
| `--export` | `FourBar.exe --export <設計檔.fbar> <資料夾>` 輸出 `cycle.csv`（一整圈）、`sim.csv`（馬達模擬）與 `params.json`（全部參數、單位與正負號約定），供外部程式重算 |
| `--bench` | `FourBar.exe --bench <資料夾>` 重新產生技術報告的每個表與圖的資料（檔案在 [docs/bench](docs/bench)） |
| `--selftest` | `FourBar.exe --selftest <檔案>` 執行 209 項自動檢查（含已知答案測試），結束碼 0 表示全部通過 |

介面預設為繁體中文，可在「語言」選單切換成英文。截圖見上方英文段。

## 驗證結果

數字都來自 `FourBar.exe --bench`（[docs/bench](docs/bench)），詳見[技術報告](docs/FourBar-v2-Technical-Report.pdf)第 4 節。

| 檢查 | 結果 |
| --- | --- |
| 設計 C 的獨立交叉檢查，360 個曲柄位置 | 13 項全數通過；最大殘差為容許值的 7×10⁻⁴ |
| 解析案例（平行四連桿，8 個曲柄角、有無曲柄角加速度，每組 9 個量） | 144 個值全數通過 |
| 靜態輸入扭矩對手推的虛功解 | 16 個值全數通過 |
| Norton《Design of Machinery》第 6 版例題 4-1、6-7、7-2、11-3、11-4 | 30 個印出值中 28 個落在最後一位的半個單位內；另外兩個是例 4-1 開式與交叉式的 θ₄（殘差 0.00512° 與 0.00504°，容許值 0.005°），符合書中兩次四捨五入 |
| 時間積分（RK4） | 實測收斂階數 4.0；步長 4 ms 時曲柄角誤差 2.7×10⁻¹¹ rad |
| 合成的重現性，種子 1–20 | 20 個都找到可行設計；分成兩組，RMS 軌跡誤差 0.9466 mm（12 個）與 0.9547 mm（8 個） |
| 自我測試 | 209 項自動檢查全數通過 |

以上是數值驗證，尚未和實體機構的量測比對。

### 案例：直線送料機構

需求：直線工作行程至少 60 mm、偏差 1 mm 以內，曲柄整圈轉動，最小傳動角 40°，60 rpm 下帶 0.5 kg 負載，最大輸入扭矩 ≤ 0.6 N·m，最大接頭反力 ≤ 100 N，在指定馬達與飛輪下轉速變動率 ≤ 0.2。扭矩與反力是在固定 60 rpm 下算的；轉速變動率來自馬達驅動模擬。

| | A：Hoeken 等比放大 | B：只看軌跡的合成 | C：限制條件合成 |
| --- | --- | --- | --- |
| 1 mm 內的直線行程 | 60.21 mm | 54.11 mm | 72.49 mm |
| 最小傳動角 | 23.07° | 2.80° | 40.00° |
| 最大輸入扭矩 | 0.238 N·m | 1.982 N·m | 0.426 N·m |
| 最大接頭反力 | 30.1 N | 460.5 N | 31.4 N |
| 轉速變動率（飛輪 0.15 kg·m²） | 0.062 | 0.259 | 0.136 |
| 全部需求 | 不通過 | 不通過 | **通過** |

只有把傳動角與整圈轉動放進搜尋的合成，得到符合全部規格的設計。三個設計都在「範例」選單裡。

## 執行

1. 到 [Releases 頁面](https://github.com/0Smallcat0/fourbar/releases/latest)下載 `FourBar-win-x64.zip`。
2. 解壓縮到任一資料夾（自足，不需要另外安裝 .NET）。
3. 執行 `FourBar.exe`。程式沒有程式碼簽章，Windows SmartScreen 可能顯示「Windows 已保護您的電腦」：按「**其他資訊 → 仍要執行**」。

設計資料庫在 `%APPDATA%\FourBar\fourbar.db`（SQLite），語言設定在 `%APPDATA%\FourBar\settings.txt`；刪掉這兩個檔就回到第一次執行的狀態。

## 從原始碼建置

需要 Windows 與 [.NET 10 SDK](https://dotnet.microsoft.com/download)。指令同英文段的〈Build from source〉。

## 給 AI 呼叫的無視窗機構求解器（`--solve`）

`FourBar.exe --solve problem.json result.json` 分析任何寫成向量迴路的平面機構（課程解答用的寫法）：轉動與滑動接頭、多個迴路、滾動接觸、偏離桿線的質心。輸出位置、一階與二階運動係數、各點速度與加速度、A/B 慣性係數、所需輸入扭矩、極限與死點位置、急回時間比，以及馬達驅動的正向動力學（課程的 Euler 法，並以 RK4 對照）；每個姿態都用有限差分交叉檢查。輸入輸出格式見 [docs/solve-cli.md](docs/solve-cli.md)，兩個過去考題的範例檔在 [docs/bench/solve-examples](docs/bench/solve-examples)。自我測試拿它對 300 組隨機四連桿的封閉解、偏置滑塊曲柄的封閉解，以及一份官方考題解答。圖形介面不變。

基準測試（2026 年 12 月）：取往屆機動學考題中 `--solve` 涵蓋的 164 個數值小題，逐題用程式對官方助教解答評分（誤差在 0.5% 或最後一位數內算通過）。FourBar 加上依題目與附圖寫的參考建模：145 題通過（88.4%）；Claude Sonnet 只看題目文字、自己呼叫 `--solve`：133 題（81.1%）；同一模型不用工具：124 題（75.6%）。差距最大的是馬達驅動的正向動力學（24 題中分別 23、20、10 題）。參考建模沒通過的多半是要從圖上量的題目、只要求單步牛頓迭代的題目，以及官方解答的筆誤。

## 範圍與限制

圖形介面只處理轉動接頭的平面四連桿（上面的 `--solve` 無視窗模式可處理一般向量迴路）。桿件為剛體、接頭理想（無間隙、無接頭摩擦，只有曲柄上的黏性項），負載為質點。不計算應力、變形或振動；馬達為穩態扭矩–轉速直線，不含電氣動態、控制或溫度限制。扭矩、反力與轉速的上限是在合成之後由需求檢查篩選，不是最佳化的目標。極值由曲柄角取樣求得。合成是隨機的全域搜尋，不宣稱找到全域最佳。主視窗的傳動角只顯示與標色、不強制；它只在合成裡是限制條件、在需求檢查裡是上下限。

## 作者

蔡知均，國立成功大學機械工程學系。起源於成功大學「視窗程式設計」課程專題。
