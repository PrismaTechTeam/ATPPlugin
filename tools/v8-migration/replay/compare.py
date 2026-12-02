"""Phase 4: compare the October 2026 replay with the actual MR2610 invoices and write the POC report.

python -I compare.py [fast|doc] [--report] [--book=AED_ATPNEW_REPLAY17] [--before=rpf16_] [--before-doc=rp16_]
                     [--suffix=-v17] [--prefix=rprc_] [--doc-prefix=rprcd_] [--answers=consol]

1. cmp.sql builds cmp_v8_line / cmp_contract / cmp_meter for the run's tables (rp_* = doc, rpf_* = fast).
2. Every contract gets a status and, when the money differs, a cause worked out from its meters.
3. Line checks: sales account, tax code, item code (V8 -> Jean mapping) and the rental n of n/N.
4. --report writes reports/POC对答案-2026-10-<today><suffix>.xlsx and .md

--book        the replay copy (default: the book of the run's latest {prefix}run row, else AED_ATPNEW_REPLAY)
--before      prefix of an earlier FAST run kept for comparison (rpf16_ = plug-in 1.5.0.16 on the same copy): its
              totals, and every contract whose amount or status changed, go into the report
--before-doc  prefix of that earlier version's DOC run (rp16_), for the customer-answer table at the top
--prefix      this run's FAST tables (default rpf_, or rp_ for doc); --doc-prefix its DOC tables (default rp_)
              -- replay.exe with REPLAY_TAG=rc writes rprc_ / rprcd_
--answers     consol = the top section is the Rental Consolidation one (27/11), not the 26/11 customer answers;
              renew  = the top section is the Renew one (27/11, renew_report.py): CSSI 00003208 renewed, the other
              candidates, every contract that changed against the --before run, the n/N +1 count
              replace = the top section is the Replace Machine one (27/11, replace_report.py): the replay-pack fix
              (CSSI 00000601), the migrated pair CSSI 00001292 -> 00003208, every contract that changed against the
              --before run, the swap list summary, the n/N +1 count

Rental Consolidation (27/11): a consolidated invoice is kept by replay.exe under ContractKey -ConsolKey with
ContractNo = the consolidation's code. The code is the fake Master Accounting CSSI the rentals were typed on
(CSSI 00002136 PPD MERSING, CSSI 00002135 PPD SEGAMAT), which is also the CSSI that cmp_v8_line gives
MR2610.0003 / 0002 (by Remark1). So cmp.sql replaces that fake contract by the consolidation: both sides meet
on the code, and the member contracts keep only their own copies. An earlier run (--before) is classified
against its OWN book (its {prefix}run row), which has no consolidations.
"""
import collections
import datetime
import os
import re
import sys
from decimal import Decimal

import pyodbc

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
REPORTS = os.path.normpath(os.path.join(HERE, "..", "..", "..", "reports"))
CONN = "DRIVER={ODBC Driver 17 for SQL Server};SERVER=localhost,1433;DATABASE=ATP_MIG;UID=sa;PWD=rs6663"
CENT = Decimal("0.005")

CAUSE_CN = {
    "MATCH": "金额对到分",
    "MATCH_EXCEPT_V8_EXTRA": "迁移的 meter 对到分；Master Accounting 单上另外有人手加的行 / 没迁移的 CSSI",
    "SKIP_AUTO_RETIRED": "plug-in 不开：合约已过到期月（plug-in 自动停用），Master Accounting 10 月也没开",
    "SKIP_NOT_STARTED": "plug-in 不开：合约 11 月后才开始",
    "SKIP_INACTIVE": "plug-in 不开：合约已停用",
    "SKIPPED_BUT_V8_BILLED": "plug-in 不开，但 Master Accounting 10 月有开单",
    "NOT_BILLED_BOTH": "两边 10 月都没开单",
    "PI_ONLY_ATP_INV": "Master Accounting 用人手发票 ATP-INV 收了同样的金额（不是 MR 单）",
    "PI_ONLY_NEW": "新合约 / 新机器：Master Accounting 10 月还没开单（多数有 10 月的 DO）",
    "PI_ONLY": "只有 plug-in 开单，Master Accounting 10 月没开",
    "V8_ONLY": "只有 Master Accounting 开单",
    "NO_OCT_READING": "Master Accounting 没有 10 月读数可用（估计读数 / 没开过单的读数）",
    "READING_RESET": "10 月读数比上期小（换机 / 归零），Master Accounting 人手处理",
    "SPECIAL_ALGO": "Master Accounting 人手用的特别算法（如 BK + CL 合并当 BK 收），plug-in 没有对应的设定",
    "MATCH_AFTER_CN": "扣掉 Master Accounting 的 credit note 后对到分（原单已用 CN 冲掉、再重开）",
    "RENTAL_DIFF": "rental 金额不同",
    "RENTAL_NOT_BILLED": "plug-in 没收 rental",
    "RENTAL_EXTRA": "plug-in 多收了 rental（Master Accounting 10 月没收这台的 rental）",
    "MIN_DIFF": "最低收费不同",
    "WAIVE_DIFF": "免租（waive）不同",
    "PRICE_DIFF": "单价不同（10 月后改过价 / Master Accounting 与 Excel 不同）",
    "COPIES_DIFF": "计费张数不同（FOC / rebate / 阶梯）",
    "METER_NOT_BILLED": "plug-in 没收这个 meter",
    "METER_EXTRA": "plug-in 收了这个 meter 的用量，Master Accounting 10 月这一行是 0（没有 waive 记录可以解释）",
    "ROUNDING": "分位差（合并行 / 四舍五入）",
    "OTHER": "其他",
    # 27/11: was FIRST_READING, whose text ("Master Accounting 当成起点") was wrong. Master Accounting billed CSSI 00000601's
    # BK normally (812 copies under the FOC of 1,000 = 0.00); the replay PACK had no previous reading because a 0.00 line
    # carries no V8 data block. stg_replay now falls back to the reading V8 billed before October (prev_src V8_TRANS),
    # so only an earlier run (--before) that still billed from the initial reading gets this label.
    "REPLAY_NO_PREV": "replay 资料的问题，不是 Master Accounting：10 月这一行 0.00（没超过 FOC），行上没有 Master Accounting 的隐藏资料块，以前的 replay 拿不到上期读数、从初始读数算起。现在 replay 用 Master Accounting 10 月前最后一张单的读数（00000601：MR2609.0917 的 74,302）",
    "RENEWED_LATER": "合约已续约，新合约期 12 月才开始；Master Accounting 10 月还在收旧合约，plug-in 12 月起收",
    "MACHINE_TERMINATED": "这台机器 Master Accounting 10 月没收（客户 Excel 标 TERMINATED，Jean 表还是 active）→ 要 Jean 确认",
    "MACHINE_NOT_BILLED": "这台机器 Master Accounting 10 月没收（新机器 / 停用中）→ 要 Jean 确认",
    "PI_ONLY_V8_DORMANT": "Master Accounting 从来没有开过单的读数，10 月也没开；plug-in 会收它的 rental / 最低收费 → 要 Jean 确认还收不收",
    "WAIVE_V8_INCONSISTENT": "Master Accounting 的 (W) 免租 10 月没照条件执行（或人手扣）→ 要 Jean 确认条件",
    "V8_DUPLICATE": "Master Accounting 同一张 rental 单开了两次（.0378 / .0378.R 一模一样）、没有 credit note 冲掉",
    "V8_MANUAL_RENTAL": "Master Accounting 人手打的 rental 单（没有 meter），算法和 meter 设定不同 → 要 Jean 确认",
    "V8_MANUAL_LINES": "Master Accounting 单上人手加的行（不是 meter 算出来的）",
    "V8_NOT_MIGRATED_CSSI": "Master Accounting 单上是没迁移的 CSSI（Jean 表已停用）的行",
    "V8_QTY_EDITED": "Master Accounting 系统算的张数和 plug-in 一样，但发票上的张数被人手改了",
    "TERMS_CHANGED_AFTER_OCT": "这个 meter 的条款 10 月后改了（Master Accounting 现在的单价 / rebate 和 10 月不同），plug-in 照现在的",
    "V8_RENEWAL_PRICE": "Master Accounting 10 月起收续约后的新租金（人手把 rental 行改成新合约的价钱），plug-in 还是旧合约的价钱 → 要客户确认新合约（价钱、开始日、期数）",
}
# 27/11: what the investigation found a contract's difference to be, where the automatic cause says less
# (only applied to the current run; the --before run keeps the label it had).
RELABEL = {"CSSI 00003208": ("V8_MANUAL_RENTAL", "V8_RENEWAL_PRICE")}
EXPLAINED = {"MATCH", "MATCH_EXCEPT_V8_EXTRA", "MATCH_AFTER_CN", "SKIP_AUTO_RETIRED", "SKIP_NOT_STARTED", "SKIP_INACTIVE",
             "NOT_BILLED_BOTH", "PI_ONLY_ATP_INV", "PI_ONLY_NEW", "NO_OCT_READING", "READING_RESET", "SPECIAL_ALGO",
             "REPLAY_NO_PREV", "RENEWED_LATER", "MACHINE_TERMINATED", "MACHINE_NOT_BILLED", "PI_ONLY_V8_DORMANT",
             "WAIVE_V8_INCONSISTENT", "V8_DUPLICATE", "V8_MANUAL_RENTAL", "ROUNDING",
             "V8_MANUAL_LINES", "V8_NOT_MIGRATED_CSSI", "V8_QTY_EDITED", "TERMS_CHANGED_AFTER_OCT", "V8_RENEWAL_PRICE"}


