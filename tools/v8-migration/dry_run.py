"""Dry-runs the phase 3 load inside ATP_MIG: schema `dry` gets empty clones of the book's tables (identity, PK,
the FKs between them, the unique codes, the book's existing meter types), then the generated load script runs
into them -- twice, to prove a re-run replaces the first run instead of doubling it.

Usage: python -I dry_run.py
"""
import os
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import connect, guard, run_sql_file  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
subprocess.run([sys.executable, "-I", os.path.join(HERE, "gen_load.py"), "ATP_MIG.dry"], check=True)

cn = connect()
cur = cn.cursor()
guard(cur)
TABLES = {  # table: identity / key column
    "zSCP2_Contract": "ContractKey", "zSCP2_Item": "ItemKey", "zSCP2_ItemMeter": "ItemMeterKey",
    "zSCP2_ContractStrategyRule": "ContractRuleKey", "zSCP_MeterType": "MeterTypeKey",
    "zSCP_MeterMultiPrice": "MeterMultiPriceKey", "zSCP_MeterMultiPriceItem": "MeterMultiPriceItemKey",
    "zSCP_MeterTrans": "MeterTransKey", "zSCP_LK_ServiceItemGrade": "ServiceItemGradeKey"}
cur.execute("IF SCHEMA_ID('dry') IS NULL EXEC('CREATE SCHEMA dry')")
for t in ["zSCP_MeterTrans", "zSCP2_ContractStrategyRule", "zSCP2_ItemMeter", "zSCP2_Item", "zSCP2_Contract",
          "zSCP_MeterMultiPriceItem", "zSCP_MeterMultiPrice", "zSCP_MeterType", "zSCP_LK_ServiceItemGrade"]:
    cur.execute("DROP TABLE IF EXISTS dry.%s" % t)
for t, k in TABLES.items():
    cur.execute("SELECT TOP 0 * INTO dry.%s FROM AED_ATPNEW.dbo.%s" % (t, t))
    cur.execute("ALTER TABLE dry.%s ADD CONSTRAINT PK_dry_%s PRIMARY KEY (%s)" % (t, t, k))
for ddl in [
    "ALTER TABLE dry.zSCP_MeterType ADD CONSTRAINT UQ_dry_mt UNIQUE (MeterTypeCode)",
    "ALTER TABLE dry.zSCP_MeterMultiPrice ADD CONSTRAINT UQ_dry_mmp UNIQUE (MeterMultiPriceCode)",
    "ALTER TABLE dry.zSCP2_Contract ADD CONSTRAINT UQ_dry_cno UNIQUE (ContractNo)",
    "ALTER TABLE dry.zSCP2_Item ADD CONSTRAINT UQ_dry_ino UNIQUE (ServiceItemNo)",
    "ALTER TABLE dry.zSCP2_Item ADD CONSTRAINT FK_dry_i_c FOREIGN KEY (ContractKey) REFERENCES dry.zSCP2_Contract (ContractKey)",
    "ALTER TABLE dry.zSCP2_ItemMeter ADD CONSTRAINT FK_dry_m_i FOREIGN KEY (ItemKey) REFERENCES dry.zSCP2_Item (ItemKey)",
    "ALTER TABLE dry.zSCP2_ItemMeter ADD CONSTRAINT FK_dry_m_t FOREIGN KEY (MeterTypeCode) REFERENCES dry.zSCP_MeterType (MeterTypeCode)",
    "ALTER TABLE dry.zSCP_MeterTrans ADD CONSTRAINT FK_dry_t_m FOREIGN KEY (ServiceItemMeterTypeKey) REFERENCES dry.zSCP2_ItemMeter (ItemMeterKey)",
    "ALTER TABLE dry.zSCP2_ContractStrategyRule ADD CONSTRAINT FK_dry_r_c FOREIGN KEY (ContractKey) REFERENCES dry.zSCP2_Contract (ContractKey)",
    "ALTER TABLE dry.zSCP_MeterMultiPriceItem ADD CONSTRAINT FK_dry_l_p FOREIGN KEY (MeterMultiPriceCode) REFERENCES dry.zSCP_MeterMultiPrice (MeterMultiPriceCode)",
    "CREATE UNIQUE INDEX UX_dry_bk ON dry.zSCP2_ItemMeter (ItemKey, MachineSerialNo) WHERE MeterRole = 'BK'",
    "CREATE UNIQUE INDEX UX_dry_cl ON dry.zSCP2_ItemMeter (ItemKey, MachineSerialNo) WHERE MeterRole = 'CL'",
    "CREATE UNIQUE INDEX UX_dry_mach ON dry.zSCP2_ItemMeter (ItemKey, MeterTypeCode, MachineSerialNo)",
]:
    cur.execute(ddl)
