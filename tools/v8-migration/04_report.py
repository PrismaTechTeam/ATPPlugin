"""Trial-run report from ATP_MIG: reports\\迁移试跑报告-<date>.xlsx + .md

Usage: python -I 04_report.py
"""
import datetime
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from openpyxl import Workbook  # noqa: E402
from openpyxl.styles import Alignment, Font, PatternFill  # noqa: E402
from openpyxl.utils import get_column_letter  # noqa: E402

from common import REPORTS, connect  # noqa: E402

TODAY = datetime.date.today().isoformat()
XLSX = os.path.join(REPORTS, "迁移试跑报告-%s.xlsx" % TODAY)
MD = os.path.join(REPORTS, "迁移试跑报告-%s.md" % TODAY)
cur = connect().cursor()


def q(sql):
    rows = cur.execute(sql).fetchall()
    return [d[0] for d in cur.description], [list(r) for r in rows]


def one(sql):
    return cur.execute(sql).fetchone()[0]


# ------------------------------------------------------------------ flag dictionary: what it means, what to do
FLAGS = {
    "DEBTOR_NOT_IN_AC": ("客户不在 AutoCount", "先在 AED_ATPNEW 建这个客户（24/11 的备份还没有），或这个合约先不迁"),
    "MULTI_DEBTOR": ("合约里有不同的客户", "问 Jean"),
    "NULL_IN_NOT_NULL": ("必填栏位是空的", "修 mapping"),
    "LADDER_MISSING": ("价格阶梯不存在", "修 mapping"),
    "NO_NEW_CODE": ("meter 没有新 code", "修对照表"),
    "NO_METER": ("合约里一个 meter 都没有", "开不出单；问 Jean 要不要迁，或补 meter"),
    "CR_UNRESOLVED": (".C/.R 的 meter 不知道是哪台机器的", "先放第一台机器，合约总额对；等 Jean 指定"),
    "DUP_ON_ITEM": ("同一台机器同一种 meter 有两个", "用 MachineSerialNo 区分；多数是 .C/.R 没分清的"),
    "DUP_DROPPED": ("合并合约里机器自己的那份 meter 不迁", "V8 开单用的是 .C/.R 那份；照 10 月"),
    "NO_V8_READING": ("V8 没有开过单的读数", "起始读数用 InitialReading；正式切换前要补"),
    "EXCEL_TERMINATED": ("Jean 是 active，客户 Excel 是 TERMINATED", "问 Jean"),
    "EXPIRED_PROVISIONAL": ("已过到期日但 10 月还在开单", "暂定到期日，原日期写在 Note；要续期"),
    "EXPIRED_KEPT": ("已过到期日、10 月没开单", "保留原日期，进去会自动停用"),
    "EXPIRING_SOON": ("11 月到明年 3 月到期", "列给 Jean 续期"),
    "NO_EXPIRY": ("没有到期日", "问 Jean 给日期"),
    "DEPT_NOT_IN_AC": ("10 月的部门不在 AutoCount", "合约部门留空；或在 AutoCount 补部门"),
    "DEPT_MIXED": ("10 月这个合约的行用了几个部门", "plug-in 每行用合约的部门；报表的部门分析会不同"),
    "PROJ_NOT_IN_AC": ("project 不在 AutoCount", "留空"),
    "OCT_READING_BELOW_LAST": ("10 月读数比上期小（换机 / 归零）", "对答案时单独看"),
    "OCT_NO_LINE": ("10 月有读数但找不到发票行", "对答案时单独看"),
    "OCT_UNLINKED_LINES": ("10 月发票有人手加的行", "plug-in 不会开这些行，差额要注明"),
    "OCT_BILLED_NOT_MIGRATED": ("10 月 V8 开了单，但 Jean 表里不是 active", "问 Jean（不迁移）"),
    "PRICE_CHANGED_AFTER_OCT": ("V8 的价钱 10 月之后改过", "用 V8 现在的价；10 月重算会不同"),
    "PRICE_FROM_EXCEL": ("用 Excel 的价钱（它和 10 月一样）", "照 10 月"),
    "PRICE_V8_NE_EXCEL": ("V8 和客户 Excel 的价钱不同", "用 V8（10 月就是这样开的）；给 Jean 核对"),
    "MAP_ASK_JEAN": ("stock code 要 Jean 定", "先用建议的"),
    "MAP_TERM_CONFIRM": ("rental 期数要确认", "先用建议的"),
    "MAP_TAX_CONFLICT": ("税码冲突", "先用建议的"),
    "MAP_NO_TAX": ("rental 不收税", "问 Jean"),
    "W_RENT_WITH_RULE": ("V8 的 (W) rental 免租 meter", "迁成 rental + WAIVE-TARGET 规则；看不出条件的要问 Jean"),
    "W_CONTRA_TO_RULE": ("V8 的 (W) 扣回行", "不迁成 meter，改成规则"),
    "EXCEL_TERM_NOT_IN_V8": ("Excel 有、V8 没有的条款", "没有迁；问 Jean 要不要加"),
    "SPECIAL_ALGORITHM": ("plug-in 做不到的特殊算法", "对答案时排除"),
    "USAGE_DIVISOR": ("读数 ÷ N 再收（绘图机 A4 → A1）", "装 1.5.0.17 后跑 phase3\\04_after_1_5_0_17.sql（meter type MR_PLO_A1）"),
    "FLAT_FOC_DROPPED": ("固定收费 meter 在 V8 有 FOC", "plug-in 会当成免几个月，所以设 0"),
    "RENTAL_ZERO": ("rental 是 0", "问 Jean"),
    "RATE_ZERO": ("BK/CL 单价是 0", "可能是 FOC，看一下"),
    "RENTAL_START_DIFF": ("rental 开始日：10 月印的 n 和规则推的不同", "用 10 月的（对得上 n/N）"),
    "RENTAL_NO_START": ("rental 没有开始日", "n/N 印不出来"),
    "MIN_FLAT_LINE": ("最低收费照 V8 每月固定收", "放 ChargesRate，不变成补差额"),
    "GROUP_ITEM": ("合约没有机器，只有 .R / .C", "建成 group item"),
    "MODE_DEFAULT_1": ("10 月格式分析里没有这个合约", "Mode 1（都是 10 月没开单的）"),
    "MODE_OCT_CONFLICT": ("合约里几台机器 10 月格式不同", "取最小的 Mode，要看"),
    "BILLDAY_DEFAULT": ("10 月没开单，开单日先设 1 号", "切换前改"),
    "BASIS_CONFLICT": ("ACCRUAL / PREPAYMENT 都有", "问 Jean"),
    "DUP_SERIAL": ("serial 重复", "PUMS 可能对错机器"),
    "NO_SERIAL": ("没有 serial", "PUMS 对不到"),
    "NOT_IN_V8": ("新机器，V8 没有", "资料取自 Jean"),
    "DEBTOR_DIFF_V8": ("Jean 和 V8 的客户不同", "用 Jean 的"),
    "MODEL_NOT_IN_AC": ("机型不在 AutoCount", "建 item"),
    "GRADE_UNKNOWN": ("等级不在 V8 等级表", "看一下"),
    "AREA_NOT_IN_AC": ("area 不在 AutoCount", "看一下"),
    "STAFF_NOT_IN_AC": ("agent 不在 AutoCount", "看一下"),
    "TOO_LONG": ("超过栏位长度，会截断", "看一下"),
}

