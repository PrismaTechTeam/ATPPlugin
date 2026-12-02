"""Replace Machine section of the POC report (compare.py --answers=replace, 27/11).

section()    the top of the report: the replay-pack fix (CSSI 00000601), the new Replace Machine feature and the migrated pair
             CSSI 00001292 -> 00003208 month by month, 00003208's October lines against Master Accounting's MR2610.1033, every
             contract whose result changed against the run before the feature, the swap list (reports\\换机清单-20261127.xlsx)
             and the n/N +1 count
extra_md()   how it was done and tested, the open questions
add_sheets() = consol_report.add_sheets
"""
import os

from consol_report import add_sheets  # noqa: F401  (compare.py calls replace_report.add_sheets)
from renew_report import nn_plus_one

OLD, NEW = "CSSI 00001292", "CSSI 00003208"
FIXED = "CSSI 00000601"
SWAP_XLSX = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "reports", "换机清单-20261127.xlsx"))

# What Master Accounting billed for the pair, and what the plug-in bills on the copy (checked 27/11, replacetest.exe pair).
PAIR_MONTHS = [
    ("6 月（换机的月份）",
     "MR2606.0923（30/06/2026）A/WSR01810：BK 464 × 0.03 = 13.92、CL 52 × 0.40 = 20.80、RA-36「MONTHLY RENTAL (34/36)」130.00；"
     "本期读数 19/06/2026（最后读数 12,274 / 8,209）",
     "旧机器 CSSI 00001292 还开：BK、CL、RA_36「(34/36) JUL 2026」（预付）；新机器 CSSI 00003208 这个月不开"),
    ("7 月",
     "MR2607.1227 A/2KF01014：上期读数 18/06/2026 : 3、BK 629 × 0.03 = 18.87、CL 380 × 0.40 = 152.00、「MONTHLY RENTAL (35/36)」130.00",
     "只有新机器；旧机器（停用）不开。期数接着算：复本上 00003208 已经续约（RA_60 从 1/11/2026），所以 7–10 月看不到 35/36；"
     "接着算 n/N 的规则在下面「月中换机」的测试里证明（47/60 → 48/60）"),
    ("8 月", "MR2608.1347 A/2KF01014：「(36/36)」130.00", "只有新机器"),
    ("10 月", "MR2610.1033：BK 20.13、CL 92.40、RA-60MTH「MONTHLY RENTAL (1/60)」150.00 = 262.53",
     "只有新机器：262.53（快速算法和 AutoCount 发票文件都一样）；旧机器没有任何一行"),
]

EXAMPLES = [
    ["新功能：换机器，旧机器留在合约里", NEW,
     "Master Accounting 在 19/6/2026 把 CSSI 00001292（WSR01810）换成 CSSI 00003208（2KF01014）：6 月 MR2606.0923 还是旧机器（34/36），"
     "7 月 MR2607.1227 是新机器（35/36，上期读数 18/06 : 3）。复本上用新的 ScpMachineReplace（和合约画面的「Replace Machine...」同一个 class）"
     "把 00001292 记成合约 CSSI 00003208 里一台停用的机器（19/06/2026 起，「Replaced by CSSI 00003208」），排在 00003208 上面，连起来。"
     "开单规则：旧机器开到换机的那个月（6 月：最后的张数 + 那个月的租金），新机器从下个月开始。10 月全部重算：1,109 / 30 / 0，和加这功能以前一样，"
     "00003208 还是 262.53，旧机器 10 月没有任何一行。"],
    ["replay 资料修正：0.00 的行没有上期读数", FIXED,
     "MR2610.0775 的 BK 812 张，没超过 FOC 1,000，Master Accounting 印 0.00；0.00 的行没有 Master Accounting 的隐藏资料块，以前的 replay 拿不到上期读数，"
     "从初始读数 96 算：75,114 − 96 − 1,000 = 2,072.50。现在 replay 用 Master Accounting 10 月前最后一张单的读数（MR2609.0917 的 74,302）："
     "812 张、0.00，合约 120.00 = 120.00。只改 replay 资料，上线用的起始读数没有动。"],
]

