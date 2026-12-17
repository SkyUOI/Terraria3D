"""Optional filtered workbook view of item model ledger. Run with uv run --no-project --with xlsxwriter."""

import csv
from collections import Counter
from pathlib import Path

import xlsxwriter

ROOT = Path(__file__).resolve().parents[2]
LEDGER_CSV = ROOT / ".godot" / "tracker" / "ITEM_MODELS.csv"


def main():
    if LEDGER_CSV.is_file():
        with LEDGER_CSV.open(encoding="utf-8-sig") as f:
            header, *data = csv.reader(f)
    else:
        from scripts.voxel_batch.ledger import records

        header = [
            "物品ID",
            "中文名",
            "内部名",
            "初筛类别",
            "登记状态",
            "项目模型或实现",
            "实验模型",
            "实验三角面",
            "同形代表ID",
            "备注",
        ]
        data = [[str(v) for v in r] for r in records()]
    states = {
        "掉落物模型": ("#C9E9FF", "#174E6F"),
        "放置模型": ("#C6F2E0", "#13594C"),
        "项目GLB": ("#C6F2E0", "#13594C"),
        "程序建模": ("#C6F2E0", "#13594C"),
        "体素映射": ("#DAF4F7", "#075361"),
        "实验GLB": ("#DEECFF", "#21518F"),
        "规则例外": ("#FFEBBE", "#804400"),
        "未登记": ("#EDF1F5", "#54677B"),
    }
    data.sort(key=lambda r: (list(states).index(r[4]), int(r[0])))
    counts = Counter(r[4] for r in data)
    with xlsxwriter.Workbook(
        ROOT / ".godot/ITEM_MODELS.xlsx",
        {"strings_to_formulas": False, "strings_to_urls": False},
    ) as book:
        ws = book.add_worksheet("物品模型")

        def fmt(bg, fg, sz=10, bold=False, align="left"):
            return book.add_format(
                {
                    "font_name": "Microsoft YaHei",
                    "font_size": sz,
                    "bold": bold,
                    "font_color": fg,
                    "bg_color": bg,
                    "align": align,
                    "valign": "vcenter",
                    "indent": 1 if align == "left" else 0,
                }
            )

        title = fmt("#152C44", "#FFFFFF", 15, True)
        sub = fmt("#E6F2F3", "#275966")
        head = fmt("#116864", "#FFFFFF", 10, True)
        body = [fmt(c, "#213950") for c in ("#FFFFFF", "#F4F8FB")]
        badges = {k: fmt(*colors, 10, True, "center") for k, colors in states.items()}
        ws.hide_gridlines(2)
        ws.set_zoom(85)
        for i, w in enumerate([11, 26, 35, 14, 15, 38, 46, 15, 16, 45]):
            ws.set_column(i, i, w)
        ws.merge_range(
            "A1:J1",
            f"Terraria3D    /    物品模型台账      ·      {len(data):,} 个物品 ID",
            title,
        )
        ws.merge_range(
            "A2:J2", "      |      ".join(f"{s}   {counts[s]:,}" for s in states), sub
        )
        ws.merge_range(
            "A3:J3",
            "按 ID 去重。项目列记录代码绑定，实验列记录本机样品，未登记表示未匹配到已知模型。类别为初筛结果。",
            sub,
        )
        for j, h in enumerate([34, 24, 22, 28]):
            ws.set_row(j, h)
        ws.write_row(3, 0, header, head)
        ws.set_default_row(20)
        for i, row in enumerate(data, 4):
            for j, value in enumerate(row):
                if j in (0, 7, 8) and value:
                    value = int(value)
                ws.write(i, j, value, badges[row[4]] if j == 4 else body[i % 2])
        ws.freeze_panes(4, 2)
        ws.autofilter(3, 0, len(data) + 3, len(header) - 1)


if __name__ == "__main__":
    main()