# the book's own meter types, so the BK/CL update and the FK see what AED_ATPNEW has
cols = [r[0] for r in cur.execute("SELECT name FROM AED_ATPNEW.sys.columns WHERE object_id = OBJECT_ID('AED_ATPNEW.dbo.zSCP_MeterType') ORDER BY column_id").fetchall()]
cl = ", ".join("[%s]" % c for c in cols)
cur.execute("SET IDENTITY_INSERT dry.zSCP_MeterType ON; INSERT dry.zSCP_MeterType (%s) SELECT %s FROM AED_ATPNEW.dbo.zSCP_MeterType; "
            "SET IDENTITY_INSERT dry.zSCP_MeterType OFF;" % (cl, cl))

script = os.path.join(HERE, "phase3", "03b_load_dry.sql")
for run in (1, 2):
    run_sql_file(cur, script)
    r = cur.execute("SELECT (SELECT COUNT(*) FROM dry.zSCP2_Contract), (SELECT COUNT(*) FROM dry.zSCP2_Item), "
                    "(SELECT COUNT(*) FROM dry.zSCP2_ItemMeter), (SELECT COUNT(*) FROM dry.zSCP_MeterTrans), "
                    "(SELECT COUNT(*) FROM dry.zSCP2_ContractStrategyRule), (SELECT COUNT(*) FROM dry.zSCP_MeterType), "
                    "(SELECT COUNT(*) FROM dry.zSCP_MeterMultiPrice), (SELECT COUNT(*) FROM dry.zSCP_LK_ServiceItemGrade), "
                    "(SELECT ACItemCode FROM dry.zSCP_MeterType WHERE MeterTypeCode = 'BK')").fetchone()
    print("  run %d: contracts %d, items %d, meters %d, readings %d, rules %d, meter types %d, ladders %d, grades %d, BK item %s"
          % ((run,) + tuple(r)))

# every rule points at a machine of its own contract; every meter's machine is in the same contract as in staging
bad = cur.execute("""
    SELECT COUNT(*) FROM dry.zSCP2_ContractStrategyRule r
    LEFT JOIN dry.zSCP2_Item i ON CAST(i.ItemKey AS nvarchar(50)) = r.ServiceItemKeys
    WHERE i.ItemKey IS NULL OR i.ContractKey <> r.ContractKey""").fetchone()[0]
print("  rules pointing at the wrong machine: %d" % bad)
bad = cur.execute("""
    SELECT COUNT(*) FROM ATP_MIG.dbo.tgt_ItemMeter s
    JOIN ATP_MIG.dbo.map_keys_dry km ON km.kind = 'M' AND km.old_key = s.ItemMeterKey
    JOIN dry.zSCP2_ItemMeter d ON d.ItemMeterKey = km.new_key
    JOIN dry.zSCP2_Item di ON di.ItemKey = d.ItemKey
    JOIN ATP_MIG.dbo.tgt_Item si ON si.ItemKey = s.ItemKey
    WHERE di.ServiceItemNo <> si.ServiceItemNo OR d.MeterTypeCode <> s.MeterTypeCode OR d.ChargesRate <> s.ChargesRate""").fetchone()[0]
print("  meters landing on a different machine / type / rate than staged: %d" % bad)
cn.close()