def D(v):
    return Decimal(str(v)) if v is not None else Decimal(0)


def q(cur, sql, *a):
    cur.execute(sql, *a)
    cols = [c[0] for c in cur.description]
    return [dict(zip(cols, r)) for r in cur.fetchall()]


BOOK = "AED_ATPNEW_REPLAY"   # the replay copy; main() sets it


NO_CONSOL = ("SELECT CAST(NULL AS bigint) AS ContractKey, CAST(NULL AS nvarchar(30)) AS ContractNo, "
             "CAST(NULL AS nvarchar(12)) AS DebtorCode WHERE 1 = 0")


def consol_sql(cur):
    """The book's active Rental Consolidations as pseudo contracts, or an empty set (a book without them)."""
    if cur.execute("SELECT OBJECT_ID(?)", BOOK + ".dbo.zSCP2_RentalConsol").fetchone()[0] is None:
        return NO_CONSOL
    return ("SELECT -rc.ConsolKey AS ContractKey, rc.ConsolCode AS ContractNo, rc.DebtorCode "
            "FROM %s.dbo.zSCP2_RentalConsol rc WHERE rc.Active = 'Y'" % BOOK)


def build(cur, prefix):
    sql = open(os.path.join(HERE, "cmp.sql"), encoding="utf-8").read().replace("{P}", prefix).replace(
        "{CONSOL}", consol_sql(cur)).replace("{BOOK}", BOOK)
    # cmp.sql is one batch: a table left by an older cmp.sql would be compiled with its old columns
    cur.execute("DROP TABLE IF EXISTS dbo.cmp_meter, dbo.cmp_contract, dbo.cmp_v8_line, dbo.cmp_mig_meter")
    cur.execute(sql)
    while cur.description is None:
        if not cur.nextset():
            break


def meter_cause(m, special, ctx=None):
    ctx = ctx or {}
    v8, pi = D(m["v8_val"]), D(m["pi_charge"])
    role, tt = (m["role"] or ""), (m["target_type"] or "")
    if special:
        return "SPECIAL_ALGO"
    if m["oct_link"] == "READING_BELOW_LAST":
        return "READING_RESET"
    # the replay pack had no previous reading for this meter (V8 billed the line at 0.00, so the line has no data block)
    # and the run billed from the initial reading. Since 27/11 the pack takes the reading V8 billed before October
    # (prev_src V8_TRANS), so this only labels an earlier run that did not have it (pi_last <> the pack's reading).
    if role in ("BK", "CL") and m["oct_inv"] and v8 == 0 and pi > 0 and (
            m["prev_reading"] is None
            or (m.get("prev_src") == "V8_TRANS" and m["pi_last"] is not None and D(m["pi_last"]) != D(m["prev_reading"]))):
        return "REPLAY_NO_PREV"
    # V8 worked out the copies (its own data block on the line) and the invoice line says something else:
    # the quantity was edited on the invoice after billing (MR2610 for 00001711: block 7,813, line 7,793)
    if role in ("BK", "CL") and m["v8_blk_usage"] is not None and m["pi_copies"] is not None \
            and D(m["pi_copies"]) == D(m["v8_blk_usage"]) and m["v8_qty"] is not None \
            and D(m["v8_qty"]) != D(m["v8_blk_usage"]):
        return "V8_QTY_EDITED"
    # the meter's terms today are not October's (rebate / price changed after October)
    if role in ("BK", "CL") and m["v8_blk_rebate"] is not None and m["cur_rebate"] is not None \
            and D(m["v8_blk_rebate"]) != D(m["cur_rebate"]):
        return "TERMS_CHANGED_AFTER_OCT"
    if m["tag"] in ctx.get("price_changed", ()) and pi != 0 and v8 != 0:
        return "TERMS_CHANGED_AFTER_OCT"
    # a meter V8 did not bill in October at all (no invoice, or linked with no line), that the plug-in does bill
    if (m["oct_inv"] is None or m["oct_link"] == "NO_LINE") and pi > 0 and v8 == 0:
        if m["tag"] in ctx.get("terminated", ()):
            return "MACHINE_TERMINATED"
        if m["tag"] not in ctx.get("billed_tags", ()):
            return "MACHINE_NOT_BILLED"
    if ctx.get("waive") and role in ("RENTAL", "WAIVE"):
        return "WAIVE_V8_INCONSISTENT"
    if abs(pi - v8) <= Decimal("0.05") and pi != 0 and v8 != 0:
        return "ROUNDING"
    if role in ("BK", "CL") or (role == "NA" and not tt.startswith("MIN") and m["is_flat"] != "Y"):
        if v8 > 0 and pi == 0:
            return "NO_OCT_READING" if not m["curr_reading"] else "METER_NOT_BILLED"
        if v8 == 0 and pi > 0:
            return "METER_EXTRA"
        if m["v8_qty"] is not None and m["pi_copies"] is not None and D(m["v8_qty"]) == D(m["pi_copies"]):
            return "PRICE_DIFF"
        return "COPIES_DIFF"
    if tt.startswith("MIN"):
        return "MIN_DIFF"
    if role == "WAIVE" or tt.startswith("WAIVE"):
        return "WAIVE_DIFF"
    if role == "RENTAL":
        if pi == 0:
            return "RENTAL_NOT_BILLED"
        if v8 == 0:
            return "RENTAL_EXTRA"
        return "RENTAL_DIFF"
    return "OTHER"


