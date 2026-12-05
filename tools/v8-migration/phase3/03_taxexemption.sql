/* Phase 3, step 3 -- debtor + rental item -> exempt tax code (run in AED_ATPNEW after the items exist; NOT run yet).
   From ATP_MIG.dbo.stg_taxex (02b_target.sql, 05/12): the stock code workbook's TaxExemption sheet with the tax code
   Master's latest monthly run uses -- A0045 RA_18/24/36/60 and G0028 RA_12 to SV-E6, P0098 RA_24 filled with SV-E6,
   AT0082 RA_14 to SV-EB2B6, and three rows Master needs that the sheet lacks (AT0082 RA_15, A0358 RA_36,
   AT0084 RA_12, all SV-EB2B6). keep = 1 AND rn = 1: one row per debtor + item (TaxExemption is UNIQUE on it; for
   3000-G0011 RA_60 and 3000-J0076 RA_36, which have two rows on the sheet, the one Master uses, else SV-E6).
   Plug-in 1.5.0.16 reads these itself (ScpLineTax), so they apply even with the book's SST default-code option on. */
IF DB_NAME() NOT IN ('AED_ATPNEW') THROW 50000, 'Run in AED_ATPNEW', 1;
/* Rows an earlier run wrote (26/11: 183 rows on the RA_n items) keep their key but take the code staging has now
   (05/12: A0045 x4 and G0028 to SV-E6, AT0082 RA_14 to SV-EB2B6). Only the migration's own items are touched. */
UPDATE t SET t.TaxCode = x.TaxCode, t.LastUpdate = t.LastUpdate + 1
FROM dbo.TaxExemption t
JOIN ATP_MIG.dbo.stg_taxex x ON x.AccNo = t.AccNo AND x.ItemCode = t.ItemCode AND x.keep = 1 AND x.rn = 1
WHERE ISNULL(x.TaxCode, '') <> '' AND t.TaxCode <> x.TaxCode
  AND EXISTS (SELECT 1 FROM ATP_MIG.dbo.stg_newitem n WHERE n.code = t.ItemCode);
SELECT @@ROWCOUNT AS rows_changed;
INSERT dbo.TaxExemption (AccNo, ItemCode, SalesExemptionNo, TaxCode, LastUpdate)
SELECT x.AccNo, x.ItemCode, x.SalesExemptionNo, x.TaxCode, 0
FROM ATP_MIG.dbo.stg_taxex x
WHERE x.keep = 1 AND x.rn = 1 AND ISNULL(x.TaxCode, '') <> ''
  AND EXISTS (SELECT 1 FROM dbo.Debtor d WHERE d.AccNo = x.AccNo)
  AND EXISTS (SELECT 1 FROM dbo.Item i WHERE i.ItemCode = x.ItemCode)
  AND NOT EXISTS (SELECT 1 FROM dbo.TaxExemption t WHERE t.AccNo = x.AccNo AND t.ItemCode = x.ItemCode);
SELECT @@ROWCOUNT AS rows_added;
SELECT TaxCode, COUNT(*) AS rows_ FROM dbo.TaxExemption GROUP BY TaxCode;
