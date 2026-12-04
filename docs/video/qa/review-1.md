# Independent review 1 (2026-12-04, sonnet subagent): no must-fix; should-fix:
1. Requirement check shot shows "Check target path errors" unticked -> 2 rows NOT CHECKED (0.930 RMS / 2.488 max vs limits 1.0/2.0 would fail max). Looks hand-picked. Fix: recapture with box ticked showing honest result, or drop shot.
2. Phone size: UI text illegible; windows ~60-75% width. Fix: scale windows to ~90% frame height or crop to plots/table.
3. A/B side by side: mechanism A tiny (~90 px). Fix: zoom A canvas / fit-to-view.
4. Motor 34-38 s: ~3 s empty "Simulating..." plot. Trim wait to <1 s.
5. Verification 42-44 s empty table "Checking..."; filled table held only 4.4 s -> hold >= 6 s or zoom.
Fine: poster, order, end card, report pages, compare, dissolves. Note: path synthesis result 0.78 mm RMS (fresh search, 64-pair metric) vs design C 0.93 mm (requirement check metric) -> explain on page.