def classify(cur, prefix, relabel=True):
    contracts = q(cur, "SELECT * FROM dbo.cmp_contract")
    meters = collections.defaultdict(list)
    for m in q(cur, "SELECT * FROM dbo.cmp_meter"):
        meters[m["contract_no"]].append(m)
    skips = {r["ContractKey"]: r["Message"] for r in q(cur, f"SELECT ContractKey, Message FROM dbo.{prefix}err WHERE Message LIKE 'SKIP%'")}
    special = {r["contract_no"] for r in q(cur, "SELECT DISTINCT contract_no FROM dbo.stg_flag WHERE flag = 'SPECIAL_ALGORITHM'")}
    # October invoices outside MR, per debtor (ATP-INV etc.)
    other = collections.defaultdict(list)
    for r in q(cur, f"SELECT DebtorCode, DocNo, Total, DocDate FROM {BOOK}.dbo.IV "
                    "WHERE DocDate BETWEEN '2026-10-01' AND '2026-10-31' AND DocNo NOT LIKE 'MR%' AND Cancelled = 'F' AND Total <> 0"):
        other[r["DebtorCode"]].append((r["DocNo"], D(r["Total"])))
    starts = {r["ContractNo"]: r["ServiceStartDate"] for r in q(cur,
              f"SELECT ContractNo, ServiceStartDate FROM {BOOK}.dbo.zSCP2_Contract WHERE CreatedBy = N'MIGRATION'")}
    dos = {r["DebtorCode"] for r in q(cur, f"SELECT DISTINCT DebtorCode FROM {BOOK}.dbo.DO "
                                           "WHERE DocDate BETWEEN '2026-09-01' AND '2026-11-30' AND Cancelled = 'F'")}
    flags_by_tag = collections.defaultdict(set)
    for r in q(cur, "SELECT DISTINCT tag, flag FROM dbo.stg_flag WHERE tag IS NOT NULL"):
        flags_by_tag[r["tag"]].add(r["flag"])
    terminated = {t for t, f in flags_by_tag.items() if "EXCEL_TERMINATED" in f}
    price_changed = {t for t, f in flags_by_tag.items() if "PRICE_CHANGED_AFTER_OCT" in f}
    billed_tags = {r["tag"] for r in q(cur, "SELECT DISTINCT target_tag AS tag FROM dbo.stg_meter WHERE oct_inv IS NOT NULL")}
    waive_contracts = {r["contract_no"] for r in q(cur, "SELECT DISTINCT contract_no FROM dbo.stg_meter WHERE waive_kind IS NOT NULL")}
    dormant = {r["contract_no"] for r in q(cur,
               "SELECT DISTINCT contract_no FROM dbo.stg_flag WHERE flag = 'NO_V8_READING'")}
    # an invoice and its ".R" twin with the same lines and amount (MR2610.0378 / .0378.R)
    dup_inv = {r["contract_no"]: D(r["amt"]) for r in q(cur, """
        WITH i AS (SELECT contract_no, inv_no, SUM(amount) AS amt, COUNT(*) AS n FROM dbo.cmp_v8_line
                   WHERE contract_no IS NOT NULL GROUP BY contract_no, inv_no)
        SELECT a.contract_no, a.amt FROM i a JOIN i b ON b.contract_no = a.contract_no AND b.inv_no = a.inv_no + '.R'
         AND b.amt = a.amt AND b.n = a.n AND a.amt <> 0""")}
    # an October MR invoice that a sales credit note reversed in full (MR2610.0378 by DCN 00001845, re-issued as
    # .0378.R): its lines no longer count. Partial CNs (cents, over-charges) are left as they are.
    cn_full = {r["iv_no"]: r["cn_no"] for r in q(cur, f"""
        SELECT iv.DocNo AS iv_no, MIN(cn.DocNo) AS cn_no
        FROM {BOOK}.dbo.ARCN cn
        JOIN {BOOK}.dbo.ARCNKnockOff k ON k.DocKey = cn.DocKey
        JOIN {BOOK}.dbo.ARInvoice iv ON iv.DocKey = k.KnockOffDocKey
        WHERE iv.DocNo LIKE 'MR2610.%' AND cn.Cancelled = 'F' AND cn.JournalType = 'SALES' AND cn.SourceType = 'CN'
        GROUP BY iv.DocNo, iv.NetTotal HAVING ABS(SUM(k.Amount) - iv.NetTotal) < 0.005""")}
    cn_rev = collections.defaultdict(lambda: [Decimal(0), set()])
    for r in q(cur, "SELECT contract_no, inv_no, amount FROM dbo.cmp_v8_line WHERE contract_no IS NOT NULL"):
        if r["inv_no"] in cn_full:
            cn_rev[r["contract_no"]][0] += D(r["amount"])
            cn_rev[r["contract_no"]][1].add("%s 已用 %s 冲掉" % (r["inv_no"], cn_full[r["inv_no"]]))
    manual_rental = {r["contract_no"] for r in q(cur,
               "SELECT DISTINCT contract_no FROM dbo.cmp_v8_line WHERE cls = 'MANUAL' AND acc = '5005' AND ISNULL(amount,0) <> 0")}

    out = []
    for c in contracts:
        cno = c["contract_no"]
        v8, pi, core = D(c["v8_amt"]), D(c["pi_amt"]), D(c["core_diff"])
        diff = pi - v8
        causes = collections.Counter()
        note = ""
        if c["ContractKey"] in skips:
            kind = skips[c["ContractKey"]].split(" ", 1)[1] if " " in skips[c["ContractKey"]] else "SKIP"
            status = "SKIPPED_BUT_V8_BILLED" if c["v8_inv"] > 0 else "SKIP_" + kind
            if c["v8_inv"] > 0 and kind == "NOT_STARTED":
                status = "RENEWED_LATER"
                note = "合约开始日 %s" % str(starts.get(cno))[:10]
            elif c["v8_inv"] > 0:
                causes[status] += abs(diff)
        elif c["v8_inv"] == 0 and c["pi_inv"] == 0:
            status = "NOT_BILLED_BOTH"
        elif abs(diff) < CENT:
            status = "MATCH"
        elif cno in cn_rev and abs(diff + cn_rev[cno][0]) < CENT:
            status = "MATCH_AFTER_CN"
            note = "；".join(sorted(cn_rev[cno][1]))
        elif abs(core) < CENT:
            status = "MATCH_EXCEPT_V8_EXTRA"
            causes["V8_MANUAL_LINES"] += abs(D(c["v8_manual"]))
            causes["V8_NOT_MIGRATED_CSSI"] += abs(D(c["v8_notmig"]))
            note = "人手行 %.2f / 没迁移的 CSSI %.2f" % (c["v8_manual"], c["v8_notmig"])
        elif c["v8_inv"] == 0:
            hits = [d for d, t in other.get(c["debtor"], []) if t == pi]
            if hits:
                status = "PI_ONLY_ATP_INV"
                note = ", ".join(hits)
            elif (starts.get(cno) and str(starts[cno])[:10] >= "2026-09-01") or c["debtor"] in dos:
                status = "PI_ONLY_NEW"
                note = "开始日 %s" % (str(starts.get(cno))[:10] if starts.get(cno) else "-")
            elif cno in dormant:
                status = "PI_ONLY_V8_DORMANT"
            else:
                status = "PI_ONLY"
        elif c["pi_inv"] == 0:
            status = "V8_ONLY"
        elif cno in dup_inv and abs(diff + dup_inv[cno]) < CENT:
            status = "V8_DUPLICATE"
            note = "Master Accounting 多开了 %.2f" % dup_inv[cno]
        else:
            status = "DIFF"
        if status in ("DIFF", "V8_ONLY", "PI_ONLY"):
            ctx = {"terminated": terminated, "billed_tags": billed_tags, "waive": cno in waive_contracts,
                   "price_changed": price_changed}
            for m in meters.get(cno, []):
                md = D(m["pi_charge"]) - D(m["v8_val"])
                if abs(md) >= CENT:
                    causes[meter_cause(m, cno in special, ctx)] += abs(md)
            extra = D(c["v8_manual"]) + D(c["v8_notmig"])
            if extra != 0:
                if cno in manual_rental and c["v8_manual"]:
                    causes["V8_MANUAL_RENTAL"] += abs(extra)
                else:
                    causes["V8_MANUAL_LINES" if c["v8_manual"] else "V8_NOT_MIGRATED_CSSI"] += abs(extra)
            if not causes:
                causes["ROUNDING" if abs(diff) <= Decimal("0.10") else "OTHER"] += abs(diff)
        main = causes.most_common(1)[0][0] if causes else status
        if status == "DIFF" and main in ("V8_MANUAL_LINES", "V8_NOT_MIGRATED_CSSI") and len(causes) == 1:
            main = "MATCH_EXCEPT_V8_EXTRA"
        if relabel and cno in RELABEL and main == RELABEL[cno][0]:
            main = RELABEL[cno][1]
        out.append(dict(c, status=status, cause=main if status in ("DIFF", "V8_ONLY", "PI_ONLY") else status,
                        causes=", ".join("%s %.2f" % (k, v) for k, v in causes.most_common()), note=note,
                        explained=(main if status in ("DIFF", "V8_ONLY", "PI_ONLY") else status) in EXPLAINED))
    return out


