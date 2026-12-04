#!/bin/sh
# Usage (from the repo): python fill.py ../bench <selftest.txt>; sh build.sh
# report-filled.md -> report.html -> PDF (headless Chrome), then page PNGs for checking
set -e
mkdir -p "$(dirname "$0")/tmp"
cd "$(dirname "$0")"
OUT="${1:-$(pwd -W)/../FourBar-v2-Technical-Report.pdf}"
pandoc report-filled.md -f markdown -t html5 --standalone --math-method=mathml --embed-resources --css print.css --metadata lang=en -o report.html
python mathfix.py report.html
"C:/Program Files/Google/Chrome/Application/chrome.exe" --headless=new --disable-gpu --no-first-run --no-default-browser-check \
  --user-data-dir="$(pwd -W)/tmp/chrome-profile" --no-pdf-header-footer --print-to-pdf="$OUT" "file:///$(pwd -W)/report.html" 2>&1 | grep "bytes written" || { echo "PDF not written"; exit 1; }
rm -rf tmp/pages && mkdir -p tmp/pages
python -c "import sys, pymupdf; d = pymupdf.open(sys.argv[1]); [p.get_pixmap(dpi=110).save('tmp/pages/p-%d.png' % (i + 1)) for i, p in enumerate(d)]; print('Pages:', d.page_count)" "$OUT"