# ------------------------------------------------------------------ numbers
N = dict(
    contracts=one("SELECT COUNT(*) FROM tgt_Contract"),
    items=one("SELECT COUNT(*) FROM tgt_Item"),
    machines=one("SELECT COUNT(*) FROM tgt_Item WHERE IsGroupItem='N'"),
    groups=one("SELECT COUNT(*) FROM tgt_Item WHERE IsGroupItem='Y'"),
    meters=one("SELECT COUNT(*) FROM tgt_ItemMeter"),
    meters_src=one("SELECT COUNT(*) FROM stg_meter"),
    dropped=one("SELECT COUNT(*) FROM stg_meter_drop"),
    contra=one("SELECT COUNT(*) FROM stg_meter WHERE waive_kind='CONTRA'"),
    mtypes=one("SELECT COUNT(*) FROM tgt_MeterType"),
    ladders=one("SELECT COUNT(*) FROM tgt_MeterMultiPrice"),
    ladder_rows=one("SELECT COUNT(*) FROM tgt_MeterMultiPriceItem"),
    grades=one("SELECT COUNT(*) FROM tgt_Grade"),
    readings=one("SELECT COUNT(*) FROM tgt_MeterTrans"),
    metered=one("SELECT COUNT(*) FROM tgt_ItemMeter m JOIN tgt_MeterType t ON t.MeterTypeCode=m.MeterTypeCode WHERE t.IsFlatCharge='N'")
    + one("SELECT COUNT(*) FROM tgt_ItemMeter WHERE MeterTypeCode IN ('BK','CL')"),
    rules=one("SELECT COUNT(*) FROM tgt_ContractStrategyRule"),
    billed=one("SELECT COUNT(*) FROM stg_contract WHERE oct_meters > 0"),
    replay=one("SELECT COUNT(*) FROM stg_replay"),
    check_fail=one("SELECT COUNT(*) FROM stg_check WHERE status='FAIL'"),
    check_pass=one("SELECT COUNT(*) FROM stg_check WHERE status='PASS'"),
    check_warn=one("SELECT COUNT(*) FROM stg_check WHERE status='WARN'"),
    flags=one("SELECT COUNT(*) FROM stg_flag"),
    oct_total=float(one("SELECT SUM(dbo.fn_n(amount)) FROM raw_v8_inv WHERE salesinvoicecode LIKE 'MR2610%' AND cancelled='N'")),
    oct_linked=float(one("SELECT SUM(oct_amount) FROM stg_replay")),
)
outlook = dict(cur.execute("SELECT outlook, COUNT(*) FROM stg_replay_risk GROUP BY outlook").fetchall())

