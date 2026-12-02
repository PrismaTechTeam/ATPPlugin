"""Phase 2: run the mapping SQL in ATP_MIG and print the headline counts.

Usage: python -I 02_map.py            (runs 02a_stage.sql, 02b_target.sql, 02c_checks.sql in order)
       python -I 02_map.py 02a         (only the files whose name starts with the argument)
"""
import os
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import connect, guard, run_sql_file  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
only = sys.argv[1] if len(sys.argv) > 1 else ""
files = sorted(f for f in os.listdir(HERE) if f[:3] in ("02a", "02b", "02c") and f.endswith(".sql") and f.startswith(only))

cn = connect()
cur = cn.cursor()
guard(cur)
for f in files:
    t = time.time()
    run_sql_file(cur, os.path.join(HERE, f))
    print("  ran %-20s %5.1fs" % (f, time.time() - t))

for label, q in [
    ("contracts", "SELECT COUNT(*) FROM dbo.tgt_Contract"),
    ("items", "SELECT COUNT(*) FROM dbo.tgt_Item"),
    ("item meters", "SELECT COUNT(*) FROM dbo.tgt_ItemMeter"),
    ("meter types (new)", "SELECT COUNT(*) FROM dbo.tgt_MeterType"),
    ("opening readings", "SELECT COUNT(*) FROM dbo.tgt_MeterTrans"),
    ("strategy rules", "SELECT COUNT(*) FROM dbo.tgt_ContractStrategyRule"),
    ("flags", "SELECT COUNT(*) FROM dbo.stg_flag"),
]:
    try:
        print("  %-20s %s" % (label, cur.execute(q).fetchone()[0]))
    except Exception as e:  # tables of a later step may not exist yet
        print("  %-20s -" % label)
cn.close()
