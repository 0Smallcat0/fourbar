#!/bin/sh
# Usage (from the repo): python fill.py ../bench <selftest.txt>; sh build.sh
# report-filled.md -> report.html -> PDF (headless Chrome), then page PNGs for checking
set -e
cd "$(dirname "$0")"
OUT="${1:-../FourBar-v2-Technical-Report.pdf}"
pandoc report-filled.md -f markdown -t html5 --standalone --math-method=mathml --embed-resources --css print.css --metadata lang=en -o report.html
python mathfix.py report.html
"C:/Program Files/Google/Chrome/Application/chrome.exe" --headless=new --disable-gpu --no-first-run --no-default-browser-check \
  --user-data-dir="$(pwd)/tmp/chrome-profile" --no-pdf-header-footer --print-to-pdf="$OUT" "file:///$(pwd -W)/report.html" 2>/dev/null
rm -rf tmp/pages && mkdir -p tmp/pages
pdftoppm -png -r 90 "$OUT" tmp/pages/p
pdfinfo "$OUT" | grep Pages
