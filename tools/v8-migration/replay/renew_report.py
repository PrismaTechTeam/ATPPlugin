"""Renew section of the POC report (compare.py --answers=renew, 27/11).

section()    the top of the report: CSSI 00003208 renewed with the plug-in's new Renew and billed again, its lines against
             Master Accounting's MR2610.1033, the other contracts asked about (3938 / 3761 / 00001817 / 3712) and whether
             Renew is their answer, every contract whose result changed against the Rental Consolidation run, and how
             many accrual rental lines still print the known n/N +1
extra_md()   how it was done and tested, the open questions
add_sheets() = consol_report.add_sheets
"""
import re

from consol_report import add_sheets  # noqa: F401  (compare.py calls renew_report.add_sheets)

RENEWED = "CSSI 00003208"

# The contracts the request asked about, with what the October invoice / the setup / the Excel say (checked 27/11).
INVESTIGATED = [
    (RENEWED, "续约（这次做了）",
     "所有资料（Master Accounting 设定、客户 Excel CUSTOMER DETAIL 第 1974 行、Jean 的表）都还是 RA-36 × 130，1/10/2023–30/9/2026，预付。"
     "机器 19/6/2026 换过（原 CSSI 00001292），7 月 35/36、8 月 36/36、9 月「MONTHLY RENTAL」130。"
     "10 月 MR2610.1033 人手改成 RA-60MTH「MONTHLY RENTAL (1/60)」150.00 SV-6。"
     "这次用新的 Renew 在复本上续约：RA_36 → RA_60、150、60 个月、1/11/2026 起（预付，10 月的单付 11 月 = 第 1 个月）、到期 31/10/2031。"
     "**条款是暂定的，要 Jean 确认**"),
    ("CSSI 3938", "不是 Renew 的问题",
     "原因 RENEWED_LATER。没有 rental，只有 BK 0.025 / CL 0.35。Master Accounting 已经把机器 CSSI 00003332 的日期改成新合约 1/12/2026–30/11/2031，"
     "但 10 月照样用同样的单价收（MR2610.1045：BK 41,758 × 0.025 = 1,043.95、CL 1 × 0.35）。客户 Excel：00003332 从 1/1/2025 开始；"
     "00003556 是新机器，1/12/2026 开始。plug-in 合约从 1/12/2026 开始，所以 10、11 月不开。"
     "Renew 只改 rental 和到期日，这里单价没变、也没有 rental，所以不用 Renew；要改的是迁移的开始日（合约 / 00003332 用 1/1/2025，00003556 自己 1/12/2026）→ 问 Jean"),
    ("CSSI 3761", "不是 Renew 的问题",
     "原因 TERMS_CHANGED。合约 1/10/2026 才开始（10 月预付 2/60），不是续约。机器 CSSI 00003379 有两个 meter：RA-60 MONTH 200 和 RA-MONTH(W) 80。"
     "10 月 MR2610.1620：200.00 和「MONTHLY RENTAL WAIVE (2/60)」−80.00，净 120 = 客户 Excel 的 120。"
     "迁移把 (W) 当成 +80 的 rental（W_RENT_WITH_RULE，看不出条件），所以 plug-in 收 280。要改的是 mapping：一个 rental 120，或 200 + 退 80 的 waive → 问 Jean"),
    ("CSSI 00001817", "不是 Renew 的问题",
     "原因 TERMS_CHANGED。合约 1/11/2024–31/10/2029、RA_60 × 30，预付，10 月是 25/60，还没到期。另外有 RA-MONTH(W)-24M（前 24 个月免租，Excel waive 24 个月 × 30）。"
     "10 月 MR2610.0293：30.00 和「MONTHLY RENTAL WAIVE (25/24)」−30.00，净 0：24 个月已经过了，Master Accounting 还在免。"
     "迁移把 (W) 当成 +30 的 rental，plug-in 收 60。要改的是 mapping（waive 前 24 个月）；第 25 个月还免不免 → 问 Jean"),
    ("CSSI 3712", "不是 Renew 的问题",
     "原因 TERMS_CHANGED。17 台机器，1/9/2026 开始（10 月 2/36），rental 每台都对。差的是 CL：10 月发票 CL 没有扣 3% rebate（MR2610.1192 CL 94 张，BK 有扣 3%），"
     "现在 Master Accounting 设定和客户 Excel 的 CL 都是 3%，plug-in 照 3% 收（92 张），17 台少 58.25。是张数的条款，不是 rental，Renew 管不到 → 问 Jean 10 月以后 CL 是不是 3%"),
]