# ------------------------------------------------------------------ workbook
wb = Workbook()
HEAD = PatternFill("solid", fgColor="1F3A5F")
RED = PatternFill("solid", fgColor="F8D7DA")
YEL = PatternFill("solid", fgColor="FFF3CD")
GRN = PatternFill("solid", fgColor="D4EDDA")


def sheet(title, head, rows, widths=None, sev_col=None):
    ws = wb.create_sheet(title)
    ws.append(head)
    for c in ws[1]:
        c.font = Font(bold=True, color="FFFFFF")
        c.fill = HEAD
        c.alignment = Alignment(wrap_text=True, vertical="top")
    for r in rows:
        ws.append([float(v) if hasattr(v, "is_finite") else v for v in r])
        if sev_col is not None:
            s = r[sev_col]
            fill = RED if s in ("ERROR", "FAIL") else YEL if s in ("WARN",) else None
            if fill:
                for c in ws[ws.max_row]:
                    c.fill = fill
    for i, w in enumerate(widths or [18] * len(head), 1):
        ws.column_dimensions[get_column_letter(i)].width = w
    ws.freeze_panes = "A2"
    ws.auto_filter.ref = ws.dimensions
    return ws


# 1. 结论
ws = wb.active
ws.title = "结论"
lines = [
    ("ATP 迁移试跑报告（阶段 1–2：暂存库 + mapping）", ""),
    ("日期", TODAY),
    ("范围", "Jean 18/11 名单内 active 的 2,202 个 CSSI；V8 .92（16/11）；客户 Excel ATP METER 20261119；stock code 方案 B"),
    ("写入了哪里", "只写 ATP_MIG（暂存库）。AED_ATPNEW 只读，没有写入。"),
    ("", ""),
    ("数量", ""),
    ("合约", "%d（预期 1,140）" % N["contracts"]),
    ("机器", "%d 台机器 + %d 个 group item（只有 .R/.C、没有机器的合约）" % (N["machines"], N["groups"])),
    ("meter", "%d（Jean 的 %d 行，去掉合并合约里重复的 %d 份、V8 (W) 扣回行 %d 行）"
     % (N["meters"], N["meters_src"], N["dropped"], N["contra"])),
    ("新 meter 类型", "%d（RA_n、MIN_n、MR_PLO）；BK / CL 用 plug-in 自带的，ACItemCode 设 MR_BK / MR_CL" % N["mtypes"]),
    ("价格阶梯", "%d 个、%d 行（V8 全部）" % (N["ladders"], N["ladder_rows"])),
    ("机器等级", "%d" % N["grades"]),
    ("起始读数", "%d（有读数的 meter %d 个；V8 最后一次开单的读数，Remark 写 V8 发票号）" % (N["readings"], N["metered"])),
    ("免租规则", "%d（V8 的 (W) meter 改成 WAIVE-TARGET）" % N["rules"]),
    ("", ""),
    ("能不能写进 AED_ATPNEW", ""),
    ("约束检查", "%d 项通过，%d 项不通过，%d 项警告（见「约束检查」）" % (N["check_pass"], N["check_fail"], N["check_warn"])),
    ("试跑写入", "阶段 3 的写入脚本在 ATP_MIG 的 dry 副本跑了两次：1,140 / 2,120 / %d 全部写入，第二次是替换不是重复；规则和 meter 都落在对的机器上" % N["meters"]),
    ("", ""),
    ("10 月重算预测", ""),
    ("10 月有开单的合约", "%d；能对上的 meter %d 个" % (N["billed"], N["replay"])),
    ("CLEAN", "%d 个合约：没有会影响金额或格式的问题" % outlook.get("CLEAN", 0)),
    ("LAYOUT_AT_RISK", "%d 个合约：金额应该对，分行 / 分张可能不同（.C/.R 没分清、group item、部门混用）" % outlook.get("LAYOUT_AT_RISK", 0)),
    ("AMOUNT_AT_RISK", "%d 个合约：金额可能对不上（人手加的行、价钱改过、免租规则、读数归零、特殊算法）" % outlook.get("AMOUNT_AT_RISK", 0)),
    ("NOT_BILLED_OCT", "%d 个合约 10 月没开单，不能对答案" % outlook.get("NOT_BILLED_OCT", 0)),
    ("10 月金额", "V8 10 月 MR 发票共 %s；迁移的 meter 对得上的 %s；差额 %s = 11 张没有读数的 rental 单 64,142.34 + 46 行人手加的 10,225.88 + 23 行 Jean 表里已停用的 6,060.01"
     % (format(N["oct_total"], ",.2f"), format(N["oct_linked"], ",.2f"), format(N["oct_total"] - N["oct_linked"], ",.2f"))),
]
for a, b in lines:
    ws.append([a, b])