def line_checks(cur, prefix):
    res = {}
    # account by item group
    res["acc"] = q(cur, f"""SELECT CASE WHEN ItemCode LIKE 'RA[_]%' THEN 'RA_n' WHEN ItemCode LIKE 'MIN[_]%' THEN 'MIN_n'
                                     WHEN ItemCode LIKE 'MR[_]%' THEN ItemCode ELSE 'other' END AS kind, AccNo,
                                COUNT(*) AS lines, SUM(SubTotal) AS amount FROM dbo.{prefix}line
                         GROUP BY CASE WHEN ItemCode LIKE 'RA[_]%' THEN 'RA_n' WHEN ItemCode LIKE 'MIN[_]%' THEN 'MIN_n'
                                     WHEN ItemCode LIKE 'MR[_]%' THEN ItemCode ELSE 'other' END, AccNo ORDER BY kind""")
    # tax: per rental meter, what V8 charged in October vs what the plug-in line carries
    res["tax"] = q(cur, f"""
        WITH pt AS (SELECT DISTINCT l.ContractKey, l.ItemCode, l.TaxCode FROM dbo.{prefix}line l)
        SELECT ISNULL(NULLIF(m.oct_tax, 'None'), '(none)') AS v8_tax, ISNULL(NULLIF(pt.TaxCode, ''), '(none)') AS pi_tax,
               CASE WHEN m.role = 'RENTAL' THEN 'rental' ELSE 'meter' END AS kind, COUNT(*) AS meters
        FROM dbo.cmp_meter m
        JOIN dbo.{prefix}meter rm ON rm.ItemMeterKey = m.ItemMeterKey AND rm.Billable = 'Y'
        JOIN pt ON pt.ContractKey = rm.ContractKey AND pt.ItemCode = rm.ACItemCode
        WHERE m.oct_inv IS NOT NULL AND ISNULL(m.v8_val, 0) <> 0
        GROUP BY ISNULL(NULLIF(m.oct_tax, 'None'), '(none)'), ISNULL(NULLIF(pt.TaxCode, ''), '(none)'),
                 CASE WHEN m.role = 'RENTAL' THEN 'rental' ELSE 'meter' END ORDER BY kind, meters DESC""")
    # item code: the meter's invoice item vs the V8 -> Jean mapping
    res["item"] = q(cur, """SELECT CASE WHEN m.pi_item = s.new_code THEN 'same' ELSE 'different' END AS result, COUNT(*) AS meters
                            FROM dbo.cmp_meter m JOIN dbo.stg_meter s ON s.meter_id = m.old_key
                            WHERE m.pi_item IS NOT NULL GROUP BY CASE WHEN m.pi_item = s.new_code THEN 'same' ELSE 'different' END""")
    res["item_bad"] = q(cur, """SELECT TOP 20 m.contract_no, m.tag, s.v8_stock, s.new_code, m.pi_item FROM dbo.cmp_meter m
                                JOIN dbo.stg_meter s ON s.meter_id = m.old_key WHERE m.pi_item IS NOT NULL AND m.pi_item <> s.new_code""")
    # rental n of n/N
    rows = q(cur, "SELECT contract_no, tag, v8_n, pi_name FROM dbo.cmp_meter WHERE role = 'RENTAL' AND v8_n IS NOT NULL AND pi_name IS NOT NULL")
    nn = collections.Counter()
    bad = []
    for r in rows:
        mo = re.search(r"\((\d+)\s*/\s*(\d+)\)", r["pi_name"] or "")
        if not mo:
            nn["plug-in 没印 n/N"] += 1
            continue
        if int(mo.group(1)) == int(r["v8_n"]):
            nn["n 一样"] += 1
        else:
            nn["n 不同"] += 1
            bad.append(r)
    res["nn"] = nn
    res["nn_bad"] = bad[:20]
    return res


def headline(rows):
    billed = [r for r in rows if r["v8_inv"] > 0]
    ok = [r for r in rows if r["ok629"]]
    okb = [r for r in ok if r["v8_inv"] > 0]
    match = lambda r: r["status"] in ("MATCH", "MATCH_EXCEPT_V8_EXTRA", "MATCH_AFTER_CN")  # noqa: E731
    same_st = ("MATCH", "MATCH_EXCEPT_V8_EXTRA", "MATCH_AFTER_CN", "NOT_BILLED_BOTH", "SKIP_AUTO_RETIRED",
               "SKIP_NOT_STARTED", "SKIP_INACTIVE")
    same = [r for r in rows if r["status"] in same_st]
    return dict(
        contracts=len(rows), v8_billed=len(billed),
        all_same=len(same), all_explained=sum(1 for r in rows if r["explained"] and r["status"] not in same_st),
        all_open=sum(1 for r in rows if not r["explained"]),
        billed_exact=sum(1 for r in billed if r["status"] == "MATCH"),
        billed_match=sum(1 for r in billed if match(r)),
        billed_explained=sum(1 for r in billed if r["explained"]),
        ok629=len(ok), ok629_billed=len(okb),
        ok629_exact=sum(1 for r in okb if r["status"] == "MATCH"),
        ok629_match=sum(1 for r in okb if match(r)),
        ok629_explained=sum(1 for r in okb if r["explained"]),
        v8_total=sum(D(r["v8_amt"]) for r in rows), pi_total=sum(D(r["pi_amt"]) for r in rows),
        v8_mig=sum(D(r["v8_mig"]) for r in rows),
        same_inv=sum(1 for r in billed if match(r) and r["v8_inv"] == r["pi_inv"]),
        diff_inv=sum(1 for r in billed if match(r) and r["v8_inv"] != r["pi_inv"]),
    )


