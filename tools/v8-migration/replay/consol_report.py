"""Rental Consolidation section of the POC report (compare.py --answers=consol, 27/11).

section()   the top of the report: the consolidated invoices against Master Accounting's, their lines, the
            contracts the investigation was about, the before/after list of every contract that differed
            before, and every other contract whose result changed
extra_md()  how it was done and checked, the tests on the copy, the open questions
add_sheets() the extra workbook sheets section() returns
"""
import collections

# The contracts the investigation was about (27/11), with what was found / done.
INVESTIGATED = [
    ("CSSI 00002136", "PPD MERSING：不是机器（客户 Excel serial = RENTAL），代表 26 台学校机器（CSSI 00002103–00002128）的月租。"
                      "Master Accounting 人手开一张 MR2610.0003 给 3000-A0150：26 行 × 240.78。"
                      "这次：26 台机器各加 RA_24 240.78（1/3/2025 起 24 个月），假合约停用，建 Rental Consolidation「PPD MERSING」，一行一台"),
    ("CSSI 00002135", "PPD SEGAMAT（ZONE C / ZONE D）：同样是假的 RENTAL CSSI，代表 34 台学校机器（CSSI 00002051–00002085 除 2053、2076，加 00003205）。"
                      "Master Accounting MR2610.0002 给 3000-A0113：ZONE D 19 台 + ZONE C 15 台，每台 131.0679。"
                      "哪台在哪个 zone 没有记录，所以合成一行 34 × 131.0679。假合约上的 240.78 是 Master Accounting 抄错的 Mersing 价钱"),
    ("CSSI 00003208", "不是合并：机器 2026 年 6 月换过，旧合约 130 / 36 个月（预付）到 9 月；Master Accounting 10 月人手把 rental 行改成 RA-60MTH「(1/60)」150，"
                      "像是续约新价。所有资料（Master Accounting meter、客户 Excel、Jean）都还是 130。没有改，要客户确认新合约"),
]

EXAMPLES = [
    ["新功能：几台机器的月租合成一张单", "CSSI 00002136",
     "PPD MERSING：Master Accounting MR2610.0003 给 3000-A0150，26 行「MONTHLY RENTAL (20/24) 学校名」× 240.78 = 6,260.28，SV-EB2B6。"
     "plug-in 原来只有假的 CSSI 00002136 一个 meter，收 1 × 240.78。现在 26 台机器各有 RA_24 240.78，Rental Consolidation「PPD MERSING」"
     "把 26 行 rental 合成一张单给 3000-A0150：26 行 × 240.78 = 6,260.28，SV-EB2B6，科目 5005，Ref PDPMDG.IP.400-6/2/2，日期 20/10/2026，"
     "一分不差；每台机器的 BK / CL 照样开给学校自己（24 个单独合约 + CSSI 3639）。"],
    ["新功能：一行合计", "CSSI 00002135",
     "PPD SEGAMAT：Master Accounting MR2610.0002 给 3000-A0113，ZONE D 19 × 131.0679 + ZONE C 15 × 131.0679 = 4,456.31。"
     "34 台机器各有 RA_36 131.0679，Rental Consolidation「PPD SEGAMAT (ZONE C & D)」一行合计：34 × 131.0679 = 4,456.31，金额一样，只是一行不是两行（zone 没有记录）。"],
]

SAME_ST = ("MATCH", "MATCH_EXCEPT_V8_EXTRA", "MATCH_AFTER_CN", "NOT_BILLED_BOTH", "SKIP_AUTO_RETIRED",
           "SKIP_NOT_STARTED", "SKIP_INACTIVE")


def q(cur, sql, *a):
    cur.execute(sql, *a)
    cols = [c[0] for c in cur.description]
    return [dict(zip(cols, r)) for r in cur.fetchall()]