ws.column_dimensions["A"].width = 26
ws.column_dimensions["B"].width = 140
for r in ws.iter_rows():
    if r[0].value and not r[1].value:
        r[0].font = Font(bold=True, size=12, color="1F3A5F")

# 2. 约束检查
h, rows = q("SELECT kind, tbl, rule_name, status, bad_rows, detail FROM stg_check ORDER BY CASE status WHEN 'FAIL' THEN 0 WHEN 'WARN' THEN 1 ELSE 2 END, kind, tbl")
sheet("约束检查", ["种类", "表", "规则", "结果", "违反行数", "定义 / 说明"], rows, [12, 26, 44, 8, 10, 80], sev_col=3)

# 3. 问题汇总
h, rows = q("SELECT flag, MAX(severity), COUNT(*), COUNT(DISTINCT contract_no) FROM stg_flag GROUP BY flag "
            "ORDER BY CASE MAX(severity) WHEN 'ERROR' THEN 0 WHEN 'WARN' THEN 1 ELSE 2 END, COUNT(*) DESC")
rows = [[f, s, n, c, FLAGS.get(f, ("", ""))[0], FLAGS.get(f, ("", ""))[1]] for f, s, n, c in rows]
sheet("问题汇总", ["问题代码", "等级", "行数", "合约数", "意思", "处理"], rows, [26, 8, 8, 8, 44, 60], sev_col=1)

