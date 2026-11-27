using System.Collections.Generic;

namespace FourBar
{
    /// <summary>Traditional Chinese text of the interface, keyed by the English text used in the code (see <see cref="Loc"/>).</summary>
    public static class Zh
    {
        public static readonly Dictionary<string, string> Table = new Dictionary<string, string>
        {
            // ---------------------------------------------------------------- main window and menus
            { "FourBar - four-bar linkage analysis and synthesis", "FourBar - 四連桿機構分析與合成" },
            { "Crank-rocker (default)", "曲柄搖桿機構（預設）" },
            { "&File", "檔案(&F)" },
            { "&New (default)", "新增（預設）(&N)" },
            { "&Open design...", "開啟設計(&O)..." },
            { "&Save design...", "儲存設計(&S)..." },
            { "Design &library...", "設計資料庫(&L)..." },
            { "Export &CSV (360 steps)...", "匯出 CSV（360 步）(&C)..." },
            { "Export P&NG picture...", "匯出 PNG 圖片(&G)..." },
            { "Page set&up...", "版面設定(&U)..." },
            { "Print pre&view...", "列印預覽(&V)..." },
            { "&Print report...", "列印報告(&P)..." },
            { "E&xit", "結束(&X)" },
            { "&Examples", "範例(&E)" },
            { "&Tools", "工具(&T)" },
            { "&Path synthesis (draw a path)...", "路徑合成（手繪軌跡）(&P)..." },
            { "&Function synthesis (3 precision points)...", "函數合成（三個精確點）(&F)..." },
            { "&Compare with a design file...", "與設計檔比較(&C)..." },
            { "&Gate challenge...", "過關挑戰(&G)..." },
            { "&Reset view", "重設視圖(&R)" },
            { "Run &self test", "執行自我測試(&S)" },
            { "&Help", "說明(&H)" },
            { "&Mouse and keyboard", "滑鼠與鍵盤(&M)" },
            { "&About", "關於(&A)" },
            { "&Language", "語言(&L)" },
            { "Link lengths", "桿長" },
            { "Ground  d", "機架   d" },
            { "Crank  r2", "曲柄   r2" },
            { "Coupler  r3", "連桿   r3" },
            { "Rocker  r4", "搖桿   r4" },
            { "Crossed assembly (other branch)", "交叉組裝（另一個分支）" },
            { "Coupler point P", "連桿點 P" },
            { "Distance from A", "到 A 點的距離" },
            { "Angle from AB (deg)", "與 AB 的夾角（度）" },
            { "Motion", "運動" },
            { "Play", "播放" },
            { "Pause", "暫停" },
            { "Speed (deg/s)", "速度（度／秒）" },
            { "Input angle (deg)", "輸入角（度）" },
            { "View", "檢視" },
            { "Coupler curve", "連桿曲線" },
            { "Grid", "格線" },
            { "Target path", "目標路徑" },
            { "Analysis", "分析" },
            { "Angles", "角度" },
            { "Velocity and acceleration", "速度與加速度" },
            { "Coupler point", "連桿點" },
            { "theta2 {0:F1}  theta3 {1:F1}  theta4 {2:F1}  mu {3:F1}  w4/w2 {4:F2}", "θ2 {0:F1}°  θ3 {1:F1}°  θ4 {2:F1}°  傳動角 {3:F1}°  ω4/ω2 {4:F2}" },
            { "theta2 {0}  (cannot assemble)", "θ2 {0}°（無法組裝）" },
            { "FourBar design (*.fbar)|*.fbar", "FourBar 設計檔 (*.fbar)|*.fbar" },
            { "Save", "儲存" },
            { "Open", "開啟" },
            { "Design library", "設計資料庫" },
            { "Compare the current design with...", "將目前的設計與…比較" },
            { "Compare", "比較" },
            { "Export CSV", "匯出 CSV" },
            { "Export PNG", "匯出 PNG" },
            { "Printing is not possible: {0}", "無法列印：{0}" },
            { "Print", "列印" },
            { "Path synthesis result", "路徑合成結果" },
            { "Function synthesis result", "函數合成結果" },
            { "Self test: all passed", "自我測試：全部通過" },
            { "Self test: FAILED", "自我測試：有項目失敗" },
            { "Mouse and keyboard", "滑鼠與鍵盤" },
            { "About", "關於" },
            {
                "Left-drag on empty space or on joint A: turn the crank\r\n" +
                "Left-drag joint B: change coupler and rocker length\r\n" +
                "Left-drag point P: move the coupler point\r\n" +
                "Left-drag pivot O4: change the ground link\r\n" +
                "Wheel: zoom     Right-drag: pan     Home: reset view\r\n" +
                "Arrow keys: step the crank 1 deg (Shift: 10 deg)\r\n" +
                "Space: play / pause\r\n" +
                "Ctrl+J: gate challenge (drag the joints so the curve passes every gate)\r\n" +
                "Click on a chart: move the crank to that angle\r\n" +
                "(Keys work after clicking the drawing.)",
                "在空白處或 A 點按住左鍵拖曳：轉動曲柄\r\n" +
                "按住左鍵拖曳 B 點：改變連桿與搖桿的長度\r\n" +
                "按住左鍵拖曳 P 點：移動連桿點\r\n" +
                "按住左鍵拖曳樞軸 O4：改變機架長度\r\n" +
                "滾輪：縮放     按住右鍵拖曳：平移     Home：重設視圖\r\n" +
                "方向鍵：曲柄每次轉 1°（加 Shift：10°）\r\n" +
                "空白鍵：播放／暫停\r\n" +
                "Ctrl+J：過關挑戰（拖曳關節，讓曲線通過每個關卡）\r\n" +
                "在圖表上按一下：把曲柄移到該角度\r\n" +
                "（先在繪圖區按一下，按鍵才會作用。）"
            },
            {
                "FourBar - planar four-bar linkage analysis and synthesis\r\n" +
                "Windows Program Design final project\r\n\r\n" +
                "Position: closed-form branch + Newton-Raphson\r\nVelocity and acceleration: Jacobian solve\r\n" +
                "Function synthesis: Freudenstein, 3 precision points\r\nPath synthesis: differential evolution + Nelder-Mead\r\n" +
                "Gate challenge: puzzles generated from a hidden linkage",
                "FourBar - 平面四連桿機構分析與合成\r\n" +
                "視窗程式設計期末專題\r\n\r\n" +
                "位置：封閉解選分支 + 牛頓－拉弗森法\r\n速度與加速度：解雅可比矩陣\r\n" +
                "函數合成：Freudenstein 方程式，三個精確點\r\n路徑合成：差分演化 + Nelder-Mead\r\n" +
                "過關挑戰：由隱藏的機構產生關卡"
            },

            // ---------------------------------------------------------------- analysis text
            { "Assembles over {0:P0} of 360 deg", "可組裝範圍：360° 中的 {0:P0}" },
            { "Rocker angle {0:F1} .. {1:F1} deg", "搖桿角度 {0:F1}° .. {1:F1}°" },
            { "Min transmission {0:F1} deg @ theta2 {1:F0}", "最小傳動角 {0:F1}°（θ2 = {1:F0}°）" },
            { "WARNING: below 40 deg, poor force transmission", "警告：低於 40°，力的傳遞不佳" },
            { "Transmission OK (>= 40 deg)", "傳動角良好（≥ 40°）" },
            { "Max |omega4/omega2|   = {0:F2}", "最大 |ω4/ω2|   = {0:F2}" },
            { "Max |alpha4/omega2^2| = {0:F2}", "最大 |α4/ω2²| = {0:F2}" },
            { "Dead points at theta2 ={0} deg", "死點位置 θ2 ={0}°" },
            { "No dead points in the input sweep", "輸入角整圈掃描中沒有死點" },
            { "Cannot be assembled at any crank angle", "任何曲柄角度都無法組裝" },
            { "Crank-rocker (Grashof)", "曲柄搖桿機構（格拉肖夫）" },
            { "Double-crank / drag link (Grashof)", "雙曲柄／拖曳連桿機構（格拉肖夫）" },
            { "Rocker-crank (Grashof)", "搖桿曲柄機構（格拉肖夫）" },
            { "Double-rocker, coupler rotates (Grashof)", "雙搖桿機構，連桿可整圈旋轉（格拉肖夫）" },
            { "Change-point (s+l = p+q)", "變點機構（s+l = p+q）" },
            { "Triple-rocker (non-Grashof)", "三搖桿機構（非格拉肖夫）" },
            { "The three angle pairs are degenerate (singular system).", "三組角度對是退化的（奇異方程組）。" },
            { "No finite link lengths (K1 or K2 is zero).", "得不到有限的桿長（K1 或 K2 為零）。" },
            { "Negative link length; try other angle pairs.", "桿長為負值；請改用其他角度對。" },

            // ---------------------------------------------------------------- design files and examples
            { "Line {0} is not \"name=number\": {1}", "第 {0} 行不是「名稱=數字」的格式：{1}" },
            { "The file has no value for {0}.", "檔案中沒有 {0} 的值。" },
            { "Link lengths must be between {0} and {1}.", "桿長必須介於 {0} 與 {1} 之間。" },
            { "The coupler point distance p is out of range.", "連桿點距離 p 超出範圍。" },
            { "Please type a name.", "請輸入名稱。" },
            { "The name contains a character that file names cannot have.", "名稱含有檔案名稱不能使用的字元。" },
            { "The name is too long (80 characters at most).", "名稱太長（最多 80 個字元）。" },
            { "Hoeken straight line", "Hoeken 直線機構" },
            { "Chebyshev straight line", "Chebyshev 直線機構" },
            { "Drag link (double crank)", "拖曳連桿（雙曲柄）" },
            { "Triple rocker (dead points)", "三搖桿（含死點）" },
            { "Parallelogram (change point)", "平行四邊形（變點）" },

            // ---------------------------------------------------------------- charts and drawing
            { "Output angle theta4 (deg)", "輸出角 θ4（度）" },
            { "Effective transmission angle (deg)", "有效傳動角（度）" },
            { "Output velocity ratio  omega4 / omega2", "輸出速度比  ω4 / ω2" },
            { "Output acceleration  alpha4 / omega2^2  (omega2 constant)", "輸出加速度  α4 / ω2²（ω2 等速）" },
            { "Speed of coupler point P per rad/s of input", "連桿點 P 的速度（輸入每 1 rad/s）" },
            { "Acceleration of P per (rad/s)^2 of input", "連桿點 P 的加速度（輸入每 (rad/s)²）" },
            { "Cannot assemble at this input angle (dead point reached)", "此輸入角無法組裝（已到死點）" },
            { "These lengths cannot be assembled at any crank angle: change a link or drag O4 closer", "這組桿長在任何曲柄角度都無法組裝：請改變桿長，或把 O4 拖近一些" },
            { "theta2 = {0:F1} deg   mu = {1:F1} deg", "θ2 = {0:F1}°   傳動角 = {1:F1}°" },
            { "Transmission angle too small (near dead point)", "傳動角太小（接近死點）" },

            // ---------------------------------------------------------------- report
            { "FourBar report", "FourBar 報告" },
            { "Four-bar linkage report: {0}", "四連桿機構報告：{0}" },
            { "FourBar kinematics analyzer, {0}", "FourBar 運動分析程式，{0}" },
            { "Dimensions", "尺寸" },
            { "Ground  d       {0,9:F2}", "機架 d       {0,9:F2}" },
            { "Crank   r2      {0,9:F2}", "曲柄 r2      {0,9:F2}" },
            { "Coupler r3      {0,9:F2}", "連桿 r3      {0,9:F2}" },
            { "Rocker  r4      {0,9:F2}", "搖桿 r4      {0,9:F2}" },
            { "Point P, p      {0,9:F2}", "P 點距離 p   {0,9:F2}" },
            { "Point P, angle  {0,9:F2} deg", "P 點夾角     {0,9:F2}°" },
            { "Assembly        {0}", "組裝方式      {0}" },
            { "open", "開口" },
            { "crossed", "交叉" },
            { "untitled", "未命名" },

            // ---------------------------------------------------------------- comparison
            { "Compare: {0}  vs  {1}", "比較：{0}  與  {1}" },
            { "{0}  (solid curves)", "{0}（實線）" },
            { "{0}  (dashed curves)", "{0}（虛線）" },
            { "Quantity", "項目" },
            { "Type", "類型" },
            { "Ground / crank / coupler / rocker", "機架／曲柄／連桿／搖桿" },
            { "Assembles over", "可組裝範圍" },
            { "Rocker swing (deg)", "搖桿擺角（度）" },
            { "Min transmission angle (deg)", "最小傳動角（度）" },
            { "Max |omega4 / omega2|", "最大 |ω4 / ω2|" },
            { "Max |alpha4 / omega2^2|", "最大 |α4 / ω2²|" },
            { "Dead points", "死點數" },

            // ---------------------------------------------------------------- path synthesis
            { "Path synthesis - draw a path, get a mechanism", "路徑合成 - 畫一條軌跡，得到一個機構" },
            { "Path ready. Press \"Find mechanism\".", "軌跡已就緒。請按「尋找機構」。" },
            { "1. Target path", "1. 目標軌跡" },
            { "Draw with the left mouse button, or pick:", "用滑鼠左鍵畫出軌跡，或選一個形狀：" },
            { "Ellipse", "橢圓" },
            { "Rounded rectangle", "圓角矩形" },
            { "D shape (flat bottom)", "D 形（底部平直）" },
            { "Kidney (bean)", "腰豆形" },
            { "Teardrop", "水滴形" },
            { "Figure eight", "8 字形" },
            { "Copy current curve", "複製目前曲線" },
            { "Clear", "清除" },
            { "Draw a closed path.", "請畫一條封閉的軌跡。" },
            { "2. Search", "2. 搜尋" },
            { "Min transmission angle", "最小傳動角" },
            { "Effort", "搜尋強度" },
            { "Quick", "快速" },
            { "Normal", "一般" },
            { "Thorough", "徹底" },
            { "Find mechanism", "尋找機構" },
            { "Stop", "停止" },
            { "3. Result", "3. 結果" },
            { "Use this mechanism", "使用此機構" },
            { "Cancel", "取消" },
            {
                "{0}\r\nError (RMS)   {1:F2} units\r\n              {2:P2} of path size\r\nMin trans.    {3:F1} deg\r\n\r\n" +
                "d   {4,8:F2}\r\nr2  {5,8:F2}  (crank)\r\nr3  {6,8:F2}\r\nr4  {7,8:F2}\r\np   {8,8:F2}",
                "{0}\r\n誤差 (RMS)    {1:F2} 單位\r\n              佔路徑大小 {2:P2}\r\n最小傳動角    {3:F1}°\r\n\r\n" +
                "d   {4,8:F2}\r\nr2  {5,8:F2}  (曲柄)\r\nr3  {6,8:F2}\r\nr4  {7,8:F2}\r\np   {8,8:F2}"
            },
            { "Best design found", "找到的最佳設計" },
            { "Searching, run {0} of {1}", "搜尋中，第 {0} 輪（共 {1} 輪）" },
            { "The crank of the current design cannot turn a full circle, so its coupler curve is not one closed loop.", "目前設計的曲柄無法轉整圈，所以它的連桿曲線不是一條封閉曲線。" },
            { "Searching...", "搜尋中…" },
            { "Stopped before a design was found.", "在找到設計之前就停止了。" },
            { "dashed: your path     pink: coupler curve of the mechanism", "虛線：你的軌跡     粉紅色：機構的連桿曲線" },
            { "Hold the left mouse button and draw one closed loop here.", "在這裡按住滑鼠左鍵，畫出一條封閉的曲線。" },
            { "The target must have {0} points.", "目標軌跡必須有 {0} 個點。" },
            { "The target path is a single point.", "目標軌跡只有一個點。" },

            // ---------------------------------------------------------------- function synthesis
            { "Function synthesis - three precision points", "函數合成 - 三個精確點" },
            { "Angles are measured from the ground line O2 -> O4, counter-clockwise.", "角度從機架線 O2 → O4 起算，逆時針為正。" },
            { "Pair", "組" },
            { "Input (deg)", "輸入角（度）" },
            { "Output (deg)", "輸出角（度）" },
            { "Output error", "輸出誤差" },
            { "Ground length d", "機架長度 d" },
            { "Synthesize", "合成" },
            { "Press \"Synthesize\".", "請按「合成」。" },
            { "Show the pose of pair", "顯示第幾組的姿態" },
            { "Use this linkage", "使用此機構" },
            { "The inputs changed. Press \"Synthesize\".", "輸入已改變，請再按「合成」。" },
            { "The three input angles must be different.", "三個輸入角必須互不相同。" },
            { "No solution: {0}", "無解：{0}" },
            { "A link would be {0:G4} units long, outside {1} .. {2}.\r\nTry other angle pairs or another ground length.", "有一根桿長會是 {0:G4} 單位，超出 {1} .. {2} 的範圍。\r\n請改用其他角度對或其他機架長度。" },
            { "cannot assemble", "無法組裝" },
            { "met (< 0.00001 deg)", "達成（< 0.00001°）" },
            { "{0} deg", "{0}°" },
            { "d  = {0,9:F2}\r\nr2 = {1,9:F2}  (crank)\r\nr3 = {2,9:F2}  (coupler)\r\nr4 = {3,9:F2}  (rocker)\r\n{4}", "d  = {0,9:F2}\r\nr2 = {1,9:F2}  (曲柄)\r\nr3 = {2,9:F2}  (連桿)\r\nr4 = {3,9:F2}  (搖桿)\r\n{4}" },
            { "All three pairs are met on the {0} assembly.", "三組角度對在「{0}」組裝下全部達成。" },
            { "Branch defect: only {0} of 3 pairs are met on one assembly. The link lengths solve the equations, but the real mechanism cannot reach all three without being taken apart. Try other pairs.", "分支缺陷：同一種組裝方式下只達成 3 組中的 {0} 組。這組桿長雖然解出了方程式，但真正的機構要拆開重組才能到達三個位置。請改用其他角度對。" },

            // ---------------------------------------------------------------- gate challenge
            { "Gate challenge - make the coupler point pass every gate", "過關挑戰 - 讓連桿點通過每一個關卡" },
            { "Puzzle number", "題號" },
            { "Next", "下一題" },
            { "Crank r2", "曲柄 r2" },
            {
                "Drag with the left mouse button:\r\n  joint B  - coupler and rocker length\r\n  point P  - the point that draws\r\n  pivot O4 - ground link\r\nSet the crank length above.\r\nDrag empty space to turn the crank.\r\nWheel zooms, right-drag pans.",
                "按住滑鼠左鍵拖曳：\r\n  B 點    - 連桿與搖桿長度\r\n  P 點    - 描繪軌跡的點\r\n  樞軸 O4 - 機架長度\r\n曲柄長度請在上方設定。\r\n拖曳空白處可轉動曲柄。\r\n滾輪縮放，按住右鍵拖曳平移。"
            },
            { "Start again", "重新開始" },
            { "Show a solution", "顯示一個解答" },
            { "Close", "關閉" },
            { "Back to my design", "回到我的設計" },
            { "Solution", "解答" },
            { "Solved!  100", "過關！  100" },
            { "Score  {0}", "分數  {0}" },
            { "gate {0}  {1}", "關卡 {0}  {1}" },
            { "passed", "已通過" },
            { "no motion", "沒有運動" },
            { "off by {0}", "差 {0}" },

            // ---------------------------------------------------------------- demo tour
            { "&Demo tour", "示範導覽(&D)" },
            { "E&dit", "編輯(&D)" },
            { "Pick a shape...", "選擇一個形狀..." },
            { "&Undo", "復原(&U)" },
            { "&Redo", "重做(&R)" },
            { "Undo and redo", "復原與重做" },
            { "Edit > Undo (Ctrl+Z) and Redo (Ctrl+Y) go back and forward through your changes. A joint drag, a run of edits in one number box, loading a design and using a synthesis result each count as one step. This step set the crank length to 60 and then pressed Undo: the crank is back at 40 and Redo would bring the 60 back.", "「編輯 → 復原」（Ctrl+Z）與「重做」（Ctrl+Y）可以在你的修改之間往回與往前。拖曳一次關節、在同一個數字框連續修改、載入一個設計、套用一個合成結果，各算一步。這一步先把曲柄長度設成 60，再按「復原」：曲柄回到 40，按「重做」會再變回 60。" },
            { "Demo tour", "示範導覽" },
            { "< Back", "< 上一步" },
            { "Next >", "下一步 >" },
            { "End tour", "結束導覽" },
            { "Finish", "完成" },
            { "Step {0} of {1}", "第 {0} 步，共 {1} 步" },
            { "The main window", "主視窗" },
            { "A four-bar linkage: the blue crank r2 drives the green coupler r3, which moves the orange rocker r4. The pink curve is the path of the coupler point P. The charts below show the output angle and the transmission angle; the text on the left classifies the mechanism. This step shows the default design, paused at 40 degrees.",
              "四連桿機構：藍色曲柄 r2 帶動綠色連桿 r3，再推動橘色搖桿 r4。粉紅色曲線是連桿點 P 走出的軌跡。下方圖表是輸出角與傳動角，左側文字說明這個機構的類型與品質。這一步顯示預設設計，停在 40 度。" },
            { "Classic mechanisms", "經典機構" },
            { "The Examples menu holds classic linkages. This is the Hoeken straight-line mechanism: the coupler point P at the end of the long coupler draws a curve whose lower side is almost a straight line. The analysis text on the left lists its numbers.",
              "「範例」選單收錄經典機構。這是 Hoeken 直線機構：長連桿末端的連桿點 P 畫出一條曲線，下方一段幾乎是直線。左側的分析文字列出它的數據。" },
            { "Dead points and warnings", "死點與警告" },
            { "The triple rocker has dead points: positions where the mechanism can lock or jump. The analysis text on the left gives the angles of the dead points and warns when the transmission angle falls below 40 degrees, where the force is passed on badly.",
              "三搖桿機構有死點：機構可能卡住或跳動的位置。左側分析文字列出死點的角度，並在傳動角低於 40 度（力的傳遞不佳）時提出警告。" },
            { "Path synthesis", "路徑合成" },
            { "Tools > Path synthesis: draw any closed path and the program searches for a four-bar whose coupler point follows it. Here a ready-made shape is searched with the same settings every time. Wait for the result: the error is the average distance between the path and the curve that was found.",
              "「工具 > 路徑合成」：畫出任意封閉路徑，程式就會搜尋連桿點能沿著它走的四連桿機構。這裡用現成的形狀、每次相同的設定搜尋。請等待結果：誤差是目標路徑與找到的曲線之間的平均距離。" },
            { "Use the result", "套用結果" },
            { "\"Use this mechanism\" copies the mechanism that was found into the main window. The dashed line is the target path, the pink curve is what the mechanism really draws.",
              "按「使用此機構」會把找到的機構放進主視窗。虛線是目標路徑，粉紅色曲線是機構實際畫出的軌跡。" },
            { "Function synthesis", "函數合成" },
            { "Tools > Function synthesis: give three pairs of input and output angle and the program computes the four-bar that matches all three exactly (Freudenstein's equation). The window shows the mechanism in each of the three positions.",
              "「工具 > 函數合成」：給三組輸入角與輸出角，程式會算出三組都完全吻合的四連桿機構（Freudenstein 方程式）。視窗顯示機構在這三個位置的姿態。" },
            { "Gate challenge", "過關挑戰" },
            { "Tools > Gate challenge is a puzzle game: drag the joints so that the coupler curve goes through all five gates. This is puzzle 7 with the hidden solution shown. The best score of every puzzle is kept in the database.",
              "「工具 > 過關挑戰」是益智遊戲：拖曳關節，讓連桿點的曲線通過全部五個關卡。這是第 7 題，並顯示了隱藏的解答。每一題的最佳分數都存在資料庫裡。" },
            { "File > Design library keeps your designs in a SQLite database: save the current design, rename, delete, load, compare it with another one, import and export .fbar text files.",
              "「檔案 > 設計資料庫」把你的設計存在 SQLite 資料庫：可另存目前設計、重新命名、刪除、載入、與另一個設計比較，也能匯入與匯出 .fbar 文字檔。" },
            { "Print preview", "預覽列印" },
            { "File > Print preview shows the one-page report with the drawing, the analysis and the charts. \"Print report\" sends the same page to the printer.",
              "「檔案 > 預覽列印」顯示一頁報告，含機構圖、分析與圖表。「列印報告」會把同一頁送到印表機。" },
            { "End of the tour", "導覽結束" },
            { "That was the tour. Drag the joints or type numbers in the main window, switch the language in the Language menu, or run the tour again from the Help menu.",
              "導覽到此結束。你可以在主視窗拖曳關節或輸入數字、在「語言」選單切換語言，或從「說明」選單再看一次導覽。" },
            // ---------------------------------------------------------------- library
            { "Export file...", "匯出檔案..." },
            { "This design cannot be read:", "無法讀取這個設計：" },
            { "The design is not in the database any more.", "資料庫中已經沒有這個設計。" },
            { "Best score: {0}", "最佳分數：{0}" },
            { "Best score: none yet", "最佳分數：尚未過關" },
            { "Best score: not saved (no database)", "最佳分數：無法儲存（資料庫無法使用）" },
            { "Load into editor", "載入編輯器" },
            { "Save current as...", "將目前設計另存..." },
            { "Rename...", "重新命名..." },
            { "Delete", "刪除" },
            { "Compare with current", "與目前設計比較" },
            { "Import file...", "匯入檔案..." },
            { "The library is empty. Use \"Save current as...\".", "資料庫是空的。請使用「將目前設計另存...」。" },
            { "d = {0:F2}  r2 = {1:F2}  r3 = {2:F2}  r4 = {3:F2}  p = {4:F2}\r\n", "d = {0:F2}  r2 = {1:F2}  r3 = {2:F2}  r4 = {3:F2}  p = {4:F2}\r\n" },
            { "This file cannot be read:", "無法讀取這個檔案：" },
            { "Save the current design", "儲存目前的設計" },
            { "My design", "我的設計" },
            { "\"{0}\" already exists. Replace it?", "「{0}」已經存在。要取代它嗎？" },
            { "Library", "資料庫" },
            { "Rename design", "重新命名設計" },
            { "A design called \"{0}\" already exists.", "已經有名為「{0}」的設計。" },
            { "Delete \"{0}\" from the library?", "要從資料庫刪除「{0}」嗎？" },
            { "Current design", "目前的設計" },
            { "Name", "名稱" },
            { "OK", "確定" },
        };
    }
}
