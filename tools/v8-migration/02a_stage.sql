/* Phase 2a -- staging views over the raw sources (ATP_MIG only).
   Master (V8) is the source of truth (04/12): Jean's 18/11 list is out of date. It still gives the contract
   grouping (Proposed_Contract_CSSI, Copier_Sequence) and the decision-B code of the meters it lists, nothing else.
   stg_cssi       every active service item in Master (machines, .C, .R); new ones grouped by debtor + Ref No
   stg_cssi_held  new in Master but no meters there yet: wait for Master
   stg_cust       the client's CUSTOMER DETAIL row per CSSI
   stg_oct_link   every October (MR2610) billed reading, tied to its V8 meter and its invoice line
   stg_meter      every meter Master has on those items, with the decision-B code and its target machine
   stg_meter_gone Jean's meter rows Master no longer has (not migrated)
   stg_flag       every issue found, one row each
*/
IF DB_NAME() <> 'ATP_MIG' THROW 50000, 'Run this only in ATP_MIG', 1;
GO
CREATE OR ALTER FUNCTION dbo.fn_d(@s nvarchar(4000)) RETURNS date AS
BEGIN
    DECLARE @t nvarchar(4000) = LTRIM(RTRIM(@s));
    IF @t IS NULL OR @t = '' RETURN NULL;
    IF @t LIKE '[0-3][0-9]-[01][0-9]-[12][0-9][0-9][0-9]%' RETURN TRY_CONVERT(date, LEFT(@t, 10), 105);
    RETURN TRY_CONVERT(date, LEFT(@t, 10), 23);
END
GO
CREATE OR ALTER FUNCTION dbo.fn_n(@s nvarchar(4000)) RETURNS decimal(28,6) AS
BEGIN
    RETURN TRY_CONVERT(decimal(28,6), NULLIF(LTRIM(RTRIM(REPLACE(@s, ',', ''))), ''));
END
GO
CREATE OR ALTER FUNCTION dbo.fn_s(@s nvarchar(4000)) RETURNS nvarchar(4000) AS
BEGIN
    RETURN ISNULL(LTRIM(RTRIM(@s)), '');
END
GO
DROP TABLE IF EXISTS dbo.stg_flag;
CREATE TABLE dbo.stg_flag (
    flag_id int IDENTITY PRIMARY KEY, entity varchar(60) NOT NULL, contract_no nvarchar(100) NULL,
    tag nvarchar(100) NULL, ref nvarchar(200) NULL, flag varchar(40) NOT NULL, severity varchar(10) NOT NULL,
    detail nvarchar(1000) NULL);
GO
/* ------------------------------------------------------------------ CSSI: Master's active service items */
DROP TABLE IF EXISTS dbo.stg_cssi;
SELECT
    dbo.fn_s(s.serviceitemcode) AS tag,
    CASE WHEN s.serviceitemcode LIKE '%.C' OR s.serviceitemcode LIKE '%.C.' THEN 'C'
         WHEN s.serviceitemcode LIKE '%.R' THEN 'R' ELSE 'M' END AS kind,
    dbo.fn_s(j.Proposed_Contract_CSSI) AS contract_no,
    TRY_CONVERT(int, dbo.fn_n(j.Copier_Sequence)) AS seq,
    CASE WHEN CHARINDEX('.', s.serviceitemcode) > 0 THEN LEFT(s.serviceitemcode, CHARINDEX('.', s.serviceitemcode) - 1)
         ELSE dbo.fn_s(s.serviceitemcode) END AS base_tag,
    TRY_CONVERT(bigint, s.serviceitemkey) AS v8_key,
    COALESCE(NULLIF(dbo.fn_s(s.debtorcode), ''), dbo.fn_s(j.Debtor_Code)) AS debtor,
    dbo.fn_s(s.debtorcode) AS v8_debtor, dbo.fn_s(j.Debtor_Code) AS jean_debtor,
    COALESCE(NULLIF(dbo.fn_s(s.stockcode), ''), dbo.fn_s(j.Stock_Code)) AS model,
    COALESCE(NULLIF(dbo.fn_s(s.departmentcode), ''), dbo.fn_s(j.Department_Code)) AS dept_raw,
    COALESCE(NULLIF(dbo.fn_s(s.jobcode), ''), dbo.fn_s(j.Job_Code)) AS job,
    COALESCE(NULLIF(dbo.fn_s(s.staffcode), ''), dbo.fn_s(j.Staff_Code)) AS staff,
    dbo.fn_s(s.termcode) AS term, dbo.fn_s(s.areacode) AS area,
    COALESCE(NULLIF(dbo.fn_s(s.refno), ''), dbo.fn_s(j.Ref_No)) AS refno,
    COALESCE(dbo.fn_d(s.servicestartdate), dbo.fn_d(j.Start_Date)) AS start_date,
    COALESCE(dbo.fn_d(s.serviceexpirydate), dbo.fn_d(j.Expiry_Date)) AS expiry_date,
    COALESCE(dbo.fn_d(s.purchasedate), dbo.fn_d(j.Purchases_Date)) AS purchase_date,
    COALESCE(NULLIF(dbo.fn_s(s.serviceitemgradecode), ''), dbo.fn_s(j.Item_Grade)) AS grade,
    COALESCE(NULLIF(dbo.fn_s(s.address1), ''), dbo.fn_s(j.Address_1)) AS addr1,
    COALESCE(NULLIF(dbo.fn_s(s.address2), ''), dbo.fn_s(j.Address_2)) AS addr2,
    COALESCE(NULLIF(dbo.fn_s(s.address3), ''), dbo.fn_s(j.Address_3)) AS addr3,
    COALESCE(NULLIF(dbo.fn_s(s.address4), ''), dbo.fn_s(j.Address_4)) AS addr4,
    dbo.fn_s(s.city) AS city, dbo.fn_s(s.postalcode) AS postcode, dbo.fn_s(s.state) AS state,
    dbo.fn_s(s.countrycode) AS country, dbo.fn_s(s.attention) AS attention, dbo.fn_s(s.phone) AS phone,
    dbo.fn_s(s.fax) AS fax, s.note AS note, dbo.fn_s(s.remark1) AS remark1, dbo.fn_s(s.remark2) AS remark2,
    COALESCE(NULLIF(dbo.fn_s(s.branchcode), ''), dbo.fn_s(j.Branch_Code)) AS branch_code,
    COALESCE(NULLIF(dbo.fn_s(s.branchname), ''), dbo.fn_s(j.Branch_Name)) AS branch_name,
    COALESCE(NULLIF(dbo.fn_s(s.doaddress1), ''), dbo.fn_s(j.DO_Address_1)) AS do1,
    COALESCE(NULLIF(dbo.fn_s(s.doaddress2), ''), dbo.fn_s(j.DO_Address_2)) AS do2,
    COALESCE(NULLIF(dbo.fn_s(s.doaddress3), ''), dbo.fn_s(j.DO_Address_3)) AS do3,
    COALESCE(NULLIF(dbo.fn_s(s.doaddress4), ''), dbo.fn_s(j.DO_Address_4)) AS do4,
    dbo.fn_s(s.docity) AS docity, dbo.fn_s(s.dopostalcode) AS dopostcode, dbo.fn_s(s.dostate) AS dostate,
    dbo.fn_s(s.docountrycode) AS docountry, dbo.fn_s(s.dophone) AS dophone, dbo.fn_s(s.dofax) AS dofax,
    dbo.fn_s(s.doemail) AS doemail, dbo.fn_s(s.docontactperson) AS docontact,
    dbo.fn_s(s.ref1) AS ref1, dbo.fn_s(s.ref2) AS ref2, dbo.fn_s(s.ref3) AS ref3, dbo.fn_s(s.ref4) AS ref4,
    dbo.fn_s(s.pmactive) AS pm_active, dbo.fn_s(s.pmintervaltype) AS pm_type,
    TRY_CONVERT(int, dbo.fn_n(s.pmintervalvalue)) AS pm_value, dbo.fn_d(s.pmstartdate) AS pm_start,
    dbo.fn_d(s.pmlastservicedate) AS pm_last, dbo.fn_s(s.stocklocationcode) AS location,
    COALESCE(NULLIF(dbo.fn_s(d.CompanyName), ''), dbo.fn_s(j.Debtor_Name)) AS debtor_name, dbo.fn_s(j.Status) AS jean_status,
    TRY_CONVERT(int, j.src_row) AS jean_row,
    CAST(CASE WHEN j.Inactive = 'N' THEN 'JEAN' ELSE 'MASTER_NEW' END AS varchar(20)) AS src,
    CAST(CASE WHEN dbo.fn_s(j.Proposed_Contract_CSSI) <> '' THEN 'JEAN' END AS varchar(30)) AS contract_src,
    dbo.fn_s(LEFT(s.created, 10)) AS v8_created
