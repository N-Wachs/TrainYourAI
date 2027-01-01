"""Puts the draft with all pictures into one file: python source/bundle.py"""
import base64
import re
from pathlib import Path

source = Path(__file__).parent
drafts = source.parent.parent
page = (source / "index.html").read_text(encoding="utf-8")
page = page.replace('<link rel="stylesheet" href="style.css">', "<style>\n" + (source / "style.css").read_text(encoding="utf-8") + "</style>")
page = re.sub(r'<script src="([^"]+)"></script>', lambda found: "<script>\n" + (source / found[1]).read_text(encoding="utf-8") + "</script>", page)

names = ["images/room.jpg", "images/pc.jpg", "pictures/tokenizer_hunt.png", "pictures/training_run-one.png", "pictures/shop_pc-gpu.png"]
pictures = "".join(
    f'  "{name}": "data:image/{"jpeg" if name.endswith("jpg") else "png"};base64,{base64.b64encode((drafts / "update_1" / name).read_bytes()).decode()}",\n'
    for name in names)
page = page.replace("<script>\n", "<script>\nconst BACKGROUNDS = {\n" + pictures + "};\n</script>\n<script>\n", 1)
(source.parent / "index.html").write_text(page, encoding="utf-8", newline="\n")
