"""Regenerate the Windows ICO from existing artwork using macOS's built-in sips."""
from pathlib import Path
import struct
import subprocess
import tempfile

root = Path(__file__).resolve().parents[2]
source = root / "MacPatroNative/Resources/icon.png"
output = root / "WindowsPatro/src/Patro.Windows/Assets/Patro.ico"
sizes = (16, 32, 48, 128, 256)
images = []
with tempfile.TemporaryDirectory() as temporary:
    for size in sizes:
        image = Path(temporary) / f"{size}.png"
        subprocess.run(["sips", "-z", str(size), str(size), str(source), "--out", str(image)], check=True, stdout=subprocess.DEVNULL)
        images.append(image.read_bytes())

offset = 6 + 16 * len(sizes)
entries = []
for size, image in zip(sizes, images):
    assert image[:8] == b"\x89PNG\r\n\x1a\n"
    entries.append(struct.pack("<BBBBHHII", size % 256, size % 256, 0, 0, 1, 32, len(image), offset))
    offset += len(image)
output.parent.mkdir(parents=True, exist_ok=True)
output.write_bytes(struct.pack("<HHH", 0, 1, len(sizes)) + b"".join(entries) + b"".join(images))
assert output.stat().st_size == offset
print(f"Generated {output.relative_to(root)} ({offset} bytes)")
