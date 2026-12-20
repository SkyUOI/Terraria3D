import json
import math
import os
import shutil
import subprocess
import sys
import tempfile
import time
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / ".godot/voxel-batch"
MODEL = "opencode-go/deepseek-v4.1-flash#low"


def prepare(ids):
    images = []
    for key in ids:
        p = Image.open(ROOT / f"vanilla-resource/Images/Item_{key}.png").convert("RGBA")
        p = p.crop(p.getbbox())
        print(key, p.size)
        if p.width % 2 or p.height % 2 or max(p.size) > 32:
            raise ValueError(f"Item {key}: expected a single frame up to 32x32")
        q = p.resize((p.width // 2, p.height // 2), 0)
        if q.resize(p.size, 0).tobytes() != p.tobytes():
            raise ValueError(f"Item {key}: expected 2x2 pixel grid")
        q.save(OUT / f"{key}.png")
        images.append(q)
    return images


def sheet(ids, images):
    im = Image.new("RGB", (960, 192), "#26344a")
    for i, (key, p) in enumerate(zip(ids, images)):
        q = p.resize((p.width * 8, p.height * 8), 0)
        im.paste(q, (i * 160 + 80 - q.width // 2, 78 - q.height // 2), q)
        ImageDraw.Draw(im).text(
            (160 * i + 40, 153),
            f"{key}   {p.width}x{p.height}",
            font=ImageFont.truetype("DejaVuSans.ttf", 16),
        )
    im.save(OUT / "source.png")


def ask(ids, images, stage):
    meta = {k: p.size for k, p in zip(ids, images)}
    prompt = f"""附件从左到右是六个原版像素物品的正投影，编号和宽高为{meta}。以像素游戏美术师身份为每款设计3D截面，正面颜色和透明轮廓本地锁定。只输出JSON对象，键为编号字符串，值为[厚度数组,截面指数,分腿起始行,腿厚度,背面类型]。厚度数组从顶往下每行一个完整深度整数1至20，长度必须等于该项高度。截面指数为2圆形、4圆角、12方形，横向按每行连续非空段分别计算超椭圆，细杆处勿过厚。分腿起始行从0计，用于桌椅在深度方向拆成前后两组腿，从指定行至底；无腿填-1和0。背面类型为字符串plain(去正面图案)、bands(横向木纹)、stone(砌石)、facet(晶体切面)、plant(有机渐变)。兼顾各视角体积、支撑和原图比例。不要解释。"""
    if stage:
        prompt += (
            "附件从上到下为原图、初稿斜面、侧面、背面。请看图找出问题，针对性修正上轮数据，保留良好结构。上轮数据"
            + (OUT / "0.json").read_text()
        )
    (OUT / f"prompt{stage}.txt").write_text(prompt)
    path = OUT / f"{stage}.json"
    with tempfile.TemporaryDirectory() as d:
        shutil.copy(
            OUT / ("review.png" if stage else "source.png"), Path(d) / "sample.png"
        )
        t = time.monotonic()
        r = subprocess.run(
            [
                "opencode",
                "run",
                "--standalone",
                "--format",
                "json",
                "-m",
                MODEL,
                "-f",
                "sample.png",
                prompt,
            ],
            cwd=d,
            capture_output=True,
            text=True,
            timeout=650,
            check=True,
        )
        events = [json.loads(line) for line in r.stdout.splitlines()]
        s = "".join(e["part"]["text"] for e in events if e["type"] == "text")
        (OUT / f"time{stage}.txt").write_text(str(round(time.monotonic() - t, 1)))
        if "{" not in s or "}" not in s:
            raise ValueError("OpenCode did not return a profile object")
        profiles = json.loads(s[s.index("{") : s.rindex("}") + 1])
        for k, p in zip(ids, images):
            sculpt(p, profiles[str(k)])
        path.write_text(json.dumps(profiles, ensure_ascii=False))


default = [5, 29, 33, 32, 34, 63]


def sculpt(p, params):
    ds, n, legs, thick, style = params
    w, h = p.size
    if not (
        len(ds) == h
        and all(type(d) == int and 1 <= d <= 20 for d in ds)
        and n in (2, 4, 12)
        and type(legs) == type(thick) == int
        and -1 <= legs < h
        and 0 <= thick <= 10
        and style in ("plant", "plain", "bands", "stone", "facet")
    ):
        raise ValueError(params)
    out = []

    def luma(rgb):
        return sum(a * b for a, b in zip(rgb, (0.3, 0.6, 0.1)))

    for r in range(h):
        row = [p.getpixel((x, r)) for x in range(w)]
        colors = sorted([c[:3] for c in row if c[3]], key=luma)
        for x, pix in enumerate(row):
            if not pix[3]:
                continue
            a = b = x
            while a and row[a - 1][3]:
                a -= 1
            while b + 1 < w and row[b + 1][3]:
                b += 1
            u = abs(2 * x - a - b) / (b - a + 1)
            split = legs >= 0 and r >= legs and thick > 0
            d = ds[r] if split else max(1, round(ds[r] * (1 - u**n) ** (1 / n)))
            for j in range(d):
                if split and thick <= j < d - thick:
                    continue
                base = colors[len(colors) // 2]
                factor = {
                    "plant": 0.86 + 0.22 * math.cos(3 * j / d),
                    "facet": 0.72 + 0.4 * ((x + 2 * j + r) // 4 % 2),
                    "bands": 0.70 if r % 4 == 0 else 0.98,
                    "stone": 0.7 if r % 3 == 0 or (j + r // 3 * 2) % 5 == 0 else 0.98,
                    "plain": 0.9,
                }[style]
                if j == d - 1:
                    factor *= 0.87
                color = (
                    pix[:3]
                    if j == 0
                    else tuple(min(255, round(v * factor)) for v in base)
                )
                out.append([x, j - d // 2, h - 1 - r, bytes(color).hex()])
    return out


def render(ids, images, stage, builder=sculpt, repair=False):
    folder = OUT / f"round{stage}"
    folder.mkdir(exist_ok=True)
    data = json.loads((OUT / f"{stage}.json").read_text())
    vox = {k: builder(p, data[str(k)]) for k, p in zip(ids, images)}
    if stage or repair:
        from topology import bridge

        edits = {}
        for k in ids:
            vox[k], edits[k] = bridge(vox[k])
        (folder / "repairs.json").write_text(json.dumps(edits))
    export_models(folder, ids, images, vox)


def preview_command(size):
    command = ["godot", "--path", ".", "--script", "preview.gd", "--resolution", size]
    if sys.platform.startswith("linux"):
        return [
            sys.executable,
            str(ROOT / "scripts/godot_offscreen.py"),
            "--timeout",
            "40",
            *command,
        ]
    return [*command, "--audio-driver", "Dummy"]


def export_models(folder, ids, images, vox, preview="preview.gd.txt"):
    (folder / "voxels.json").write_text(json.dumps(vox))
    (folder / "sizes.json").write_text(
        json.dumps({k: p.size for k, p in zip(ids, images)})
    )
    (folder / "project.godot").write_text("config_version=5\n")
    shutil.copy(HERE / preview, folder / "preview.gd")
    with (folder / "blender.log").open("w") as f:
        subprocess.run(
            [
                "blender",
                "-t",
                "4",
                "-b",
                "--factory-startup",
                "--python-exit-code",
                "1",
                "-P",
                HERE / "bake.py",
            ],
            cwd=folder,
            stdout=f,
            stderr=subprocess.STDOUT,
            check=True,
        )
    for size in ["1280x720", "1536x900", "1024x768"]:
        with (
            (folder / f"{size}.log").open("w") as f,
            tempfile.TemporaryDirectory() as tmp,
        ):
            subprocess.run(
                preview_command(size),
                cwd=folder,
                stdout=f,
                stderr=subprocess.STDOUT,
                env=dict(os.environ, XDG_DATA_HOME=tmp, T3_CAPTURE_SIZE=size),
                timeout=75,  # Allow the supervisor to stop the isolated display.
                check=True,
            )


def strip(stage, angle):
    im = Image.open(OUT / f"round{stage}/1280-{angle}.png")
    row = Image.new("RGB", (960, 180))
    for i in range(6):
        x = round(640 + (i % 3 - 1) * 316.8)
        y = 180 + 360 * (i // 3)
        row.paste(
            im.crop((x - 157, y - 177, x + 157, y + 177)).resize((160, 180), 0),
            (160 * i, 0),
        )
    return row


def review():
    im = Image.new("RGB", (960, 732))
    im.paste(Image.open(OUT / "source.png"))
    for i, a in enumerate([38, 90, 155]):
        im.paste(strip(0, a), (0, 192 + 180 * i))
    im.save(OUT / "review.png")


def report(ids, images):
    font = ImageFont.truetype("DejaVuSans.ttf", 16)
    for name, angles in [("compare", [38, 90]), ("reverse", [0, 155])]:
        c = Image.new("RGB", (1080, 912), "#26344a")
        c.paste(Image.open(OUT / "source.png"), (120, 0))
        draw = ImageDraw.Draw(c)
        draw.text((16, 78), "Original", font=font)
        for j, a in enumerate(angles):
            for stage in range(2):
                y = 192 + (2 * j + stage) * 180
                c.paste(strip(stage, a), (120, y))
                draw.text(
                    (16, y + 75), ["Draft", "Revision"][stage] + f"  {a}°", font=font
                )
                draw.line((0, y, 1079, y), fill="#435469")
        c.save(OUT / f"{name}.png")


def quality(ids, images):
    import csv

    results = []
    for stage in range(2):
        folder = OUT / f"round{stage}"
        checks = json.loads((folder / "checks.json").read_text())
        for key in ids:
            check = checks[str(key)]
            check["front_iou"] = 100.0
        for width, height in [(1280, 720), (1536, 900), (1024, 768)]:
            with Image.open(folder / f"{width}-0.png") as front:
                bg = front.getpixel((0, 0))
                scale = height * 0.65 / 30
                for index, (key, p) in enumerate(zip(ids, images)):
                    cx = width / 2 + (index % 3 - 1) * 13.2 * height / 30
                    cy = height * (0.25 if index < 3 else 0.75)
                    # Compare at logical pixel centers, not antialiased edges.
                    expected = set()
                    actual = set()
                    for y in range(-1, p.height + 1):
                        for x in range(-1, p.width + 1):
                            if (
                                0 <= x < p.width
                                and 0 <= y < p.height
                                and p.getpixel((x, y))[3]
                            ):
                                expected.add((x, y))
                            color = front.getpixel(
                                (
                                    int(cx + (x + 0.5 - p.width / 2) * scale),
                                    int(cy + (y + 0.5 - p.height / 2) * scale),
                                )
                            )
                            if max(abs(a - b) for a, b in zip(color, bg)) > 4:
                                actual.add((x, y))
                    q = checks[str(key)]
                    q["front_iou"] = min(
                        q["front_iou"],
                        round(100 * len(expected & actual) / len(expected | actual), 2),
                    )
        for key in ids:
            q = checks[str(key)]
            ok = (
                q["components"] == 1
                and not q["bad_edges"]
                and not q["bad_vertices"]
                and q["volume"] == q["voxels"]
                and q["front_iou"] == 100
            )
            results.append(
                {
                    "stage": stage,
                    "id": key,
                    **q,
                    "status": "visual_review" if ok else "hold",
                }
            )
    with (OUT / "report.csv").open("w", newline="") as f:
        writer = csv.DictWriter(f, fieldnames=list(results[0]))
        writer.writeheader()
        writer.writerows(results)


def main():
    import argparse

    global OUT
    cli = argparse.ArgumentParser()
    cli.add_argument("ids", type=int, nargs="*")
    cli.add_argument(
        "--go",
        action="store_true",
        help="send contact sheets to OpenCode Go for uncached rounds",
    )
    cli.add_argument(
        "--fresh", action="store_true", help="start a separate uncached Go run"
    )
    args = cli.parse_args()
    if args.fresh and not args.go:
        cli.error("--fresh requires --go")
    ids = args.ids or default
    if len(set(ids)) != 6 or len(ids) != 6:
        cli.error("use six distinct item IDs")
    if ids != default:
        OUT = OUT / "-".join(map(str, ids))
    OUT.mkdir(parents=True, exist_ok=True)
    if args.fresh:
        OUT = Path(tempfile.mkdtemp(prefix="run-", dir=OUT))
    images = prepare(ids)
    sheet(ids, images)
    if (
        ids == default
        and not args.fresh
        and not (OUT / "0.json").exists()
        and (HERE / "profiles.json").exists()
    ):
        for stage, profile in enumerate(
            json.loads((HERE / "profiles.json").read_text())
        ):
            (OUT / f"{stage}.json").write_text(json.dumps(profile))
    for stage in range(2):
        if not (OUT / f"{stage}.json").exists():
            if not args.go:
                cli.error("missing profiles, use --go")
            ask(ids, images, stage)
        render(ids, images, stage)
        if not stage:
            review()
    report(ids, images)
    quality(ids, images)
    print(OUT)


if __name__ == "__main__":
    main()
