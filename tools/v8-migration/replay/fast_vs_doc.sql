/* fast vs doc: for every contract the doc run (rp_*) built, is the fast run (rpf_*) the same -- invoice count,
   total, and every charge line's item, amount, tax code and account? Run right after both, on the same copy. */
SET NOCOUNT ON;
WITH d AS (SELECT ContractKey, COUNT(*) inv, SUM(Total) tot FROM dbo.rp_inv GROUP BY ContractKey),
f AS (SELECT ContractKey, COUNT(*) inv, SUM(Total) tot FROM dbo.rpf_inv GROUP BY ContractKey),
c AS (SELECT DISTINCT ContractKey FROM dbo.rp_meter)
SELECT COUNT(*) AS contracts,
       SUM(CASE WHEN ISNULL(d.inv,0) = ISNULL(f.inv,0) THEN 1 ELSE 0 END) AS same_invoices,
       SUM(CASE WHEN ABS(ISNULL(d.tot,0) - ISNULL(f.tot,0)) < 0.005 THEN 1 ELSE 0 END) AS same_total,
       SUM(ISNULL(d.tot,0)) AS doc_total, SUM(ISNULL(f.tot,0)) AS fast_total
FROM c LEFT JOIN d ON d.ContractKey = c.ContractKey LEFT JOIN f ON f.ContractKey = c.ContractKey;

-- line level: same multiset of (item, amount, tax, account) per contract
WITH dl AS (SELECT ContractKey, ItemCode, CAST(SubTotal AS decimal(19,2)) amt, ISNULL(TaxCode,'') tax, AccNo, COUNT(*) n
            FROM dbo.rp_line GROUP BY ContractKey, ItemCode, CAST(SubTotal AS decimal(19,2)), ISNULL(TaxCode,''), AccNo),
fl AS (SELECT ContractKey, ItemCode, CAST(SubTotal AS decimal(19,2)) amt, ISNULL(TaxCode,'') tax, AccNo, COUNT(*) n
       FROM dbo.rpf_line WHERE ContractKey IN (SELECT DISTINCT ContractKey FROM dbo.rp_meter)
       GROUP BY ContractKey, ItemCode, CAST(SubTotal AS decimal(19,2)), ISNULL(TaxCode,''), AccNo)
SELECT COUNT(*) AS line_groups,
       SUM(CASE WHEN dl.ContractKey IS NOT NULL AND fl.ContractKey IS NOT NULL AND dl.n = fl.n THEN 1 ELSE 0 END) AS same,
       SUM(CASE WHEN dl.ContractKey IS NULL THEN 1 ELSE 0 END) AS only_fast,
       SUM(CASE WHEN fl.ContractKey IS NULL THEN 1 ELSE 0 END) AS only_doc
FROM dl FULL JOIN fl ON fl.ContractKey = dl.ContractKey AND fl.ItemCode = dl.ItemCode AND fl.amt = dl.amt
                    AND fl.tax = dl.tax AND fl.AccNo = dl.AccNo;

WITH dl AS (SELECT ContractKey, ItemCode, CAST(SubTotal AS decimal(19,2)) amt, ISNULL(TaxCode,'') tax, AccNo, COUNT(*) n
            FROM dbo.rp_line GROUP BY ContractKey, ItemCode, CAST(SubTotal AS decimal(19,2)), ISNULL(TaxCode,''), AccNo),
fl AS (SELECT ContractKey, ItemCode, CAST(SubTotal AS decimal(19,2)) amt, ISNULL(TaxCode,'') tax, AccNo, COUNT(*) n
       FROM dbo.rpf_line WHERE ContractKey IN (SELECT DISTINCT ContractKey FROM dbo.rp_meter)
       GROUP BY ContractKey, ItemCode, CAST(SubTotal AS decimal(19,2)), ISNULL(TaxCode,''), AccNo)
SELECT TOP 20 COALESCE(dl.ContractKey, fl.ContractKey) ck, COALESCE(dl.ItemCode, fl.ItemCode) item,
       dl.amt doc_amt, fl.amt fast_amt, dl.tax doc_tax, fl.tax fast_tax, dl.AccNo doc_acc, fl.AccNo fast_acc, dl.n dn, fl.n fn
FROM dl FULL JOIN fl ON fl.ContractKey = dl.ContractKey AND fl.ItemCode = dl.ItemCode AND fl.amt = dl.amt
                    AND fl.tax = dl.tax AND fl.AccNo = dl.AccNo
WHERE dl.ContractKey IS NULL OR fl.ContractKey IS NULL OR dl.n <> fl.n
ORDER BY ck;