def arg(name, default=None):
    for a in sys.argv[1:]:
        if a.startswith("--" + name + "="):
            return a.split("=", 1)[1]
    return default


def exists(cur, table):
    return cur.execute("SELECT OBJECT_ID(?)", "dbo." + table).fetchone()[0] is not None


def run_info(cur, prefix):
    """The latest run of these tables (replay.exe adds a {prefix}run row per run): book, plug-in version."""
    if not exists(cur, prefix + "run"):
        return {}
    r = q(cur, f"SELECT TOP 1 Book, PluginVersion, RunAt FROM dbo.{prefix}run ORDER BY RunAt DESC")
    return r[0] if r else {}


def doc_amounts(cur, prefix):
    """contract_no -> (invoices, total) of a doc run, for the contracts of the replay copy."""
    if not exists(cur, prefix + "inv"):
        return {}
    return {r["ContractNo"]: (r["n"], D(r["tot"])) for r in q(cur, f"""
        SELECT i.ContractNo, COUNT(*) AS n, SUM(i.Total) AS tot FROM dbo.{prefix}inv i
        WHERE i.ContractKey < 0 OR i.ContractKey IN (SELECT ContractKey FROM {BOOK}.dbo.zSCP2_Contract) GROUP BY i.ContractNo""")}


def fast_vs_doc(cur, doc="rp_", fast="rpf_"):
    """For every contract the doc run built: the same invoices, total and charge lines (item, amount, tax code,
    account) in the fast run? Both runs must be of the same plug-in on the same copy."""
    keys = [r["ContractKey"] for r in q(cur, f"SELECT DISTINCT ContractKey FROM dbo.{doc}meter "
                                              f"WHERE ContractKey < 0 OR ContractKey IN (SELECT ContractKey FROM {BOOK}.dbo.zSCP2_Contract)")]
    if not keys:
        return None

    def per(prefix):
        inv = collections.defaultdict(lambda: [0, Decimal(0)])
        for r in q(cur, f"SELECT ContractKey, Total FROM dbo.{prefix}inv"):
            inv[r["ContractKey"]][0] += 1
            inv[r["ContractKey"]][1] += D(r["Total"])
        lines = collections.defaultdict(collections.Counter)
        for r in q(cur, f"SELECT ContractKey, ItemCode, SubTotal, ISNULL(TaxCode,'') AS TaxCode, AccNo FROM dbo.{prefix}line"):
            lines[r["ContractKey"]][(r["ItemCode"], D(r["SubTotal"]).quantize(Decimal("0.01")), r["TaxCode"], r["AccNo"])] += 1
        return inv, lines
    di, dl = per(doc)
    fi, fl = per(fast)
    names = {r["ContractKey"]: r["ContractNo"] for r in q(cur, f"SELECT ContractKey, ContractNo FROM {BOOK}.dbo.zSCP2_Contract "
                                                            f"UNION ALL SELECT ContractKey, ContractNo FROM ({consol_sql(cur)}) x")}
    res = dict(contracts=len(keys), invoices=sum(di[k][0] for k in keys), same_inv=0, same_total=0, lines=0, same_lines=0,
               diffs=[])
    for k in keys:
        res["same_inv"] += di[k][0] == fi[k][0]
        same_t = abs(di[k][1] - fi[k][1]) < CENT
        res["same_total"] += same_t
        n = sum(dl[k].values())
        res["lines"] += n
        res["same_lines"] += sum((dl[k] & fl[k]).values())
        if not same_t or dl[k] != fl[k]:
            res["diffs"].append((names.get(k, k), di[k][1], fi[k][1]))
    return res


STATUS_CN = {
    "MATCH": "对到分",
    "MATCH_AFTER_CN": "对到分（扣掉 credit note 后）",
    "MATCH_EXCEPT_V8_EXTRA": "对上（Master Accounting 另有人手行）",
    "NOT_BILLED_BOTH": "两边都不开",
    "SKIP_AUTO_RETIRED": "两边都不开（合约已过期）",
    "SKIP_NOT_STARTED": "两边都不开（合约还没开始）",
}


def status_cn(r):
    if r is None:
        return "-"
    if r["status"] in STATUS_CN:
        return STATUS_CN[r["status"]]
    return ("原因清楚：" if r["explained"] else "还没解释：") + r["cause"]


# The contracts the customer's answers (26/11) are about, in the order of the request.
ANSWERS = [
    ("CSSI 3752", "机器 00001554 绘图机：读数 ÷ 8 再收。改用 meter type MR_PLO_A1（item 还是 MR_PLO，UsageDivisor 8，四舍五入）"),
    ("CSSI 3856", "机器 00001833 CL：客户锁了彩色，技术员测试印的不收。复本上记 waive 32 张（15/10）"),
    ("CSSI 3664", "整笔 rental：1.5.0.16 的发票文件开成 0.00，1.5.0.17 修好"),
    ("CSSI 3770", "整笔 rental：同上"),
    ("CSSI 3882", "整笔 rental：同上"),
    ("CSSI 3909", "MR2610.0378 已用 DCN 00001845 冲掉、重开 .0378.R（没有改）"),
    ("CSSI 3629", "合起来的 meter，免费张数每台各自算（没有改）"),
    ("CSSI 3906", "同上（没有改）"),
    ("CSSI 3628", "同上（没有改）"),
    ("CSSI 00001430", "Master Accounting 10 月没照自己的 (W) 免租条件；客户还没回复，照旧"),
]

# Why a contract outside ANSWERS changed between the two runs (filled in after checking each one).
CHANGE_NOTES = {}


def money(v):
    return "-" if v is None else "{:,.2f}".format(v)


