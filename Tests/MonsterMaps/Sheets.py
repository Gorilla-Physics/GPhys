"""Combine a map's per-stage review renders into one labelled contact sheet per stage."""
import sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

STAGES = ["draft", "model", "materials", "props", "lighting", "finished"]
TITLES = {
    "draft": "1. Rough draft (blockout)",
    "model": "2. Full model (clay bake)",
    "materials": "3. Textures + Source reflections/cubemaps",
    "props": "4. Built-in props",
    "lighting": "5. Final lighting (baked radiosity + realtime)",
    "finished": "6. Finished",
}


def font(size):
    for name in ("segoeuib.ttf", "arialbd.ttf", "DejaVuSans-Bold.ttf"):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            pass
    return ImageFont.load_default()


def main(folder):
    folder = Path(folder)
    out = folder / "sheets"
    out.mkdir(exist_ok=True)
    big, small = font(34), font(22)
    for index, stage in enumerate(STAGES, 1):
        shots = sorted(folder.glob(f"{index:02d}-{stage}-*.png"))
        if not shots:
            continue
        plan = [s for s in shots if s.stem.endswith("-0-plan")]
        views = [s for s in shots if s not in plan]
        tile_w, tile_h = 800, 450
        cols = 3
        rows = (len(views) + cols - 1) // cols
        plan_h = 0
        plan_img = None
        if plan:
            plan_img = Image.open(plan[0]).convert("RGB")
            plan_img = plan_img.resize((tile_w * cols, int(plan_img.height * tile_w * cols / plan_img.width)))
            plan_h = plan_img.height + 40
        sheet = Image.new("RGB", (tile_w * cols, 70 + plan_h + rows * (tile_h + 34)), (18, 19, 21))
        draw = ImageDraw.Draw(sheet)
        draw.text((20, 16), f"{folder.name.title()} - {TITLES[stage]}", font=big, fill=(235, 235, 235))
        y = 70
        if plan_img:
            draw.text((20, y), "Top-down plan (roof hidden)", font=small, fill=(180, 180, 180))
            sheet.paste(plan_img, (0, y + 34))
            y += plan_h
        for i, view in enumerate(views):
            image = Image.open(view).convert("RGB").resize((tile_w, tile_h), Image.LANCZOS)
            x, yy = (i % cols) * tile_w, y + (i // cols) * (tile_h + 34)
            label = view.stem.split("-", 3)[-1].replace("-", " ")
            draw.text((x + 12, yy + 4), label, font=small, fill=(200, 200, 200))
            sheet.paste(image, (x, yy + 32))
        sheet.save(out / f"{index:02d}-{stage}.jpg", quality=90)
        print(out / f"{index:02d}-{stage}.jpg")


if __name__ == "__main__":
    main(sys.argv[1])
