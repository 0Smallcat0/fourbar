# Showcase video

`demo.mp4` on the portfolio page is rendered from this folder (Remotion, silent, 1920×1080, 30 fps).

1. Capture the real windows: `dotnet build -c Release -o bin capture`, then
   `bin/framecap.exe <folder> A|B|C <tab> [zh]` (crank sweep, 180 frames) or `bin/framecap.exe <folder> path|verify|motor` (run recording, a frame every 40 ms).
   Put them in `public/cap/A2`, `B2`, `C2` (tab 2, coupler point), `path`, `verify`, `motor`; stills in `public/still/`.
2. `python` regenerates `src/manifest.ts` from the `t<ms>.png` names (see the comment there).
3. `npm install`, `npx remotion render src/index.ts FourBarDemo out/demo.mp4 --codec=h264 --crf=16 --muted`.
4. QA: `node <motion-showreel>/scripts/inspect.mjs qa out/demo.mp4 --audio none --expect-size 1920x1080 --expect-fps 30 --timeline timeline.js --expect-duration 54.17` (the length in timeline.js `DUR`).
