// Deliberate holds for motion-showreel inspect.mjs (seconds): finished results left on screen to be read.
// 11-12.5 target path while the search runs (real 1.1 s search); 14-16.7 synthesis result; 23.6-32.3 compare + dynamics stills;
// 33-37.3 motor result; 38.4-45.8 verification table (fills at 38.33 s: the deliberate jump); 46.6-50.8 report pages; 51.1- end card.
export const DUR = 1625 / 30;
export const HOLDS = [[11, 12.5], [13.9, 16.8], [23.6, 28.3], [28.6, 32.3], [33, 37.3], [38.4, 45.8], [46.6, 50.8], [51.1, 54.17]];
