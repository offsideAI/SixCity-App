"""Contact sheet of captures. Usage: python pipeline/sheet.py out.jpg a.png b.png ... (two per row)."""
import sys
from PIL import Image
im = [Image.open(p).convert("RGB").resize((1000, 562), Image.LANCZOS) for p in sys.argv[2:]]
s = Image.new("RGB", (2000, 562 * ((len(im) + 1) // 2)))
for i, a in enumerate(im):
    s.paste(a, (i % 2 * 1000, i // 2 * 562))
s.save(sys.argv[1], quality=88)