INTO dbo.stg_cssi
FROM dbo.raw_v8_serviceitem s
LEFT JOIN dbo.raw_jean_cssi j ON j.Service_Tag = s.serviceitemcode
LEFT JOIN dbo.raw_ac_debtor d ON d.AccNo = s.debtorcode
WHERE s.inactive = 'N';

ALTER TABLE dbo.stg_cssi ADD serial nvarchar(100) NULL;
GO
UPDATE dbo.stg_cssi SET serial =
    CASE WHEN CHARINDEX('/', dept_raw) > 0 THEN LTRIM(RTRIM(RIGHT(dept_raw, CHARINDEX('/', REVERSE(dept_raw)) - 1)))
         ELSE dept_raw END
WHERE kind = 'M';

-- Jean's list against Master: what Master stopped, what Master no longer has
INSERT dbo.stg_flag (entity, contract_no, tag, flag, severity, detail)
SELECT 'machine', dbo.fn_s(j.Proposed_Contract_CSSI), dbo.fn_s(j.Service_Tag),
       CASE WHEN s.serviceitemkey IS NULL THEN 'NOT_IN_MASTER' ELSE 'INACTIVE_IN_MASTER' END,
       CASE WHEN s.serviceitemkey IS NULL THEN 'WARN' ELSE 'INFO' END,
       CASE WHEN s.serviceitemkey IS NULL THEN N'Jean 的表有，Master 没有这个 CSSI：不搬'
            ELSE N'Jean 18/11 是 active，Master 已停用（' + ISNULL(LEFT(s.lastmodified, 10), N'') + N'）：不搬' END
FROM dbo.raw_jean_cssi j LEFT JOIN dbo.raw_v8_serviceitem s ON s.serviceitemcode = j.Service_Tag
WHERE j.Inactive = 'N' AND ISNULL(s.inactive, 'Y') <> 'N';
INSERT dbo.stg_flag (entity, contract_no, tag, flag, severity, detail)
SELECT 'machine', contract_no, tag, 'DEBTOR_DIFF_JEAN', 'INFO', N'Jean ' + jean_debtor + N' / Master ' + v8_debtor + N'：用 Master'
FROM dbo.stg_cssi WHERE jean_debtor <> '' AND jean_debtor <> v8_debtor;
GO
/* New in Master (not in Jean's 18/11 list). Master keeps no contract grouping (servicecontract is empty,
   serviceitem.contractno is blank), so:
     a .C / .R          -> the contract named after its base number, when we have it
     same debtor + Ref No as a contract we already have -> that contract (the one with the most CSSIs)
     otherwise          -> the new ones with the same debtor + Ref No (no Ref No: same debtor + start + expiry)
                           form one contract, numbered after its first CSSI
   A new one with no meters in Master waits (stg_cssi_held): nothing to bill yet. */
UPDATE c SET contract_no = c.base_tag, contract_src = 'BASE_TAG'
FROM dbo.stg_cssi c
WHERE c.contract_src IS NULL AND c.kind IN ('C', 'R')
  AND EXISTS (SELECT 1 FROM dbo.stg_cssi x WHERE x.contract_src = 'JEAN' AND x.contract_no = c.base_tag);

WITH e AS (
    SELECT debtor, refno, contract_no,
           ROW_NUMBER() OVER (PARTITION BY debtor, refno ORDER BY COUNT(*) DESC, contract_no) AS rn,
           COUNT(*) OVER (PARTITION BY debtor, refno) AS kinds
    FROM dbo.stg_cssi WHERE contract_src = 'JEAN' AND refno <> '' GROUP BY debtor, refno, contract_no)
UPDATE c SET contract_no = e.contract_no,
             contract_src = CASE WHEN e.kinds > 1 THEN 'REFNO_EXISTING_AMBIG' ELSE 'REFNO_EXISTING' END
FROM dbo.stg_cssi c JOIN e ON e.debtor = c.debtor AND e.refno = c.refno AND e.rn = 1
WHERE c.contract_src IS NULL AND c.refno <> '';

WITH g AS (
    SELECT tag, MIN(tag) OVER (PARTITION BY debtor, CASE WHEN refno <> '' THEN refno
                                                         ELSE CONCAT(N'|', start_date, N'|', expiry_date) END) AS first_tag
    FROM dbo.stg_cssi WHERE contract_src IS NULL)
UPDATE c SET contract_no = CASE WHEN CHARINDEX('.', g.first_tag) > 0 THEN LEFT(g.first_tag, CHARINDEX('.', g.first_tag) - 1)
                                ELSE g.first_tag END,
             contract_src = CASE WHEN c.refno <> '' THEN 'REFNO_NEW' ELSE 'NO_REFNO' END
FROM dbo.stg_cssi c JOIN g ON g.tag = c.tag;

-- their position: after the contract's last machine, in CSSI order
WITH n AS (SELECT tag, contract_no, ROW_NUMBER() OVER (PARTITION BY contract_no ORDER BY tag) AS rn
           FROM dbo.stg_cssi WHERE seq IS NULL AND jean_row IS NULL),
m AS (SELECT contract_no, MAX(seq) AS mx FROM dbo.stg_cssi GROUP BY contract_no)
UPDATE c SET seq = ISNULL(m.mx, 0) + n.rn
FROM dbo.stg_cssi c JOIN n ON n.tag = c.tag JOIN m ON m.contract_no = c.contract_no;

-- no meters in Master yet: held back
DROP TABLE IF EXISTS dbo.stg_cssi_held;
SELECT c.* INTO dbo.stg_cssi_held
FROM dbo.stg_cssi c
WHERE c.src = 'MASTER_NEW'
  AND NOT EXISTS (SELECT 1 FROM dbo.raw_v8_serviceitemmetertype m WHERE TRY_CONVERT(bigint, m.serviceitemkey) = c.v8_key);
DELETE c FROM dbo.stg_cssi c JOIN dbo.stg_cssi_held h ON h.tag = c.tag;

