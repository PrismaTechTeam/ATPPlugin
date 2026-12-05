"""Phase 1: load every raw source into ATP_MIG.raw_* (drop + recreate, re-runnable).

Sources
  V8 v8_atp_main @ 192.168.1.92:3309 (read-only)
  Jean's 18/11 workbook: CSSI Detail, Meter Mapping
  Client workbook ATP METER 20261119.xlsx: CUSTOMER DETAIL, METER
  Our stock code mapping workbook (decision B) and the October invoice-format workbook
  AED_ATPNEW (read-only): the October MR2610 invoices = the answer key, and the masters we check against

Usage: python -I 01_load_raw.py
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import openpyxl  # noqa: E402

from common import (BOOK_DB, CLIENT_XLSX, FORMAT_XLSX, JEAN_XLSX, STOCKMAP_XLSX, connect, ensure_stage_db,
                    guard, load_rows, mysql_query)

ensure_stage_db()
cn = connect()
cur = cn.cursor()
guard(cur)

# ------------------------------------------------------------------ V8
print("V8 (192.168.1.92:3309 v8_atp_main)")
V8_TABLES = {
    "raw_v8_serviceitem": "SELECT * FROM serviceitem",
    "raw_v8_serviceitemmetertype": "SELECT * FROM serviceitemmetertype",
    "raw_v8_metertype": "SELECT * FROM metertype",
    "raw_v8_metermultiprice": "SELECT * FROM metermultiprice",
    "raw_v8_metermultipriceitem": "SELECT * FROM metermultipriceitem",
    "raw_v8_serviceitemgrade": "SELECT * FROM serviceitemgrade",
    # every reading row with the invoice number it was billed on (173k rows; small enough to take whole)
    "raw_v8_metertrans": "SELECT t.serviceitemmetertranskey, t.serviceitemmetertypekey, t.metertransdate, "
                         "t.metertransreading, t.salesinvoicekey, s.salesinvoicecode, s.salesinvoicedate, s.cancelled "
                         "FROM serviceitemmetertrans t LEFT JOIN salesinvoice s ON s.salesinvoicekey = t.salesinvoicekey",
    "raw_v8_inv": "SELECT salesinvoicekey, salesinvoicecode, salesinvoicedate, debtorcode, descr, refno, remark1, "
                  "remark2, cancelled, amount, taxamount, amountaftertax, departmentcode, jobcode "
                  "FROM salesinvoice WHERE salesinvoicecode LIKE 'MR2610%' OR salesinvoicecode LIKE 'MR2609%'",
    "raw_v8_invitem": "SELECT i.salesinvoicekey, i.salesinvoicecode, i.id, i.pos, i.itemno, i.stockcode, i.descr, "
                      "i.moredescr, i.qty, i.unitprice, i.uom, i.amount, i.gsttypecode, i.salestaxamount, i.acccode, "
                      "i.departmentcode, i.jobcode, i.rowtype, i.discountformat, i.foc "
                      "FROM salesinvoiceitem i WHERE i.salesinvoicecode LIKE 'MR2610%' OR i.salesinvoicecode LIKE 'MR2609%'",
}
for t, q in V8_TABLES.items():
    h, rows = mysql_query(q)
    load_rows(cur, t, h, list(enumerate(rows, 1)))


# ------------------------------------------------------------------ Excel
def sheet(path, name, header_row, first_data_row, max_col=None):
    wb = openpyxl.load_workbook(path, read_only=True, data_only=True)
    ws = wb[name]
    head = None
    rows = []
    for i, r in enumerate(ws.iter_rows(values_only=True), 1):
        if max_col:
            r = r[:max_col]
        if i == header_row:
            head = list(r)
        elif i >= first_data_row and any(v not in (None, "") for v in r):
            rows.append((i, list(r)))
    wb.close()
    return head, rows


print("Jean (18/11)")
load_rows(cur, "raw_jean_cssi", *sheet(JEAN_XLSX, "CSSI Detail", 1, 2))
load_rows(cur, "raw_jean_meter", *sheet(JEAN_XLSX, "Meter Mapping", 1, 2))
load_rows(cur, "raw_jean_taxdebtor", *sheet(JEAN_XLSX, "Rental Tax by Debtor", 1, 2))

print("Client (ATP METER 20261119)")
load_rows(cur, "raw_cust_detail", *sheet(CLIENT_XLSX, "CUSTOMER DETAIL", 2, 3, 61))
load_rows(cur, "raw_cust_meter", *sheet(CLIENT_XLSX, "METER", 2, 3, 56))

print("Our workbooks")
load_rows(cur, "raw_map_meter", *sheet(STOCKMAP_XLSX, "每行meter", 1, 2))
load_rows(cur, "raw_map_newitem", *sheet(STOCKMAP_XLSX, "要新建的item", 1, 2))
load_rows(cur, "raw_map_taxex", *sheet(STOCKMAP_XLSX, "TaxExemption", 1, 2))
load_rows(cur, "raw_map_mtype", *sheet(STOCKMAP_XLSX, "plug-in meter类型", 1, 2))
load_rows(cur, "raw_map_jean", *sheet(STOCKMAP_XLSX, "要Jean定", 1, 2))
load_rows(cur, "raw_map_v8code", *sheet(STOCKMAP_XLSX, "V8对照新code", 1, 2))
load_rows(cur, "raw_fmt_contract", *sheet(FORMAT_XLSX, "客户格式", 1, 2))

# ------------------------------------------------------------------ AED_ATPNEW (read-only copies)
print("AED_ATPNEW (read-only)")
for t, q in {
    "raw_ac_iv": "SELECT DocKey, DocNo, DocDate, DebtorCode, Description, Ref, RefDocNo, Remark1, Total, Tax, NetTotal, "
                 "Cancelled FROM %s.dbo.IV WHERE DocNo LIKE 'MR2610%%'" % BOOK_DB,
    "raw_ac_ivdtl": "SELECT d.DocKey, h.DocNo, d.DtlKey, d.Seq, d.ItemCode, d.Description, d.Qty, d.UnitPrice, d.UOM, "
                    "d.SubTotal, d.TaxCode, d.Tax, d.AccNo, d.DeptNo, d.ProjNo, d.Classification "
                    "FROM %s.dbo.IVDTL d JOIN %s.dbo.IV h ON h.DocKey=d.DocKey WHERE h.DocNo LIKE 'MR2610%%'" % (BOOK_DB, BOOK_DB),
    "raw_ac_debtor": "SELECT AccNo, CompanyName, TaxCode, ExemptNo, AccountGroup, IsActive, DisplayTerm, AreaCode, "
                     "SalesAgent FROM %s.dbo.Debtor" % BOOK_DB,
    "raw_ac_item": "SELECT ItemCode, Description, ItemGroup, ItemType, TaxCode, Classification, IsActive, HasSerialNo, "
                   "BaseUOM, SalesUOM FROM %s.dbo.Item" % BOOK_DB,
    "raw_ac_dept": "SELECT DeptNo, Description, IsActive FROM %s.dbo.Dept" % BOOK_DB,
    "raw_ac_project": "SELECT ProjNo, Description, IsActive FROM %s.dbo.Project" % BOOK_DB,
    "raw_ac_area": "SELECT AreaCode, Description FROM %s.dbo.Area" % BOOK_DB,
    "raw_ac_agent": "SELECT SalesAgent, Description, IsActive FROM %s.dbo.SalesAgent" % BOOK_DB,
    "raw_ac_term": "SELECT DisplayTerm, Terms FROM %s.dbo.Terms" % BOOK_DB,
    "raw_ac_itemgroup": "SELECT ItemGroup, Description, SalesCode FROM %s.dbo.ItemGroup" % BOOK_DB,
    "raw_ac_taxexemption": "SELECT AccNo, ItemCode, SalesExemptionNo, TaxCode FROM %s.dbo.TaxExemption" % BOOK_DB,
    # rental lines of the last three monthly runs (Master's own invoices, synced in): which tax code Master uses now
    # for each customer's rental -- 02b builds stg_taxex from it (05/12, "follow Master")
    "raw_ac_rentaltax": "SELECT h.DocNo, h.DocDate, h.DebtorCode, d.Seq, d.ItemCode, d.Description, d.SubTotal, d.TaxCode "
                        "FROM %s.dbo.IVDTL d JOIN %s.dbo.IV h ON h.DocKey=d.DocKey "
                        "WHERE h.DocNo LIKE 'MR%%' AND h.Cancelled='F' AND d.ItemCode LIKE 'RA%%' AND h.DocDate >= "
                        "(SELECT DATEADD(month, -3, MAX(DocDate)) FROM %s.dbo.IV WHERE DocNo LIKE 'MR%%')"
                        % (BOOK_DB, BOOK_DB, BOOK_DB),
}.items():
    rows = cur.execute(q).fetchall()
    head = [d[0] for d in cur.description]
    load_rows(cur, t, head, list(enumerate([list(r) for r in rows], 1)))

cn.close()
print("done")
