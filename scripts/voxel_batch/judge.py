import csv
import hashlib
import json
import shutil
import subprocess
import tempfile
import time
from pathlib import Path

import batch as b
from PIL import Image, ImageDraw

BASE = b.OUT
OUT = BASE / "judge"
IDS = b.default
RUBRIC = """独立像素美术验收。每列顶部是原始物品图标，下方两版A和B各有38°、90°、155°视图。只看图，不使用工具。按小尺寸自由视角静态道具标准独立判断每版：辨识度、体积比例、侧背配色层次、结构可信度。有明显问题就拒绝。相同结果同判。只输出紧凑JSON对象，键为物品编号字符串，每项值为[A是否通过布尔,B是否通过布尔,较优版本"A"或"B"或"=",未过版最重要可操作修正建议不超过22字]。请勿解释。"""


def call(folder, name, img, prompt, go):
    path = folder / (name + ".json")
    sig = hashlib.sha256(
        img.read_bytes() + prompt.encode() + b.MODEL.encode()
    ).hexdigest()
    if path.exists():
        obj = json.loads(path.read_text())
        if obj["signature"] != sig:
            raise ValueError("Cache mismatch; use a fresh run")
        return obj["data"]
    if not go:
        raise ValueError("Missing review; --go required")
    with tempfile.TemporaryDirectory() as d:
        shutil.copy(img, Path(d) / "sheet.png")
        start = time.monotonic()
        r = subprocess.run(
            [
                "opencode",
                "run",
                "--standalone",
                "--format",
                "json",
                "-m",
                b.MODEL,
                "-f",
                "sheet.png",
                prompt,
            ],
            cwd=d,
            capture_output=True,
            check=True,
            text=True,
            timeout=650,
        )
        events = [json.loads(line) for line in r.stdout.splitlines()]
        text = "".join(e["part"]["text"] for e in events if e["type"] == "text")
        data = json.loads(text[text.index("{") : text.rindex("}") + 1])
        path.write_text(
            json.dumps(
                {
                    "signature": sig,
                    "seconds": round(time.monotonic() - start, 1),
                    "data": data,
                },
                ensure_ascii=False,
                indent=2,
            )
        )
        return data


def pair(folder, flip):
    im = Image.new("RGB", (1010, 1272), "#26344a")
    im.paste(Image.open(b.OUT / "source.png"), (50, 0))
    for j, stage in enumerate([int(flip), int(not flip)]):
        for i, a in enumerate([38, 90, 155]):
            y = 192 + 180 * (i + 3 * j)
            im.paste(b.strip(stage, a), (50, y))
            ImageDraw.Draw(im).text(
                (8, y + 80), "AB"[j], font=b.ImageFont.truetype("DejaVuSans.ttf", 24)
            )
    path = folder / "blind.png"
    im.save(path)
    return path


def sculpt(image, params):
    profile, mix, patches = params
    if type(mix) != int or not 0 <= mix <= 100 or len(patches) > 12:
        raise ValueError(params)
    w, h = image.size
    offsets = {}
    for x, r, width, height, front, back in patches:
        if not all(type(v) == int for v in (x, r, width, height, front, back)) or not (
            0 <= x < w
            and 0 <= r < h
            and 0 < width <= w
            and 0 < height <= h
            and abs(front) <= 4
            and abs(back) <= 4
        ):
            raise ValueError(patches)
        for col in range(x, min(w, x + width)):
            for row in range(r, min(h, r + height)):
                offsets[col, h - 1 - row] = (front, back)
    columns = {}
    for x, y, z, c in b.sculpt(image, profile):
        columns.setdefault((x, z), {})[y] = c
    result = []
    for (x, z), cells in columns.items():
        lo, hi = min(cells), max(cells)
        face = cells[lo]
        a, d = offsets.get((x, z), (0, 0))
        if len(cells) == hi - lo + 1:
            start = min(hi, lo - a)
            end = max(start, hi + d)
            cells = {
                y: cells.get(max(lo + 1, min(y, hi)), face)
                for y in range(start, end + 1)
            }
        for y, c in cells.items():
            if y == min(cells):
                c = face
            elif mix:
                c = bytes(
                    round((i * (100 - mix) + j * mix) / 100)
                    for i, j in zip(bytes.fromhex(c), bytes.fromhex(face))
                ).hex()
            result.append([x, y, z, c])
    return result