INSERT dbo.stg_flag (entity, contract_no, tag, flag, severity, detail)
SELECT 'machine', contract_no, tag, 'WAIT_MASTER_METERS', 'INFO',
       N'Master 新开（' + v8_created + N'），还没有 meter：等 Master 补上再搬'
FROM dbo.stg_cssi_held;
INSERT dbo.stg_flag (entity, contract_no, tag, flag, severity, detail)
SELECT 'machine', contract_no, tag, 'MASTER_NEW', CASE WHEN contract_src = 'REFNO_EXISTING_AMBIG' THEN 'WARN' ELSE 'INFO' END,
       N'Master 新开（' + v8_created + N'），Jean 的表没有。合约 ' + contract_no + N'：'
       + CASE contract_src WHEN 'JEAN' THEN N'Jean 18/11 的分组（当时是 inactive）'
                           WHEN 'BASE_TAG' THEN N'按编号归到原合约'
                           WHEN 'REFNO_EXISTING' THEN N'同客户同 Ref No ' + refno + N' 的现有合约'
                           WHEN 'REFNO_EXISTING_AMBIG' THEN N'同客户同 Ref No ' + refno + N' 有几个现有合约，取机器最多的'
                           WHEN 'REFNO_NEW' THEN N'新合约（同客户同 Ref No ' + refno + N' 的新 CSSI 合一起）'
                           ELSE N'新合约（没有 Ref No；同客户同起止日的新 CSSI 合一起）' END
FROM dbo.stg_cssi WHERE src = 'MASTER_NEW';
INSERT dbo.stg_flag (entity, contract_no, tag, flag, severity, detail)
SELECT 'contract', c.contract_no, MIN(c.tag), 'CONTRACT_NO_CLASH', 'ERROR', N'新合约编号和现有合约重复'
FROM dbo.stg_cssi c
WHERE c.contract_src IN ('REFNO_NEW', 'NO_REFNO')
  AND EXISTS (SELECT 1 FROM dbo.stg_cssi x WHERE x.contract_no = c.contract_no AND x.contract_src NOT IN ('REFNO_NEW', 'NO_REFNO'))
GROUP BY c.contract_no;
INSERT dbo.stg_flag (entity, contract_no, tag, flag, severity, detail)
SELECT 'machine', contract_no, tag, 'NO_SERIAL', 'WARN', N'部门代码没有 serial：' + dept_raw
FROM dbo.stg_cssi WHERE kind = 'M' AND ISNULL(serial, '') = '';
INSERT dbo.stg_flag (entity, contract_no, tag, flag, severity, detail)
SELECT 'machine', c.contract_no, c.tag, 'DUP_SERIAL', 'WARN', N'serial ' + c.serial + N' 重复 ' + CAST(d.n AS nvarchar) + N' 次：PUMS 可能对错机器'
FROM dbo.stg_cssi c JOIN (SELECT serial, COUNT(*) n FROM dbo.stg_cssi WHERE kind = 'M' AND serial <> '' GROUP BY serial HAVING COUNT(*) > 1) d
  ON d.serial = c.serial WHERE c.kind = 'M';
GO
/* ------------------------------------------------------------------ client CUSTOMER DETAIL, one row per CSSI */
DROP TABLE IF EXISTS dbo.stg_cust;
SELECT x.* INTO dbo.stg_cust FROM (
    SELECT dbo.fn_s(Code) AS tag, dbo.fn_s(Status) AS status,
        dbo.fn_n(Rental_Amt) AS rental_amt, TRY_CONVERT(int, dbo.fn_n(Contract_Month)) AS contract_month,
        dbo.fn_n(Rate_of_BK) AS rate_bk, dbo.fn_n(Rate_of_CL) AS rate_cl,
        dbo.fn_n(Fixed_Rebate_BK) AS reb_bk, dbo.fn_n(Fixed_Rebate_CL) AS reb_cl,
        dbo.fn_n(FOC_BK) AS foc_bk, dbo.fn_n(FOC_CL) AS foc_cl,
        dbo.fn_d(Contract_start_date) AS start_date, dbo.fn_d(contract_end_date) AS end_date,
        dbo.fn_n(Waive_rental_MR_Target_RM) AS waive_rm, dbo.fn_n(Waive_rental_MR_BK_Target_pcs) AS waive_bk_pcs,
        dbo.fn_n(Waive_rental_MR_CL_Target_pcs) AS waive_cl_pcs,
        TRY_CONVERT(int, dbo.fn_n(Rental_Waive_until_month)) AS waive_until_month,
        TRY_CONVERT(int, dbo.fn_n(No_of_Valid_Mths_rental_waive)) AS waive_months,
        dbo.fn_n(Rental_amount_waive) AS waive_amount, dbo.fn_n(COMMITTED_PRINT_CHARGES) AS committed,
        UPPER(dbo.fn_s(Rental_Type)) AS rental_type, dbo.fn_s(REMARKS) AS remarks,
        ROW_NUMBER() OVER (PARTITION BY dbo.fn_s(Code)
                           ORDER BY CASE WHEN Status = 'ACTIVE' THEN 0 ELSE 1 END, TRY_CONVERT(int, src_row)) AS rn
    FROM dbo.raw_cust_detail WHERE dbo.fn_s(Code) <> '') x
WHERE x.rn = 1;

INSERT dbo.stg_flag (entity, contract_no, tag, flag, severity, detail)
SELECT 'machine', c.contract_no, c.tag, 'EXCEL_TERMINATED', 'WARN', N'Jean 是 active，客户 Excel 是 ' + u.status
FROM dbo.stg_cssi c JOIN dbo.stg_cust u ON u.tag = c.tag WHERE u.status IN ('TERMINATED');
GO
/* ------------------------------------------------------------------ October: every billed reading -> its invoice line */
DROP TABLE IF EXISTS dbo.stg_oct_line;
-- the invoice lines, with the V8 data block (when it has one) split into its 15 values
SELECT i.salesinvoicekey AS inv_key, i.salesinvoicecode AS inv_no, TRY_CONVERT(int, i.pos) AS pos,
       TRY_CONVERT(int, i.id) AS line_id, dbo.fn_s(i.stockcode) AS stock, dbo.fn_s(i.descr) AS descr,
       dbo.fn_n(i.qty) AS qty, dbo.fn_n(i.unitprice) AS unitprice, dbo.fn_n(i.amount) AS amount,
       dbo.fn_s(i.gsttypecode) AS tax, dbo.fn_s(i.departmentcode) AS dept, dbo.fn_s(i.jobcode) AS job,
       dbo.fn_s(i.acccode) AS acc, h.salesinvoicedate AS inv_date, dbo.fn_s(h.debtorcode) AS inv_debtor,
       dbo.fn_s(h.remark1) AS inv_remark1,
       b.v1 AS blk_type, b.v3 AS blk_min, b.v4 AS blk_rate, b.v5 AS blk_foc, b.v6 AS blk_rebate,
       b.v8 AS blk_last, b.v9 AS blk_usage, b.v10 AS blk_charge, b.v11 AS blk_ladder, b.v12 AS blk_rebqty,
       CASE WHEN i.moredescr LIKE '1. Mt Type;%' THEN 1 ELSE 0 END AS has_block