# 4. 全部问题
h, rows = q("SELECT f.severity, f.flag, f.entity, f.contract_no, f.tag, f.ref, f.detail FROM stg_flag f "
            "ORDER BY CASE f.severity WHEN 'ERROR' THEN 0 WHEN 'WARN' THEN 1 ELSE 2 END, f.flag, f.contract_no, f.tag")
sheet("全部问题", ["等级", "问题代码", "对象", "合约", "CSSI", "ref", "说明"], rows, [8, 24, 12, 18, 20, 10, 100], sev_col=0)

# 5. 10月重算预测
h, rows = q("SELECT r.contract_no, r.debtor, r.mode, r.mode_src, r.machines, r.oct_meters, r.oct_invoices, r.oct_amount, "
            "r.unlinked_amount, r.outlook, r.risks FROM stg_replay_risk r "
            "ORDER BY CASE r.outlook WHEN 'AMOUNT_AT_RISK' THEN 0 WHEN 'LAYOUT_AT_RISK' THEN 1 WHEN 'CLEAN' THEN 2 ELSE 3 END, r.contract_no")
sheet("10月重算预测", ["合约", "客户", "Mode", "Mode 来源", "机器", "10月 meter", "10月发票", "10月金额(对上的发票)",
                   "人手加的行", "预测", "风险"], rows, [18, 13, 6, 12, 6, 9, 9, 14, 12, 16, 80])

# 6. 合约
h, rows = q("SELECT c.ContractNo, c.DebtorCode, s.mode, c.BillingMode, c.RentalSeparateInvoice, c.RentalLumpSum, c.BillingDay, "
            "c.RentalBillingDay, c.RentalBasis, c.DeptNo, c.ProjNo, c.ServiceStartDate, c.ServiceExpiryDate, s.expiry_date, "
            "s.machines, (SELECT COUNT(*) FROM tgt_Item i WHERE i.ContractKey=c.ContractKey), "
            "(SELECT COUNT(*) FROM tgt_Item i JOIN tgt_ItemMeter m ON m.ItemKey=i.ItemKey WHERE i.ContractKey=c.ContractKey), "
            "c.[Description] FROM tgt_Contract c JOIN stg_contract s ON s.ck=c.ContractKey ORDER BY c.ContractNo")
sheet("合约", ["合约", "客户", "Mode", "BillingMode", "Rental另开", "一口价", "开单日", "Rental日", "Basis", "部门", "Project",
             "开始", "到期(迁移)", "原到期", "机器", "item", "meter", "说明"], rows,
      [18, 13, 6, 10, 9, 7, 7, 8, 6, 14, 9, 11, 11, 11, 6, 6, 6, 40])

# 7. meter
h, rows = q("""SELECT c.ContractNo, i.ServiceItemNo, sm.tag, sm.split_rule, sm.v8_stock, sm.v8_mtype, sm.new_code, m.MeterTypeCode,
                      m.MeterRole, m.ChargesRate, m.MinimumCharges, m.FOCQty, m.RebateQtyInPercent, m.MeterMultiPriceCode,
                      m.RentalMonths, m.RentalStartDate, m.MachineSerialNo, p.price_src, p.v8_price, p.oct_price, p.xl_price,
                      sm.oct_inv, sm.oct_prev, sm.oct_curr, sm.oct_amount, sm.oct_printed_n
               FROM tgt_ItemMeter m JOIN tgt_Item i ON i.ItemKey=m.ItemKey JOIN tgt_Contract c ON c.ContractKey=i.ContractKey
               JOIN stg_meter sm ON sm.meter_id=m.ItemMeterKey JOIN stg_price p ON p.meter_id=sm.meter_id
               ORDER BY c.ContractNo, i.Pos, i.ServiceItemNo, m.MeterRole""")