EXAMPLES = [
    ["新功能：同一个合约续约", RENEWED,
     "Master Accounting MR2610.1033（28/10/2026）：BK 671 × 0.03 = 20.13、CL 231 × 0.40 = 92.40、RA-60MTH「MONTHLY RENTAL (1/60)」150.00 SV-6，合计 262.53。"
     "续约前 plug-in 收 RA_36「MONTHLY RENTAL (36/36) NOV 2026」130（少 20）。在复本上用 Renew（ScpContractRenewal，和合约画面的 Renew... 同一个 class）续约："
     "同一个 rental meter 改成 RA_60、150、60 个月、1/11/2026 起，合约到期 31/10/2031；旧条款记在 zSCP2_ContractRenewal 和合约的修改记录。"
     "重算：RA_60「MONTHLY RENTAL (1/60) NOV 2026」150.00 SV-6 科目 5005、BK 20.13、CL 92.40，合计 262.53，一分不差（快速算法、AutoCount 发票文件、真的存档的单都一样）。"],
]

SAME_ST = ("MATCH", "MATCH_EXCEPT_V8_EXTRA", "MATCH_AFTER_CN", "NOT_BILLED_BOTH", "SKIP_AUTO_RETIRED",
           "SKIP_NOT_STARTED", "SKIP_INACTIVE")


def q(cur, sql, *a):
    cur.execute(sql, *a)
    cols = [c[0] for c in cur.description]
    return [dict(zip(cols, r)) for r in cur.fetchall()]


def nn_plus_one(cur, book, prefix):
    """Every rental line this run PRINTS, against the month it should name for October 2026, by the contract's rental
    basis: how many still carry the known +1 (ScpInvoiceLayout.RentalMonthNo falls back to TODAY for an accrual rental
    row with no staged date; the counter on the printed line comes from it, while the run's own meter name -- what
    compare.py's n/N check reads -- is worked out from the billing month and is right).
    Accrual: month n = months from the meter's start to Oct 2026 + 1; in advance: the row's RentalToN. Both capped at N."""
    meters = {}
    for r in q(cur, f"""SELECT m.ContractKey, m.job, im.RentalStartDate, im.RentalMonths, ISNULL(con.RentalBasis,'A') AS basis, m.RentalToN
                        FROM dbo.{prefix}meter m JOIN {book}.dbo.zSCP2_ItemMeter im ON im.ItemMeterKey = m.ItemMeterKey
                        JOIN {book}.dbo.zSCP2_Item i ON i.ItemKey = im.ItemKey JOIN {book}.dbo.zSCP2_Contract con ON con.ContractKey = i.ContractKey
                        WHERE m.Billable = 'Y' AND m.ACItemCode LIKE 'RA[_]%' AND im.RentalStartDate IS NOT NULL AND im.RentalMonths > 0"""):
        st, N = r["RentalStartDate"], r["RentalMonths"]
        n = (r["RentalToN"] or 0) if r["basis"] == "P" else (2026 - st.year) * 12 + (10 - st.month) + 1
        meters.setdefault((r["ContractKey"], r["job"]), []).append((max(1, min(n, N)), N, r["basis"]))
    out = {"A": {"lines": 0, "same": 0, "plus1": 0, "other": 0, "contracts": set()},
           "P": {"lines": 0, "same": 0, "plus1": 0, "other": 0, "contracts": set()}}
    for r in q(cur, f"""SELECT l.ContractKey, l.job, l.Description, i.ContractNo FROM dbo.{prefix}line l
                        JOIN dbo.{prefix}inv i ON i.ContractKey = l.ContractKey AND i.job = l.job WHERE l.ItemCode LIKE 'RA[_]%'"""):
        mo = re.search(r"\((\d+)(?:-(\d+))?\s*/\s*(\d+)\)", r["Description"] or "")
        ms = meters.get((r["ContractKey"], r["job"]), [])
        if not mo or not ms:
            continue
        n, N = int(mo.group(2) or mo.group(1)), int(mo.group(3))
        cand = [x for x in ms if x[1] == N] or ms
        b = out["P" if any(x[2] == "P" for x in cand) else "A"]
        b["lines"] += 1
        if n in {x[0] for x in cand}:
            b["same"] += 1
        elif n in {x[0] + 1 for x in cand}:
            b["plus1"] += 1
            b["contracts"].add(r["ContractNo"])
        else:
            b["other"] += 1
    return out