INTO dbo.stg_oct_line
FROM dbo.raw_v8_invitem i
JOIN dbo.raw_v8_inv h ON h.salesinvoicekey = i.salesinvoicekey AND h.cancelled = 'N'
OUTER APPLY (
    SELECT MAX(CASE WHEN p.ordinal = 2 THEN LTRIM(RTRIM(p.value)) END) AS v1,
           MAX(CASE WHEN p.ordinal = 4 THEN dbo.fn_n(p.value) END) AS v3,
           MAX(CASE WHEN p.ordinal = 5 THEN dbo.fn_n(p.value) END) AS v4,
           MAX(CASE WHEN p.ordinal = 6 THEN dbo.fn_n(p.value) END) AS v5,
           MAX(CASE WHEN p.ordinal = 7 THEN dbo.fn_n(p.value) END) AS v6,
           MAX(CASE WHEN p.ordinal = 9 THEN dbo.fn_n(p.value) END) AS v8,
           MAX(CASE WHEN p.ordinal = 10 THEN dbo.fn_n(p.value) END) AS v9,
           MAX(CASE WHEN p.ordinal = 11 THEN dbo.fn_n(p.value) END) AS v10,
           MAX(CASE WHEN p.ordinal = 12 THEN LTRIM(RTRIM(p.value)) END) AS v11,
           MAX(CASE WHEN p.ordinal = 13 THEN dbo.fn_n(p.value) END) AS v12
    FROM STRING_SPLIT(REPLACE(i.moredescr, CHAR(13), ''), CHAR(10), 1) p
    WHERE i.moredescr LIKE '1. Mt Type;%') b
WHERE i.salesinvoicecode LIKE 'MR2610%' AND dbo.fn_s(i.stockcode) <> '';
GO
DROP TABLE IF EXISTS dbo.stg_oct_blk;
SELECT DISTINCT inv_key, stock INTO dbo.stg_oct_blk FROM dbo.stg_oct_line WHERE has_block = 1;
GO
DROP TABLE IF EXISTS dbo.stg_oct_link;
WITH tr0 AS (   -- October billed readings: one per meter
    SELECT TRY_CONVERT(bigint, t.serviceitemmetertypekey) AS v8_meter_key, t.salesinvoicekey AS inv_key,
           t.salesinvoicecode AS inv_no, dbo.fn_n(t.metertransreading) AS reading,
           TRY_CONVERT(datetime2, t.metertransdate) AS read_at,
           dbo.fn_s(m.metertypecode) AS mtype, dbo.fn_s(mt.stockcode) AS stock
    FROM dbo.raw_v8_metertrans t
    JOIN dbo.raw_v8_serviceitemmetertype m ON m.serviceitemmetertypekey = t.serviceitemmetertypekey
    LEFT JOIN dbo.raw_v8_metertype mt ON mt.metertypecode = m.metertypecode
    WHERE t.salesinvoicecode LIKE 'MR2610%' AND t.cancelled = 'N'),
tr AS (
    SELECT tr0.*, CASE WHEN b.inv_key IS NOT NULL THEN tr0.mtype ELSE '' END AS bkey,
           ROW_NUMBER() OVER (PARTITION BY tr0.inv_key, tr0.stock, CASE WHEN b.inv_key IS NOT NULL THEN tr0.mtype ELSE '' END
                              ORDER BY tr0.reading, tr0.v8_meter_key) AS k
    FROM tr0 LEFT JOIN dbo.stg_oct_blk b ON b.inv_key = tr0.inv_key AND b.stock = tr0.stock),
ln AS (
    SELECT l.*, CASE WHEN l.has_block = 1 THEN l.blk_type ELSE '' END AS bkey,
           ROW_NUMBER() OVER (PARTITION BY l.inv_key, l.stock, CASE WHEN l.has_block = 1 THEN l.blk_type ELSE '' END
                              ORDER BY ISNULL(l.blk_last, 0) + ISNULL(l.blk_usage, 0), l.pos) AS k
    FROM dbo.stg_oct_line l)
SELECT tr.v8_meter_key, tr.inv_key, tr.inv_no, tr.reading, tr.read_at, tr.mtype, tr.stock,
       ln.pos, ln.descr, ln.qty, ln.unitprice, ln.amount, ln.tax, ln.dept, ln.job, ln.inv_date, ln.inv_debtor,
       ln.has_block, ln.blk_min, ln.blk_rate, ln.blk_foc, ln.blk_rebate, ln.blk_last, ln.blk_usage, ln.blk_charge,
       ln.blk_ladder, ln.blk_rebqty,
       CASE WHEN PATINDEX('%([0-9]%/%[0-9])%', ln.descr) > 0
            THEN TRY_CONVERT(int, LTRIM(RTRIM(SUBSTRING(ln.descr, PATINDEX('%([0-9]%/%[0-9])%', ln.descr) + 1,
                 CHARINDEX('/', ln.descr, PATINDEX('%([0-9]%/%[0-9])%', ln.descr)) - PATINDEX('%([0-9]%/%[0-9])%', ln.descr) - 1)))) END AS printed_n,
       CASE WHEN ln.pos IS NULL THEN 'NO_LINE'
            WHEN ln.has_block = 1 AND tr.reading < ln.blk_last THEN 'READING_BELOW_LAST'
            ELSE 'OK' END AS link_status,
       CAST(NULL AS nvarchar(100)) AS billed_stock
INTO dbo.stg_oct_link
FROM tr
LEFT JOIN ln ON ln.inv_key = tr.inv_key AND ln.stock = tr.stock AND ln.bkey = tr.bkey AND ln.k = tr.k;
GO
/* Master renamed a meter type after October (00000096 MIN 30-12MTH -> MIN 300-12 MTH, 00003283-85 RA-12MTH_EB2B ->
   RA-12MTH_E): the reading's stock code today is not the one on the October line, so it found no line. Take the
   invoice's one line nobody claimed of the same kind (MIN / rental) -- when exactly one line and one reading fit. */
WITH miss AS (
    SELECT v8_meter_key, inv_key, CASE WHEN stock LIKE 'MIN%' THEN 'MIN' WHEN stock LIKE 'RA-%' OR stock LIKE 'RA[_]%' THEN 'RA' END AS kind
    FROM dbo.stg_oct_link WHERE link_status = 'NO_LINE'),
fr AS (
    SELECT l.*, CASE WHEN l.stock LIKE 'MIN%' THEN 'MIN' WHEN l.stock LIKE 'RA-%' OR l.stock LIKE 'RA[_]%' THEN 'RA' END AS kind
    FROM dbo.stg_oct_line l
    WHERE l.has_block = 0 AND NOT EXISTS (SELECT 1 FROM dbo.stg_oct_link k WHERE k.inv_key = l.inv_key AND k.pos = l.pos)),
cand AS (
    SELECT miss.v8_meter_key, fr.*, COUNT(*) OVER (PARTITION BY miss.v8_meter_key) AS n_lines,
           COUNT(*) OVER (PARTITION BY fr.inv_key, fr.pos) AS n_readings
    FROM miss JOIN fr ON fr.inv_key = miss.inv_key AND fr.kind = miss.kind)
UPDATE k SET pos = c.pos, descr = c.descr, qty = c.qty, unitprice = c.unitprice, amount = c.amount, tax = c.tax,
             dept = c.dept, job = c.job, inv_date = c.inv_date, inv_debtor = c.inv_debtor, has_block = c.has_block,
             printed_n = CASE WHEN PATINDEX('%([0-9]%/%[0-9])%', c.descr) > 0
                 THEN TRY_CONVERT(int, LTRIM(RTRIM(SUBSTRING(c.descr, PATINDEX('%([0-9]%/%[0-9])%', c.descr) + 1,
                      CHARINDEX('/', c.descr, PATINDEX('%([0-9]%/%[0-9])%', c.descr)) - PATINDEX('%([0-9]%/%[0-9])%', c.descr) - 1)))) END,
             link_status = 'OK', billed_stock = c.stock
