# FourBar　四連桿機構分析與合成

**繁體中文** | [English](#english)

Windows Forms 程式（C#、.NET 10），用來分析平面四連桿機構：拖曳機構看它運動、畫一條軌跡讓程式找出能走出這條軌跡的機構，或用過關遊戲練習調整連桿點曲線。介面預設為繁體中文，可在「語言」選單切換成英文。

![主視窗](docs/img/main.png)

## 快速開始（不用安裝 .NET）

1. 到 [Releases 頁面](https://github.com/0Smallcat0/fourbar/releases/latest)下載 `FourBar-win-x64.zip`。
2. 解壓縮到任一資料夾（整個資料夾是自足的，不需要另外安裝 .NET）。
3. 執行 `FourBar.exe`，程式以繁體中文開啟。
4. 想一次看完所有功能：按「說明 → 示範導覽」（快速鍵 **Ctrl+T**），依畫面右側小視窗的說明按「下一步」。

示範導覽共 11 步，每次都從固定的設計與固定的搜尋設定開始，所以每次看到的畫面和數字都相同。可用 ← → 鍵換步、Esc 結束。

資料存放位置：設計資料庫 `%APPDATA%\FourBar\fourbar.db`（SQLite），語言設定 `%APPDATA%\FourBar\settings.txt`。刪除這兩個檔案就回到第一次執行的狀態。

## 功能與重現步驟

| 功能 | 說明 | 重現步驟 |
| --- | --- | --- |
| 即時分析 | Grashof 類型、搖桿範圍、死點、傳動角、速度與加速度曲線，拖曳時即時更新 | 開啟程式後拖曳畫面上的點 B；左側「分析」與下方圖表立刻變動 |
| 直接編輯 | 在畫面上拖曳 B、連桿點 P、支點 O4，可縮放、平移、單步轉動曲柄 | 拖曳點 P；滾輪縮放、右鍵拖曳平移、Home 還原視角 |
| 路徑合成 | 畫一條封閉軌跡，背景搜尋出連桿點能走出它的四連桿 | 工具 → 路徑合成（Ctrl+D）→ 形狀選「橢圓」→ 按「尋找機構」→ 等進度條跑完 → 「使用此機構」 |
| 函數合成 | 三組輸入／輸出角算出連桿長度（Freudenstein），並偵測分支缺陷 | 工具 → 函數合成（Ctrl+M）→ 按「合成」；把三組輸出角改成 10、80、20 再合成，會出現紅色的分支缺陷警告 |
| 過關挑戰 | 有編號的謎題：調整機構讓連桿點曲線通過五個關卡；每一題的最佳分數存進資料庫 | 工具 → 過關挑戰（Ctrl+J）→ 拖曳 B、P、O4 或改曲柄長度；按「顯示一個解答」可看隱藏的答案 |
| 設計資料庫 | SQLite 資料庫：儲存、重新命名、刪除、載入、與目前設計比較；仍可匯入與匯出 `.fbar` 文字檔 | 檔案 → 設計資料庫（Ctrl+L）→ 「將目前設計另存…」→ 選一筆 →「重新命名…」「與目前設計比較」「載入編輯器」 |
| 兩種裝配同時顯示 | 同一組桿長可以用「開式」或「交叉式」兩種方式裝起來，連桿點曲線不同；畫面用粉紅實線畫目前的裝配、藍色虛線畫另一種，左下角有圖例 | 開啟程式，看畫面上方的藍色虛線；勾選或取消「交叉組裝」，實線與虛線互換 |
| 復原與重做 | 拖曳關節、數字框與滑桿修改、載入設計、套用合成結果都可以復原與重做（一次拖曳或同一個數字框連續修改算一步，最多 200 步） | 拖曳點 B 後按 Ctrl+Z 回到拖曳前的桿長，按 Ctrl+Y 再做一次；也可用「編輯」選單 |
| 輸出 | 一頁式列印報告（含預覽）、360 步 CSV 表、PNG 圖片 | 檔案 → 列印預覽（Ctrl+Shift+P）；匯出 CSV（Ctrl+E）、匯出 PNG（Ctrl+G） |

### 路徑合成

![路徑合成](docs/img/path-synthesis.png)

### 過關挑戰

![過關挑戰](docs/img/challenge.png)

### 函數合成、設計資料庫、比較

![函數合成](docs/img/function-synthesis.png)

![設計資料庫](docs/img/library.png)

![比較](docs/img/compare.png)

### 列印報告

<img src="docs/img/report.png" alt="一頁式報告" width="560">

## 從原始碼建置與執行

需要 Windows 與 [.NET 10 SDK](https://dotnet.microsoft.com/download)（或更新版本）。

```powershell
dotnet run --project src/FourBar -c Release
```

兩個命令列模式：

```powershell
# 執行全部檢查並把結果寫入檔案（結束碼 0 = 全部通過）
dotnet run --project src/FourBar -c Release -- --selftest "$PWD\selftest.txt"

# 用真實資料開啟每個視窗並存成文件用的圖片（加 en 為英文介面）
dotnet run --project src/FourBar -c Release -- --shot "$PWD\docs\img"
```

## 使用說明

### 主視窗

用數字框或滑桿設定桿長（機架 `d`、曲柄 `r2`、連桿 `r3`、搖桿 `r4`），以及連桿點離 A 點的距離和它與連桿的夾角。「交叉組裝」切換同一組四根桿的另一種組裝方式。分析區與三個圖表分頁會隨每次修改更新；點擊圖表會把曲柄轉到該角度。

| 滑鼠或按鍵 | 動作 |
| --- | --- |
| 左鍵拖曳空白處或 A 點 | 轉動曲柄 |
| 左鍵拖曳 B 點 | 改變連桿與搖桿長度 |
| 左鍵拖曳 P 點 | 移動連桿點 |
| 左鍵拖曳支點 O4 | 改變機架長度 |
| 滾輪 / 右鍵拖曳 / Home | 縮放 / 平移 / 還原視角 |
| 方向鍵（加 Shift） | 曲柄每次轉 1°（10°） |
| 空白鍵 | 播放或暫停 |
| F1 | 說明 |

按鍵要先點一下畫面才作用在畫面上。連桿的顏色表示傳動角：40° 以上為綠色、30° 起為橘色、低於 30° 為紅色。

### 選單與快速鍵

| 指令 | 快速鍵 |
| --- | --- |
| 新增、開啟、儲存設計檔 | Ctrl+N、Ctrl+O、Ctrl+S |
| 設計資料庫 | Ctrl+L |
| 匯出 CSV、匯出 PNG | Ctrl+E、Ctrl+G |
| 列印報告、列印預覽 | Ctrl+P、Ctrl+Shift+P |
| 路徑合成 | Ctrl+D |
| 函數合成 | Ctrl+M |
| 與設計檔比較 | Ctrl+K |
| 過關挑戰 | Ctrl+J |
| 示範導覽 | Ctrl+T |
| 復原、重做 | Ctrl+Z、Ctrl+Y |

「範例」選單可載入經典機構，包括 Hoeken 與 Chebyshev 直線機構。第一次執行時，這些範例會放進設計資料庫（只放一次，刪掉的不會再出現）。

### 替軌跡找機構

1. 畫一條封閉軌跡、選內建形狀，或複製目前設計的連桿點曲線。
2. 選最小可接受的傳動角與搜尋強度。
3. 按「尋找機構」。搜尋時會即時播放目前最好的設計；「停止」會保留它。
4. 「使用此機構」把它載入主視窗，你畫的軌跡以虛線顯示。

### 過關挑戰

每個題號固定給同樣的五個關卡。拖曳 B 點、P 點、支點 O4，並設定曲柄長度，讓連桿點曲線通過每一個關卡。通過的關卡算滿分，差一點的算部分分數，100 分代表五關全過。「顯示一個解答」會顯示關卡所取自的隱藏機構。每一題的最高分存在資料庫，下次開啟同一題會顯示。

## 運作原理

### 位置、速度、加速度

給定曲柄角 θ2，迴路閉合式

```
r2·e^(iθ2) + r3·e^(iθ3) = d + r4·e^(iθ4)
```

先用兩圓交點求解（這同時決定組裝分支），再用 Newton-Raphson 修正。對兩個純量方程式微分一次，得到 ω3、ω4 的 2×2 線性方程組；微分兩次，同一個矩陣配上新的右側，得到 α3、α4。

### 函數合成

Freudenstein 方程式 `-K1·cos φ + K2·cos ψ + K3 = cos(φ - ψ)`，其中 `K1 = d/r4`、`K2 = d/r2`，對三個未知數是線性的，所以三組角度對應一個 3×3 方程組。解出的桿長再於兩種組裝分支上檢查；若沒有任何一個分支能同時通過三組角度，視窗會回報分支缺陷。

### 路徑合成

機構被移動、旋轉或縮放時，連桿點曲線的形狀不變，所以只需搜尋五個數字（機架、連桿、搖桿與連桿點，曲柄固定為 1）加上分支。對每個候選，最佳的位置、旋轉與縮放有封閉解：把兩條曲線視為置中的複數序列 `z`（候選）與 `w`（目標），最小平方相似變換為 `a = Σ conj(z)·w / Σ|z|²`，對每個循環位移與兩個方向都試。形狀用差分進化（平行計算）搜尋，再用 Nelder-Mead 精修；傳動角太差會被懲罰。

## 專案結構

| `src/FourBar` 內的檔案 | 內容 |
| --- | --- |
| `Kinematics.cs` | 機構模型、求解器、分析、Freudenstein 合成 |
| `PathSynthesis.cs` | 曲線重新取樣、擬合與搜尋 |
| `Challenge.cs` | 謎題產生與計分 |
| `DesignStore.cs` | 設計檔格式、檢查與內建範例 |
| `DesignDb.cs` | SQLite 設計資料庫與過關最佳分數（ADO.NET，參數化查詢） |
| `History.cs` | 復原與重做的兩個堆疊（最多 200 步） |
| `Loc.cs`、`Zh.cs` | 語言切換與繁體中文對照表 |
| `MechanismView.cs`、`ChartRenderer.cs` | 繪圖，螢幕、圖片匯出與印表機共用 |
| `MainForm.cs`、`PathForm.cs`、`SynthesisForm.cs`、`LibraryForm.cs`、`CompareForm.cs`、`ChallengeForm.cs`、`TourForm.cs` | 各視窗 |
| `CanvasPanel.cs`、`PlotPanel.cs`、`PreviewPanel.cs`、`Motion.cs` | 互動控制項與動畫 |
| `ReportPrinter.cs` | 列印報告 |
| `SelfTest.cs`、`InteractionTest.cs`、`LangTest.cs`、`DbTest.cs`、`UndoTest.cs`、`FixTest.cs`、`TourTest.cs`、`ScreenShots.cs` | 檢查與文件圖片 |

視窗全部用程式碼建立（沒有設計工具產生的檔案）。

## 測試

自我測試涵蓋：隨機機構的迴路閉合、速度與加速度對數值微分、Grashof 分類、死點、兩種合成法、設計檔格式、資料庫（暫存資料庫檔上的儲存、重新命名、刪除、分數、SQL 注入字串、連線關閉）、中英文介面的版面（無截斷、無重疊）與完整翻譯、復原與重做（滑鼠拖曳、數字框、滑桿、載入設計、選單）、傳動角標示與滑桿範圍、兩種裝配的連桿曲線、路徑合成的形狀選單、示範導覽的每一步、列印頁面、謎題規則，以及真實控制項上的滑鼠與鍵盤處理。最新結果：[docs/selftest-result-2026-11-28.txt](docs/selftest-result-2026-11-28.txt)（131 項全部通過）。

---

<a id="english"></a>

# FourBar (English)

A Windows Forms app (C#, .NET 10) for planar four-bar linkages: drag a mechanism and watch it move, draw a path and let the program find a linkage that follows it, or solve gate puzzles by shaping the coupler curve. The interface starts in Traditional Chinese; the Language menu switches it to English.

## Quick start (no .NET needed)

1. Download `FourBar-win-x64.zip` from the [Releases page](https://github.com/0Smallcat0/fourbar/releases/latest).
2. Unzip it to any folder (the folder is self-contained).
3. Run `FourBar.exe`.
4. For a guided look at every feature press **Help → Demo tour** (Ctrl+T) and click Next. The tour has 11 steps and always starts from the same designs and the same search settings, so the numbers are the same every time.

The design library is the SQLite file `%APPDATA%\FourBar\fourbar.db`; the language setting is `%APPDATA%\FourBar\settings.txt`.

## Features

| Feature | What it does |
| --- | --- |
| Live analysis | Grashof type, rocker range, dead points, transmission angle, velocity and acceleration charts, updated while you drag |
| Direct editing | Drag joint B, the coupler point P or the pivot O4 on the drawing; zoom, pan and step the crank |
| Path synthesis | Draw a closed loop with the mouse; a background search returns a four-bar whose coupler point traces it |
| Function synthesis | Three input/output angle pairs to link lengths (Freudenstein), with branch-defect detection |
| Gate challenge | Numbered puzzles: shape the linkage until its coupler curve passes through five gates; the best score of each puzzle is stored |
| Design library | SQLite database: save, rename, delete, load and compare designs; `.fbar` text files can still be imported and exported |
| Both assemblies at once | The same link lengths can be assembled open or crossed, which gives different coupler curves; the picture draws the current assembly as a solid pink line and the other as a dashed blue line, with a legend at the bottom left | Open the program and look at the dashed blue curve; tick or untick 'Crossed assembly' and the solid and dashed curves swap |
| Undo and redo | Joint drags, number-box and slider edits, loading a design and using a synthesis result can be undone and redone (a drag, or a run of edits in one number box, is one step; up to 200 steps) |
| Output | One-page printed report with preview, 360-step CSV table, PNG picture |
| Demo tour | Help → Demo tour: eleven steps that open each feature with fixed data |
| Languages | Traditional Chinese (default) and English, switched at run time |

To reproduce a feature: Tools → Path synthesis (Ctrl+D), shape "Ellipse", Find mechanism, Use this mechanism; Tools → Function synthesis (Ctrl+M), Synthesize; Tools → Gate challenge (Ctrl+J), drag the joints or press Show a solution; File → Design library (Ctrl+L), Save current as..., Rename, Compare with current; File → Print preview (Ctrl+Shift+P).

## Build and run

Requires Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or newer.

```powershell
dotnet run --project src/FourBar -c Release
```

Two command-line modes:

```powershell
# run all checks and write the result to a file (exit code 0 = all passed)
dotnet run --project src/FourBar -c Release -- --selftest "$PWD\selftest.txt"

# open every window with real data and save the pictures used in this page (add en for English)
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
| Demo tour | Ctrl+T |
| Undo, redo | Ctrl+Z, Ctrl+Y |

The **Examples** menu loads classic mechanisms, including the Hoeken and Chebyshev straight-line linkages. On the first run the examples are also put into the design library (once; a deleted one does not come back).

### Finding a mechanism for a path

1. Draw a closed loop, pick a built-in shape, or copy the coupler curve of the current design.
2. Choose the smallest acceptable transmission angle and the search effort.
3. Press **Find mechanism**. The best design so far is animated while the search runs; **Stop** keeps it.
4. **Use this mechanism** loads it into the main window with your path shown dashed.

### Gate challenge

Each puzzle number always gives the same five gates. Drag joint B, point P and pivot O4, and set the crank length, until the coupler curve goes through every gate. A gate passed counts fully, a near miss counts in part, and 100 means all five. **Show a solution** displays the hidden linkage the gates were taken from. The best score of every puzzle is kept in the database and shown when the puzzle is opened again.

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
| `DesignStore.cs` | Design file format, validation, built-in examples |
| `DesignDb.cs` | SQLite design library and best gate-challenge scores (ADO.NET, parameterised statements) |
| `History.cs` | The undo and redo stacks (up to 200 steps) |
| `Loc.cs`, `Zh.cs` | Language switch and the Traditional Chinese table |
| `MechanismView.cs`, `ChartRenderer.cs` | Drawing, shared by screen, picture export and printer |
| `MainForm.cs`, `PathForm.cs`, `SynthesisForm.cs`, `LibraryForm.cs`, `CompareForm.cs`, `ChallengeForm.cs`, `TourForm.cs` | Windows |
| `CanvasPanel.cs`, `PlotPanel.cs`, `PreviewPanel.cs`, `Motion.cs` | Interactive controls and animation |
| `ReportPrinter.cs` | The printed report |
| `SelfTest.cs`, `InteractionTest.cs`, `LangTest.cs`, `DbTest.cs`, `UndoTest.cs`, `FixTest.cs`, `TourTest.cs`, `ScreenShots.cs` | Checks and documentation pictures |

The windows are built in code (no designer files).

## Tests

The self test covers loop closure on random linkages, velocity and acceleration against numerical derivatives, Grashof classification, dead points, both synthesis methods, the design file format, the database (save, rename, delete, scores, SQL-injection strings, closed connections on a temporary database file), the layout of every window in both languages (no clipped or overlapping text) and the completeness of the translation, undo and redo (mouse drags, number boxes, slider, loading a design, the menu), the transmission-angle label, slider ranges, the curves of both assemblies, the shape box of the path synthesis, every step of the demo tour, the printed page, the puzzle rules, and mouse and keyboard handling on the real controls. Latest result: [docs/selftest-result-2026-11-28.txt](docs/selftest-result-2026-11-28.txt) (131 checks passed).