def section(cur, book, prefix, doc_prefix, rows, before, h, hb, ver, ver_before, doc_now, doc_before,
            status_cn, money, D, CENT):
    now = {r["contract_no"]: r for r in rows}
    old = {r["contract_no"]: r for r in before}
    md, sheets = [], []
    md.append("## 新功能 Renew：同一个合约续约（旧条款留底）\n")
    md.append("plug-in 本来可以换机器，但不能让同一个合约续约。新功能：合约过期、或机器的 rental 已经收满 N 个月时，合约画面出现「Renew...」。"
              "续约时每个 rental meter 填新的 meter type / 价钱 / 期数 N / 开始日，合约的新到期日（默认 = 开始日 + N 个月 − 1 天，可以改）、新 Ref No（可以不填）和备注；"
              "画面用开单的同一套程序预览下一张单会印什么（照合约的预付 / 后付）。"
              "已经开过单的月份不能再算进新合约（预付的单已经付了下个月）。"
              "rental meter 是原地改（同一个 ItemMeterKey），所以以前的单、读数、盖章都还连着；旧条款记在新表 zSCP2_ContractRenewal 和合约的修改记录（Change History）。"
              "BK / CL 单价不在续约画面，照常在合约上改。比较好的做法还是开新合约，这个只是给少数情况用。\n")
    md.append("全部 %d 个合约，一样 / 原因清楚 / 还没解释：Rental Consolidation 那一轮（%s）是 %d / %d / %d，这次（续约 CSSI 00003208 以后）是 **%d / %d / %d**。\n" % (
        h["contracts"], ver_before, hb["all_same"], hb["all_explained"], hb["all_open"],
        h["all_same"], h["all_explained"], h["all_open"]))

    # ---- the contracts asked about
    md.append("| 合约 | Renew？ | 证据（10 月发票 / 设定 / Excel）和结论 | Master Accounting | 续约前 | 这次 | 结果 |")
    md.append("|---|---|---|---|---|---|---|")
    top_head = ["合约", "证据和结论", "Master Accounting", "续约前（Rental Consolidation 那一轮）", "这次（快速算法）", "这次（发票文件）",
                "续约前结果", "这次结果"]
    top_data = []
    for cno, verdict, what in INVESTIGATED:
        r, b = now.get(cno), old.get(cno)
        v8 = D(r["v8_amt"]) if r else None
        d_new = doc_now.get(cno, (None, None))[1]
        f_new = D(r["pi_amt"]) if r else None
        f_old = D(b["pi_amt"]) if b else None
        new_txt = money(d_new if d_new is not None else f_new) + ("" if d_new is not None else "（快速算法）")
        md.append("| %s | %s | %s | %s | %s | %s | %s |" % (cno, verdict, what, money(v8), money(f_old), new_txt, status_cn(r)))
        top_data.append([cno, verdict + "：" + what.replace("**", ""), float(v8) if v8 is not None else None,
                         float(f_old) if f_old is not None else None, float(f_new) if f_new is not None else None,
                         float(d_new) if d_new is not None else None, status_cn(b), status_cn(r)])
    md.append("")

    # ---- 00003208 line by line
    md.append("### CSSI 00003208 的 10 月单：一行一行对\n")
    ck = q(cur, f"SELECT ContractKey FROM {book}.dbo.zSCP2_Contract WHERE ContractNo = ?", RENEWED)[0]["ContractKey"]
    fast = q(cur, f"SELECT seq, ItemCode, Description, Qty, UnitPrice, SubTotal, ISNULL(TaxCode,'') AS TaxCode, AccNo FROM dbo.{prefix}line "
                  f"WHERE ContractKey = ? ORDER BY job, seq", ck)
    doc = q(cur, f"SELECT seq, ItemCode, Description, Qty, UnitPrice, SubTotal, ISNULL(TaxCode,'') AS TaxCode, Tax, AccNo FROM dbo.{doc_prefix}line "
                 f"WHERE ContractKey = ? ORDER BY job, seq", ck) if cur.execute("SELECT OBJECT_ID(?)", "dbo." + doc_prefix + "line").fetchone()[0] else []
    before_lines = q(cur, "SELECT seq, ItemCode, Description, Qty, UnitPrice, SubTotal, ISNULL(TaxCode,'') AS TaxCode FROM dbo.rprc_line "
                          "WHERE ContractKey = ? ORDER BY job, seq", ck)
    v8 = q(cur, "SELECT inv_no, pos, stock, descr, qty, unitprice, amount, tax, acc FROM dbo.cmp_v8_line "
                "WHERE contract_no = ? AND ISNULL(amount,0) <> 0 ORDER BY inv_no, pos", RENEWED)
    md.append("| | Master Accounting MR2610.1033 | 续约前 plug-in | 这次 plug-in（快速算法） | 这次 AutoCount 发票文件 |")
    md.append("|---|---|---|---|---|")

    def key(item):
        s = (item or "").upper()
        return "RENT" if s.startswith("RA") else ("BK" if "BK" in s else ("CL" if ("CL" in s or "COLOR" in s) else s))

    def fmt(x, desc="Description", qty="Qty", up="UnitPrice", amt="SubTotal", tax="TaxCode", item="ItemCode"):
        if not x:
            return "-"
        return "%s「%s」%s × %s = %s%s" % (x.get(item), x.get(desc), "{:,.0f}".format(float(x[qty])) if x.get(qty) is not None else "",
                                          "{:,.4f}".format(float(x[up])).rstrip("0").rstrip(".") if x.get(up) is not None else "",
                                          money(D(x[amt])), (" " + x[tax]) if x.get(tax) not in (None, "", "None") else "")

    line_rows = []
    for k, label in (("RENT", "月租"), ("BK", "BK"), ("CL", "CL")):
        m = next((x for x in v8 if key(x["stock"]) == k), None)
        b = next((x for x in before_lines if key(x["ItemCode"]) == k), None)
        f = next((x for x in fast if key(x["ItemCode"]) == k), None)
        d = next((x for x in doc if key(x["ItemCode"]) == k), None)
        md.append("| %s | %s | %s | %s | %s |" % (label, fmt(m, "descr", "qty", "unitprice", "amount", "tax", "stock"), fmt(b), fmt(f), fmt(d)))
        line_rows.append([label, m and m["stock"], m and m["descr"], m and float(m["amount"]), m and m["tax"],
                          b and b["ItemCode"], b and b["Description"], b and float(b["SubTotal"]),
                          f and f["ItemCode"], f and f["Description"], f and float(f["SubTotal"]), f and f["TaxCode"], f and f["AccNo"],
                          d and d["ItemCode"], d and d["Description"], d and float(d["SubTotal"]), d and d["TaxCode"], d and d["AccNo"]])
    tot = lambda xs, a: sum(D(x[a]) for x in xs)  # noqa: E731
    md.append("| **合计** | **%s** | %s | **%s** | **%s** |\n" % (money(tot(v8, "amount")), money(tot(before_lines, "SubTotal")),
                                                              money(tot(fast, "SubTotal")), money(tot(doc, "SubTotal")) if doc else "-"))
    md.append("Master Accounting 印「MONTHLY RENTAL (1/60)」，plug-in 印「MONTHLY RENTAL (1/60) NOV 2026」：预付的合约 plug-in 一直会写这张单付的是哪个月（ATP-10），n/N 一样是 1/60。\n")
    sheets.append(("续约合约明细", ["行", "MA item", "MA 说明", "MA 金额", "MA 税码", "续约前 item", "续约前说明", "续约前金额",
                                 "这次 item", "这次说明", "这次金额", "这次税码", "这次科目", "发票文件 item", "发票文件说明", "发票文件金额", "发票文件税码", "发票文件科目"],
                   line_rows, [6, 11, 30, 10, 9, 9, 36, 10, 9, 36, 10, 9, 7, 9, 36, 10, 9, 7]))

    # ---- what the renewal kept
    ren = q(cur, f"SELECT RenewedAt, RenewedBy, ServiceItemNo, OldMeterTypeCode, NewMeterTypeCode, OldChargesRate, NewChargesRate, "
                 f"OldRentalMonths, NewRentalMonths, OldRentalStart, NewRentalStart, RentalBasis, OldContractExpiry, NewContractExpiry, "
                 f"OldItemExpiry, NewItemExpiry, Remark FROM {book}.dbo.zSCP2_ContractRenewal WHERE ContractKey = ? ORDER BY RenewalKey", ck)
    for x in ren:
        md.append("留底（zSCP2_ContractRenewal）：%s，%s → %s，%s → %s，N %s → %s，开始 %s → %s，合约到期 %s → %s，机器到期 %s → %s，%s，备注「%s」。\n" % (
            x["ServiceItemNo"], x["OldMeterTypeCode"], x["NewMeterTypeCode"], money(D(x["OldChargesRate"])), money(D(x["NewChargesRate"])),
            x["OldRentalMonths"], x["NewRentalMonths"], str(x["OldRentalStart"])[:10], str(x["NewRentalStart"])[:10],
            str(x["OldContractExpiry"])[:10], str(x["NewContractExpiry"])[:10], str(x["OldItemExpiry"])[:10], str(x["NewItemExpiry"])[:10],
            "预付" if x["RentalBasis"] == "P" else "后付", x["Remark"]))

    # ---- every contract whose result changed against the Rental Consolidation run
    changed = []
    for cno, r in sorted(now.items()):
        b = old.get(cno)
        if b is None or abs(D(r["pi_amt"]) - D(b["pi_amt"])) >= CENT or r["status"] != b["status"] or r["cause"] != b["cause"]:
            changed.append((cno, b, r))
    for cno, b in sorted(old.items()):
        if cno not in now:
            changed.append((cno, b, None))
    unexpected = [c for c in changed if c[0] != RENEWED]
    md.append("### 和 Rental Consolidation 那一轮比，结果有变的合约\n")
    md.append("变了 %d 个：%s。%s\n" % (
        len(changed), "、".join(c[0] for c in changed) if changed else "没有",
        "只有续约的 CSSI 00003208，其他 %d 个合约的金额、状态、原因都一样。" % (len(rows) - 1) if not unexpected
        else "**没想到的 %d 个，要查**：%s" % (len(unexpected), "、".join(c[0] for c in unexpected))))
    ch_rows = []
    if changed:
        md.append("| 合约 | 续约前 | 这次 |\n|---|---|---|")
        for cno, b, r in changed:
            md.append("| %s | %s %s | %s %s |" % (cno, money(D(b["pi_amt"])) if b else "-", status_cn(b),
                                                money(D(r["pi_amt"])) if r else "-", status_cn(r)))
            ch_rows.append([cno, float(D(b["pi_amt"])) if b else None, b["status"] if b else None, b["cause"] if b else None,
                            float(D(r["pi_amt"])) if r else None, r["status"] if r else None, r["cause"] if r else None,
                            "预期（续约）" if cno == RENEWED else "没想到"])
        md.append("")
    sheets.append(("结果有变的合约", ["合约", "续约前金额", "续约前状态", "续约前原因", "这次金额", "这次状态", "这次原因", "预期吗"],
                   ch_rows, [16, 12, 22, 24, 12, 22, 24, 12]))

    # ---- the n/N +1 that is not fixed
    nn = nn_plus_one(cur, book, prefix)
    a, p = nn["A"], nn["P"]
    md.append("### 还没修的 n/N +1（这次照规定不修）\n")
    md.append("这次印出来的 rental 行（快速算法）和 10 月应该印的月份比：后付（accrual）%d 行，对的 %d 行、**多 1 的 %d 行（%d 个合约 / 合并单）**、其他 %d；"
              "预付 %d 行，对的 %d、多 1 的 %d、其他 %d。后付的 rental 行没有读数日期，ScpInvoiceLayout.RentalMonthNo 用今天（11 月）算，"
              "所以 11 月重算 10 月会多 1（例如 CSSI 00000005 印 (39/60)，Master Accounting 是 (38/60)）；在 10 月当月开单就不会。"
              "后付里「对的」是已经超过 N、印 N/N 的。预付的用开单月份算，不受影响。和 Rental Consolidation 那一轮一样多，Renew 没有改它。"
              "（compare.py 的 n/N 检查看的是 meter 名称，那个是对的，所以它没有算到这个问题。）\n" % (
                  a["lines"], a["same"], a["plus1"], len(a["contracts"]), a["other"], p["lines"], p["same"], p["plus1"], p["other"]))
    sheets.append(("nN加1", ["合约（后付，n 多 1）"], [[c] for c in sorted(a["contracts"])], [20]))
    return md, (top_head, top_data, "Renew 续约"), sheets