SAME_ST = ("MATCH", "MATCH_EXCEPT_V8_EXTRA", "MATCH_AFTER_CN", "NOT_BILLED_BOTH", "SKIP_AUTO_RETIRED",
           "SKIP_NOT_STARTED", "SKIP_INACTIVE")


def q(cur, sql, *a):
    cur.execute(sql, *a)
    cols = [c[0] for c in cur.description]
    return [dict(zip(cols, r)) for r in cur.fetchall()]


def swap_summary():
    """Counts and the strongest examples from the swap workbook (read-only analysis)."""
    try:
        from openpyxl import load_workbook
        wb = load_workbook(SWAP_XLSX, read_only=True)
        rows = list(wb["换机清单"].iter_rows(values_only=True))
    except Exception as e:  # the workbook is optional for the report
        return None, str(e)
    hdr = rows[0]
    ci = {h: i for i, h in enumerate(hdr)}
    data = rows[1:]
    conf = {"高": 0, "中": 0, "低": 0}
    migrated_old = {"高": 0, "中": 0, "低": 0}
    new_not_migrated = 0
    consol = 0
    for r in data:
        c = r[ci["信心"]]
        conf[c] = conf.get(c, 0) + 1
        if str(r[ci["旧机有没有迁移"]] or "").startswith("已迁移"):
            migrated_old[c] = migrated_old.get(c, 0) + 1
        if str(r[ci["新机迁移到哪个合约"]] or "").startswith("没有"):
            new_not_migrated += 1
        if r[ci["Rental Consolidation"]]:
            consol += 1
    top = [r for r in data if r[ci["信心"]] == "高"]
    top.sort(key=lambda r: -(r[ci["分数"]] or 0))
    return dict(total=len(data), conf=conf, migrated_old=migrated_old, new_not_migrated=new_not_migrated, consol=consol,
                top=top[:12], ci=ci, migrated_rows=[r for r in data if str(r[ci["旧机有没有迁移"]] or "").startswith("已迁移")]), ""