FROM dbo.stg_oct_link k JOIN cand c ON c.v8_meter_key = k.v8_meter_key AND c.n_lines = 1 AND c.n_readings = 1
WHERE k.link_status = 'NO_LINE';
GO
/* ------------------------------------------------------------------ meters: every meter Master has on the CSSIs above
   Paired with Jean's Meter Mapping row (same CSSI + meter type, n-th of that type) for the decision-B code.
   Master only (new CSSI, or a type Master changed since 18/11): the code from 'V8对照新code' by the meter type's
   stock code, else RA-<n>... -> RA_<n>. Jean only: Master took the meter off -> stg_meter_gone, not migrated. */
DROP TABLE IF EXISTS dbo.stg_meter;
WITH jm AS (
    SELECT jm.*, dbo.fn_s(jm.Meter_Service_Tag) AS tag0, dbo.fn_s(jm.Meter_Meter_Type) AS mt0, dbo.fn_s(jm.Meter_Stock_Code) AS sc0,
           dbo.fn_n(jm.Meter_Charges_rate) AS rate0, dbo.fn_n(jm.Meter_Min_Charges) AS min0,
           ROW_NUMBER() OVER (PARTITION BY jm.Meter_Service_Tag, jm.Meter_Meter_Type ORDER BY TRY_CONVERT(int, jm.src_row)) AS kv,
           ROW_NUMBER() OVER (PARTITION BY jm.Meter_Service_Tag, jm.Meter_Stock_Code, jm.Meter_Meter_Type,
                              dbo.fn_n(jm.Meter_Charges_rate), dbo.fn_n(jm.Meter_Min_Charges) ORDER BY TRY_CONVERT(int, jm.src_row)) AS km
    FROM dbo.raw_jean_meter jm JOIN dbo.stg_cssi c ON c.tag = dbo.fn_s(jm.Meter_Service_Tag)),
vm AS (
    SELECT m.*, s.serviceitemcode AS tag0,
           ROW_NUMBER() OVER (PARTITION BY s.serviceitemcode, m.metertypecode ORDER BY TRY_CONVERT(bigint, m.serviceitemmetertypekey)) AS kv
    FROM dbo.raw_v8_serviceitemmetertype m JOIN dbo.raw_v8_serviceitem s ON s.serviceitemkey = m.serviceitemkey
    JOIN dbo.stg_cssi c ON c.tag = s.serviceitemcode),
mm AS (
    SELECT m.*, ROW_NUMBER() OVER (PARTITION BY m.CSSI, m.V8_stock_code, m.V8_meter_type, dbo.fn_n(m.col_3), dbo.fn_n(m.col_4)
                                   ORDER BY TRY_CONVERT(int, m.src_row)) AS km
    FROM dbo.raw_map_meter m),
vc AS (
    SELECT dbo.fn_s(V8_stock_code) AS sc, dbo.fn_s(code) AS code,
           ROW_NUMBER() OVER (PARTITION BY dbo.fn_s(V8_stock_code) ORDER BY TRY_CONVERT(int, src_row)) AS rn
    FROM dbo.raw_map_v8code WHERE dbo.fn_s(code) <> ''),
pr AS (
    SELECT COALESCE(jm.tag0, vm.tag0) AS tag0, TRY_CONVERT(int, jm.src_row) AS jrow,
           TRY_CONVERT(bigint, vm.serviceitemmetertypekey) AS vkey
    FROM jm FULL JOIN vm ON vm.tag0 = jm.tag0 AND vm.metertypecode = jm.Meter_Meter_Type AND vm.kv = jm.kv)
SELECT
    ROW_NUMBER() OVER (ORDER BY pr.tag0, ISNULL(pr.jrow, 2147483647), pr.vkey) AS meter_id,
    pr.tag0 AS tag, c.kind AS src_kind, c.contract_no, pr.jrow AS jean_row,
    pr.vkey AS v8_meter_key,
    COALESCE(jm.mt0, dbo.fn_s(vm.metertypecode)) AS v8_mtype, COALESCE(jm.sc0, dbo.fn_s(mt.stockcode)) AS v8_stock,
    COALESCE(NULLIF(dbo.fn_s(mt.descr), ''), dbo.fn_s(jm.Meter_Meter_Type_Name)) AS mname,
    COALESCE(NULLIF(dbo.fn_s(mm.code), ''), vc.code,
             CASE WHEN dbo.fn_s(vm.metertypecode) LIKE 'RA-[0-9]%'
                  THEN 'RA_' + LEFT(SUBSTRING(dbo.fn_s(vm.metertypecode), 4, 20),
                                    PATINDEX('%[^0-9]%', SUBSTRING(dbo.fn_s(vm.metertypecode), 4, 20) + 'x') - 1) END, '') AS new_code,
    dbo.fn_s(mm.Jean_code) AS jean_code, dbo.fn_s(mm.col_2) AS category,
    dbo.fn_s(mm.col_5) AS map_status, dbo.fn_s(mm.Jean) AS jean_tax, dbo.fn_s(mm.col_6) AS map_note,
    -- Master's values; Jean's only for a meter Master no longer has (dropped below)
    COALESCE(dbo.fn_n(vm.chargesrate), jm.rate0, 0) AS rate,
    COALESCE(dbo.fn_n(vm.minimumcharges), jm.min0, 0) AS min_chg,
    COALESCE(dbo.fn_n(vm.focqty), dbo.fn_n(jm.Meter_FOC_Qty), 0) AS foc,
    COALESCE(dbo.fn_n(vm.rebateqtyinpercent), dbo.fn_n(jm.Meter_Rebate_Qty), 0) AS rebate,
    CASE WHEN pr.vkey IS NOT NULL THEN dbo.fn_s(vm.metermultipricecode) ELSE dbo.fn_s(jm.Meter_Multi_Price_Code) END AS ladder,
    COALESCE(dbo.fn_n(vm.initialreading), dbo.fn_n(jm.Meter_Initial_Reading), 0) AS initial_reading,
    COALESCE(dbo.fn_d(vm.initialreadingdate), dbo.fn_d(jm.Meter_Start_Date)) AS initial_date,
    jm.rate0 AS jean_rate, jm.min0 AS jean_min,
    CAST(CASE WHEN pr.jrow IS NULL THEN 'MASTER_ONLY' WHEN pr.vkey IS NULL THEN 'JEAN_ONLY' ELSE 'BOTH' END AS varchar(12)) AS master_state,
    CAST(CASE WHEN NULLIF(dbo.fn_s(mm.code), '') IS NOT NULL THEN 'JEAN_MAP' WHEN vc.code IS NOT NULL THEN 'V8CODE'
              WHEN dbo.fn_s(vm.metertypecode) LIKE 'RA-[0-9]%' THEN 'NAME' END AS varchar(10)) AS code_src
INTO dbo.stg_meter
FROM pr
JOIN dbo.stg_cssi c ON c.tag = pr.tag0
LEFT JOIN jm ON TRY_CONVERT(int, jm.src_row) = pr.jrow
LEFT JOIN vm ON TRY_CONVERT(bigint, vm.serviceitemmetertypekey) = pr.vkey
LEFT JOIN dbo.raw_v8_metertype mt ON mt.metertypecode = COALESCE(jm.mt0, vm.metertypecode)
LEFT JOIN mm ON mm.CSSI = jm.tag0 AND ISNULL(mm.V8_stock_code, '') = ISNULL(jm.Meter_Stock_Code, '')
            AND ISNULL(mm.V8_meter_type, '') = ISNULL(jm.Meter_Meter_Type, '')
            AND dbo.fn_n(mm.col_3) = jm.rate0 AND dbo.fn_n(mm.col_4) = jm.min0 AND mm.km = jm.km
