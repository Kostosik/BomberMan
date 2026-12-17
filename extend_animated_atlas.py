from pathlib import Path
from PIL import Image

root = Path(__file__).resolve().parent
assets = root / "Assets" / "Textures" / "Arena"
terrain_path = assets / "arena.png"
sprites_path = assets / "arena_sprites_animated.png"
output_path = assets / "arena_animated.png"

if not terrain_path.is_file():
    raise FileNotFoundError(f"Arena atlas not found: {terrain_path}")

if not sprites_path.is_file():
    raise FileNotFoundError(f"Animated sprite strip not found: {sprites_path}")

with Image.open(terrain_path) as image:
    source_atlas = image.convert("RGBA")

with Image.open(sprites_path) as image:
    sprites = image.convert("RGBA")

if source_atlas.height != 24 or source_atlas.width < 144:
    raise ValueError(
        "Expected an arena atlas containing at least six 24x24 terrain tiles "
        f"(width >= 144, height 24), got {source_atlas.width}x{source_atlas.height}.")

if sprites.size != (192, 24):
    raise ValueError(
        "Expected eight 24x24 animation tiles (192x24), "
        f"got {sprites.width}x{sprites.height}.")

# Preserve only the original six terrain tiles. If arena.png already contains
# the previous three static sprites, their copies are replaced by the new,
# consistently sized animation sprites below.
terrain = source_atlas.crop((0, 0, 144, 24))

combined = Image.new("RGBA", (336, 24), (0, 0, 0, 0))
combined.alpha_composite(terrain, (0, 0))
combined.alpha_composite(sprites, (144, 0))
combined.save(output_path, format="PNG", optimize=True)

print(f"Created: {output_path}")
print("Atlas size: 336x24 (14 tiles of 24x24).")
print("Tiles 0-5: terrain; tiles 6-13: player and bomb animation frames.")
