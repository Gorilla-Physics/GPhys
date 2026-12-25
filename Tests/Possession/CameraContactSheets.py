import argparse
import csv
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


def contact_sheets(folder, views):
    with (folder / "positions.tsv").open(encoding="utf-8") as source:
        rows = list(csv.DictReader(source, delimiter="\t"))
    columns, count = 3, 18
    size, caption, gap = 180, 28, 10
    width = len(views) * size + gap
    font = ImageFont.truetype("segoeui.ttf", 16)
    for page, start in enumerate(range(0, len(rows), count), 1):
        entries = rows[start:start + count]
        height = ((len(entries) + columns - 1) // columns) * (size + caption + gap) + gap
        sheet = Image.new("RGB", (columns * width + gap, height), "#17232f")
        draw = ImageDraw.Draw(sheet)
        for i, row in enumerate(entries):
            left = gap + i % columns * width
            top = gap + i // columns * (size + caption + gap)
            draw.text((left + 4, top + 3), row["id"] + "  " + row["label"], font=font, fill="white")
            for offset, view in enumerate(views):
                screenshot = folder / f"{row['id']}-{view}.jpg"
                if not screenshot.exists():
                    continue
                image = Image.open(screenshot).resize((size, size), Image.Resampling.LANCZOS)
                sheet.paste(image, (left + size * offset, top + caption))
        sheet.save(folder / f"{'-'.join(views)}-{page:02}.jpg", quality=93)


def compare(folder, before):
    with (folder / "positions.tsv").open(encoding="utf-8") as source:
        rows = list(csv.DictReader(source, delimiter="\t"))
    focus = {"RetroApache", "Hunter_P", "BigMama"}
    rows = [row for row in rows if row["actor"] in focus or row["prefab"] in focus]
    size, title, gap = 320, 33, 12
    sheet = Image.new("RGB", (3 * size + 4 * gap, title + gap + len(rows) * (size + title + gap)), "#17232f")
    draw = ImageDraw.Draw(sheet)
    font = ImageFont.truetype("segoeui.ttf", 19)
    for col, heading in enumerate(("Previous eye", "Updated eye", "Updated first person")):
        draw.text((gap + col * (size + gap), gap), heading, font=font, fill="white")
    for i, row in enumerate(rows):
        top = title + gap + i * (size + title + gap)
        draw.text((gap, top), row["label"], font=font, fill="white")
        for col, (path, view) in enumerate(((before, "side"), (folder, "side"), (folder, "pov"))):
            image = Image.open(path / f"{row['id']}-{view}.jpg")
            sheet.paste(image, (gap + col * (size + gap), top + title))
    sheet.save(folder / "camera-comparison.jpg", quality=94)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("folder", type=Path)
    parser.add_argument("views", nargs="*", default=["front", "side"])
    parser.add_argument("--before", type=Path)
    args = parser.parse_args()
    contact_sheets(args.folder, args.views)
    if args.before:
        compare(args.folder, args.before)