LEFT JOIN vc ON vc.sc = dbo.fn_s(mt.stockcode) AND vc.rn = 1;
GO
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', m.contract_no, m.tag, CAST(m.jean_row AS nvarchar), 'METER_GONE_IN_MASTER', 'INFO',
       m.v8_mtype + N' ' + CONVERT(nvarchar, CAST(m.rate AS decimal(18,4))) + N' / min ' + CONVERT(nvarchar, CAST(m.min_chg AS decimal(18,2)))
       + N'：Jean 18/11 有，Master 现在没有这个 meter：不搬'
FROM dbo.stg_meter m WHERE m.master_state = 'JEAN_ONLY';
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', m.contract_no, m.tag, CAST(m.v8_meter_key AS nvarchar), 'METER_NEW_IN_MASTER', 'INFO',
       m.v8_mtype + N' ' + CONVERT(nvarchar, CAST(m.rate AS decimal(18,4))) + N' / min ' + CONVERT(nvarchar, CAST(m.min_chg AS decimal(18,2)))
       + N' → ' + m.new_code + N'：Master 有，Jean 18/11 的表没有（代码取自 '
       + CASE m.code_src WHEN 'V8CODE' THEN N'V8对照新code' WHEN 'NAME' THEN N'meter 类型名称' ELSE N'—' END + N'）'
FROM dbo.stg_meter m JOIN dbo.stg_cssi c ON c.tag = m.tag
WHERE m.master_state = 'MASTER_ONLY' AND c.src = 'JEAN';

DROP TABLE IF EXISTS dbo.stg_meter_gone;
SELECT * INTO dbo.stg_meter_gone FROM dbo.stg_meter WHERE master_state = 'JEAN_ONLY';
DELETE dbo.stg_meter WHERE master_state = 'JEAN_ONLY';

ALTER TABLE dbo.stg_meter ADD
    role varchar(10) NULL, target_type nvarchar(40) NULL, is_flat char(1) NULL, n_months int NULL,
    target_tag nvarchar(100) NULL, split_rule varchar(30) NULL, waive_kind varchar(20) NULL,
    oct_inv nvarchar(40) NULL, oct_rate decimal(19,6) NULL, oct_min decimal(19,6) NULL, oct_foc decimal(19,6) NULL,
    oct_rebate decimal(19,6) NULL, oct_charge decimal(19,6) NULL, oct_amount decimal(19,6) NULL,
    oct_prev decimal(19,6) NULL, oct_curr decimal(19,6) NULL, oct_printed_n int NULL, oct_dept nvarchar(100) NULL,
    oct_job nvarchar(100) NULL, oct_date date NULL, oct_tax nvarchar(40) NULL, oct_link varchar(20) NULL;
GO
UPDATE m SET
    role = CASE WHEN m.new_code = 'MR_BK' THEN 'BK' WHEN m.new_code = 'MR_CL' THEN 'CL'
                WHEN m.new_code LIKE 'RA[_]%' THEN 'RENTAL' ELSE 'NA' END,
    target_type = CASE WHEN m.new_code = 'MR_BK' THEN 'BK' WHEN m.new_code = 'MR_CL' THEN 'CL' ELSE m.new_code END,
    is_flat = CASE WHEN m.new_code LIKE 'RA[_]%' OR m.new_code LIKE 'MIN[_]%' THEN 'Y' ELSE 'N' END,
    n_months = CASE WHEN m.new_code LIKE 'RA[_]%' OR m.new_code LIKE 'MIN[_]%'
                    THEN TRY_CONVERT(int, SUBSTRING(m.new_code, CHARINDEX('_', m.new_code) + 1, 10)) END,
    waive_kind = CASE WHEN m.v8_mtype LIKE '%(W)%' THEN CASE WHEN m.min_chg < 0 THEN 'CONTRA' ELSE 'RENT' END END,
    oct_inv = o.inv_no, oct_rate = o.blk_rate, oct_min = o.blk_min, oct_foc = o.blk_foc, oct_rebate = o.blk_rebate,
    oct_charge = o.blk_charge, oct_amount = o.amount, oct_prev = o.blk_last,
    oct_curr = o.reading,
    oct_printed_n = o.printed_n, oct_dept = o.dept, oct_job = o.job, oct_date = TRY_CONVERT(date, o.inv_date),
    oct_tax = o.tax, oct_link = o.link_status
FROM dbo.stg_meter m
LEFT JOIN dbo.stg_oct_link o ON o.v8_meter_key = m.v8_meter_key;
GO
/* ------------------------------------------------------------------ items to create (05/12)
   The workbook's "要新建的item" sheet, plus every RA_n a Master meter now needs that is neither in the book nor on
   the sheet (RA_15 for CSSI 00003638, RA-15MTH_EB2B). The extra ones copy the sheet's RA rows: MONTHLY RENTAL,
   MTH, item type R001; CreateItems puts them in R004 with SV-6 like every RA_n. phase3\CreateItems.cs reads this. */
DROP TABLE IF EXISTS dbo.stg_newitem;
SELECT TRY_CONVERT(int, src_row) AS src_row, LTRIM(RTRIM(code)) AS code, LTRIM(RTRIM(col)) AS col, item_group,
       LTRIM(RTRIM(UOM)) AS UOM, LTRIM(RTRIM(Item_Type)) AS Item_Type, CAST('WORKBOOK' AS varchar(10)) AS src
INTO dbo.stg_newitem
FROM dbo.raw_map_newitem WHERE ISNULL(LTRIM(RTRIM(code)), '') <> '';
GO
INSERT dbo.stg_newitem (src_row, code, col, item_group, UOM, Item_Type, src)
SELECT 1000 + ROW_NUMBER() OVER (ORDER BY TRY_CONVERT(int, SUBSTRING(x.new_code, 4, 10))), x.new_code,
       N'MONTHLY RENTAL ( /' + SUBSTRING(x.new_code, 4, 10) + N')', N'RENTAL(?)', N'MTH', N'R001', 'MASTER'
FROM (SELECT DISTINCT new_code FROM dbo.stg_meter
      WHERE new_code LIKE 'RA[_][0-9]%' AND SUBSTRING(new_code, 4, 10) NOT LIKE '%[^0-9]%') x
WHERE NOT EXISTS (SELECT 1 FROM dbo.raw_ac_item a WHERE a.ItemCode = x.new_code)
  AND NOT EXISTS (SELECT 1 FROM dbo.stg_newitem n WHERE n.code = x.new_code);
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'item', NULL, NULL, n.code, 'NEW_ITEM_ADDED', 'INFO',
       n.code + N'：Master 的 meter 要用，AutoCount 和要新建的 item 清单都没有，照 RA 的样子加进要新建的清单（'
       + CAST((SELECT COUNT(*) FROM dbo.stg_meter m WHERE m.new_code = n.code) AS nvarchar) + N' 个 meter）'
