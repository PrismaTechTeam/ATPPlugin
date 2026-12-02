"""Phase 1b: per-machine PUMS readings from the client workbook -> ATP_MIG.raw_cust_pums (drop + recreate).

Why: in a combined contract (.C) Master Accounting keeps ONE meter for the whole fleet (the summed reading),
but the free copies are per machine (ARENA STABIL: 4 machines x 6,000 free, 2 with none). The machines'
own readings exist only in the client's "DATA PUMS OR MANUAL METER" sheet (one row per CSSI, one block of
columns per month). 02a/02b use September (opening for the replay) and October (the replay reading).

Usage: python -I 01b_load_pums.py
"""
import datetime
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import openpyxl  # noqa: E402

from common import CLIENT_XLSX, connect, guard, load_rows  # noqa: E402

SHEET = "DATA PUMS OR MANUAL METER"
MONTHS = {"sep": "30092026", "oct": "31102026"}
FIELDS = {"voucher": "Service Voucher", "date": "Service Date", "bk": "TOTAL BLACK", "cl": "TOTAL COLOR",
          "use_bk": "USAGE BK", "use_cl": "USAGE CL"}


def as_date(v):
    if isinstance(v, (int, float)) and 30000 < v < 60000:          # an Excel serial left as a number
        return (datetime.datetime(1899, 12, 30) + datetime.timedelta(days=int(v))).strftime("%Y-%m-%d")
    if isinstance(v, datetime.datetime):
        return v.strftime("%Y-%m-%d")
    return v


wb = openpyxl.load_workbook(CLIENT_XLSX, read_only=True, data_only=True)
ws = wb[SHEET]
head, out = None, []
for i, r in enumerate(ws.iter_rows(values_only=True), 1):
    if i == 1:
        head = [str(h or "").replace("\n", " ") for h in r]
        col = {}
        for m, prefix in MONTHS.items():
            for f, label in FIELDS.items():
                hits = [j for j, h in enumerate(head) if h.startswith(prefix) and label.upper() in h.upper()]
                if not hits:
                    raise SystemExit("column not found: %s %s" % (prefix, label))
                col[m + "_" + f] = hits[0]
        continue
    if i < 3 or not r[0] or not str(r[0]).startswith("CSSI"):
        continue
    row = [str(r[0]).strip(), r[1], r[2], r[4], r[5]]
    for k in col:
        v = r[col[k]]
        row.append(as_date(v) if k.endswith("_date") else v)
    out.append((i, row))
wb.close()

headers = ["tag", "status", "debtor", "model", "serial"] + list(col.keys())
cn = connect()
cur = cn.cursor()
guard(cur)
load_rows(cur, "raw_cust_pums", headers, out)