def section(cur, book, prefix, doc_prefix, rows, before, h, hb, ver, ver_before, doc_now, doc_before,
            status_cn, money, D, CENT):
    now = {r["contract_no"]: r for r in rows}
    old = {r["contract_no"]: r for r in before}
    md, sheets = [], []
    md.append("## 新功能 Replace Machine：换机器，旧机器留在合约里\n")
    md.append("以前在合约里换机器，旧机器会被拿出合约（变成没有合约的机器），合约里看不到它和它的读数、单、Billing History。"
              "新功能：合约的机器表上按「Replace Machine...」，选旧机器、新机器（新的 CSSI，或一台没有合约的现有机器）和换机日期。"
              "旧机器留在合约里，换机日期起停用（灰色，「Replaced by CSSI xxx on dd/MM/yyyy」）；新机器排在它下面（另一个颜色，「Replaces CSSI yyy」），"
              "自动带过去：rental 的条款（meter type、价钱、开始日、期数 N、预付 / 后付，所以 n/N 接着算）、行的标签、Bill Group / 合并组、DO / 分店 / 地址、"
              "Rental Consolidation 里的位置（同一行字、同一个排序）；BK / CL 的单价、FOC、rebate、阶梯价一样，但用新机器自己的起始读数（换机时输入）。"
              "开单：旧机器开到换机的那个月（最后的张数 + 那个月的租金），新机器从下个月开始，租金期数接着算，同一个月不会收两次租金。"
              "如果换机日期在这台机器的开单日以后（例如开单日 1 号、19 号换机），那个月的单已经在换机前开了，所以旧机器最后的张数和租金放在下个月的单，新机器再下个月开始。"
              "旧机器的读数、单、Billing History 都留在旧机器上。要有新的权限 REPLACE MACHINE。\n")
    md.append("全部 %d 个合约，一样 / 原因清楚 / 还没解释：Renew 那一轮是 1108 / 31 / 0；先修好 replay 资料（CSSI 00000601）以后是 %d / %d / %d；"
              "这次（plug-in 加了换机、复本记了 CSSI 00001292 → 00003208 以后）是 **%d / %d / %d**。\n" % (
                  h["contracts"], hb["all_same"], hb["all_explained"], hb["all_open"], h["all_same"], h["all_explained"], h["all_open"]))

    # ---- the replay pack fix
    md.append("### 先修 replay 资料：CSSI 00000601（只改 replay，不改上线的起始读数）\n")
    r, b = now.get(FIXED), old.get(FIXED)
    md.append("replay 的上期读数是从 Master Accounting 10 月发票行的隐藏资料块拿的。CSSI 00000601（3000-M0027）的 BK 在 MR2610.0775 用了 812 张，"
              "没超过 FOC 1,000，所以这一行是 0.00，0.00 的行没有资料块，replay 拿不到上期读数，plug-in 就从初始读数 96 算起："
              "75,114 − 96 − 1,000 = 2,072.50。这不是 Master Accounting 当成第一次读数（以前的原因写错了）。"
              "现在没有资料块的计数 meter，改用 Master Accounting 10 月以前最后一张单的读数（没取消的 meter trans、连到没取消的单，按日期排）："
              "00000601 是 MR2609.0917（25/9/2026）的 74,302。2,938 行里只有这一行改了。结果：812 张、BK 0.00，合约 %s = Master Accounting %s，%s。"
              "原因标签改名 REPLAY_NO_PREV（字也改对了），只用来标 Renew 那一轮（它还是从 96 算）。\n" % (
                  money(D(r["pi_amt"])) if r else "-", money(D(r["v8_amt"])) if r else "-", status_cn(r)))

    top_head = ["合约", "证据和结论", "Master Accounting", "改以前", "这次（快速算法）", "这次（发票文件）", "改以前结果", "这次结果"]
    top_data = []
    for cno, what in ((FIXED, "replay 资料修正：0.00 的行没有上期读数，改用 Master Accounting 9 月开单的读数 74,302（MR2609.0917）。Renew 那一轮 2,192.50（BK 多 2,072.50）"),
                      (NEW, "换机 CSSI 00001292 → 00003208（19/6/2026）记进复本：旧机器停用留在合约里，10 月不开任何一行")):
        r = now.get(cno)
        d_new = doc_now.get(cno, (None, None))[1]
        f_new = D(r["pi_amt"]) if r else None
        f_old = 2192.50 if cno == FIXED else (float(D(old[cno]["pi_amt"])) if cno in old else None)
        top_data.append([cno, what, float(D(r["v8_amt"])) if r else None, f_old,
                         float(f_new) if f_new is not None else None, float(d_new) if d_new is not None else None,
                         "原因清楚：REPLAY_NO_PREV" if cno == FIXED else status_cn(old.get(cno)), status_cn(r)])

    # ---- the pair, month by month
    md.append("### 这一对：CSSI 00001292 → CSSI 00003208（BEEANTAH，3000-B0025，19/6/2026）\n")
    oldrow = q(cur, f"SELECT i.ItemKey, i.Pos, i.Inactive, CONVERT(varchar(10), i.InactiveDate, 103) AS d, i.InactiveReason, "
                    f"(SELECT COUNT(*) FROM {book}.dbo.zSCP2_ItemMeter m WHERE m.ItemKey = i.ItemKey) AS meters "
                    f"FROM {book}.dbo.zSCP2_Item i WHERE i.ServiceItemNo = ?", OLD)
    newrow = q(cur, f"SELECT i.ItemKey, i.Pos, CONVERT(varchar(10), i.ReplacedDate, 103) AS d, i.ReplacesItemKey "
                    f"FROM {book}.dbo.zSCP2_Item i WHERE i.ServiceItemNo = ?", NEW)
    if oldrow and newrow:
        o, n = oldrow[0], newrow[0]
        md.append("迁移第 10 步（phase3\\replacements.exe，用 ScpMachineReplace.RecordPast）在复本 %s 上把 00001292 建在合约 CSSI 00003208 里："
                  "停用 %s、%s 起，原因「%s」，排第 %d（00003208 排第 %d），%d 个 meter（BK 0.03 / CL 0.40 / RA_36 130 从 1/10/2023 × 36，预付），"
                  "最后读数 12,274 / 8,209（19/06/2026，MR2606.0923）；00003208 记着它换掉的是 %s（%s）。00003208 自己的 meter 没有动（已经续约成 RA_60）。"
                  "可以重复跑（第二次「already recorded」）。**AED_ATPNEW 没有跑。**\n" % (
                      book, o["Inactive"], o["d"], o["InactiveReason"], o["Pos"] + 1, n["Pos"] + 1, o["meters"], OLD, n["d"]))
    md.append("| 月份 | Master Accounting | plug-in（复本） |\n|---|---|---|")
    pair_rows = []
    for m, ma, pi in PAIR_MONTHS:
        md.append("| %s | %s | %s |" % (m, ma, pi))
        pair_rows.append([m, ma, pi])
    md.append("")
    sheets.append(("换机这一对", ["月份", "Master Accounting", "plug-in（复本）"], pair_rows, [16, 90, 90]))

    # ---- 00003208's October, line by line
    md.append("### CSSI 00003208 的 10 月单：一行一行对\n")
    ck = q(cur, f"SELECT ContractKey FROM {book}.dbo.zSCP2_Contract WHERE ContractNo = ?", NEW)[0]["ContractKey"]
    fast = q(cur, f"SELECT seq, ItemCode, Description, Qty, UnitPrice, SubTotal, ISNULL(TaxCode,'') AS TaxCode, AccNo FROM dbo.{prefix}line "
                  f"WHERE ContractKey = ? ORDER BY job, seq", ck)
    doc = q(cur, f"SELECT seq, ItemCode, Description, Qty, UnitPrice, SubTotal, ISNULL(TaxCode,'') AS TaxCode, Tax, AccNo FROM dbo.{doc_prefix}line "
                 f"WHERE ContractKey = ? ORDER BY job, seq", ck) if cur.execute("SELECT OBJECT_ID(?)", "dbo." + doc_prefix + "line").fetchone()[0] else []
    before_lines = q(cur, "SELECT seq, ItemCode, Description, Qty, UnitPrice, SubTotal, ISNULL(TaxCode,'') AS TaxCode FROM dbo.rprm0_line "
                          "WHERE ContractKey = ? ORDER BY job, seq", ck)
    v8 = q(cur, "SELECT inv_no, pos, stock, descr, qty, unitprice, amount, tax, acc FROM dbo.cmp_v8_line "
                "WHERE contract_no = ? AND ISNULL(amount,0) <> 0 ORDER BY inv_no, pos", NEW)
    md.append("| | Master Accounting MR2610.1033 | 加换机以前 plug-in | 这次 plug-in（快速算法） | 这次 AutoCount 发票文件 |")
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
        line_rows.append([label, m and m["stock"], m and m["descr"], m and float(m["amount"]), b and b["ItemCode"], b and b["Description"],
                          b and float(b["SubTotal"]), f and f["ItemCode"], f and f["Description"], f and float(f["SubTotal"]), f and f["TaxCode"],
                          f and f["AccNo"], d and d["ItemCode"], d and d["Description"], d and float(d["SubTotal"]), d and d["TaxCode"], d and d["AccNo"]])
    tot = lambda xs, a: sum(D(x[a]) for x in xs)  # noqa: E731
    md.append("| **合计** | **%s** | %s | **%s** | **%s** |\n" % (money(tot(v8, "amount")), money(tot(before_lines, "SubTotal")),
                                                              money(tot(fast, "SubTotal")), money(tot(doc, "SubTotal")) if doc else "-"))
    old_meter_rows = q(cur, f"SELECT COUNT(*) AS n FROM dbo.{prefix}meter WHERE ItemKey = (SELECT ItemKey FROM {book}.dbo.zSCP2_Item WHERE ServiceItemNo = ?)", OLD)[0]["n"]
    md.append("旧机器 00001292 在这次重算里的 meter 行：%d（10 月不开，加了它也一样）。\n" % old_meter_rows)
    sheets.append(("换机合约明细", ["行", "MA item", "MA 说明", "MA 金额", "以前 item", "以前说明", "以前金额",
                                 "这次 item", "这次说明", "这次金额", "这次税码", "这次科目", "发票文件 item", "发票文件说明", "发票文件金额", "发票文件税码", "发票文件科目"],
                   line_rows, [6, 11, 30, 10, 9, 36, 10, 9, 36, 10, 9, 7, 9, 36, 10, 9, 7]))

    # ---- every contract whose result changed against the run before the feature
    changed = []
    for cno, r in sorted(now.items()):
        b = old.get(cno)
        if b is None or abs(D(r["pi_amt"]) - D(b["pi_amt"])) >= CENT or r["status"] != b["status"] or r["cause"] != b["cause"]:
            changed.append((cno, b, r))
    for cno, b in sorted(old.items()):
        if cno not in now:
            changed.append((cno, b, None))
    md.append("### 和加换机以前那一轮比，结果有变的合约\n")
    md.append("变了 %d 个%s\n" % (len(changed), "：" + "、".join(c[0] for c in changed) + "。**要查**" if changed else
                                "：全部 %d 个合约的金额、状态、原因都一样（发票 1,633 张、4,096 行，每一行、每个 meter 都一样。CSSI 3643 两个 RA_24 / 两个 MR_BK 行印的先后每次重算可能不同，"
                                "金额一样——以前就有：SQL 没有固定排序）。" % len(rows)))
    ch_rows = [[cno, float(D(b["pi_amt"])) if b else None, b["status"] if b else None, b["cause"] if b else None,
                float(D(r["pi_amt"])) if r else None, r["status"] if r else None, r["cause"] if r else None] for cno, b, r in changed]
    sheets.append(("结果有变的合约", ["合约", "以前金额", "以前状态", "以前原因", "这次金额", "这次状态", "这次原因"],
                   ch_rows, [16, 12, 22, 24, 12, 22, 24]))

    # ---- the swap list
    sw, err = swap_summary()
    md.append("### 换机清单（只分析，没有改任何资料）：reports\\换机清单-20261127.xlsx\n")
    if sw:
        ci = sw["ci"]
        md.append("同一个客户、旧机器（停用或 Excel TERMINATED）被新机器（active）接着租约的，一共 **%d 对**：高 %d、中 %d、低 %d（规则在 Excel 的「方法」）。"
                  "两个已知的例子（00001292 → 00003208、Segamat 00002053 → 00003205）都是「高」。"
                  "新机器没有迁移的 %d 对（多数是以前的换机，新机器后来也停了）；新机器在 Rental Consolidation 里的只有 %d 对（Segamat）。\n" % (
                      sw["total"], sw["conf"].get("高", 0), sw["conf"].get("中", 0), sw["conf"].get("低", 0), sw["new_not_migrated"], sw["consol"]))
        mo = sw["migrated_old"]
        md.append("**要注意：%d 台已经换走的旧机器被迁移成 active 的机器**（高 %d、中 %d、低 %d），其中很多和换它的新机器在同一个合约里——"
                  "上线后可能两台都开单。Master Accounting 里它们多数还是 active，只有客户 Excel 写 TERMINATED。要先和 Jean 确认，再决定用不用换机记录。\n" % (
                      sum(mo.values()), mo.get("高", 0), mo.get("中", 0), mo.get("低", 0)))
        md.append("最有把握的例子（Master Accounting 换机单 + 租金期数接续 + 开单交接 + Ref / 日期相同）：\n")
        md.append("| 旧 → 新 | 客户 | 换机日期 | 旧机最后一张单 | 新机第一张单 |\n|---|---|---|---|---|")
        top_rows = []
        for r in sw["top"][:10]:
            dt = r[ci["换机日期(推断)"]]
            dts = dt.strftime("%d/%m/%Y") if hasattr(dt, "strftime") else str(dt)
            md.append("| %s → %s | %s | %s | %s | %s |" % (r[ci["旧 CSSI"]], r[ci["新 CSSI"]], r[ci["客户名称"]], dts, r[ci["旧机最后一张单"]] or "-", r[ci["新机第一张单"]] or "-"))
        for r in sw["top"]:
            dt = r[ci["换机日期(推断)"]]
            top_rows.append([r[ci["旧 CSSI"]], r[ci["新 CSSI"]], r[ci["客户代码"]], r[ci["客户名称"]],
                             dt.strftime("%d/%m/%Y") if hasattr(dt, "strftime") else str(dt), r[ci["旧机最后一张单"]], r[ci["新机第一张单"]], r[ci["证据"]]])
        md.append("")
        mig_rows = [[r[ci["旧 CSSI"]], r[ci["旧 S/N"]], r[ci["旧机有没有迁移"]], r[ci["新 CSSI"]], r[ci["新机迁移到哪个合约"]], r[ci["信心"]],
                     r[ci["换机日期(推断)"]].strftime("%d/%m/%Y") if hasattr(r[ci["换机日期(推断)"]], "strftime") else r[ci["换机日期(推断)"]], r[ci["备注/疑问"]]]
                    for r in sw["migrated_rows"]]
        sheets.append(("换机清单-最有把握", ["旧 CSSI", "新 CSSI", "客户", "客户名称", "换机日期", "旧机最后一张单", "新机第一张单", "证据"],
                       top_rows, [16, 16, 12, 34, 12, 30, 30, 80]))
        sheets.append(("旧机已迁移-要确认", ["旧 CSSI", "旧 S/N", "旧机迁移到", "新 CSSI", "新机迁移到", "信心", "换机日期", "备注"],
                       mig_rows, [16, 12, 24, 16, 24, 6, 12, 60]))
    else:
        md.append("（读不到清单：%s）\n" % err)

    # ---- the n/N +1 that is not fixed
    nn = nn_plus_one(cur, book, prefix)
    a, p = nn["A"], nn["P"]
    md.append("### 还没修的 n/N +1（这次照规定不修）\n")
    md.append("这次印出来的 rental 行（快速算法）：后付 %d 行，对的 %d、**多 1 的 %d 行（%d 个合约 / 合并单）**、其他 %d；预付 %d 行，对的 %d、多 1 的 %d、其他 %d。"
              "和 Renew 那一轮一样，换机没有改它（ScpInvoiceLayout.RentalMonthNo 用今天算后付的 n）。\n" % (
                  a["lines"], a["same"], a["plus1"], len(a["contracts"]), a["other"], p["lines"], p["same"], p["plus1"], p["other"]))
    return md, (top_head, top_data, "Replace Machine 换机"), sheets