# Filled in from the test runs on the copy (renewtest.exe rules / doc, renewals.exe), 27/11.
TESTS = """## 在复本上测的（AED_ATPNEW_REPLAYRN，renewtest.exe / renewals.exe）

1. **按钮什么时候出现**（ScpContractRenewal.State，今天 27/11/2026）：
   - CSSI 00003208（预付，RA_36 从 1/10/2023）：11 月是第 39 / 36 个月 → 出现；续约后 → 不出现，改出现「Renewal History」。
   - CSSI 3743（后付，RA_36 从 1/12/2023）：11 月 36 / 36，最后一个月 → 出现。
   - CSSI 3907（预付，RA_12 从 1/1/2026）：11 月的单付 12 / 12 → 出现。
   - CSSI 3850：14/11/2026 已经到期（这个月还没被自动停用）→ 出现。
   - CSSI 00000029（36 / 60）、CSSI 3761（3 / 60）、CSSI 3932（没有 rental，2027 年到期）→ 不出现。
   - 权限 RENEW CONTRACT：ADMIN 没有 AccessRight 那一行 → 不出现；在复本上给了 → 出现（复本上留着，方便以后点画面）。
2. **已经开过单的月份不能再算**（测试用的盖章，测完删掉）：
   - 后付，10 月已开单：新开始日 1/10/2026 → 不让存（「OCT 2026 is already billed … Start it in NOV 2026 or later」）；1/11/2026 → 可以；
     1/1/2027 → 可以，但提醒 11、12 月会用新价钱、印 (1/N)。
   - 预付，10 月已开单（那张单已经付了 11 月）：新开始日 1/11/2026 → 不让存；1/12/2026 → 可以。
   - 画面打开以后才有人开了单：按 Renew 时再查一次 → 不让存，meter 没有改，也没有留底行。
3. **被自动停用的过期合约**（CSSI 3743，测完全部改回去，逐栏比对一样）：模拟 30/9/2026 到期、plug-in 自动停用（Expired (auto)）→ 按钮出现 →
   续约 → 合约重新 Active、两个 rental meter 改了、留底 2 行、修改记录 16 行；续约后按钮不出现、历史出现。提醒客户的 Tax Exemption 只有 RA_36（SV-EB2B6），换 RA_24 会变成 SV-6。
4. **00003208 真的开单、删单**（MeterInvoiceGenerator，和 Generate 一样存档）：见下面「真的开单」。
5. **迁移步骤可以重复跑**：`renewals.exe AED_ATPNEW_REPLAYRN --apply` 第二次跑 →「already renewed to these terms -- nothing to do」。
6. **画面**（在复本上用真的 AutoCount 登入、画面不显示在桌面上打开，没有存）：CSSI 3907 的合约画面出现「Renew...」、没有「Renewal History」；
   续约画面 2 行（两台机器都打勾）、预览出来、可以按 Renew。CSSI 00003208 续约后：合约画面只有「Renewal History」，打开是只读、历史 1 行。
   顺便发现：预付的合约如果在旧合约最后一个月开单以前就续约（3907：11 月的单本来付 12 月 = 12/12），默认的开始日 1/1/2027 会让 12 月两边都不收 → 现在会提醒。
7. **检查新加的提醒 / 不让存**（另一个 agent 检查以后加的，测试用的规则测完删掉）：合约有「前 N 个月免租」规则 → 提醒新合约又会免；没打勾、自己有到期日的机器 → 提醒会停；
   新到期日已经过了 → 不让存；预付、新开始日 ≤ 下一张单的月份 → 提醒那几个月没人收；开始日不是 1 号 → 结束日照月份算（15/12/2026 × 36 到 30/11/2029）。
"""


