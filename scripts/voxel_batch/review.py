"""Offline contact sheet for comparing the source with Godot renders."""

import base64
import io
import json
from pathlib import Path

from PIL import Image


def review(
    out, rows, images, shot, *, title="第三批模型对照", categories=None, alternate=None
):
    picks = [r for r in rows if r["status"] == "visual_review"]
    labels = categories or {"ore": "矿石", "material": "基础材料", "food": "食物"}
    data = []
    for row in picks:
        k = row["id"]
        strip = Image.new("RGB", (1100, 220), "#27344a")
        q = images[k]
        scale = min(9, 210 // max(q.size))
        q = q.resize((q.width * scale, q.height * scale), 0)
        strip.paste(q, (110 - q.width // 2, 110 - q.height // 2), q)
        for i, a in enumerate([0, 38, 90, 155], 1):
            strip.paste(shot(k, a), (220 * i, 0))
        buf = io.BytesIO()
        strip.save(buf, "PNG")
        data.append(
            [
                k,
                row["name"],
                labels[row["family"]],
                base64.b64encode(buf.getvalue()).decode(),
            ]
        )
    if alternate is not None:
        for entry in data:
            variants = alternate[entry[0]]
            entry.extend(variants if isinstance(variants, list) else [variants])
    template = Path(__file__).with_name("review.html").read_text()
    template = template.replace("第三批模型对照", title).replace(
        "/*CATEGORIES*/", "".join(f"<option>{v}</option>" for v in labels.values())
    )
    (out / "review.html").write_text(template.replace("/*DATA*/", json.dumps(data)))
    return {entry[0]: entry[3] for entry in data}
