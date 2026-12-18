"""Generate the Nothing Hub app icon (run with Python + Pillow)."""
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "src" / "NothingHub" / "Assets"
ASSETS.mkdir(parents=True, exist_ok=True)

SIZE = 1024
img = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
draw = ImageDraw.Draw(img)
draw.rounded_rectangle((36, 36, SIZE - 36, SIZE - 36), radius=210, fill="#0B0B0B", outline="#3B3B3B", width=14)

# 5 x 5 dot-matrix "N".
pattern = ("10001", "11001", "10101", "10011", "10001")
pitch, radius, origin = 128, 41, 246
for row, line in enumerate(pattern):
    for col, value in enumerate(line):
        if value == "1":
            x, y = origin + col * pitch, origin + row * pitch + 14
            draw.ellipse((x - radius, y - radius, x + radius, y + radius), fill="#F3F1EC")

# The single red dot is the Nothing-style accent.
draw.ellipse((756, 174, 850, 268), fill="#E32029")

png = img.resize((512, 512), Image.Resampling.LANCZOS)
png.save(ASSETS / "app-logo.png")
img.save(ASSETS / "app.ico", format="ICO", sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
print("Wrote", ASSETS / "app.ico", "and", ASSETS / "app-logo.png")