def extra_md(fvd, ver, book, money, doc_test=""):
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
这一轮只对续约的 CSSI 00003208 建发票文件（其他合约的开单程序没有改：plug-in 只多了一个「预览时先在内存里改条款」的选项，平常不用）。

%s
%s
## 怎么做的

1. 新表 `zSCP2_ContractRenewal`（plug-in 装上时自动建，`SQL\\02_CreateTable_zSCP2_ContractRenewal.sql`）：每次续约每个 meter 一行，
   旧 / 新 meter type、价钱（旧的 rate 和 minimum）、N、开始日、合约到期日、机器到期日、Ref No、上次开单的月份、已经付到哪个月、有没有重新 Active、备注、谁、什么时候。
   另外写合约的修改记录（zSCP2_ContractAudit，来源 RENEWAL），合约的 Change History 看得到。
2. 逻辑全部在 `Classes\\ScpContractRenewal.cs`（State / Load / Check / Preview / Apply / History），画面和工具都叫它。
3. 合约画面（zSCP2_Contract_Form）多一组「Renewal」：「Renew...」（合约过期，或机器的 rental 收满 N 个月，而且有 RENEW CONTRACT 权限才出现）、
   「Renewal History」（续约过才出现）。续约画面 `ContractRenew_Form`：每个 rental meter 一行（打勾、旧条款、已经付到哪个月、新 meter type / 价钱 / N / 开始日、新的结束日、机器续约后的到期日），
   合约新到期日（默认 = 开始日 + N 个月 − 1 天）、新 Ref No、备注、预览哪个月的单、「Check & Preview」、续约历史。改 N 时 RA_36 会自动建议 RA_60（有这个 meter type 的话）。