def section(cur, book, prefix, doc_prefix, rows, before, h, hb, ver, ver_before, doc_now, doc_before,
            status_cn, money, D, CENT):
    now = {r["contract_no"]: r for r in rows}
    old = {r["contract_no"]: r for r in before}
    md, sheets = [], []
    md.append("## 新功能 Rental Consolidation：几台机器的月租合成一张单\n")
    md.append("有些客户的月租 Master Accounting 是人手合成一张单开给总部（PPD MERSING：26 间学校的机器，一张单给 3000-A0150），"
              "但每台机器的 BK / CL 张数还是开给学校自己。plug-in 原来一个合约只有一个客户，26 台的月租会变成 26 张单。"
              "新功能 Rental Consolidation 把几台机器（可以来自不同合约、不同客户）的 rental 行合成一张单，开给指定的客户；"
              "BK / CL 和最低收费照旧开在机器自己的合约上。rental 的规则（价钱、n/N、预付 / 后付、免租、waive、到期）还是跟机器自己的合约。\n")
    md.append("全部 %d 个合约，一样 / 原因清楚 / 还没解释：%s 是 %d / %d / %d，这次（%s + Rental Consolidation）是 **%d / %d / %d**。\n" % (
        h["contracts"], ver_before, hb["all_same"], hb["all_explained"], hb["all_open"], ver,
        h["all_same"], h["all_explained"], h["all_open"]))

    # ---- the investigated contracts
    md.append("| 合约 | 查到什么 / 这次做了什么 | Master Accounting | %s | 这次 | 结果 |" % ver_before)
    md.append("|---|---|---|---|---|---|")
    top_head = ["合约", "查到什么 / 这次做了什么", "Master Accounting", ver_before, "这次（快速算法）", "这次（发票文件）", ver_before + " 结果", "这次结果"]
    top_data = []
    for cno, what in INVESTIGATED:
        r, b = now.get(cno), old.get(cno)
        v8 = D(r["v8_amt"]) if r else None
        d_new = doc_now.get(cno, (None, None))[1]
        f_new = D(r["pi_amt"]) if r else None
        f_old = D(b["pi_amt"]) if b else None
        new_txt = money(d_new if d_new is not None else f_new) + ("" if d_new is not None else "（快速算法）")
        md.append("| %s | %s | %s | %s | %s | %s |" % (cno, what, money(v8), money(f_old), new_txt, status_cn(r)))
        top_data.append([cno, what, float(v8) if v8 is not None else None, float(f_old) if f_old is not None else None,
                         float(f_new) if f_new is not None else None, float(d_new) if d_new is not None else None,
                         status_cn(b), status_cn(r)])
    md.append("")

    # ---- the consolidated invoices, line by line, against Master Accounting's
    invs = q(cur, f"SELECT ContractKey, ContractNo, job, DebtorCode, RefDocNo, DocDate, Lines, Total, Consol, Description "
                  f"FROM dbo.{prefix}inv WHERE ISNULL(Consol,'') <> '' ORDER BY ContractNo")
    has_doc = cur.execute("SELECT OBJECT_ID(?)", "dbo." + doc_prefix + "inv").fetchone()[0] is not None
    line_rows = []
    md.append("### 合并的发票（快速算法%s）\n" % ("；括号里是 AutoCount 真的发票文件" if has_doc else ""))
    md.append("| 合并 | 客户 | Ref | 日期 | 行数 | 合计 | item / 税码 / 科目 | Master Accounting | 一样吗 |")
    md.append("|---|---|---|---|---|---|---|---|---|")
    for iv in invs:
        lines = q(cur, f"SELECT seq, ItemCode, Description, Qty, UnitPrice, SubTotal, TaxCode, AccNo FROM dbo.{prefix}line "
                       f"WHERE ContractKey = ? AND job = ? ORDER BY seq", iv["ContractKey"], iv["job"])
        dl = []
        if has_doc:
            dl = q(cur, f"SELECT l.seq, l.ItemCode, l.Description, l.Qty, l.UnitPrice, l.SubTotal, l.TaxCode, l.AccNo FROM dbo.{doc_prefix}line l "
                        f"JOIN dbo.{doc_prefix}inv v ON v.ContractKey = l.ContractKey AND v.job = l.job "
                        f"WHERE v.Consol = ? ORDER BY l.seq", iv["Consol"])
        v8 = q(cur, "SELECT inv_no, pos, stock, descr, qty, unitprice, amount, tax, acc FROM dbo.cmp_v8_line "
                    "WHERE contract_no = ? AND ISNULL(amount,0) <> 0 ORDER BY inv_no, pos", iv["Consol"])
        v8_inv = sorted({x["inv_no"] for x in v8})
        v8_tot = sum(D(x["amount"]) for x in v8)
        kinds = sorted({"%s / %s / %s" % (x["ItemCode"], x["TaxCode"] or "(none)", x["AccNo"]) for x in lines})
        v8_kinds = sorted({"%s / %s / %s" % (x["stock"], x["tax"], x["acc"]) for x in v8})
        same = abs(D(iv["Total"]) - v8_tot) < CENT and len(set(x["TaxCode"] for x in lines)) == 1 and \
            {x["tax"] for x in v8} == {x["TaxCode"] for x in lines}
        doc_tot = sum(D(x["SubTotal"]) for x in dl) if dl else None
        md.append("| %s %s | %s | %s | %s | %d%s | %s%s | %s | %s：%d 行，%s，%s | %s |" % (
            iv["Consol"], iv["Description"], iv["DebtorCode"], iv["RefDocNo"], str(iv["DocDate"])[:10],
            len(lines), "（%d）" % len(dl) if dl else "", money(D(iv["Total"])),
            "（%s）" % money(doc_tot) if doc_tot is not None else "", "；".join(kinds),
            "、".join(v8_inv), len(v8), money(v8_tot), "；".join(v8_kinds),
            "金额、税码一样" if same else "不一样"))
        for i in range(max(len(lines), len(v8))):
            p = lines[i] if i < len(lines) else {}
            m = v8[i] if i < len(v8) else {}
            d = dl[i] if i < len(dl) else {}
            line_rows.append([iv["Consol"], i + 1,
                              p.get("ItemCode"), p.get("Description"), float(p["Qty"]) if p else None,
                              float(p["UnitPrice"]) if p else None, float(p["SubTotal"]) if p else None, p.get("TaxCode"), p.get("AccNo"),
                              float(d["SubTotal"]) if d else None, d.get("TaxCode") if d else None,
                              m.get("inv_no"), m.get("stock"), m.get("descr"), float(m["qty"]) if m else None,
                              float(m["unitprice"]) if m else None, float(m["amount"]) if m else None, m.get("tax"), m.get("acc")])
    md.append("")
    md.append("每台机器一行（PPD MERSING）的说明照 Master Accounting MR2610.0003 自己的写法：「MONTHLY RENTAL (n/24) 学校名」，"
              "学校名存在 Rental Consolidation 每台机器的「Line text」。n 印成 21，Master Accounting 是 20："
              "这是已知的 n/N +1 问题（rental 行没有读数日期时用今天的月份，ScpInvoiceLayout.RentalMonthNo），这次不修，只记下来。\n")
    sheets.append(("合并发票明细", ["合并", "#", "plug-in item", "plug-in 说明", "数量", "单价", "金额", "税码", "科目",
                                  "发票文件 金额", "发票文件 税码", "Master Accounting 单", "MA item", "MA 说明", "MA 数量", "MA 单价", "MA 金额", "MA 税码", "MA 科目"],
                   line_rows, [14, 4, 8, 52, 7, 10, 11, 9, 7, 11, 9, 13, 11, 52, 7, 10, 11, 9, 7]))

    # ---- the member contracts: their own (copies) result must not move
    members = q(cur, f"SELECT rc.ConsolCode, c.ContractNo, COUNT(*) AS machines FROM {book}.dbo.zSCP2_RentalConsolItem ci "
                     f"JOIN {book}.dbo.zSCP2_RentalConsol rc ON rc.ConsolKey = ci.ConsolKey "
                     f"JOIN {book}.dbo.zSCP2_Item i ON i.ItemKey = ci.ItemKey JOIN {book}.dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey "
                     f"GROUP BY rc.ConsolCode, c.ContractNo ORDER BY rc.ConsolCode, c.ContractNo")
    mem_rows, mem_changed = [], 0
    for m in members:
        r, b = now.get(m["ContractNo"]), old.get(m["ContractNo"])
        changed = (r is None) != (b is None) or (r and b and (abs(D(r["pi_amt"]) - D(b["pi_amt"])) >= CENT or r["status"] != b["status"]))
        mem_changed += 1 if changed else 0
        mem_rows.append([m["ConsolCode"], m["ContractNo"], m["machines"], status_cn(b), float(D(b["pi_amt"])) if b else None,
                         status_cn(r), float(D(r["pi_amt"])) if r else None, "变了" if changed else "一样"])
    md.append("合并里的机器所在的合约（%d 个）自己的结果（BK / CL）：%s。\n" % (
        len(members), "全部和 %s 一样" % ver_before if mem_changed == 0 else "%d 个变了，要查" % mem_changed))
    sheets.append(("合并的机器所在合约", ["合并", "合约", "机器", ver_before + " 结果", ver_before + " 金额", "这次结果", "这次金额", "前后"],
                   mem_rows, [16, 16, 8, 30, 12, 30, 12, 8]))

    # ---- every contract that differed before: before / after
    md.append("### %s 不一样的 %d 个合约：前后对照\n" % (ver_before, sum(1 for b in before if b["status"] not in SAME_ST)))
    md.append("| 合约 | %s 原因 | %s 金额 | Master Accounting | 这次金额 | 这次结果 | 前后 |" % (ver_before, ver_before))
    md.append("|---|---|---|---|---|---|---|")
    ba_rows = []
    for b in sorted((x for x in before if x["status"] not in SAME_ST), key=lambda x: x["contract_no"]):
        r = now.get(b["contract_no"])
        moved = r is None or abs(D(r["pi_amt"]) - D(b["pi_amt"])) >= CENT or r["status"] != b["status"] or r["cause"] != b["cause"]
        what = "-" if r is None else ("一样" if not moved else (
            "对上了" if r["status"] in SAME_ST else ("原因改了" if abs(D(r["pi_amt"]) - D(b["pi_amt"])) < CENT else "金额变了")))
        md.append("| %s | %s | %s | %s | %s | %s | %s |" % (b["contract_no"], b["cause"], money(D(b["pi_amt"])), money(D(b["v8_amt"])),
                                                         money(D(r["pi_amt"])) if r else "-", status_cn(r), what))
        ba_rows.append([b["contract_no"], b["cause"], float(D(b["pi_amt"])), float(D(b["v8_amt"])),
                        float(D(r["pi_amt"])) if r else None, r["status"] if r else None, r["cause"] if r else None, status_cn(r), what])
    md.append("")
    sheets.append(("34个合约前后", ["合约", ver_before + " 原因", ver_before + " 金额", "Master Accounting", "这次金额", "这次状态", "这次原因",
                                  "这次结果", "前后"], ba_rows, [16, 24, 12, 14, 12, 22, 24, 40, 10]))

    # ---- anything else that moved
    others = []
    for cno, r in sorted(now.items()):
        b = old.get(cno)
        if b is None or abs(D(r["pi_amt"]) - D(b["pi_amt"])) >= CENT or r["status"] != b["status"] or r["cause"] != b["cause"]:
            if b is not None and b["status"] not in SAME_ST:
                continue   # listed above
            others.append((cno, b, r))
    for cno, b in sorted(old.items()):
        if cno not in now:
            others.append((cno, b, None))
    md.append("其他合约（%s 时一样的 %d 个）：" % (ver_before, hb["all_same"]) + (
        "金额、状态都和 %s 一样。\n" % ver_before if not others else "有 %d 个变了：\n" % len(others)))
    if others:
        md.append("| 合约 | %s | 这次 |\n|---|---|---|" % ver_before)
        for cno, b, r in others:
            md.append("| %s | %s %s | %s %s |" % (cno, money(D(b["pi_amt"])) if b else "-", status_cn(b),
                                                money(D(r["pi_amt"])) if r else "-", status_cn(r)))
        md.append("")
    return md, (top_head, top_data, "Rental Consolidation"), sheets


