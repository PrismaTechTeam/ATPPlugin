"""Shared helpers for the V8 -> AED_ATPNEW migration tools.

Everything here writes ONLY to the staging database ATP_MIG. AED_ATPNEW is read, never written.
"""
import datetime
import os
import re
import subprocess
import sys

import pyodbc

sys.stdout.reconfigure(encoding="utf-8")

SQL_SERVER = "localhost"
SQL_USER, SQL_PASS = "sa", "rs6663"
STAGE_DB = "ATP_MIG"
BOOK_DB = "AED_ATPNEW"          # read-only from these tools

MYSQL = r"C:\Program Files\MariaDB 10.11\bin\mysql.exe"
V8 = dict(host="192.168.1.92", port="3309", user="root", db="v8_atp_main")

# The client workbooks sit in the Windows user's Downloads folder (any user name);
# set ATP_MIG_DOWNLOADS to read them from another folder.
DOWNLOADS = os.environ.get("ATP_MIG_DOWNLOADS") or os.path.join(os.path.expanduser("~"), "Downloads")
JEAN_XLSX = DOWNLOADS + r"\ATP_CSSI_Raw_Data_With_Meter_Mapping.xlsx"
CLIENT_XLSX = DOWNLOADS + r"\ATP METER 20261119.xlsx"
REPORTS = r"C:\Dev\Plugin\ATP\reports"
STOCKMAP_XLSX = REPORTS + r"\StockCode对照-V8转Jean-2026-11-25.xlsx"
FORMAT_XLSX = REPORTS + r"\客户发票格式-2026年10月-v3.xlsx"


def connect(db=STAGE_DB, autocommit=True):
    cn = pyodbc.connect(
        "DRIVER={ODBC Driver 17 for SQL Server};SERVER=%s;DATABASE=%s;UID=%s;PWD=%s;TrustServerCertificate=yes"
        % (SQL_SERVER, db, SQL_USER, SQL_PASS), autocommit=autocommit)
    return cn


def ensure_stage_db():
    cn = connect("master")
    cn.cursor().execute("IF DB_ID('%s') IS NULL CREATE DATABASE [%s]" % (STAGE_DB, STAGE_DB))
    cn.close()


def guard(cur):
    """Refuse to run anything unless the cursor is on the staging database."""
    name = cur.execute("SELECT DB_NAME()").fetchone()[0]
    if name != STAGE_DB:
        raise SystemExit("Refusing to write: connected to %s, not %s" % (name, STAGE_DB))


def clean_name(h, used):
    s = re.sub(r"[^0-9A-Za-z_]+", "_", str(h or "").strip()).strip("_") or "col"
    if s[0].isdigit():
        s = "c_" + s
    s = s[:100]
    base, i = s, 2
    while s.lower() in used:
        s = "%s_%d" % (base, i)
        i += 1
    used.add(s.lower())
    return s


def to_text(v):
    if v is None:
        return None
    if isinstance(v, datetime.datetime):
        return v.strftime("%Y-%m-%d %H:%M:%S") if (v.hour or v.minute or v.second) else v.strftime("%Y-%m-%d")
    if isinstance(v, datetime.date):
        return v.strftime("%Y-%m-%d")
    if isinstance(v, float):
        return repr(v) if v != int(v) else str(int(v))
    s = str(v)
    return s[:4000]


def load_rows(cur, table, headers, rows, add_rownum=True):
    """DROP + CREATE raw table (all NVARCHAR(4000)) and bulk insert."""
    guard(cur)
    used = set()
    cols = [clean_name(h, used) for h in headers]
    if add_rownum:
        cols = ["src_row"] + cols
    cur.execute("IF OBJECT_ID('dbo.%s') IS NOT NULL DROP TABLE dbo.%s" % (table, table))
    cur.execute("CREATE TABLE dbo.%s (%s)" % (table, ", ".join("[%s] NVARCHAR(4000) NULL" % c for c in cols)))
    data = []
    for i, r in rows:
        vals = [to_text(v) for v in r[:len(headers)]] + [None] * max(0, len(headers) - len(r))
        if add_rownum:
            vals = [str(i)] + vals
        data.append(vals)
    if data:
        cur.fast_executemany = True
        cur.executemany("INSERT INTO dbo.%s VALUES (%s)" % (table, ",".join("?" * len(cols))), data)
    print("  %-34s %7d rows  %3d cols" % (table, len(data), len(cols)))
    return cols


def mysql_query(sql):
    """Run a read-only query on V8 and return (headers, rows) with V8's TSV escaping undone."""
    out = subprocess.run(
        [MYSQL, "-h", V8["host"], "-P", V8["port"], "-u", V8["user"], "--default-character-set=utf8mb4",
         "-B", V8["db"], "-e", sql], capture_output=True)
    if out.returncode != 0:
        raise SystemExit("mysql failed: " + out.stderr.decode("utf-8", "replace"))
    text = out.stdout.decode("utf-8", "replace")
    lines = text.split("\n")
    if lines and lines[-1] == "":
        lines.pop()
    if not lines:
        return [], []
    headers = lines[0].split("\t")

    def unesc(s):
        if s == "NULL":
            return None
        if "\\" not in s:
            return s
        return re.sub(r"\\(.)", lambda m: {"t": "\t", "n": "\n", "r": "\r", "0": "\0", "\\": "\\"}.get(m.group(1), m.group(1)), s)

    rows = [[unesc(c) for c in ln.split("\t")] for ln in lines[1:]]
    return headers, rows


def run_sql_file(cur, path):
    """Run a T-SQL file split on GO lines."""
    guard(cur)
    text = open(path, encoding="utf-8").read()
    for batch in re.split(r"^\s*GO\s*$", text, flags=re.M | re.I):
        if batch.strip():
            cur.execute(batch)
            while cur.nextset():
                pass