def edits(folder, go, current, feedback):
    prompt = (
        """你是建模师，按独立评审反馈改进体素静态道具。附件各列顶端为原图，下面依次为现模型斜侧背三视图。仅返回待改编号的紧凑JSON，不用工具。各值为[原参数组,颜色混合百分数,浮雕矩形列表]。原参数组=[逐行完整厚度数组(1到20整数,顶到底保持长度),截面指数(2椭圆4圆角12方),前后分腿起始行(-1无),腿厚,侧背样式(plain/bands/stone/plant/facet)]。颜色混合整数0至100将原图对应像素颜色混入侧背，避免整排同色。浮雕每项[x,行,宽,高,前凸格数,后凸格数]左上0起，凸出范围-4至4，负为凹进；重叠最后矩形优先，分腿处无效。保持支撑连接。不要解释。当前待改数据（宽高、参数、反馈）"""
        + json.dumps(feedback, ensure_ascii=False)
    )
    return call(folder, "artist", folder / "input.png", prompt, go)


def decisions(raw, keys):
    for k in keys:
        a, b_, vote, note = raw[k]
        if (
            type(a) != bool
            or type(b_) != bool
            or vote not in ("A", "B", "=")
            or not isinstance(note, str)
        ):
            raise ValueError(raw[k])
    return raw


def status(path, stage):
    with (path / "report.csv").open() as f:
        return {
            r["id"]: r["status"] == "visual_review"
            for r in csv.DictReader(f)
            if int(r["stage"]) == stage
        }


def choose(pair_result, flip, valid, changed):
    new = pair_result[int(not flip)]
    vote = pair_result[2]
    if not changed or not valid:
        return False, False
    if vote == "AB"[int(flip)]:
        return False, False
    if new and vote != "=":
        return True, True
    return vote == "AB"[int(not flip)], False


def save(path, data):
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2))