def add_sheets(wb, sheets, at):
    from openpyxl.styles import Alignment, Font, PatternFill
    from openpyxl.utils import get_column_letter
    head_fill = PatternFill("solid", fgColor="DDEBF7")
    for i, (title, header, data, widths) in enumerate(sheets):
        ws = wb.create_sheet(title, at + i)
        ws.append(header)
        for c in ws[1]:
            c.font = Font(bold=True)
            c.fill = head_fill
            c.alignment = Alignment(wrap_text=True, vertical="top")
        for r in data:
            ws.append(r)
        for j, w in enumerate(widths, 1):
            ws.column_dimensions[get_column_letter(j)].width = w
        ws.freeze_panes = "A2"


# Filled in from the test run on the copy (consoltest.exe, scratchpad rc\test), 27/11.
TESTS = """## 在复本上真的开单、删单（AED_ATPNEW_REPLAYRC，consoltest.exe）

用 Meter Invoice Run 自己的读法（ScpInvoiceRun.LoadRows / BuildItems，2026 年 10 月 20 号）：

1. 列表上 PPD MERSING 是**一张单**：CSSI 00002136，客户 3000-A0150，26 台机器、25 个合约，6,260.28，日期 20/10/2026；
   26 行 rental 的「Consolidation」栏都是 PPD MERSING。PPD SEGAMAT 也是一张：34 台、34 个合约，4,456.31。
2. 只选 23 台去开单 → 问「PPD MERSING has 3 more machines not selected … Include them?」；答 Yes 后 26 台都选上。
3. 真的开单、存档：**MR2610.1668**（最后一次测试；第一次是 MR2610.1667，一样也删掉了），3000-A0150，Ref PDPMDG.IP.400-6/2/2，说明「Rental- [PPD MERSING]」，
   26 行 RA_24 × 240.78 = **6,260.28**，税码全部 SV-EB2B6、科目 5005、税 0；每行下面一行「Model / S/N」。
   - meter 盖章 26 个（每台机器的 rental meter 各一个），meter trans 26，读数记录 26。
   - 合约快照（zSCP2_ContractSnapshot）25 行：一张单里 25 个合约，各一行。
   - Billing History：CSSI 00002104 和 CSSI 3639 都看到 MR2610.1668，Billed To 3000-A0150，Consolidation「PPD MERSING」。
   - 电邮（Bulk Email Invoice）用发票自己的客户（IV.DebtorCode = 3000-A0150）；CN（MeterCN_Form）也用发票的客户。
4. 开单后列表：Invoiced · MR2610.1668。
5. **删单**（ScpInvoiceDelete，和 Meter Invoice Run 的 Delete 一样）：发票删掉，26 个盖章、26 个 meter trans 清掉，
   **26 台机器又是 Ready**。
6. 机器停用 / 过期：
   - 一台机器停用（CSSI 00002128）：单只有 **25 行 6,019.50**，没有出错，也不会问「还有机器没选」。
   - 一个合约过期（CSSI 00002127 到期 30/09/2026，plug-in 自动停用）：一样 25 行 6,019.50。
   - 机器自己到期、合约还在（CSSI 00002126）：这本账的设定「Include expired items」= 是，所以还是 26 行（和其他机器一样，看设定）。
7. 存档时的检查（Validate，测试用，不存）：代码重复、没有名称、客户不存在、同一台机器两次、机器已经在别的合并、机器没有 rental meter、一行合计但部门 / project 不一样 —— 每一个都挡下来，说明清楚。
8. 合并里一台机器临时加一个「看张数的 waive」（测试 meter，测完删掉）：编辑画面不让存（「its rental waive depends on its copies」），只开合并单（没有那台的张数）时整轮不开，说是 CSSI 00002104 —— 不会开错。
9. 测完把资料改回去；删单后留下的 26 个 10 月暂存记录（rental meter，没有发票）也清掉。复本回到重算时的样子（再算一次，27 行完全一样）。

注意：删单后如果留着那些暂存记录，再开的单 n/N 印 (20/24)（用暂存日期），没有就印 (21/24)（用今天）。这就是已知的 n/N 问题，这次不修。
"""