# Filled in from the test runs on the copy (replacetest.exe pair / mid / consol / form, replacements.exe), 27/11.
TESTS = """## 在复本上测的（AED_ATPNEW_REPLAYRM，replacetest.exe；测完从备份还原，复本回到重算时的样子）

1. **迁移的这一对，每个月开谁**（pair）：用 4 个地方的读法看 6、7、10、11 月——ForContract（replay / Calculation Test / Renew 预览用的）、
   Meter Invoice Run、Meter Reading、PUMS 自动抓读数：6 月只有旧机器 00001292（rental (34/36) JUL 2026，和 MR2606.0923 一样），
   7、10、11 月只有新机器 00003208。00003208 的 Renew：按钮不出现、续约历史还在、旧机器不会被拿去续约。
   不让存的：换一台已经停用的机器；新机器在它自己接手的那个月又被换；新机器的序号和旧的一样；序号已经在别台 active 的机器上；CSSI 号码已经有了；
   换机日期在机器开始以前。
   **开单日决定哪个月是旧机器最后一个月**：CSSI 00000614 开单日是 1 号，19/12/2026 换机 → 12 月的单 1/12 已经开了，旧机器最后的张数和租金放在 2027 年 1 月的单，
   新机器 2 月开始；同一台机器在 1/12 换（开单日当天）→ 12 月是最后一个月。
2. **月中换机，真的开单**（mid，CSSI 00000038，预付，RA_60 × 150 从 1/2/2023，BK FOC 2,000）：一台没有合约、没有记录的测试机器
   CSSI TESTRM-0001 在 15/11/2026 换掉它（用「现有机器」那条路）。
   - 旧机器停用、15/11/2026 起、「Replaced by CSSI TESTRM-0001」；新机器排在它下面、连起来；Ref No、开始日、到期日、分店、Bill Group 等都带过去；
     3 个 meter 的 type、单价、FOC、rebate、开始日、N、预付都一样，新机器 BK 从 5、CL 从 2 开始（15/11/2026 的读数）；修改记录 9 行（REPLACE）。
   - **11 月（换机的月份）**：四个地方都只有旧机器。真的开单存档 **MR2611.0013**：RA_60「MONTHLY RENTAL (47/60) DEC 2026」150.00、
     BK 2,500 − FOC 2,000 = 500 × 0.03 = 15.00（Current Meter Reading (15/11/2026)）、CL 40 × 0.45 = 18.00；旧机器 3 个 meter 盖了 11 月的章。
   - **12 月**：只有新机器。rental「(48/60) JAN 2027」**只收一个月**——11 月已经开单、新 meter 自己没开过单，以前的规则会补收两个月（新机器「晚加入」），
     现在知道它是换上来的；BK 上期读数 = 新机器的起始读数 5（15/11/2026）：2,700 − 2,000 = 700 × 0.03 = 21.00、CL 30 × 0.45 = 13.50、合计 184.50。
   - 画面打开以后才有人盖章（测试用的章）：按 Replace 时再查 → 不让存，什么都没写。
   - **删掉 MR2611.0013**：发票、3 个盖章、开单读数都清掉，11 月又是「没开过单」，旧机器 11 月还要开。
3. **后付（accrual）也一样**（accrual，测完还原）：新打的号码 CSSI TESTRM-0003 在 10/11/2026 换掉 CSSI 00000005（RA_60 × 100 从 1/9/2023）：11 月只有旧机器「MONTHLY RENTAL (39/60)」100.00，12 月只有新机器「(40/60)」100.00，期数接着算。测试加了一条只针对旧机器的 WAIVE-TARGET 规则：换机后规则同时写了两台机器（新机器第一个月起照样免租）。
4. **Rental Consolidation 带过去**（consol，测完还原）：一台新的测试机器 CSSI TESTRM-0002 在 15/10/2026 换掉 PPD SEGAMAT 里的 CSSI 00003205：
   成员变成新机器，排序和行字一样，旧机器不再是成员。这台机器的合约（CSSI 3635）开单日是 1 号，15/10 在开单日以后，所以旧机器开到 11 月、新机器 12 月开始。
   10、11 月合并单还是 34 台 4,456.31，旧机器的租金在合并单上、**印在它原来的位置**（另一个 agent 发现原来会排到最后、没有行字，已改）、学校自己的单没有租金；
   12 月 34 台 4,456.31，换成新机器的租金。
5. **画面**（真的 AutoCount 登入，画面不显示在桌面上打开，没有存）：合约 CSSI 00003208 的机器表：「Replace Machine...」可以按；
   第 1 行 00001292 灰色「Replaced by CSSI 00003208 on 19/06/2026」，第 2 行 00003208 浅蓝色「Replaces CSSI 00001292 (19/06/2026)」；灰色那行不能改。
   换机画面：3 个 meter、BK / CL 要填新机器的起始读数（黄色）、「Check & Preview」写出每个月开谁、n/N、提醒；没有按 Replace 就什么都没存。
   图：tools\\v8-migration\\replay\\replace_grid_CSSI_00003208.png、replace_dialog_CSSI_00003208.png。
6. **迁移步骤可以重复跑**：`replacements.exe AED_ATPNEW_REPLAYRM --apply` 第二次 →「already recorded」，什么都没改。
"""