sheet("meter", ["合约", "机器", "来源 CSSI", "归属规则", "V8 stock", "V8 meter类型", "新 code", "meter类型", "角色", "单价/金额",
                "最低", "FOC", "rebate%", "阶梯", "期数", "rental开始", "MachineSerialNo", "价钱来源", "V8", "10月", "Excel",
                "10月发票", "10月上期", "10月本期", "10月金额", "10月 n"], rows,
      [16, 18, 18, 12, 18, 22, 9, 9, 8, 10, 7, 8, 7, 12, 5, 11, 10, 11, 9, 9, 9, 13, 10, 10, 10, 6])

# 8. 不迁的 meter
h, rows = q("""SELECT d.contract_no, d.tag, d.target_tag, d.role, d.v8_mtype, d.reason FROM stg_meter_drop d
               UNION ALL SELECT m.contract_no, m.tag, m.target_tag, m.role, m.v8_mtype, 'W_CONTRA' FROM stg_meter m WHERE m.waive_kind='CONTRA'
               ORDER BY 1, 2""")
sheet("不迁的meter", ["合约", "来源 CSSI", "机器", "角色", "V8 meter类型", "原因"], rows, [18, 20, 20, 8, 26, 18])

# 9. 起始读数
h, rows = q("""SELECT c.ContractNo, i.ServiceItemNo, t.MeterTypeCode, t.MeterTransDate, t.MeterTransReading, t.Remark
               FROM tgt_MeterTrans t JOIN tgt_Item i ON i.ItemKey=t.ServiceItemKey JOIN tgt_Contract c ON c.ContractKey=i.ContractKey
               ORDER BY c.ContractNo, i.ServiceItemNo""")
sheet("起始读数", ["合约", "机器", "meter类型", "读数日期", "读数", "说明"], rows, [18, 20, 10, 20, 12, 40])

# 10. 计划要改的地方
plan = [
    ("最低收费 MIN", "plug-in 把 code 以 MIN 开头、又有 MinimumCharges 的 meter 当成「补差额」。V8 是每月固定另收一行。",
     "金额放 ChargesRate、MinimumCharges = 0：照 V8 固定收，不会变成补差额。83 行。"),
    ("合并合约的重复 meter", "合并合约里机器自己有 BK/CL/rental，.C/.R 底下又有同一台机器的一份；V8 开单用的是 .C/.R 那份。计划没有预料到。",
     "同一台机器同一种角色：10 月开过单的那份留下，没开单的不迁；都没开单就留 .C/.R 那份。去掉 %d 份，否则会重复开单。" % N["dropped"]),
    (".C/.R 拆回机器", "计划估 154 行要 Jean 指定。", "按 serial / 只有一台机器自动拆完，剩 91 行（24 个合约），先放第一台机器。"),
    ("只有 .R 的合约", "计划写「放第一台机器」，但这 33 个合约根本没有机器。", "建成合约的 group item（IsGroupItem = Y），plug-in 本来就支持。"),
    ("固定收费 meter 的 FOC", "plug-in 把固定收费 meter 的 FOC 当成「免几个月 rental」。", "设 0；V8 有 FOC 的 2 个列出来。"),
    ("V8 的 (W) 免租 meter", "计划没有提到 V8 本身已经有 14 个免租 meter。",
     "有条件的改成 WAIVE-TARGET 规则（13 条）；扣回行（负数）5 行不迁；看不出条件的 2 行要问 Jean。"),
    ("客户 Excel 的策略条款", "计划估 committed 17、满 RM 免 8、满张数免 6…", "这些在 V8 已经是 MIN / (W) meter；Excel 有、V8 没有的只剩 2 台机器（1 个合约）。"),
    ("rental 开始日", "计划用「开始日，16 号以后改下个月 1 号」。", "10 月有印 n/N 的，用 10 月的 n 倒推开始日，保证 n/N 对得上；7 个和规则不同。"),
    ("10 月的「Mt Usage」", "V8 发票里的 usage 是扣了 FOC 和 rebate 之后的张数，不是本期 − 上期。", "对答案要比金额，不要比 usage；本期读数用 metertrans。"),
    ("新机器的客户", "CSSI 00003595 的客户 3000-P0103 不在 24/11 的 AED_ATPNEW 备份里。", "阶段 3 之前要先建这个客户，或这台先不迁。"),
    ("开单日 / 10 月金额", "", "10 月 V8 共 %s；迁移的 meter 对得上 %s；其余是没有读数的 rental 单、人手加的行、Jean 已停用的 CSSI。"
     % (format(N["oct_total"], ",.2f"), format(N["oct_linked"], ",.2f"))),
]
sheet("计划要改的地方", ["项目", "原本的计划 / 发现", "现在的做法"], [list(p) for p in plan], [20, 70, 90])