def extra_md(fvd, ver, book, money):
    if fvd:
        diffs = "；".join("%s 发票文件 %s / 快速 %s" % (c, money(a), money(b)) for c, a, b in fvd["diffs"])
        check = ("用 `ScpInvoiceBuilder.BuildInvoice` 建真的 AutoCount 发票文件（不存档）的 %d 个合约（%d 张单），和快速算法比："
                 "发票张数 %d / %d 一样，合约总额 %d / %d 一样，发票行（item、金额、税码、科目）%d / %d 一样。%s\n"
                 % (fvd["contracts"], fvd["invoices"], fvd["same_inv"], fvd["contracts"], fvd["same_total"], fvd["contracts"],
                    fvd["same_lines"], fvd["lines"], ("不同的：" + diffs + "。") if diffs else "完全一样。"))
    else:
        check = "这一轮没有跑真的发票文件。\n"
    return """
## 两种算法互相核对（快速算法 vs AutoCount 真的发票文件，复本 %s）

%s
## 怎么做的

1. 新表 `zSCP2_RentalConsol`（合并：代码、名称、开单客户、Ref、开单日、一台一行 / 一行合计、Active、备注）和
   `zSCP2_RentalConsolItem`（哪几台机器、次序、每台的说明；一台机器只能在一个合并里），plug-in 装上时自动建。
2. 新画面 Service & Contract > Rental Consolidation（列表 + 编辑）：选合约、勾机器加进去，机器可以来自不同合约、不同客户。
   存的时候检查：客户存在、一台机器只在一个合并、机器要有 rental meter。另外不收：租金要看张数的机器（waive by target、
   waive-target / committed-minimum 规则）、group machine、有整组 / 整合约 waive 的合约、Inter-Billing 的合约；一行合计时各合约的部门 / project 要一样。
   权限 RENTAL CONSOLIDATION SHOW / EDIT（没有 EDIT 只能看）。
3. 开单（`ScpInvoiceJobs.Build`）最后一步 `ScpRentalConsol.Consolidate`：所有规则算完以后，才把合并里机器的 rental 行（和退租金的 waive 行）
   搬到合并的那张单：客户 = 合并的客户，Ref = 合并的 Ref No（空就用代码），说明「Rental- [名称]」，日期 = 合并的开单日（空就用第一台机器自己的 rental 日期）。
   BK / CL 和最低收费留在机器自己的合约单。空掉的单不开。
   保险：合并里有机器的租金要看张数、这一轮却没有它的张数 → 不开，说是哪几台；名单读进来以后合并被停用 / 删掉 → 不开，要 Refresh；
   读不到合并的资料（不是没有表）→ 不开，不会默默把租金开给学校。
4. 发票行：一台一行时不理会合约自己的 rental 合并组（CSSI 3639 两台本来会合成一行），每行「MONTHLY RENTAL (n/N) + 说明」；一行合计时 N UNIT × 单价。
5. Meter Invoice Run：rental 行多一栏「Consolidation」；合并的单在列表上是一张（代码、客户、名称、几台几个合约），预览 / 进度也叫这个名字；
   只选了一部分机器去开单时会问「PPD MERSING has N more machines not selected — include them?」。Billing History 多「Billed To」和「Consolidation」两栏。
6. 迁移：`phase3\\05_rental_consolidation.sql`（`-v BOOK`，检查 DB_NAME()、表、税码，可以重复跑）。每次 phase 3 重新 load 以后要再跑；
   **AED_ATPNEW 还没有跑**，这次只在复本 %s 跑。
7. 检查过、不用改：每行的部门 / project 照那一行自己的合约；税码照发票的客户（ScpLineTax）；盖章是每个 meter 一个，删单会放回每台机器；
   合约快照一张单几个合约就几行；电邮和 CN 都用发票的客户。
8. 顺手修（原来就有）：Meter Invoice Run 右下的说明总是被「Everything this invoice needs is here」盖掉。
9. 写完后照规定请另一个 agent 检查商业逻辑：2 个重要、4 个中等问题都改了（见 NOTES.md 27/11）。tests 文件夹里的旧测试是给别的测试账本写的，这次没有跑；
   全部 1139 个合约的重算就是这次的回归测试。

## 怎么对答案（合并的单）

replay.exe 把合并里的合约放在一起开（一次 Build，像 Meter Invoice Run 开一天的单），合并的单记在合约号 = 合并代码下面
（CSSI 00002136 / CSSI 00002135，就是 Master Accounting 人手单 Remark1 写的假 CSSI）。cmp.sql 用合并代替同号的假合约：
Master Accounting 的 MR2610.0003 / 0002 和 plug-in 的合并单在同一个代码下比；机器自己的合约两边都只剩 BK / CL。其他合约照旧一个一个开，和 1.5.0.17 一样。
结果写在 ATP_MIG 的新表 `rprc_*`（快速）/ `rprcd_*`（发票文件）；1.5.0.17 的 `rpf_*` / `rp_*` 没有动。

%s
## 还要问的

1. **Master Accounting 已经开好以后几个月的租金单**：MR2611.0002 / 0003、MR2612.0002 / 0003（各 4,456.31 / 6,260.28）已经在 AED_ATPNEW 里，
   Master Accounting 也已经建到 2027 年 2 月（Mersing 24/24）和 2028 年 1 月（Segamat 36/36）。上线后 plug-in 也开的话会重复收。要决定从哪个月起由 plug-in 开、已经开好的怎么处理。
2. **PPD SEGAMAT 的 zone**：Master Accounting 分 ZONE D 19 台 + ZONE C 15 台两行，哪台在哪个 zone 没有记录。现在合成一行 34 × 131.0679（金额一样）。
   要两行的话：客户给每台的 zone，再分成两个合并（会变成两张单），或以后加「按组分行」。
3. **单价 131.0679**：每台的租金只在 Master Accounting 发票上（34 台合 4,456.31），Master Accounting / Excel / Jean 每台都是 0。请 Jean 确认。
4. **开单日**：两个合并都设 20 号（Master Accounting 的单都是 20 号），机器自己的合约是 1 号（迁移时的默认）。请确认。
5. **CSSI 00003208**：10 月 Master Accounting 收 150（RA-60MTH 1/60），plug-in 130。要客户给新合约（150、开始日、60 个月），再改 meter。
6. **说明里的 n/N**：plug-in 印 (21/24)，Master Accounting (20/24)：已知的 +1 问题，这次不修。
7. 资料小问题（没改）：CSSI 00002115 BK 单价是 100（Excel 0.0271）、CSSI 00002112 CL 单价 0（Excel 0.339）；MR2610.0003 的「SJKC JAMALUANG」照抄（学校叫 JEMALUANG）。

## 之前的（1.5.0.17）

迁移 mapping 的修正和客户回复（÷ 8、waive、整笔 rental）见 `POC对答案-2026-10-20261126-v17.md`，这次没有改。
""" % (book, check, book, TESTS)
