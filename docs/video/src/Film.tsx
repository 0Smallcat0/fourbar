// FourBar v2 showcase, silent. Real application windows captured by FrameCap (docs/video/capture), native size,
// on a warm off-white backdrop; cuts are 0.5 s dissolves; no captions (the page around the video carries the words).
import React from 'react';
import { AbsoluteFill, Img, interpolate, Sequence, staticFile, useCurrentFrame } from 'remotion';
import { RUNS } from './manifest';

const BG = '#FBF9F5';
const FADE = 15;
const pad3 = (n: number) => String(n).padStart(3, '0');
const pad6 = (n: number) => String(n).padStart(6, '0');

// A window screenshot at a given scale, centred, with a soft shadow.
const fit = (w: number, h: number) => Math.min(940 / h, 1760 / w);
const Win: React.FC<{ src: string; w: number; h: number; scale?: number; x?: number; y?: number }> = ({ src, w, h, scale = fit(w, h), x = 0, y = 0 }) => (
  <div style={{ position: 'absolute', left: 960 + x - (w * scale) / 2, top: 540 + y - (h * scale) / 2, width: w * scale, height: h * scale,
    boxShadow: '0 24px 70px rgba(40,30,20,0.13), 0 3px 10px rgba(40,30,20,0.08)' }}>
    <Img src={src} style={{ width: '100%', height: '100%', display: 'block' }} />
  </div>
);

// Crank sweep: 180 frames, 2 degrees each.
const sweep = (dir: string, f: number) => staticFile(`cap/${dir}/f${pad3(f % 180)}.png`);

// Run recording: hold the first frame, then play at real time, then hold the last.
const run = (dir: string, f: number, lead = 30, t0 = 0, speed = 1) => {
  const ms = t0 + Math.max(0, ((f - lead) / 30) * 1000 * speed);
  const ts = RUNS[dir];
  let t = ts[0];
  for (const v of ts) if (v <= ms) t = v;
  return staticFile(`cap/${dir}/t${pad6(t)}.png`);
};

type Scene = { d: number; el: (f: number) => React.ReactNode };
const SCENES: Scene[] = [
  { d: 330, el: (f) => <Win src={sweep('C2', f)} w={1196} h={799} /> },
  { d: 200, el: (f) => <Win src={run('path', f, 24, 124)} w={1056} h={1069} /> },
  { d: 210, el: (f) => <Win src={sweep('B2', f)} w={1196} h={799} /> },
  { d: 165, el: () => <Win src={staticFile('still/compare.png')} w={1296} h={899} /> },
  { d: 135, el: () => <Win src={staticFile('still/dynamics.png')} w={1216} h={789} /> },
  { d: 165, el: (f) => <Win src={run('motor', f, 15, 0, 4)} w={1116} h={759} /> },
  { d: 270, el: (f) => <Win src={run('verify', f, 15, 0, 3)} w={1496} h={679} /> },
  { d: 165, el: () => (<>
      {[1, 5, 7].map((p, i) => <Win key={p} src={staticFile(`still/page${p}.png`)} w={1240} h={1754} scale={760 / 1754} x={(i - 1) * 580} />)}
    </>) },
  { d: 105, el: () => (
      <AbsoluteFill style={{ alignItems: 'center', justifyContent: 'center' }}>
        <div style={{ fontFamily: 'Georgia, "Times New Roman", serif', fontSize: 96, color: '#1d1b18', letterSpacing: 1 }}>FourBar</div>
      </AbsoluteFill>) },
];

const starts: number[] = [];
let acc = 0;
for (const s of SCENES) { starts.push(acc); acc += s.d - FADE; }
export const TOTAL = acc + FADE;

const Shot: React.FC<{ s: Scene; first: boolean; last: boolean }> = ({ s, first, last }) => {
  const f = useCurrentFrame();
  const fadeIn = first ? interpolate(f, [0, 20], [0, 1], { extrapolateRight: 'clamp' }) : interpolate(f, [0, FADE], [0, 1], { extrapolateLeft: 'clamp', extrapolateRight: 'clamp' });
  const fadeOut = last ? 1 : interpolate(f, [s.d - FADE, s.d], [1, 0], { extrapolateLeft: 'clamp', extrapolateRight: 'clamp' });
  return <AbsoluteFill style={{ opacity: Math.min(fadeIn, fadeOut) }}>{s.el(f)}</AbsoluteFill>;
};

export const Film: React.FC = () => (
  <AbsoluteFill style={{ backgroundColor: BG }}>
    {SCENES.map((s, i) => (
      <Sequence key={i} from={starts[i]} durationInFrames={s.d}>
        <Shot s={s} first={i === 0} last={i === SCENES.length - 1} />
      </Sequence>
    ))}
  </AbsoluteFill>
);
