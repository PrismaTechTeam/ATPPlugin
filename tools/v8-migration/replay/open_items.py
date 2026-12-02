"""Lists the contracts compare.py could not explain, with their differing meters (debug aid)."""
import sys

import pyodbc

sys.path.insert(0, __import__("os").path.dirname(__import__("os").path.abspath(__file__)))
import compare  # noqa: E402

sys.stdout.reconfigure(encoding="utf-8")
prefix = "rp_" if len(sys.argv) > 1 and sys.argv[1] == "doc" else "rpf_"
cn = pyodbc.connect(compare.CONN, autocommit=True)
cur = cn.cursor()
rows = compare.classify(cur, prefix)
bad = [r for r in rows if not r["explained"]]
for r in bad:
    print("%-16s ok=%d v8=%9.2f pi=%9.2f d=%8.2f %-18s | %s | %s" % (
        r["contract_no"], r["ok629"], r["v8_amt"], r["pi_amt"], float(r["pi_amt"]) - float(r["v8_amt"]),
        r["cause"], r["causes"][:60], (r["flags"] or "")[:70]))
if bad:
    names = ",".join("'%s'" % r["contract_no"] for r in bad)
    cur.execute("""SELECT m.contract_no, LEFT(m.tag,16) AS tag, m.role, m.target_type AS tt, m.oct_stock, m.v8_qty, m.v8_price,
                          CAST(m.v8_val AS decimal(10,2)) AS v8, m.pi_copies, m.pi_rate, CAST(m.pi_charge AS decimal(10,2)) AS pi,
                          m.oct_foc, m.oct_rebate, m.prev_reading, m.curr_reading, LEFT(m.pi_note,45) AS note
                   FROM dbo.cmp_meter m WHERE m.contract_no IN (%s)
                     AND ABS(ISNULL(m.pi_charge,0) - ISNULL(m.v8_val,0)) >= 0.005 ORDER BY m.contract_no""" % names)
    for r in cur.fetchall():
        print("   ", tuple(r))
