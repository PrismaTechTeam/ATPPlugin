"""Writes reports/POC对答案-2026-10-<today><suffix>.xlsx and .md from compare.py's results.

top_md / top_sheet: a section compare.py puts first (the customer-answer table, before vs after)."""
import datetime
import os
from decimal import Decimal

from openpyxl import Workbook
from openpyxl.styles import Alignment, Font, PatternFill
from openpyxl.utils import get_column_letter

GREEN = PatternFill("solid", fgColor="E2F0D9")
YELLOW = PatternFill("solid", fgColor="FFF2CC")
RED = PatternFill("solid", fgColor="FCE4D6")
HEAD = PatternFill("solid", fgColor="DDEBF7")
BOLD = Font(bold=True)


def _sheet(wb, title, header, rows, widths):
    ws = wb.create_sheet(title)
    ws.append(header)
    for c in ws[1]:
        c.font = BOLD
        c.fill = HEAD
        c.alignment = Alignment(wrap_text=True, vertical="top")
    for r in rows:
        ws.append(r)
    for i, w in enumerate(widths, 1):
        ws.column_dimensions[get_column_letter(i)].width = w
    ws.freeze_panes = "A2"
    return ws


def write(rows, h, agg, checks, mode, cause_cn, outdir, examples=None, version="1.5.0.16", book="AED_ATPNEW_REPLAY",
          suffix="", top_md=None, top_sheet=None):
    today = datetime.date.today().strftime("%Y%m%d")
    base = os.path.join(outdir, "POC对答案-2026-10-%s%s" % (today, suffix))
    wb = Workbook()
    ws = wb.active
    ws.title = "总结"
    lines = [
        ["ATP POC 对答案：plug-in 重算 2026 年 10 月 vs Master Accounting 实际发票 MR2610", ""],
        ["计算方式", "plug-in %s 自己的开单流程（%s）；上期读数 = Master Accounting 9 月开单读数，本期 = 10 月读数；在 AED_ATPNEW 的复本 %s 上算，没有存任何单"
         % (version, "AutoCount 真的发票文件" if mode == "doc" else "折行 + BuildInvoice 的金额规则", book)],
        ["", ""],
        ["迁移的合约", h["contracts"]],
        ["  一样（金额对到分，或两边都不开单）", h["all_same"]],
        ["  不一样，但原因清楚", h["all_explained"]],
        ["  还没解释", h["all_open"]],
        ["10 月 Master Accounting 有开单的合约", h["v8_billed"]],
        ["  金额对到分", h["billed_exact"]],
        ["  也对上（Master Accounting 单上另有人手行 / 没迁移的 CSSI / 原单已用 credit note 冲掉）", h["billed_match"] - h["billed_exact"]],
        ["  不同但原因清楚（不是迁移错误）", h["billed_explained"] - h["billed_match"]],
        ["  还没解释的", h["v8_billed"] - h["billed_explained"]],
        ["「可以迁移」629 个合约里 10 月有开单的", h["ok629_billed"]],
        ["  金额对到分", h["ok629_exact"]],
        ["  对到分 + 只差 Master Accounting 人手行", h["ok629_match"]],
        ["  对上或原因清楚", h["ok629_explained"]],
        ["", ""],
        ["Master Accounting 10 月（归到迁移合约的 MR 单）", float(h["v8_total"])],
        ["  其中迁移的 meter 开的", float(h["v8_mig"])],
        ["plug-in 重算", float(h["pi_total"])],
        ["对上的合约里，发票张数一样 / 不一样", "%d / %d" % (h["same_inv"], h["diff_inv"])],
    ]
    for r in lines:
        ws.append(r)
    ws.column_dimensions["A"].width = 58
    ws.column_dimensions["B"].width = 90
    ws["A1"].font = Font(bold=True, size=13)

    if top_sheet:
        head, data = top_sheet[0], top_sheet[1]
        title = top_sheet[2] if len(top_sheet) > 2 else "客户回复以后"   # compare.py --answers=consol names its own
        t = _sheet(wb, title, head, data, [16, 60, 16, 16, 16, 16, 16, 30, 30])
        for row in t.iter_rows(min_row=2):
            for c in row[2:7]:
                c.number_format = "#,##0.00"
            st = str(row[7].value or "")
            fill = GREEN if st.startswith(("对到分", "对上", "两边")) else (YELLOW if st.startswith("原因清楚") else RED)
            for c in row:
                c.fill = fill

    _sheet(wb, "差异原因", ["原因", "说明", "合约数", "其中可以迁移", "plug-in − Master Accounting（RM）", "算不算迁移错误"],
           [[k, cause_cn.get(k, ""), n, ok, float(amt), "不是" if k in (
               "MATCH_EXCEPT_V8_EXTRA", "MATCH_AFTER_CN", "SKIP_AUTO_RETIRED", "SKIP_NOT_STARTED", "SKIP_INACTIVE", "NOT_BILLED_BOTH",
               "PI_ONLY_ATP_INV", "PI_ONLY_NEW", "NO_OCT_READING", "READING_RESET", "SPECIAL_ALGO") else "要看"]
            for k, (n, amt, ok) in sorted(agg.items(), key=lambda kv: -abs(kv[1][1]))],
           [26, 60, 10, 12, 18, 14])

    order = {"DIFF": 0, "V8_ONLY": 1, "PI_ONLY": 2}
    data = sorted(rows, key=lambda r: (r["explained"], order.get(r["status"], 9), -abs(float(r["pi_amt"]) - float(r["v8_amt"]))))
    ws2 = _sheet(wb, "合约对照",
                 ["合约", "客户", "可以迁移", "Master Accounting 张数", "plug-in 张数", "Master Accounting 金额", "其中迁移 meter", "人手行", "没迁移 CSSI",
                  "plug-in 金额", "差额", "状态", "主要原因", "原因说明", "各原因金额", "备注", "旗标"],
                 [[r["contract_no"], r["debtor"], "是" if r["ok629"] else "", r["v8_inv"], r["pi_inv"],
                   float(r["v8_amt"]), float(r["v8_mig"]), float(r["v8_manual"]), float(r["v8_notmig"]),
                   float(r["pi_amt"]), round(float(r["pi_amt"]) - float(r["v8_amt"]), 2), r["status"], r["cause"],
                   cause_cn.get(r["cause"], ""), r["causes"], r["note"], r["flags"] or ""] for r in data],
                 [16, 13, 8, 8, 9, 12, 12, 10, 10, 12, 10, 22, 22, 40, 40, 30, 50])
    for row in ws2.iter_rows(min_row=2):
        st = row[11].value
        fill = GREEN if st in ("MATCH", "MATCH_EXCEPT_V8_EXTRA", "MATCH_AFTER_CN") else (YELLOW if row[13].value and row[12].value in (
            "SKIP_AUTO_RETIRED", "SKIP_NOT_STARTED", "NOT_BILLED_BOTH", "PI_ONLY_ATP_INV", "PI_ONLY_NEW",
            "NO_OCT_READING", "READING_RESET", "SPECIAL_ALGO") else RED)
        for c in row[:13]:
            c.fill = fill

    acc_rows = [[r["kind"], r["AccNo"], r["lines"], float(r["amount"] or 0)] for r in checks["acc"]]
    ws3 = _sheet(wb, "科目税码", ["发票行 item", "科目", "行数", "金额"], acc_rows, [16, 10, 10, 14])
    ws3.append([])
    ws3.append(["税码（每个 10 月有开单的 meter）", "Master Accounting 10 月", "plug-in", "meter 数"])
    for r in checks["tax"]:
        ws3.append([r["kind"], r["v8_tax"], r["pi_tax"], r["meters"]])
    ws3.append([])
    ws3.append(["item code（Master Accounting → Jean 对照）", "", "", ""])
    for r in checks["item"]:
        ws3.append([r["result"], "", "", r["meters"]])
    ws3.append([])
    ws3.append(["rental 的 n（n/N）", "", "", ""])
    for k, v in checks["nn"].items():
        ws3.append([k, "", "", v])
    for r in checks["nn_bad"]:
        ws3.append(["  " + r["contract_no"], r["tag"], "Master Accounting %s" % r["v8_n"], r["pi_name"]])

    if examples:
        _sheet(wb, "例子", ["原因", "合约", "说明"], examples, [24, 18, 120])

    wb.save(base + ".xlsx")

    # ---------------------------------------------------------------- markdown summary
    md = []
    md.append("# ATP POC 对答案：plug-in 重算 2026 年 10 月 vs Master Accounting MR2610（%s）\n" % datetime.date.today().isoformat())
    md.append("plug-in %s 自己的开单流程，上期读数 = Master Accounting 9 月开单读数、本期 = 10 月读数，在 AED_ATPNEW 的复本 "
              "%s 上算，**没有存任何单、没有写读数**。明细：`%s.xlsx`\n" % (version, book, os.path.basename(base)))
    if top_md:
        md.extend(top_md)
        md.append("## 全部合约\n")
    md.append("| | 合约 |\n|---|---|")
    md.append("| **全部迁移的合约** | **%d** |" % h["contracts"])
    md.append("| 　一样（金额对到分，或两边都不开单） | %d |" % h["all_same"])
    md.append("| 　不一样，但原因清楚 | %d |" % h["all_explained"])
    md.append("| 　还没解释 | %d |" % h["all_open"])
    md.append("| 10 月 Master Accounting 有开单 | %d |" % h["v8_billed"])
    md.append("| 金额对到分 | %d |" % h["billed_exact"])
    md.append("| 也对上（Master Accounting 单上另有人手行 / 没迁移 CSSI / 原单已用 credit note 冲掉） | %d |" % (h["billed_match"] - h["billed_exact"]))
    md.append("| 不同但原因清楚（不是迁移错误） | %d |" % (h["billed_explained"] - h["billed_match"]))
    md.append("| 还没解释 | %d |" % (h["v8_billed"] - h["billed_explained"]))
    md.append("| 「可以迁移」629 个里 10 月有开单 | %d |" % h["ok629_billed"])
    md.append("| 　其中对到分 / 对上或原因清楚 | %d / %d |\n" % (h["ok629_exact"], h["ok629_explained"]))
    md.append("Master Accounting 10 月（归到迁移合约）%.2f；plug-in %.2f。\n" % (h["v8_total"], h["pi_total"]))
    md.append("## 差异原因\n\n| 原因 | 合约 | 可以迁移 | plug-in − Master Accounting | 说明 |\n|---|---|---|---|---|")
    for k, (n, amt, ok) in sorted(agg.items(), key=lambda kv: -abs(kv[1][1])):
        md.append("| %s | %d | %d | %.2f | %s |" % (k, n, ok, amt, cause_cn.get(k, "")))
    md.append("\n## 科目、税码、item code、n/N\n")
    for r in checks["acc"]:
        md.append("- %s → %s：%d 行" % (r["kind"], r["AccNo"], r["lines"]))
    for r in checks["tax"]:
        md.append("- 税码 %s：Master Accounting %s / plug-in %s：%d 个 meter" % (r["kind"], r["v8_tax"], r["pi_tax"], r["meters"]))
    for r in checks["item"]:
        md.append("- item code %s：%d 个 meter" % (r["result"], r["meters"]))
    md.append("- rental n/N：" + "，".join("%s %d" % kv for kv in checks["nn"].items()))
    if examples:
        md.append("\n## 例子\n")
        for e in examples:
            md.append("- **%s** %s：%s" % tuple(e))
    with open(base + ".md", "w", encoding="utf-8") as f:
        f.write("\n".join(md) + "\n")
    return base