FROM dbo.stg_newitem n WHERE n.src = 'MASTER';
GO
/* .C / .R meters go back to a machine: the serial in the code, else the only machine, else the first */
WITH cand AS (
    SELECT m.meter_id, c.tag AS mtag, c.seq,
           CASE WHEN LEN(c.serial) >= 5 AND UPPER(m.v8_stock + ' ' + m.v8_mtype + ' ' + m.mname) LIKE '%' + UPPER(c.serial) + '%' THEN 1 ELSE 0 END AS hit,
           COUNT(*) OVER (PARTITION BY m.meter_id) AS machines
    FROM dbo.stg_meter m JOIN dbo.stg_cssi c ON c.contract_no = m.contract_no AND c.kind = 'M'
    WHERE m.src_kind IN ('C', 'R')),
pick AS (
    SELECT meter_id,
           CASE WHEN SUM(hit) = 1 THEN MAX(CASE WHEN hit = 1 THEN mtag END)
                WHEN MAX(machines) = 1 THEN MAX(mtag) END AS mtag,
           CASE WHEN SUM(hit) = 1 THEN 'SERIAL' WHEN MAX(machines) = 1 THEN 'ONLY_MACHINE'
                WHEN SUM(hit) > 1 THEN 'SERIAL_AMBIGUOUS' ELSE 'UNRESOLVED' END AS rule_
    FROM cand GROUP BY meter_id)
UPDATE m SET target_tag = COALESCE(p.mtag, (SELECT TOP 1 c.tag FROM dbo.stg_cssi c WHERE c.contract_no = m.contract_no AND c.kind = 'M' ORDER BY c.seq, c.tag)),
             split_rule = p.rule_
FROM dbo.stg_meter m JOIN pick p ON p.meter_id = m.meter_id;

UPDATE dbo.stg_meter SET target_tag = tag, split_rule = 'OWN' WHERE src_kind = 'M';
-- contracts with no machine at all (only a .R / .C): the pseudo item becomes the contract's group item
UPDATE dbo.stg_meter SET target_tag = tag, split_rule = 'GROUP_ITEM' WHERE target_tag IS NULL;

INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', contract_no, tag, CAST(meter_id AS nvarchar), 'CR_UNRESOLVED', 'WARN',
       v8_stock + N' / ' + v8_mtype + N' 放在合约第一台机器 ' + target_tag + N'（等 Jean 指定）'
FROM dbo.stg_meter WHERE split_rule IN ('UNRESOLVED', 'SERIAL_AMBIGUOUS');
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'contract', contract_no, tag, NULL, 'GROUP_ITEM', 'INFO', N'合约没有机器，只有 ' + tag + N'：建成合约的 group item（IsGroupItem=Y）'
FROM (SELECT DISTINCT contract_no, tag FROM dbo.stg_meter WHERE split_rule = 'GROUP_ITEM') x;
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', contract_no, tag, CAST(meter_id AS nvarchar), 'MAP_' + CASE map_status WHEN N'要 Jean 定' THEN 'ASK_JEAN' WHEN N'期数要确认' THEN 'TERM_CONFIRM'
       WHEN N'税码冲突' THEN 'TAX_CONFLICT' WHEN N'不收税' THEN 'NO_TAX' ELSE 'OTHER' END, 'WARN',
       N'用建议的 ' + new_code + N'；' + map_note
FROM dbo.stg_meter WHERE map_status IN (N'要 Jean 定', N'期数要确认', N'税码冲突', N'不收税');
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', contract_no, tag, CAST(meter_id AS nvarchar), 'NO_NEW_CODE', 'ERROR', v8_stock + N' / ' + v8_mtype
FROM dbo.stg_meter WHERE ISNULL(new_code, '') = '';
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', contract_no, tag, CAST(meter_id AS nvarchar), 'CODE_NO_ITEM', 'ERROR',
       v8_mtype + N' → ' + new_code + N'：AutoCount 没有这个 item，也不在要新建的 item 清单'
FROM dbo.stg_meter m
WHERE new_code NOT IN ('', 'MR_BK', 'MR_CL')
  AND NOT EXISTS (SELECT 1 FROM dbo.raw_ac_item a WHERE a.ItemCode = m.new_code)
  AND NOT EXISTS (SELECT 1 FROM dbo.stg_newitem n WHERE n.code = m.new_code);
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', contract_no, tag, CAST(meter_id AS nvarchar), 'OCT_' + oct_link, 'WARN', oct_inv + N' ' + v8_mtype
FROM dbo.stg_meter WHERE oct_link IN ('NO_LINE', 'READING_BELOW_LAST');
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', m.contract_no, m.tag, CAST(m.meter_id AS nvarchar), 'OCT_TYPE_RENAMED', 'INFO',
       m.oct_inv + N'：10 月开单时是 ' + o.billed_stock + N'，Master 现在是 ' + m.v8_mtype + N'（同一个 meter，改了类型）'
FROM dbo.stg_meter m JOIN dbo.stg_oct_link o ON o.v8_meter_key = m.v8_meter_key WHERE o.billed_stock IS NOT NULL;
GO
/* ------------------------------------------------------------------ one combined meter, free copies per machine (26/11)
   Most merged contracts keep one V8 meter per machine under the .C (CSSI 3624: three BK meters, each with its own
   FOC). Two keep ONE meter for the whole fleet -- the summed reading -- while the free copies are per machine:
     CSSI 3629 ARENA STABIL  MR2610.0821  6 machines, 4 with FOC 6,000  -> billed 7,131 of 24,032
     CSSI 3906 SKY ACTIVE    MR2610.0847.R 14 machines, 10 with FOC 5,000, 3% rebate per machine -> 40,094 of 76,599
   V8 cannot take FOC per machine off one reading, so ATP worked it out in Excel (00001936.F "CALCULATION FOC")
   and typed the quantity. Migrated as one meter the plug-in bills the whole 24,032.

   Rule: a .C BK / CL meter that is the only one of its role on the .C, in a contract of 2+ machines that all have
   their own PUMS readings (raw_cust_pums, 01b_load_pums.py), is replaced by one meter per machine -- the machine's
   own reading, its FOC from CUSTOMER DETAIL, the .C's rate and rebate -- when October proves it: that way gives
   the October quantity and the summed way does not. The plug-in merges the machines into one line
   (MergeGroupCodeMeter COPIES) and floors the rebate per machine (ScpInvoiceBuilder), as ATP's Excel does.
   The machines get the meters, so PUMS can fill each reading at go-live; the .C meter goes (02b, SPLIT_PER_MACHINE). */
IF OBJECT_ID('dbo.raw_cust_pums') IS NULL THROW 50001, 'raw_cust_pums missing: run 01b_load_pums.py first', 1;
ALTER TABLE dbo.stg_meter ADD split_v8_key bigint NULL;
GO
DROP TABLE IF EXISTS dbo.stg_split_c;
WITH cm AS (
    SELECT m.meter_id, m.contract_no, m.tag, m.role, m.v8_meter_key, m.foc, m.rebate, m.oct_prev, m.oct_curr,
           COUNT(*) OVER (PARTITION BY m.tag, m.role) AS n_role
    FROM dbo.stg_meter m WHERE m.src_kind = 'C' AND m.role IN ('BK', 'CL')),