def answers_section(rows, before, doc_now, doc_before, h, hb, ver, ver_before):
    """The table at the top of the report: per answered contract, Master Accounting vs both plug-in versions.
    Amounts are the real AutoCount documents (doc run) when there is one, else the fast run."""
    now = {r["contract_no"]: r for r in rows}
    old = {r["contract_no"]: r for r in before} if before else {}
    md, sheet = [], []
    md.append("## 客户回复以后：plug-in %s → %s\n" % (ver_before, ver))
    if hb:
        md.append("全部 %d 个合约，一样 / 原因清楚 / 还没解释：%s 是 %d / %d / %d，%s 是 **%d / %d / %d**。\n" % (
            h["contracts"], ver_before, hb["all_same"], hb["all_explained"], hb["all_open"],
            ver, h["all_same"], h["all_explained"], h["all_open"]))
    md.append("| 合约 | 客户回复 / 这次做了什么 | Master Accounting | %s | %s | %s 结果 |" % (ver_before, ver, ver))
    md.append("|---|---|---|---|---|---|")
    head = ["合约", "客户回复 / 这次做了什么", "Master Accounting", ver_before + "（发票文件）", ver_before + "（快速算法）",
            ver + "（发票文件）", ver + "（快速算法）", ver + " 结果", ver_before + " 结果"]
    new_gap, old_gap = [], []
    for cno, what in ANSWERS:
        r, b = now.get(cno), old.get(cno)
        v8 = D(r["v8_amt"]) if r else None
        v8_txt = money(v8)
        if r and r["status"] == "MATCH_AFTER_CN":
            v8_txt += "（扣 CN 后 %s）" % money(D(r["pi_amt"]))   # matched after the CN: what is left = the plug-in's
        d_old = doc_before.get(cno, (None, None))[1]
        f_old = D(b["pi_amt"]) if b else None
        d_new = doc_now.get(cno, (None, None))[1]
        f_new = D(r["pi_amt"]) if r else None
        old_txt = money(d_old if d_old is not None else f_old)
        if d_old is not None and f_old is not None and abs(d_old - f_old) >= CENT:
            old_txt += "（快速算法 %s）" % money(f_old)
            old_gap.append(cno)
        new_txt = money(d_new if d_new is not None else f_new)
        if d_new is not None and f_new is not None and abs(d_new - f_new) >= CENT:
            new_txt += "（快速算法 %s）" % money(f_new)
            new_gap.append(cno)
        if d_new is None:
            new_txt += "（快速算法）"
        md.append("| %s | %s | %s | %s | %s | %s |" % (cno, what, v8_txt, old_txt, new_txt, status_cn(r)))
        sheet.append([cno, what, float(v8) if v8 is not None else None,
                      float(d_old) if d_old is not None else None, float(f_old) if f_old is not None else None,
                      float(d_new) if d_new is not None else None, float(f_new) if f_new is not None else None,
                      status_cn(r), status_cn(b)])
    md.append("")
    note = ("金额是每个合约 10 月的合计（不含税），%s / %s 两栏是 AutoCount 真的发票文件（BuildInvoice，不存档）。" % (ver_before, ver)
            + ("%s 的快速算法和发票文件一样。" % ver if not new_gap else
               "%s 的快速算法和发票文件不同的：%s（括号里是快速算法）。" % (ver, "、".join(new_gap))))
    if old_gap:
        note += ("%s 的快速算法本来就算对 %s（所以上一版报告是「对到分」），开错的是真的发票文件（括号里是快速算法）。"
                 % (ver_before, "、".join(old_gap)))
    md.append(note + "\n")
    changed = []
    if before:
        for cno, r in now.items():
            b = old.get(cno)
            if b is None or abs(D(r["pi_amt"]) - D(b["pi_amt"])) >= CENT or r["status"] != b["status"] or r["cause"] != b["cause"]:
                changed.append((cno, b, r))
        answered = {c for c, _ in ANSWERS}
        others = [c for c in changed if c[0] not in answered]
        md.append("其他合约（快速算法，全部 %d 个）：" % len(rows) + (
            "%s 和 %s 的金额、状态都一样。\n" % (ver_before, ver) if not others else "有 %d 个变了：\n" % len(others)))
        if others:
            md.append("| 合约 | %s | %s | 为什么 |\n|---|---|---|---|" % (ver_before, ver))
            for cno, b, r in sorted(others):
                md.append("| %s | %s %s | %s %s | %s |" % (cno, money(D(b["pi_amt"])) if b else "-", status_cn(b),
                                                          money(D(r["pi_amt"])), status_cn(r), CHANGE_NOTES.get(cno, "要查")))
            md.append("")
    return md, (head, sheet), changed


def extra_md(fvd, ver, book):
    """Written under the summary: how the result was checked, and what changed in the mapping to get there."""
    if fvd:
        diffs = "；".join("%s 发票文件 %s / 快速 %s" % (c, money(a), money(b)) for c, a, b in fvd["diffs"])
        check = ("用 `ScpInvoiceBuilder.BuildInvoice` 建真的 AutoCount 发票文件（不存档）的 %d 个合约（%d 张单），和整批用的快速算法比："
                 "发票张数 %d / %d 一样，合约总额 %d / %d 一样，发票行（item、金额、税码、科目）%d / %d 一样。%s\n"
                 % (fvd["contracts"], fvd["invoices"], fvd["same_inv"], fvd["contracts"], fvd["same_total"], fvd["contracts"],
                    fvd["same_lines"], fvd["lines"], ("不同的：" + diffs + "。") if diffs else
                    "所以整批结果就是 plug-in %s 真的会开出来的单（包括 ÷ 8、waive 和整笔 rental）。" % ver))
    else:
        check = "这一轮没有跑真的发票文件。\n"
    return """
## 两种算法互相核对（%s，快速算法 vs AutoCount 真的发票文件，复本 %s）

%s
另外：在这台电脑上 AutoCount 建一张 meter 单要 5-15 秒（每一行明细约 150 毫秒，读数说明行占大部分），1,600 张要几个小时。正式切换前要在客户电脑量一次。

## 之前改的 mapping（02b_target.sql，已写进 AED_ATPNEW）

1. 合并合约：Master Accounting 10 月一个原 CSSI 一张单的，每台机器的 Bill Group = 原 CSSI 号码（155 个合约、930 台机器）。
2. 最低收费：10 月发票行有读数区块、或金额小于最低额的 → 补差额（MinimumCharges，单价 0），18 个；其余照 Master Accounting 固定收。
3. 一个 rental meter 收几台：用 10 月整行金额；Master Accounting 人手单用 code 里的台数（16 个 meter）。
4. 已过到期日、10 月还在开单的机器：机器本身也用暂定到期日（不只合约），不然预付 rental 会停收。
5. 同一台机器两个 rental：留 10 月真的收钱的那个；(W) rental 重复的不迁（3 个）。
6. .R / .C 整笔收 rental 的合约：机器自己 10 月没收的 rental 不迁（10 个）。
7. Jean 表多一个点的号码（1781.C.）重复的 meter 不迁。
8. 起始读数：按 Master Accounting 最后一张发票取，不按读数日期（Master Accounting 有 1899、8024 年的日期，原本会拿到 2024 年的旧读数）；日期不合理的用发票日期。
9. 新 item 的描述去掉「( /36)」，免得发票印成「MONTHLY RENTAL ( /60) (36/60)」。
10. 客户不在 24/11 备份里的合约（CSSI 00003595 / 3000-P0103）不迁，等新备份。

## 26/11 上午

11. 合起来的 meter、免费张数每台各自算：Master Accounting 的 .C 只有一个合起来的 BK / CL meter，但 FOC（和 rebate 去小数）是每台机器各自的。
    规则：合约 2 台以上机器、每台都有自己的 PUMS 读数（客户 Excel「DATA PUMS OR MANUAL METER」），而且「每台各自算」才对得上 10 月发票张数 →
    拆成每台机器自己的 meter（.C 的单价、rebate；机器自己的 FOC 和读数），.C 那个不迁。3 个合约：CSSI 3629 ARENA STABIL、CSSI 3906 SKY ACTIVE、CSSI 3628。
    其他 10 个「每台有 FOC」的合并合约，Master Accounting 本来就是每台一个 meter，不用改。
    起始读数用机器 10 月的 PUMS 读数（Master Accounting 没有每台机器的读数）。plug-in 的 rebate 本来就是每台机器各自去小数（ScpInvoiceBuilder，NewMoneyRules），和 ATP 的 Excel 一样。
12. Credit note：10 月 MR 单被 Master Accounting 的销售 credit note 整张冲掉的有 3 张（MR2610.0378、0121、1115），这些单不算；
    另外 18 张有部分 CN（多数是几分钱到 RM 19 的调整，13 张是 3000-A0350 JPNJ；较大的是 MR2610.0774 434.60、1654 1,526.21、1196 215.32、1033 137.80），没有扣。
    MR2610.0218 是押金抵付（JV），不是冲单。

## 26/11 下午：客户回复以后（plug-in %s）

13. 绘图机读数 ÷ 8（CSSI 3752，机器 00001554）：客户同意由系统来除。新增 meter type MR_PLO_A1（item 还是 MR_PLO，UsageDivisor 8，四舍五入），
    只有这台的 meter 改用它，单价、免费 100 张照旧在 meter 上；其余 19 个绘图机 meter 还是 MR_PLO。
    UsageDivisor 这一栏要装了 1.5.0.17 才有，所以是 phase 3 另外一步：`phase3\\04_after_1_5_0_17.sql`（每次重新 load 以后也要再跑一次）。
    这次只在复本 %s 跑过，AED_ATPNEW 还没有（1.5.0.17 还没装）。
14. 测试印的彩色不收（CSSI 3856，机器 00001833 CL）：客户锁了彩色。1.5.0.17 有 waive 记录（zSCP2_MeterWaive：日期、张数、原因），开单时自动扣掉。
    复本上记了一笔 15/10/2026、32 张、「Colour locked by customer - technician test prints」（`replay\\waive_replay.sql`），只给这次重算用；
    上线以后由 admin 自己在 Readings & Waives 记，不是迁移步骤。
15. 整笔 rental 开成 0（CSSI 3664、3770、3882）：1.5.0.17 先设 UOM 再填数量 / 单价，真的发票文件对了（这次没有改 plug-in）。
16. CSSI 00001430（WAIVE_V8_INCONSISTENT −150.00）照旧：plug-in 照 (W) 条件算是对的，是 Master Accounting 10 月漏了自己的 waive；客户还没回复。

## Master Accounting 10 月没有归到迁移合约的单：15,828.12

MR2610.0001（S0140，MDKT rental，没有 CSSI）9,500.00、MR2610.0469 BIS rebate 2,577.56、MR2610.1654（CSSI 00003512）2,185.23、
其余是 Jean 已停用的 CSSI（1481.C、1986、1660、2076、613）。
""" % (ver, book, check, ver, book)