for ws in wb.worksheets:
    for row in ws.iter_rows(min_row=2):
        for c in row:
            c.alignment = Alignment(wrap_text=False, vertical="top")
wb["结论"].column_dimensions["B"].width = 140
for ws in (wb["计划要改的地方"], wb["问题汇总"]):
    for row in ws.iter_rows(min_row=2):
        for c in row:
            c.alignment = Alignment(wrap_text=True, vertical="top")
wb.save(XLSX)

# ------------------------------------------------------------------ markdown summary
top = cur.execute("SELECT TOP 14 flag, MAX(severity), COUNT(*), COUNT(DISTINCT contract_no) FROM stg_flag "
                  "WHERE severity IN ('ERROR','WARN') GROUP BY flag ORDER BY CASE MAX(severity) WHEN 'ERROR' THEN 0 ELSE 1 END, COUNT(*) DESC").fetchall()
md = ["# ATP 迁移试跑报告（阶段 1–2）— %s" % TODAY, "",
      "只写了暂存库 `ATP_MIG`；AED_ATPNEW 没有写入。明细：`%s`" % os.path.basename(XLSX), "",
      "| 表 | 行数 | 预期 |", "|---|---|---|",
      "| 合约 | %d | 1,140 |" % N["contracts"],
      "| 机器 + group item | %d + %d | 2,086 台 |" % (N["machines"], N["groups"]),
      "| meter | %d | 约 5,100（Jean %d 行，去掉重复 %d、扣回 %d） |" % (N["meters"], N["meters_src"], N["dropped"], N["contra"]),
      "| 新 meter 类型 | %d | 32 |" % N["mtypes"],
      "| 起始读数 | %d | — |" % N["readings"],
      "| 免租规则 | %d | — |" % N["rules"], "",
      "约束检查：%d 通过、%d 不通过、%d 警告。阶段 3 写入脚本在 dry 副本跑两次都成功。" % (N["check_pass"], N["check_fail"], N["check_warn"]), "",
      "10 月重算预测（%d 个有开单的合约）：CLEAN %d、LAYOUT_AT_RISK %d、AMOUNT_AT_RISK %d；10 月没开单 %d。"
      % (N["billed"], outlook.get("CLEAN", 0), outlook.get("LAYOUT_AT_RISK", 0), outlook.get("AMOUNT_AT_RISK", 0), outlook.get("NOT_BILLED_OCT", 0)), "",
      "## 主要问题", "", "| 问题 | 等级 | 行数 | 合约 | 意思 |", "|---|---|---|---|---|"]
for f, s, n, c in top:
    md.append("| %s | %s | %d | %d | %s |" % (f, s, n, c, FLAGS.get(f, ("", ""))[0]))
md += ["", "## 计划要改的地方", ""] + ["- **%s**：%s" % (a, c) for a, b, c in plan]
open(MD, "w", encoding="utf-8").write("\n".join(md) + "\n")
print("written", XLSX)
print("written", MD)