4. 原地改 meter（同一个 ItemMeterKey）检查过：meter type 有 FK 到 zSCP_MeterType（新的要存在）、同一台机器不能有两个同 type（UQ_zSCP2_ItemMeter_Machine，会先挡下来）；
   盖章（zSCP2_MeterEntry）、waive、价钱表都挂在 ItemMeterKey 上；zSCP_MeterTrans 自己记了开单时的 meter type（以前的单照旧，改 CN 也照旧）。
   n/N 从新开始日重新算；预付的 RentalFromN / ToN、最后一个月不收、新机器补两个月，都照原来的 ApplyRentalBasis。
5. 旧的单不动：每张都有自己的合约快照（zSCP2_ContractSnapshot）和读数记录。合约开始日不改（10 月的 BK / CL 还要照常开）。
6. 迁移：`phase3\\Renewals.cs`（renewals.exe，phase 3 第 9 步「06_renewals」）用同一个 class 续约，名单写在里面（现在只有 CSSI 00003208，暂定条款）。
   检查方式和 04 / 05 一样：DB_NAME() = BOOK、BOOK 是 AED_ATPNEW 或它的复本、表要存在；不加 --apply 只检查和预览；可以重复跑。
   每次 phase 3 重新 load 以后要再跑。**AED_ATPNEW 没有跑**，这次只在复本 %s 跑。
