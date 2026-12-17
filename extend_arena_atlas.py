from pathlib import Path
from PIL import Image

root = Path(__file__).resolve().parent
atlas_path = root / "Assets" / "Textures" / "Arena" / "arena.png"
sprites_path = root / "Assets" / "Textures" / "Arena" / "arena_sprites.png"
output_path = root / "Assets" / "Textures" / "Arena" / "arena_extended.png"

if not atlas_path.is_file():
    raise FileNotFoundError(f"Original arena atlas not found: {atlas_path}")
if not sprites_path.is_file():
    raise FileNotFoundError(f"New sprite strip not found: {sprites_path}")

with Image.open(atlas_path) as image:
    original = image.convert("RGBA")

with Image.open(sprites_path) as image:
    sprites = image.convert("RGBA")

if original.size != (144, 24):
    raise ValueError(
        f"Expected the original atlas to be 144x24, got {original.width}x{original.height}.")
if sprites.size != (72, 24):
    raise ValueError(
        f"Expected the new sprite strip to be 72x24, got {sprites.width}x{sprites.height}.")

extended = Image.new("RGBA", (216, 24), (0, 0, 0, 0))
extended.alpha_composite(original, (0, 0))
extended.alpha_composite(sprites, (144, 0))
extended.save(output_path, format="PNG", optimize=True)

print(f"Created: {output_path}")
print("Atlas size: 216x24; tiles 0-5 preserved, tiles 6-8 added.")