def extra_md(fvd, ver, book, money):
    if fvd:
        diffs = "；".join("%s 发票文件 %s / 快速 %s" % (c, money(a), money(b)) for c, a, b in fvd["diffs"])
        check = ("用 `ScpInvoiceBuilder.BuildInvoice` 建真的 AutoCount 发票文件（不存档）的 %d 个合约（%d 张单），和快速算法比："
                 "发票张数 %d / %d 一样，合约总额 %d / %d 一样，发票行 %d / %d 一样。%s\n"
                 % (fvd["contracts"], fvd["invoices"], fvd["same_inv"], fvd["contracts"], fvd["same_total"], fvd["contracts"],
                    fvd["same_lines"], fvd["lines"], ("不同的：" + diffs + "。") if diffs else "完全一样。"))
    else:
        check = "这一轮没有跑真的发票文件。\n"
    return """
## 两种算法互相核对（快速算法 vs AutoCount 真的发票文件，复本 %s）

%s
这一轮只对 CSSI 00003208（换机的合约）建发票文件。

%s
## 怎么做的

1. 新栏位（plug-in 装上时自动加，`SQL\\02_Update_zSCP2_Item_v15_Replace.sql`）：zSCP2_Item 的 InactiveDate / InactiveReason（旧机器停用的日期和原因）、
   ReplacesItemKey / ReplacedDate（新机器换掉的是哪台、哪一天）。
2. 逻辑全部在 `Classes\\ScpMachineReplace.cs`（Load / Check / Apply / RecordPast / 开单规则），画面、迁移工具、测试都叫它。
   Apply 在一个 transaction 里：重新读合约、旧机器、有没有被换过、有没有新的盖章（锁住），画面打开以后有变就不做。
3. **开单规则只有一个地方**：换机时决定新机器从哪个月开始开单（存在 zSCP2_Item.ReplaceFromPeriod）：换机日期在开单日当天或以前 → 下个月；在开单日以后 → 再下个月（那个月的单在换机前已经开了，旧机器最后的张数放在下个月）。旧机器开到那个月以前，新机器从那个月开始（就算有人把旧机器改回 active 也一样，同一个合约里）——所有开单的读法都加了这条；
   停用的旧机器在它最后的月份还算「在用」（开最后的张数和租金）。PUMS 自动抓读数不碰被换掉的机器（最后读数由人输入，免得之后的读数把它盖掉、锁住）。Meter Invoice Run、Meter Reading、PUMS 自动抓读数、Rental Consolidation、Inter-Billing、
   Calculation Test、Renew 预览都用同一条。预付的合约：换上来的机器第一个月只收一个月租金（旧机器上个月已经付了）。
4. Rental Consolidation：成员换成新机器（行字、排序一样）；旧机器在它最后的月份，租金还是开在合并单上，位置和行字也一样。
   合约里只针对这台机器的 strategy 规则（例如 WAIVE-TARGET）也自动加上新机器。
5. Renew：被换掉的机器不列出来；换上来的机器如果自己还没开过单，就看它换掉的机器开到哪个月。
6. 合约画面：机器表上的「Replace Machine...」（要先存合约、要有 REPLACE MACHINE 权限），换机画面 `ReplaceMachine_Form`；
   机器表多一栏「Replaced / Replaces」，旧机器灰色、新机器浅蓝色；被换掉的机器那一行不能改、不能删（Detach 会提醒）。
7. 迁移：`phase3\\Replacements.cs`（replacements.exe，phase 3 第 10 步「07_replacements」），名单现在只有 CSSI 00001292 → 00003208。
   检查方式和 04 / 05 / 06 一样：DB_NAME() = BOOK、BOOK 是 AED_ATPNEW 或它的复本、栏位要存在；不加 --apply 只检查；可以重复跑；
   每次 phase 3 重新 load 以后要再跑。**AED_ATPNEW 没有跑**，这次只在复本 %s 跑。
8. 写完后请另一个 agent 独立检查（2 个 HIGH、6 个 MEDIUM、9 个 LOW，见 NOTES.md 27/11）：开单日在换机日以前会漏掉最后的张数、只针对这台机器的 strategy 规则没带过去、合并单上的行字 / 位置、PUMS 自动抓读数会盖掉最后读数、旧的合约画面存档会把换机改回去、Inter-Billing 的合约——都改了，改完整个重算、全部测试再跑一次。还没做的：「取消换机」。

## 还要问的

1. **换机清单要先看**：417 对里哪些要记进去（高 314 对）。特别是 **31 台已经换走、却被迁移成 active 的旧机器**：上线后可能和新机器一起开单。
2. 旧机器最后的读数在它最后的月份照常在 Meter Reading 输入（换机画面没有这一栏；PUMS 自动抓读数不会抓它）。
3. 换错了不能在画面上「取消换机」（删除会挡住）；另一个 agent 也建议做，要不要做请决定。
4. n/N +1（后付的 rental 重算以前的月份时）、起始读数用哪一个，照规定这次不改，等决定。
5. 新画面还没有人真的在 AutoCount 里点过（编译过、用工具在真的 AutoCount 登入下打开过）；上线前要点一次。装到客户账本后要给 REPLACE MACHINE 权限（AccessRight）。
""" % (book, check, TESTS, book)