7. 写完后请另一个 agent 独立检查（见 NOTES.md 27/11），真的问题都改了。

## 还要问的

1. **CSSI 00003208 的新条款**（RA_60、150、60 个月、1/11/2026 起、到期 31/10/2031、Ref No 不变）是照 Master Accounting 10 月发票推的，**要 Jean 确认**；
   特别是开始日（预付：10 月的单付 11 月）和有没有新的合约号码 / Ref No。9 月的单已经开了，不用管。
2. CSSI 3938：迁移的开始日要不要用客户 Excel 的 1/1/2025（00003332），新机器 00003556 自己从 1/12/2026 开始。
3. CSSI 3761 / 00001817：(W) 退租金的 meter 迁成了正的 rental；要 Jean 给条件（3761 是不是一直 200 − 80 = 120；00001817 第 25 个月以后还免不免）。
4. CSSI 3712：10 月 CL 没有扣 3%%，现在设定和 Excel 都是 3%%，从哪个月开始扣。
5. n/N +1（后付的 rental 重算以前的月份时）照规定这次不修，等决定。
6. 新画面还没有在 AutoCount 里真的点过（只编译、用工具测）；上线前要点一次。装到客户的账本后要给 ADMIN 等人 RENEW CONTRACT 权限（AccessRight），和 WAIVE METER USAGE 一样。
""" % (book, check, TESTS, doc_test, book)


# The real October invoice of CSSI 00003208 saved and deleted on the copy (renewtest.exe doc); filled in after the run.
DOC_TEST = """## 真的开单、删单（CSSI 00003208，renewtest.exe doc，复本 AED_ATPNEW_REPLAYRN）

