/* Phase 3, step 3 -- debtor + rental item -> exempt tax code (run in AED_ATPNEW after the items exist; NOT run yet).
   185 of the 186 rows in the stock code workbook; the one without a tax code is left out (it is in the trial report).
   Plug-in 1.5.0.16 reads these itself (ScpLineTax), so they apply even with the book's SST default-code option on. */
IF DB_NAME() NOT IN ('AED_ATPNEW') THROW 50000, 'Run in AED_ATPNEW', 1;
INSERT dbo.TaxExemption (AccNo, ItemCode, SalesExemptionNo, TaxCode, LastUpdate)
SELECT LTRIM(RTRIM(x.AccNo)), LTRIM(RTRIM(x.Item_Code)), LEFT(ISNULL(LTRIM(RTRIM(x.SalesExemptionNo)), N''), 60),
       LTRIM(RTRIM(x.TaxCode)), 0
FROM ATP_MIG.dbo.raw_map_taxex x
WHERE ISNULL(x.TaxCode, '') <> ''
  AND EXISTS (SELECT 1 FROM dbo.Debtor d WHERE d.AccNo = LTRIM(RTRIM(x.AccNo)))
  AND EXISTS (SELECT 1 FROM dbo.Item i WHERE i.ItemCode = LTRIM(RTRIM(x.Item_Code)))
  AND NOT EXISTS (SELECT 1 FROM dbo.TaxExemption t WHERE t.AccNo = LTRIM(RTRIM(x.AccNo)) AND t.ItemCode = LTRIM(RTRIM(x.Item_Code)))
  /* TaxExemption is UNIQUE on (AccNo, ItemCode). Two debtors have both SV-E6 and SV-EB2B6 under one Jean code
     (the workbook's tax conflicts, on Jean's list). Keep the code October used most:
     3000-G0011 RA_60 -> SV-E6 (6 lines, vs 2 SV-EB2B6); 3000-J0076 RA_36 -> SV-E6 (all 3 lines). Both are 0%. */
  AND NOT (LTRIM(RTRIM(x.AccNo)) IN ('3000-G0011', '3000-J0076') AND LTRIM(RTRIM(x.TaxCode)) = 'SV-EB2B6');
SELECT TaxCode, COUNT(*) AS rows_ FROM dbo.TaxExemption GROUP BY TaxCode;
