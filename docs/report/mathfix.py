# Chrome draws MathML combining accents (U+0307, U+0308) off-centre; use the spacing forms and a stretchy overline.
import sys
p = sys.argv[1]; s = open(p, encoding="utf-8").read()
s = s.replace('<mo accent="true">\u0307</mo>', '<mo accent="true">\u02d9</mo>')
s = s.replace('<mo accent="true">\u0308</mo>', '<mo accent="true">\u00a8</mo>')
s = s.replace('<mo accent="true">\u00af</mo>', '<mo accent="true" stretchy="true">\u203e</mo>')
s = s.replace('<mo accent="true">\u203e</mo>', '<mo accent="true" stretchy="true">\u203e</mo>')
open(p, "w", encoding="utf-8", newline="\n").write(s)
# keep short tables on one page; long ones (Tables 1 and 3) may break between rows
import re
def keep(m):
    t = m.group(0)
    return t.replace("<table>", '<table style="break-inside: avoid">', 1) if t.count("<tr") <= 16 else t
s = re.sub(r"<table>.*?</table>", keep, s, flags=re.S)
open(p, "w", encoding="utf-8", newline="\n").write(s)