mach AS (
    SELECT c.contract_no, c.tag, ISNULL(u.foc_bk, 0) AS foc_bk, ISNULL(u.foc_cl, 0) AS foc_cl, ISNULL(u.rate_cl, 0) AS rate_cl,
           dbo.fn_n(p.sep_bk) AS sep_bk, dbo.fn_n(p.oct_bk) AS oct_bk, dbo.fn_n(p.sep_cl) AS sep_cl, dbo.fn_n(p.oct_cl) AS oct_cl,
           COUNT(*) OVER (PARTITION BY c.contract_no) AS machines
    FROM dbo.stg_cssi c LEFT JOIN dbo.stg_cust u ON u.tag = c.tag LEFT JOIN dbo.raw_cust_pums p ON p.tag = c.tag
    WHERE c.kind = 'M'),
-- the machines that get a meter of the .C's role: every machine for BK; for CL the ones with a colour rate or colour usage
pm AS (
    SELECT cm.meter_id, cm.rebate, mach.tag, mach.machines,
           CASE cm.role WHEN 'BK' THEN mach.sep_bk ELSE mach.sep_cl END AS sep_r,
           CASE cm.role WHEN 'BK' THEN mach.oct_bk ELSE mach.oct_cl END AS oct_r,
           CASE cm.role WHEN 'BK' THEN mach.foc_bk ELSE mach.foc_cl END AS mfoc
    FROM cm JOIN mach ON mach.contract_no = cm.contract_no
    WHERE cm.n_role = 1
      AND (cm.role = 'BK' OR mach.rate_cl > 0 OR ISNULL(mach.oct_cl, 0) - ISNULL(mach.sep_cl, 0) > 0)),
pm2 AS (   -- per machine: copies over its own FOC, less the rebate floored per machine
    SELECT pm.*, e.ex, e.ex - FLOOR(e.ex * pm.rebate / 100) AS bill
    FROM pm CROSS APPLY (SELECT CASE WHEN pm.oct_r - pm.sep_r - pm.mfoc > 0 THEN pm.oct_r - pm.sep_r - pm.mfoc ELSE 0 END AS ex) e),
pqs AS (SELECT meter_id, MAX(machines) AS machines, COUNT(*) AS n, COUNT(oct_r - sep_r) AS n_read, SUM(bill) AS pm_qty
        FROM pm2 GROUP BY meter_id),
oq AS (SELECT v8_meter_key, MAX(qty) AS qty FROM dbo.stg_oct_link GROUP BY v8_meter_key),
cand AS (
    SELECT cm.meter_id, cm.contract_no, cm.tag, cm.role, cm.v8_meter_key, pqs.machines, pqs.n AS meters_new, pqs.pm_qty,
           x.ex - FLOOR(x.ex * cm.rebate / 100) AS comb_qty, oq.qty AS oct_qty,
           CASE WHEN pqs.n_read = pqs.n AND pqs.machines >= 2 THEN 1 ELSE 0 END AS complete
    FROM cm JOIN pqs ON pqs.meter_id = cm.meter_id
    CROSS APPLY (SELECT CASE WHEN cm.oct_curr - cm.oct_prev - cm.foc > 0 THEN cm.oct_curr - cm.oct_prev - cm.foc ELSE 0 END AS ex) x
    LEFT JOIN oq ON oq.v8_meter_key = cm.v8_meter_key),
ok AS (   -- the contract: every candidate complete, every October quantity reproduced, and the split changes one of them
    SELECT contract_no FROM cand GROUP BY contract_no
    HAVING MIN(complete) = 1
       AND SUM(CASE WHEN oct_qty IS NOT NULL AND pm_qty <> oct_qty THEN 1 ELSE 0 END) = 0
       AND SUM(CASE WHEN oct_qty IS NOT NULL AND comb_qty <> oct_qty THEN 1 ELSE 0 END) > 0)
SELECT c.* INTO dbo.stg_split_c FROM cand c JOIN ok ON ok.contract_no = c.contract_no;

-- the machines' meters: the .C meter's terms, the machine's own FOC and readings
INSERT dbo.stg_meter (meter_id, tag, src_kind, contract_no, jean_row, v8_meter_key, v8_mtype, v8_stock, mname, new_code, jean_code,
    category, map_status, jean_tax, map_note, rate, min_chg, foc, rebate, ladder, initial_reading, initial_date, jean_rate, jean_min,
    role, target_type, is_flat, n_months, target_tag, split_rule, waive_kind, oct_inv, oct_rate, oct_min, oct_foc, oct_rebate,
    oct_charge, oct_amount, oct_prev, oct_curr, oct_printed_n, oct_dept, oct_job, oct_date, oct_tax, oct_link, split_v8_key)
SELECT 100000 + ROW_NUMBER() OVER (ORDER BY m.meter_id, c.tag), c.tag, 'M', m.contract_no, m.jean_row, NULL, m.v8_mtype, m.v8_stock,
    m.mname, m.new_code, m.jean_code, m.category, m.map_status, m.jean_tax, m.map_note, m.rate, m.min_chg,
    CASE m.role WHEN 'BK' THEN ISNULL(u.foc_bk, 0) ELSE ISNULL(u.foc_cl, 0) END, m.rebate, m.ladder,
    CASE m.role WHEN 'BK' THEN dbo.fn_n(p.sep_bk) ELSE dbo.fn_n(p.sep_cl) END, TRY_CONVERT(date, p.sep_date), m.jean_rate, m.jean_min,
    m.role, m.target_type, m.is_flat, m.n_months, c.tag, 'PER_MACHINE_FOC', m.waive_kind, m.oct_inv, m.oct_rate, m.oct_min,
    CASE m.role WHEN 'BK' THEN ISNULL(u.foc_bk, 0) ELSE ISNULL(u.foc_cl, 0) END, m.oct_rebate, NULL, NULL,
    CASE m.role WHEN 'BK' THEN dbo.fn_n(p.sep_bk) ELSE dbo.fn_n(p.sep_cl) END,
    CASE m.role WHEN 'BK' THEN dbo.fn_n(p.oct_bk) ELSE dbo.fn_n(p.oct_cl) END,
    m.oct_printed_n, m.oct_dept, m.oct_job, m.oct_date, m.oct_tax, m.oct_link, m.v8_meter_key
FROM dbo.stg_split_c s
JOIN dbo.stg_meter m ON m.meter_id = s.meter_id
JOIN dbo.stg_cssi c ON c.contract_no = s.contract_no AND c.kind = 'M'
LEFT JOIN dbo.stg_cust u ON u.tag = c.tag
LEFT JOIN dbo.raw_cust_pums p ON p.tag = c.tag
WHERE m.role = 'BK' OR ISNULL(u.rate_cl, 0) > 0 OR ISNULL(dbo.fn_n(p.oct_cl), 0) - ISNULL(dbo.fn_n(p.sep_cl), 0) > 0;

UPDATE m SET split_rule = 'SPLIT_TO_MACHINES' FROM dbo.stg_meter m JOIN dbo.stg_split_c s ON s.meter_id = m.meter_id;

INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', contract_no, tag, CAST(meter_id AS nvarchar), 'PER_MACHINE_FOC', 'INFO',
       role + N'：V8 一个合起来的 meter；FOC 是每台机器各自的。拆成 ' + CAST(meters_new AS nvarchar) + N' 台机器各自的 meter（各自 PUMS 读数、各自 FOC）。'
       + N'10 月：每台各自算 ' + CONVERT(nvarchar, CAST(pm_qty AS decimal(18,0))) + N'，合起来算 ' + CONVERT(nvarchar, CAST(comb_qty AS decimal(18,0)))
       + N'，发票 ' + ISNULL(CONVERT(nvarchar, CAST(oct_qty AS decimal(18,0))), N'-')
FROM dbo.stg_split_c;
GO