def main():
    global BOOK
    mode = sys.argv[1] if len(sys.argv) > 1 and not sys.argv[1].startswith("--") else "fast"
    doc_prefix = arg("doc-prefix", "rp_")
    prefix = arg("prefix", doc_prefix if mode == "doc" else "rpf_")
    cn = pyodbc.connect(CONN, autocommit=True)
    cur = cn.cursor()
    info = run_info(cur, prefix)
    BOOK = arg("book", info.get("Book") or "AED_ATPNEW_REPLAY")
    book_now = BOOK
    ver = info.get("PluginVersion") or "1.5.0.16"
    print(f"book {BOOK}, plug-in {ver} ({prefix}*)")

    # an earlier version's fast run on the same copy, classified the same way first (cmp_* is rebuilt after)
    before_prefix = arg("before")
    before, hb, ver_before = None, None, None
    if before_prefix:
        # classified against the book that run was made on (it has no consolidations of its own)
        BOOK = run_info(cur, before_prefix).get("Book") or book_now
        build(cur, before_prefix)
        before = classify(cur, before_prefix, relabel=False)
        hb = headline(before)
        ver_before = run_info(cur, before_prefix).get("PluginVersion") or "before"
        print(f"before ({before_prefix}*, {ver_before} on {BOOK}): same {hb['all_same']} / explained {hb['all_explained']} / open {hb['all_open']}")
        BOOK = book_now

    build(cur, prefix)
    rows = classify(cur, prefix)
    h = headline(rows)
    for k, v in h.items():
        print(f"{k:>18}  {v}")
    agg = collections.defaultdict(lambda: [0, Decimal(0), 0])
    for r in rows:
        if r["status"] in ("MATCH",):
            continue
        a = agg[r["cause"]]
        a[0] += 1
        a[1] += D(r["pi_amt"]) - D(r["v8_amt"])
        a[2] += 1 if r["ok629"] else 0
    print()
    for k, (n, amt, ok) in sorted(agg.items(), key=lambda kv: -abs(kv[1][1])):
        print(f"  {k:<24} {n:>4}  ok629 {ok:>3}  {amt:>12.2f}  {CAUSE_CN.get(k, '')}")
    checks = line_checks(cur, prefix)
    print()
    for r in checks["acc"]:
        print("  acc", r)
    for r in checks["tax"]:
        print("  tax", r)
    print("  item", checks["item"])
    print("  n/N", dict(checks["nn"]))

    fvd = fast_vs_doc(cur, doc_prefix, prefix) if mode == "fast" and exists(cur, doc_prefix + "inv") else None
    if fvd:
        print("\nfast vs doc:", {k: v for k, v in fvd.items() if k != "diffs"}, fvd["diffs"][:10])
    top_md, top_sheet = None, None
    consol = arg("answers") == "consol"
    renew = arg("answers") == "renew"
    replace = arg("answers") == "replace"
    extra_sheets = []
    if before is not None and replace:
        import replace_report  # noqa: E402
        top_md, top_sheet, extra_sheets = replace_report.section(
            cur, BOOK, prefix, doc_prefix, rows, before, h, hb, ver, ver_before,
            doc_amounts(cur, doc_prefix), doc_amounts(cur, arg("before-doc", "")) if arg("before-doc") else {},
            status_cn, money, D, CENT)
        print()
        print("\n".join(top_md))
    elif before is not None and renew:
        import renew_report  # noqa: E402
        top_md, top_sheet, extra_sheets = renew_report.section(
            cur, BOOK, prefix, doc_prefix, rows, before, h, hb, ver, ver_before,
            doc_amounts(cur, doc_prefix), doc_amounts(cur, arg("before-doc", "")) if arg("before-doc") else {},
            status_cn, money, D, CENT)
        print()
        print("\n".join(top_md))
    elif before is not None and consol:
        import consol_report  # noqa: E402
        top_md, top_sheet, extra_sheets = consol_report.section(
            cur, BOOK, prefix, doc_prefix, rows, before, h, hb, ver, ver_before,
            doc_amounts(cur, doc_prefix), doc_amounts(cur, arg("before-doc", "")) if arg("before-doc") else {},
            status_cn, money, D, CENT)
        print()
        print("\n".join(top_md))
    elif before is not None:
        top_md, top_sheet, changed = answers_section(rows, before, doc_amounts(cur, doc_prefix),
                                                     doc_amounts(cur, arg("before-doc", "")) if arg("before-doc") else {},
                                                     h, hb, ver, ver_before)
        print()
        print("\n".join(top_md))
    if "--report" in sys.argv:
        import report  # noqa: E402
        ex = EXAMPLES
        if consol:
            import consol_report  # noqa: E402
            ex = consol_report.EXAMPLES + EXAMPLES
        if renew:
            import consol_report  # noqa: E402
            import renew_report  # noqa: E402
            ex = renew_report.EXAMPLES + consol_report.EXAMPLES + EXAMPLES
        if replace:
            import consol_report  # noqa: E402
            import renew_report  # noqa: E402
            import replace_report  # noqa: E402
            ex = replace_report.EXAMPLES + renew_report.EXAMPLES + consol_report.EXAMPLES + EXAMPLES
        base = report.write(rows, h, agg, checks, mode, CAUSE_CN, REPORTS, ex,
                            version=ver + (" + Rental Consolidation + Renew + Replace Machine（都没发布）" if replace else
                                           " + Rental Consolidation + Renew（都没发布）" if renew else
                                           " + Rental Consolidation（没发布）" if consol else ""), book=BOOK,
                            suffix=arg("suffix", ""), top_md=top_md, top_sheet=top_sheet)
        if replace:
            import replace_report  # noqa: E402
            text = replace_report.extra_md(fvd, ver, BOOK, money)
        elif renew:
            import renew_report  # noqa: E402
            text = renew_report.extra_md(fvd, ver, BOOK, money, renew_report.DOC_TEST)
        elif consol:
            import consol_report  # noqa: E402
            text = consol_report.extra_md(fvd, ver, BOOK, money)
        else:
            text = extra_md(fvd, ver, BOOK)
        with open(base + ".md", "a", encoding="utf-8") as f:
            f.write(text)
        from openpyxl import load_workbook
        wb = load_workbook(base + ".xlsx")
        ws = wb.create_sheet("核对与修正", 2 if top_sheet else 1)
        for line in text.strip().splitlines():
            ws.append([line.lstrip("# ").strip()])
        ws.column_dimensions["A"].width = 160
        if extra_sheets:
            import consol_report  # noqa: E402
            consol_report.add_sheets(wb, extra_sheets, 3 if top_sheet else 2)
        wb.save(base + ".xlsx")
        print("written", base + ".xlsx / .md")