续约以后，用 10 月的读数（上期 9 月 2,211 / 1,042，本期 10 月 2,882 / 1,273）照 Generate 的方法（MeterInvoiceGenerator）真的开单、存档：

1. **MR2610.1669**，28/10/2026，3000-B0025，Ref CSSI 00003208：
   - RA_60「MONTHLY RENTAL (1/60) NOV 2026」1 × 150.00 = 150.00，SV-6 税 9.00，科目 5005；
   - MR_BK「BK COPY + PRINT A4&A3」671 × 0.03 = 20.13，科目 5002；
   - MR_CL「COLOR COPY + PRINT A4&A3」231 × 0.40 = 92.40，科目 5002；
   - 合计 262.53 + 税 9.00 = 271.53，和 Master Accounting MR2610.1033 一样（150 / 20.13 / 92.40，SV-6）。
   - 3 个 meter 盖了 10 月的章，meter trans 3 行（rental 那行记的 meter type 是 RA_60），读数记录 3 行，合约快照 1 行。
2. 这时再试一次续约（只检查，不存）：读到「已经开到 OCT 2026（MR2610.1669），预付，已经付到 NOV 2026」；
   新开始日 1/11/2026 → **不让存**（「NOV 2026 is already billed … Start it in DEC 2026 or later」）；1/12/2026 → 可以，预览「NOV 2026 invoice -> MONTHLY RENTAL (1/60) DEC 2026 150.00」。
3. **删单**（ScpInvoiceDelete，和 Meter Invoice Run 的 Delete 一样）：发票删掉，3 个盖章、3 行 meter trans 都清掉，10 月没有盖章了，meter 又是「没开过单」。
   删单后留下的 3 个暂存记录（没有发票）也删掉，复本回到重算时的样子。

另外：第二次整批重算时，PPD MERSING 那一批（25 个合约一起开）有一次「The rental consolidations could not be applied」，只重算那一批就正常（1,633 张单、4,096 行，和 Rental Consolidation 那一轮一样）。
这是 Rental Consolidation 的保护：读合并资料出错就整批不开（不会把租金开给学校），这台电脑的 SQL 有时会超时。和 Renew 无关，记下来。
"""