def gallery(sources, accepted):
    from zipfile import ZipFile

    with ZipFile(OUT / "approved.zip", "w") as dest:
        for k in sorted(accepted):
            dest.write(sources[k] / f"{k}.glb", f"{k}.glb")
    for i, k in enumerate(map(str, IDS)):
        tries = [
            folder.parent / "round1"
            for folder in sorted(OUT.glob("pass*/artist.json"))
            if k in json.loads(folder.read_text())["data"]
            and (folder.parent / "decision.json").exists()
        ]
        if not tries:
            continue
        im = Image.new("RGB", (1000, 300 * (1 + len(tries))), "#26344a")
        draw = ImageDraw.Draw(im)
        font = b.ImageFont.truetype("DejaVuSans.ttf", 18)
        for row, folder in enumerate([BASE / "round1", *tries]):
            for j, a in enumerate([0, 38, 90, 155]):
                with Image.open(folder / f"1280-{a}.png") as shot:
                    cx = round(640 + (i % 3 - 1) * 316.8)
                    cy = 180 + 360 * (i // 3)
                    im.paste(
                        shot.crop((cx - 125, cy - 125, cx + 125, cy + 125)),
                        (250 * j, 46 + 300 * row),
                    )
                draw.text(
                    (250 * j + 18, 15 + 300 * row),
                    ("Before" if not row else f"Try {row}") + f"    {a}°",
                    font=font,
                )
        im.save(OUT / f"compare-{k}.png")


def run(go, limit):
    b.OUT = BASE
    OUT.mkdir(exist_ok=True)
    images = b.prepare(IDS)
    keys = [str(i) for i in IDS]
    current = {
        k: [v, 0, []] for k, v in json.loads((BASE / "1.json").read_text()).items()
    }
    raw = decisions(call(OUT, "initial", pair(OUT, True), RUBRIC, go), keys)
    ok = status(BASE, 1)
    accepted = {k for k in keys if ok[k] and raw[k][0]}
    history = [sorted(accepted)]
    feedback = {k: raw[k][3] for k in keys}
    sources = {k: BASE / "round1" for k in keys}
    stalled = 0
    reason = "limit"
    for n in range(1, limit + 1):
        pending = [k for k in keys if k not in accepted]
        print("Round", n, "pending", pending, flush=True)
        if not pending:
            break
        folder = OUT / f"pass{n}"
        folder.mkdir(exist_ok=True)
        b.OUT = folder
        shutil.copy(BASE / "source.png", folder / "source.png")
        save(folder / "0.json", current)
        # The control and candidate must use the same automatic topology repair.
        b.render(IDS, images, 0, sculpt, repair=True)
        b.review()
        shutil.copy(folder / "review.png", folder / "input.png")
        notes = {
            k: [images[keys.index(k)].size, current[k], feedback[k]] for k in pending
        }
        reply = edits(folder, go, current, notes)
        proposed = current.copy()
        for k in pending:
            if k in reply:
                try:
                    sculpt(images[keys.index(k)], reply[k])
                except (ValueError, TypeError, IndexError, KeyError):
                    feedback[k] = "上次参数无效，按格式重写。" + feedback[k]
                    continue
                proposed[k] = reply[k]
        save(folder / "1.json", proposed)
        b.render(IDS, images, 1, sculpt)
        b.quality(IDS, images)
        valid = status(folder, 1)
        arrays = [
            json.loads((folder / f"round{i}/voxels.json").read_text()) for i in (0, 1)
        ]
        changed = [k for k in pending if arrays[0][k] != arrays[1][k] and valid[k]]
        improved = []
        for k in pending:
            if not valid[k]:
                feedback[k] = "候选网格断开或非流形，请减小局部深度差。" + feedback[k]
        if changed:
            flip = bool(n % 2 == 0)
            scores = decisions(
                call(
                    folder,
                    "critic",
                    pair(folder, flip),
                    RUBRIC + "只需评审这些编号：" + ",".join(changed),
                    go,
                ),
                changed,
            )
            for k in changed:
                take, passed = choose(scores[k], flip, valid[k], True)
                feedback[k] = scores[k][3] or feedback[k]
                if take:
                    current[k] = proposed[k]
                    sources[k] = folder / "round1"
                    improved.append(k)
                    if passed:
                        accepted.add(k)
        save(
            folder / "decision.json",
            {"improved": improved, "accepted": sorted(accepted), "feedback": feedback},
        )
        history.append(sorted(accepted))
        stalled = 0 if improved else stalled + 1
        if stalled >= 2:
            reason = "stalled"
            break
    final = OUT / "selected"
    final.mkdir(exist_ok=True)
    for k, source in sources.items():
        shutil.copy(source / f"{k}.glb", final / f"{k}.glb")
    save(
        OUT / "summary.json",
        {
            "history": history,
            "stop": "passed" if len(accepted) == len(keys) else reason,
            "pending": sorted(set(keys) - accepted),
            "source": {k: str(v.relative_to(BASE)) for k, v in sources.items()},
        },
    )
    save(final / "profiles.json", current)
    gallery(sources, accepted)
    print((OUT / "summary.json").read_text())


if __name__ == "__main__":
    import argparse

    parser = argparse.ArgumentParser()
    parser.add_argument("--go", action="store_true")
    parser.add_argument("--limit", type=int, default=3, choices=range(1, 9))
    parser.add_argument(
        "--batch", type=Path, default=BASE, help="directory from batch.py"
    )
    args = parser.parse_args()
    BASE = args.batch.resolve()
    OUT = BASE / "judge"
    IDS = [int(k) for k in json.loads((BASE / "round1/sizes.json").read_text())]
    if len(IDS) != 6:
        parser.error("expected six items")
    run(args.go, args.limit)