# One worked example per main cause (checked line by line during phase 4).
EXAMPLES = [
    ["对到分", "CSSI 00000029",
     "MR2610.0765 = 760.66。plug-in：rental RA_60「MONTHLY RENTAL (36/60) NOV 2026」265.00，SV-6，科目 5005；"
     "BK 8,482 × 0.03 = 254.46、CL 536 × 0.45 = 241.20，没有税，科目 5002。合计 760.66，一分不差。"],
    ["迁移规则修正：最低收费补差额", "CSSI 00002140",
     "Master Accounting MR2610.1529 的「MINIMUM RM 400 OF COMMITTED PRINT CHARGES (17/24)」印 0.00，因为 BK 329.72 + CL 1,909.50 已超过 400。"
     "原本照「固定另收」迁移会多收 400。现在按 10 月发票行判断（有读数区块 / 金额小于最低额 = 补差额），18 个 MIN meter 设成补差额，金额对上。"],
    ["迁移规则修正：一个 rental meter 收几台", "CSSI 3643",
     "Master Accounting MR2610.1333「RENTAL HSI - 13 UNIT MEDIUM DUTY」= 13 × 441.75 = 5,742.75，原本只迁了单价 441.75。"
     "现在 meter 带 10 月整行金额（Master Accounting 人手单则用 code 里的台数，如 MR2610.0004「RA-34 UNIT」34 × 288），16 个 meter，要 Jean 指定是哪几台才拆回每台。"],
    ["迁移规则修正：合并合约一 CSSI 一张单", "CSSI 3681",
     "52 个原 CSSI 合成一个合约，Master Accounting 10 月开 52 张单；原本迁成 1 张。现在每台机器的 Bill Group = 原 CSSI 号码，plug-in 照样开 52 张（155 个合并合约）。"],
    ["不是迁移错误：Master Accounting 人手改张数", "CSSI 00001711",
     "Master Accounting 系统算的 BK 是 76,148 − 68,335 = 7,813 张（发票行的读数区块），plug-in 也是 7,813 × 0.025 = 195.33；"
     "但 Master Accounting 发票上的张数被改成 7,793（194.83）。同类 6 个合约，列给 Jean。"],
    ["客户回复后对上：绘图机读数 ÷ 8", "CSSI 3752",
     "机器 CSSI 00001554 是绘图机（Canon TM-5300），meter 数 A4，Master Accounting 按 A1 收：PUMS 读数 101,618 − 96,195 = 5,423，"
     "同事人手 ÷ 8 = 678，扣 100 免费 = 578 × 3.00 = 1,734.00（MR2610.1577「678 (5423/8)」）。客户同意由系统来除："
     "这台的 meter 改用 meter type MR_PLO_A1（item 还是 MR_PLO，UsageDivisor 8，四舍五入；phase3\\04_after_1_5_0_17.sql）。"
     "1.5.0.17 算 578 × 3.00 = 1,734.00，发票印「Meter Usage : 678 (5423/8)」「Meter FOC Qty : 100」「Meter Charges Usage : 578」。"
     "合约 2,534.00，和 Master Accounting 一样（1.5.0.16 照读数收 5,323 × 3.00，是 16,769.00）。"],
    ["客户回复后对上：客户锁了彩色，测试印的不收", "CSSI 3856",
     "机器 CSSI 00001833 的 CL 10 月 285 → 317 = 32 张，是技术员测试印的；Master Accounting 人手免掉（MR2610.0303「Waive Meter Usage : 32 / 0」，9 月也免）。"
     "1.5.0.17 有 waive 记录：复本上记一笔 15/10/2026、32 张、「Colour locked by customer - technician test prints」，"
     "plug-in 开单时自动扣掉，CL 0.00，发票印「Waive Meter Usage : 32」「Meter Charges Usage : 0」（原因不印）。"
     "合约 672.71，和 Master Accounting 一样（1.5.0.16 多收 32 × 0.38 = 12.16）。上线后由 admin 自己在 Readings & Waives 记。"],
    ["迁移规则修正：合起来的 meter，免费张数每台各自算", "CSSI 3629",
     "ARENA STABIL：Master Accounting 只有一个合起来的 meter（00001936.C，10 月用了 24,032 张），但免费张数是每台机器各自的："
     "4 台各免 6,000、2 台没有免费 → 2,208 + 0 + 0 + 1,453 + 1,262 + 2,208 = 7,131 张（MR2610.0821）。原本迁成一个合起来的 meter，plug-in 收 24,032 张。"
     "现在每台机器有自己的 meter（自己的 PUMS 读数、自己的 FOC），plug-in 合成一行 7,131 × 0.019 = 135.49，一分不差。同样的还有 CSSI 3906（SKY ACTIVE，再扣 3% rebate、每台各自去小数）和 CSSI 3628。"],
    ["扣掉 credit note 后对到分", "CSSI 3909",
     "MR2610.0378 和 MR2610.0378.R 内容一样（各 12,693.90），但 0378 已在 29/10/2026 用 DCN 00001845（13,455.53，含 6% 税）冲掉、再重开成 .0378.R。"
     "客户 10 月实际只收 12,693.90，和 plug-in 一样。"],
    ["1.5.0.16 的 plug-in 问题，1.5.0.17 已修好", "CSSI 3664",
     "整笔 rental（RentalLumpSum = Y）：1.5.0.16 的真的 AutoCount 发票文件是 1 × 0.00（先填单价、后设 UOM = MTH，"
     "AutoCount 用 item 的 MTH 价钱（空）把单价盖成 0）。1.5.0.17 先设 UOM 再填数量 / 单价：发票文件 RA_36「MONTHLY RENTAL (14/36)」"
     "1 × 485.44。同样的 CSSI 3770 1 × 5,097.00、CSSI 3882 1 × 250.00，3 个合约共 5,832.44，都和 Master Accounting 一样。"],
]


if __name__ == "__main__":
    sys.path.insert(0, HERE)
    main()
