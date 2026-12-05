/* Phase 2b -- the target rows, in exactly AED_ATPNEW's column layout (ATP_MIG only).
   src_*  : the computed values, one table per target, with helper columns (_contract, _tag, ...)
   tgt_*  : SELECT TOP 0 * INTO from AED_ATPNEW, filled by usp_fill (keys are staging keys;
            phase 3 maps them to the real identities)
*/
IF DB_NAME() <> 'ATP_MIG' THROW 50000, 'Run this only in ATP_MIG', 1;
GO
/* ------------------------------------------------------------------ generic fill: lengths + NULLs logged, then insert */
CREATE OR ALTER PROCEDURE dbo.usp_fill @src sysname, @tgt sysname, @key sysname AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @c sysname, @ty sysname, @len int, @nullable bit, @sql nvarchar(max);
    DECLARE @hasC bit = CASE WHEN COL_LENGTH(@src, '_contract') IS NOT NULL THEN 1 ELSE 0 END;
    DECLARE @hasT bit = CASE WHEN COL_LENGTH(@src, '_tag') IS NOT NULL THEN 1 ELSE 0 END;
    DECLARE cur CURSOR LOCAL FAST_FORWARD FOR
        SELECT t.name, ty.name, CASE WHEN ty.name IN ('nvarchar', 'nchar') AND t.max_length > 0 THEN t.max_length / 2
                                     WHEN ty.name IN ('varchar', 'char') AND t.max_length > 0 THEN t.max_length ELSE -1 END,
               t.is_nullable
        FROM sys.columns t JOIN sys.types ty ON ty.user_type_id = t.user_type_id
        WHERE t.object_id = OBJECT_ID(@tgt) AND t.is_identity = 0
          AND EXISTS (SELECT 1 FROM sys.columns s WHERE s.object_id = OBJECT_ID(@src) AND s.name = t.name);
    OPEN cur; FETCH NEXT FROM cur INTO @c, @ty, @len, @nullable;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        IF @len > 0
        BEGIN
            SET @sql = N'INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail) SELECT '''
                + @tgt + N''', ' + CASE WHEN @hasC = 1 THEN N'_contract' ELSE N'NULL' END + N', '
                + CASE WHEN @hasT = 1 THEN N'_tag' ELSE N'NULL' END + N', CAST(' + QUOTENAME(@key) + N' AS nvarchar(50)), ''TOO_LONG'', ''WARN'', N'''
                + @c + N' 超过 ' + CAST(@len AS nvarchar) + N' 字，会截断：'' + LEFT(' + QUOTENAME(@c) + N', 200) FROM ' + @src
                + N' WHERE LEN(' + QUOTENAME(@c) + N') > ' + CAST(@len AS nvarchar);
            EXEC (@sql);
        END
        IF @nullable = 0
        BEGIN
            SET @sql = N'INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail) SELECT '''
                + @tgt + N''', ' + CASE WHEN @hasC = 1 THEN N'_contract' ELSE N'NULL' END + N', '
                + CASE WHEN @hasT = 1 THEN N'_tag' ELSE N'NULL' END + N', CAST(' + QUOTENAME(@key) + N' AS nvarchar(50)), ''NULL_IN_NOT_NULL'', ''ERROR'', N'''
                + @c + N''' FROM ' + @src + N' WHERE ' + QUOTENAME(@c) + N' IS NULL';
            EXEC (@sql);
        END
        FETCH NEXT FROM cur INTO @c, @ty, @len, @nullable;
    END
    CLOSE cur; DEALLOCATE cur;

    DECLARE @cols nvarchar(max), @sel nvarchar(max);
    SELECT @cols = STRING_AGG(CAST(QUOTENAME(t.name) AS nvarchar(max)), N',') WITHIN GROUP (ORDER BY t.column_id),
           @sel = STRING_AGG(CAST(CASE WHEN ty.name IN ('nvarchar', 'nchar', 'varchar', 'char') AND t.max_length > 0
                    THEN N'LEFT(' + QUOTENAME(t.name) + N',' + CAST(CASE WHEN ty.name LIKE 'n%' THEN t.max_length / 2 ELSE t.max_length END AS nvarchar) + N')'
                    ELSE QUOTENAME(t.name) END AS nvarchar(max)), N',') WITHIN GROUP (ORDER BY t.column_id)
    FROM sys.columns t JOIN sys.types ty ON ty.user_type_id = t.user_type_id
    WHERE t.object_id = OBJECT_ID(@tgt)
      AND EXISTS (SELECT 1 FROM sys.columns s WHERE s.object_id = OBJECT_ID(@src) AND s.name = t.name);
    SET @sql = CASE WHEN OBJECTPROPERTY(OBJECT_ID(@tgt), 'TableHasIdentity') = 1 THEN N'SET IDENTITY_INSERT ' + @tgt + N' ON; ' ELSE N'' END
             + N'INSERT ' + @tgt + N' (' + @cols + N') SELECT ' + @sel + N' FROM ' + @src + N';'
             + CASE WHEN OBJECTPROPERTY(OBJECT_ID(@tgt), 'TableHasIdentity') = 1 THEN N' SET IDENTITY_INSERT ' + @tgt + N' OFF;' ELSE N'' END;
    EXEC (@sql);
END
GO
/* ------------------------------------------------------------------ contract-level facts */
DROP TABLE IF EXISTS dbo.stg_contract;
WITH lead AS (
    SELECT c.*, ROW_NUMBER() OVER (PARTITION BY c.contract_no ORDER BY CASE c.kind WHEN 'M' THEN 0 ELSE 1 END, c.seq, c.tag) AS rn
    FROM dbo.stg_cssi c),
agg AS (
    SELECT contract_no, COUNT(*) AS members, SUM(CASE WHEN kind = 'M' THEN 1 ELSE 0 END) AS machines,
           MIN(start_date) AS start_date, MAX(expiry_date) AS expiry_date,
           COUNT(DISTINCT debtor) AS debtors
    FROM dbo.stg_cssi GROUP BY contract_no),
oct AS (
    SELECT contract_no, COUNT(*) AS oct_meters, COUNT(DISTINCT oct_inv) AS oct_invoices
    FROM dbo.stg_meter WHERE oct_inv IS NOT NULL GROUP BY contract_no)
SELECT ROW_NUMBER() OVER (ORDER BY a.contract_no) AS ck, a.*, l.tag AS lead_tag, l.debtor, l.debtor_name,
       ISNULL(o.oct_meters, 0) AS oct_meters, ISNULL(o.oct_invoices, 0) AS oct_invoices,
       CAST(NULL AS int) AS mode, CAST(NULL AS varchar(30)) AS mode_src,
       CAST(NULL AS char(1)) AS basis, CAST(NULL AS int) AS bill_day, CAST(NULL AS int) AS rental_day,
       CAST(NULL AS nvarchar(100)) AS dept, CAST(NULL AS nvarchar(100)) AS proj,
       CAST(NULL AS date) AS expiry_target, CAST(NULL AS nvarchar(400)) AS expiry_note,
       CAST(NULL AS nvarchar(100)) AS default_from
INTO dbo.stg_contract
FROM agg a JOIN lead l ON l.contract_no = a.contract_no AND l.rn = 1
LEFT JOIN oct o ON o.contract_no = a.contract_no;
GO
-- Mode: what the October invoices did, from the 19/11 per-contract analysis (keyed by CSSI base number)
WITH f AS (
    SELECT dbo.fn_s(CSSI) AS base_tag, TRY_CONVERT(int, dbo.fn_n(Mode_2)) AS mode FROM dbo.raw_fmt_contract),
m AS (
    SELECT DISTINCT c.contract_no, f.mode FROM dbo.stg_cssi c JOIN f ON f.base_tag = c.base_tag WHERE f.mode IS NOT NULL),
pick AS (
    SELECT contract_no, MIN(mode) AS mode, COUNT(*) AS n FROM m GROUP BY contract_no)
UPDATE s SET mode = ISNULL(p.mode, 1),
             mode_src = CASE WHEN p.contract_no IS NULL THEN 'DEFAULT_1' WHEN p.n > 1 THEN 'OCT_CONFLICT' ELSE 'OCT' END
FROM dbo.stg_contract s LEFT JOIN pick p ON p.contract_no = s.contract_no;

INSERT dbo.stg_flag (entity, contract_no, flag, severity, detail)
SELECT 'contract', contract_no, 'MODE_' + mode_src, CASE WHEN mode_src = 'OCT_CONFLICT' THEN 'WARN' ELSE 'INFO' END,
       N'用 Mode ' + CAST(mode AS nvarchar) + CASE WHEN mode_src = 'DEFAULT_1' THEN N'（10 月格式分析里没有这个合约）'
                                                 ELSE N'（合约里几台机器 10 月的格式不同，取最小的）' END
FROM dbo.stg_contract WHERE mode_src <> 'OCT';

-- Rental basis from the client's Excel (ACCRUAL / PREPAYMENT)
WITH b AS (
    SELECT c.contract_no, u.rental_type, COUNT(*) AS n
    FROM dbo.stg_cssi c JOIN dbo.stg_cust u ON u.tag = c.tag
    WHERE u.rental_type IN ('ACCRUAL', 'PREPAYMENT') GROUP BY c.contract_no, u.rental_type),
p AS (
    SELECT contract_no, MAX(CASE WHEN rental_type = 'PREPAYMENT' THEN n ELSE 0 END) AS pre,
           MAX(CASE WHEN rental_type = 'ACCRUAL' THEN n ELSE 0 END) AS acc FROM b GROUP BY contract_no)
UPDATE s SET basis = CASE WHEN p.pre > p.acc THEN 'P' ELSE 'A' END
FROM dbo.stg_contract s LEFT JOIN p ON p.contract_no = s.contract_no;
UPDATE dbo.stg_contract SET basis = 'A' WHERE basis IS NULL;
INSERT dbo.stg_flag (entity, contract_no, flag, severity, detail)
SELECT 'contract', s.contract_no, 'BASIS_CONFLICT', 'WARN', N'Excel 里 ACCRUAL 和 PREPAYMENT 都有，用 ' + s.basis
FROM dbo.stg_contract s
WHERE (SELECT COUNT(DISTINCT u.rental_type) FROM dbo.stg_cssi c JOIN dbo.stg_cust u ON u.tag = c.tag
       WHERE c.contract_no = s.contract_no AND u.rental_type IN ('ACCRUAL', 'PREPAYMENT')) > 1;

-- Billing day = the October meter invoice's day; rental day = the rental invoice's day (rental-separate modes only)
WITH d AS (
    SELECT contract_no, CASE WHEN role = 'RENTAL' THEN 'R' ELSE 'M' END AS k, DAY(oct_date) AS dd, COUNT(*) AS n
    FROM dbo.stg_meter WHERE oct_date IS NOT NULL GROUP BY contract_no, CASE WHEN role = 'RENTAL' THEN 'R' ELSE 'M' END, DAY(oct_date)),
r AS (SELECT d.*, ROW_NUMBER() OVER (PARTITION BY contract_no, k ORDER BY n DESC, dd) AS rn FROM d)
UPDATE s SET bill_day = COALESCE((SELECT TOP 1 dd FROM r WHERE r.contract_no = s.contract_no AND r.k = 'M' AND r.rn = 1),
                                 (SELECT TOP 1 dd FROM r WHERE r.contract_no = s.contract_no AND r.k = 'R' AND r.rn = 1), 1),
             rental_day = ISNULL((SELECT TOP 1 dd FROM r WHERE r.contract_no = s.contract_no AND r.k = 'R' AND r.rn = 1), 0)
FROM dbo.stg_contract s;
UPDATE dbo.stg_contract SET bill_day = 28 WHERE bill_day > 28;
UPDATE dbo.stg_contract SET rental_day = 28 WHERE rental_day > 28;

-- A contract made only of CSSIs new in Master (no October invoice, not in Jean's list): mode, rental basis and
-- billing days from the same customer's contract with the most CSSIs that V8 billed in October
WITH nw AS (
    SELECT s.contract_no, s.debtor FROM dbo.stg_contract s
    WHERE NOT EXISTS (SELECT 1 FROM dbo.stg_cssi c WHERE c.contract_no = s.contract_no
                      AND ISNULL(c.contract_src, '') NOT IN ('REFNO_NEW', 'NO_REFNO'))),
sib AS (
    SELECT nw.contract_no, o.contract_no AS from_contract, o.mode, o.basis, o.bill_day, o.rental_day,
           ROW_NUMBER() OVER (PARTITION BY nw.contract_no ORDER BY o.members DESC, o.contract_no) AS rn
    FROM nw JOIN dbo.stg_contract o ON o.debtor = nw.debtor AND o.contract_no <> nw.contract_no AND o.oct_meters > 0)
UPDATE s SET mode = sib.mode, mode_src = 'CUSTOMER', basis = sib.basis, bill_day = sib.bill_day,
             rental_day = sib.rental_day, default_from = sib.from_contract
FROM dbo.stg_contract s JOIN sib ON sib.contract_no = s.contract_no AND sib.rn = 1;
DELETE f FROM dbo.stg_flag f JOIN dbo.stg_contract s ON s.contract_no = f.contract_no
WHERE f.flag = 'MODE_DEFAULT_1' AND s.mode_src = 'CUSTOMER';
INSERT dbo.stg_flag (entity, contract_no, flag, severity, detail)
SELECT 'contract', contract_no, 'CUSTOMER_DEFAULT', 'INFO',
       N'Master 新开的合约：Mode ' + CAST(mode AS nvarchar) + N'、租金 ' + basis + N'、开单日 ' + CAST(bill_day AS nvarchar)
       + CASE WHEN rental_day > 0 THEN N'、租金日 ' + CAST(rental_day AS nvarchar) ELSE N'' END
       + N' 跟同客户的合约 ' + default_from
FROM dbo.stg_contract WHERE mode_src = 'CUSTOMER';

INSERT dbo.stg_flag (entity, contract_no, flag, severity, detail)
SELECT 'contract', contract_no, 'BILLDAY_DEFAULT', 'INFO', N'10 月没有开单，开单日先设 1 号'
FROM dbo.stg_contract WHERE oct_meters = 0 AND mode_src <> 'CUSTOMER';

-- Department / project: what the October lines carried; only codes AutoCount has
WITH d AS (
    SELECT contract_no, oct_dept AS v, COUNT(*) AS n FROM dbo.stg_meter WHERE ISNULL(oct_dept, '') <> '' GROUP BY contract_no, oct_dept),
r AS (SELECT d.*, ROW_NUMBER() OVER (PARTITION BY contract_no ORDER BY n DESC, v) AS rn, COUNT(*) OVER (PARTITION BY contract_no) AS kinds FROM d)
UPDATE s SET dept = r.v FROM dbo.stg_contract s JOIN r ON r.contract_no = s.contract_no AND r.rn = 1;
WITH d AS (
    SELECT m.contract_no, COALESCE(NULLIF(m.oct_job, ''), c.job) AS v, COUNT(*) AS n
    FROM dbo.stg_meter m JOIN dbo.stg_cssi c ON c.tag = m.tag WHERE COALESCE(NULLIF(m.oct_job, ''), c.job) <> ''
    GROUP BY m.contract_no, COALESCE(NULLIF(m.oct_job, ''), c.job)),
r AS (SELECT d.*, ROW_NUMBER() OVER (PARTITION BY contract_no ORDER BY n DESC, v) AS rn FROM d)
UPDATE s SET proj = r.v FROM dbo.stg_contract s JOIN r ON r.contract_no = s.contract_no AND r.rn = 1;

INSERT dbo.stg_flag (entity, contract_no, flag, severity, detail)
SELECT 'contract', contract_no, 'DEPT_NOT_IN_AC', 'WARN', N'10 月的部门 ' + dept + N' 不在 AutoCount（或超过 10 字），留空'
FROM dbo.stg_contract s WHERE ISNULL(dept, '') <> '' AND NOT EXISTS (SELECT 1 FROM dbo.raw_ac_dept d WHERE d.DeptNo = s.dept);
UPDATE s SET dept = '' FROM dbo.stg_contract s WHERE NOT EXISTS (SELECT 1 FROM dbo.raw_ac_dept d WHERE d.DeptNo = s.dept);
INSERT dbo.stg_flag (entity, contract_no, flag, severity, detail)
SELECT 'contract', s.contract_no, 'DEPT_MIXED', 'INFO', N'10 月这个合约的行用了 ' + CAST(x.kinds AS nvarchar) + N' 个部门；plug-in 每行都用合约的部门 ' + ISNULL(s.dept, '')
FROM dbo.stg_contract s JOIN (SELECT contract_no, COUNT(DISTINCT oct_dept) AS kinds FROM dbo.stg_meter WHERE ISNULL(oct_dept, '') <> '' GROUP BY contract_no) x
  ON x.contract_no = s.contract_no WHERE x.kinds > 1;
INSERT dbo.stg_flag (entity, contract_no, flag, severity, detail)
SELECT 'contract', contract_no, 'PROJ_NOT_IN_AC', 'WARN', N'project ' + proj + N' 不在 AutoCount，留空'
FROM dbo.stg_contract s WHERE ISNULL(proj, '') <> '' AND NOT EXISTS (SELECT 1 FROM dbo.raw_ac_project p WHERE p.ProjNo = s.proj);
UPDATE s SET proj = '' FROM dbo.stg_contract s WHERE NOT EXISTS (SELECT 1 FROM dbo.raw_ac_project p WHERE p.ProjNo = s.proj);

INSERT dbo.stg_flag (entity, contract_no, flag, severity, detail)
SELECT 'contract', contract_no, 'MULTI_DEBTOR', 'ERROR', N'合约里有 ' + CAST(debtors AS nvarchar) + N' 个不同的客户，用第一台机器的 ' + debtor
FROM dbo.stg_contract WHERE debtors > 1;
INSERT dbo.stg_flag (entity, contract_no, flag, severity, detail)
SELECT 'contract', contract_no, 'DEBTOR_NOT_IN_AC', 'ERROR', N'客户 ' + debtor + N' 不在 AutoCount'
FROM dbo.stg_contract s WHERE NOT EXISTS (SELECT 1 FROM dbo.raw_ac_debtor d WHERE d.AccNo = s.debtor);

-- Expiry, option 4: billed in October -> provisional (cut-over month + 2), the original kept in Note; otherwise kept
UPDATE dbo.stg_contract SET
    expiry_target = CASE WHEN expiry_date < '2026-11-01' AND oct_meters > 0 THEN EOMONTH(GETDATE(), 2) ELSE expiry_date END,
    expiry_note = CASE WHEN expiry_date < '2026-11-01' AND oct_meters > 0
                       THEN N'MIGRATION: original expiry ' + CONVERT(nvarchar, expiry_date, 23) + N' had passed but the contract was still billed in Oct 2026; provisional expiry set, to be renewed.' END;
INSERT dbo.stg_flag (entity, contract_no, flag, severity, detail)
SELECT 'contract', contract_no,
       CASE WHEN oct_meters > 0 THEN 'EXPIRED_PROVISIONAL' ELSE 'EXPIRED_KEPT' END,
       'WARN',
       N'原到期日 ' + CONVERT(nvarchar, expiry_date, 23) +
       CASE WHEN oct_meters > 0 THEN N'，10 月还在开单 → 暂定 ' + CONVERT(nvarchar, expiry_target, 23)
            ELSE N'，10 月没开单 → 保留，进去后 plug-in 会自动停用' END
FROM dbo.stg_contract WHERE expiry_date < '2026-11-01';
INSERT dbo.stg_flag (entity, contract_no, flag, severity, detail)
SELECT 'contract', contract_no, 'EXPIRING_SOON', 'INFO', N'到期日 ' + CONVERT(nvarchar, expiry_date, 23) + N'（2026-11 到 2027-03），要续期'
FROM dbo.stg_contract WHERE expiry_date BETWEEN '2026-11-01' AND '2027-03-31';
INSERT dbo.stg_flag (entity, contract_no, flag, severity, detail)
SELECT 'contract', contract_no, 'NO_EXPIRY', 'INFO', N'没有到期日，合约永远不会自动到期'
FROM dbo.stg_contract WHERE expiry_date IS NULL;
GO
/* Same machine, new CSSI in Master (machine renewed or moved to another customer / contract while the old CSSI is
   still active there): the old CSSI stops the day before the new one starts, so the plug-in never bills the machine
   twice (it bills a machine while COALESCE(item expiry, contract expiry) >= the period). The machine's own expiry
   (src_Item, below); the contract's too when every machine of it moved. A new CSSI that starts before the old one
   (Master kept the deal's start date) changes nothing: flagged. The new CSSI counts even while it waits for its
   meters (stg_cssi_held): Master already moved the machine (A0381 took 00003324 / 00003328 of CSSI 3713 from 01/12). */
DROP TABLE IF EXISTS dbo.stg_serial_move;
SELECT x.* INTO dbo.stg_serial_move FROM (
    SELECT o.tag AS old_tag, o.contract_no AS old_contract, o.start_date AS old_start, o.expiry_date AS old_expiry,
           n.tag AS new_tag, n.contract_no AS new_contract, n.debtor AS new_debtor, n.start_date AS new_start, o.serial, n.held,
           CASE WHEN DATEADD(day, -1, n.start_date) >= ISNULL(o.start_date, '19000101') THEN DATEADD(day, -1, n.start_date) END AS old_end,
           CAST(NULL AS date) AS item_before,
           ROW_NUMBER() OVER (PARTITION BY o.tag ORDER BY n.start_date, n.tag) AS rn
    FROM (SELECT tag, kind, src, serial, contract_no, debtor, start_date, 0 AS held FROM dbo.stg_cssi
          UNION ALL SELECT tag, kind, src, serial, contract_no, debtor, start_date, 1 FROM dbo.stg_cssi_held) n
    JOIN dbo.stg_cssi o ON o.serial = n.serial AND o.tag <> n.tag AND o.kind = 'M' AND o.src = 'JEAN'
    WHERE n.kind = 'M' AND n.src = 'MASTER_NEW' AND LEN(n.serial) >= 5) x
WHERE x.rn = 1;
GO

WITH whole AS (   -- contracts whose every machine moved
    SELECT m.old_contract, MAX(m.old_end) AS old_end
    FROM dbo.stg_serial_move m GROUP BY m.old_contract
    HAVING COUNT(m.old_end) = COUNT(*)
       AND COUNT(*) = (SELECT COUNT(*) FROM dbo.stg_cssi c WHERE c.contract_no = m.old_contract AND c.kind = 'M'))
UPDATE s SET expiry_target = w.old_end,
             expiry_note = N'MIGRATION: machine moved to a new CSSI in Master; contract ends ' + CONVERT(nvarchar, w.old_end, 23)
                           + ISNULL(N' (original expiry ' + CONVERT(nvarchar, s.expiry_date, 23) + N')', N'') + N'.'
FROM dbo.stg_contract s JOIN whole w ON w.old_contract = s.contract_no
WHERE s.expiry_target IS NULL OR s.expiry_target > w.old_end;

GO
/* ------------------------------------------------------------------ the mode's columns */
DROP TABLE IF EXISTS dbo.stg_mode;
CREATE TABLE dbo.stg_mode (mode int PRIMARY KEY, split char(3), r char(1), m char(1));
INSERT dbo.stg_mode VALUES (1,'ONE','A','A'),(2,'ONE','M','A'),(3,'ONE','A','P'),(4,'ONE','M','M'),
 (5,'RS','A','A'),(6,'RS','M','A'),(7,'RS','A','P'),(8,'RS','M','P'),(9,'RS','P','P'),(10,'RS','P','A'),
 (11,'PM','P','P'),(12,'ONE','L','A'),(13,'RS','L','A'),(14,'ONE','P','P'),(15,'RS','L','P');
GO
/* ------------------------------------------------------------------ items: machines + group items */
DROP TABLE IF EXISTS dbo.stg_item;
SELECT ROW_NUMBER() OVER (ORDER BY x.contract_no, x.is_group, x.seq, x.tag) AS ik, x.*
INTO dbo.stg_item
FROM (
    SELECT c.tag, c.contract_no, c.seq, 'N' AS is_group FROM dbo.stg_cssi c WHERE c.kind = 'M'
    UNION ALL
    SELECT DISTINCT m.target_tag, m.contract_no, 0, 'Y' FROM dbo.stg_meter m WHERE m.split_rule = 'GROUP_ITEM') x;
GO
/* ------------------------------------------------------------------ src_Contract */
DROP TABLE IF EXISTS dbo.src_Contract;
SELECT s.ck AS ContractKey, s.contract_no AS ContractNo, N'' AS ContractTypeCode, s.debtor AS DebtorCode,
    s.start_date AS ContractDate, s.start_date AS ServiceStartDate, s.expiry_target AS ServiceExpiryDate,
    CAST(0 AS decimal(19,6)) AS ContractValue, CAST(s.bill_day AS tinyint) AS BillingDay,
    CASE WHEN md.split = 'PM' THEN 'S' ELSE 'G' END AS BillingMode,
    l.addr1 AS Address1, l.addr2 AS Address2, l.addr3 AS Address3, l.addr4 AS Address4,
    l.attention AS Attention, l.phone AS Phone, l.term AS TermCode, l.area AS AreaCode, l.staff AS StaffCode,
    COALESCE(NULLIF(l.branch_name, N''), s.debtor_name) AS [Description], N'' AS Remark1, N'' AS Remark2,
    s.expiry_note AS Note, 'N' AS Inactive, GETDATE() AS Created, GETDATE() AS Modified,
    N'MIGRATION' AS CreatedBy, N'MIGRATION' AS ModifiedBy, GETDATE() AS LastModified, l.refno AS ReferenceNo,
    l.city AS City, l.postcode AS PostalCode, l.state AS [State], l.country AS Country, l.fax AS Fax,
    l.ref1 AS Ref1, l.ref2 AS Ref2, l.ref3 AS Ref3, l.ref4 AS Ref4,
    l.branch_code AS DelBranchCode, l.branch_name AS DelBranchName,
    CONCAT_WS(CHAR(13) + CHAR(10), NULLIF(l.do1, N''), NULLIF(l.do2, N''), NULLIF(l.do3, N''), NULLIF(l.do4, N'')) AS DelAddress,
    l.docity AS DelCity, l.dopostcode AS DelPostalCode, l.dostate AS DelState, l.docountry AS DelCountry,
    l.dophone AS DelPhone, l.dofax AS DelFax, l.doemail AS DelEmail, l.docontact AS DelContactPerson,
    'N' AS BillOnMonthEnd, ISNULL(s.dept, N'') AS DeptNo, ISNULL(s.proj, N'') AS ProjNo, N'' AS StrategyCode,
    CASE WHEN md.split = 'RS' THEN 'Y' ELSE 'N' END AS RentalSeparateInvoice, 'M' AS FOCResetUnit, 0 AS FOCResetN,
    CASE WHEN md.split = 'RS' THEN s.rental_day ELSE 0 END AS RentalBillingDay,
    N'' AS InvoiceReportName, 'N' AS GenerateSOA, N'' AS SOAReportName, 'N' AS PeriodFollowContract,
    'N' AS GenerateMeterListing, N'' AS BillingFormatCode, 'A' AS RentalLineMode, 'A' AS MeterLineMode,
    'Y' AS UseNewLayout, 'B' AS MachineLineShows, 'Y' AS ShowModelOnLine, 'Y' AS ShowSerialOnLine,
    'Y' AS ShowUnitsOnLine, CAST(NULL AS int) AS BillFromPeriod, 'T' AS TierMode, s.basis AS RentalBasis,
    CASE WHEN md.r = 'L' THEN 'Y' ELSE 'N' END AS RentalLumpSum, 'Y' AS ShowReadingsOnLine,
    s.contract_no AS _contract, s.lead_tag AS _tag, s.mode AS _mode
INTO dbo.src_Contract
FROM dbo.stg_contract s
JOIN dbo.stg_cssi l ON l.tag = s.lead_tag
JOIN dbo.stg_mode md ON md.mode = s.mode;
GO
/* ------------------------------------------------------------------ src_Item */
DROP TABLE IF EXISTS dbo.src_Item;
SELECT i.ik AS ItemKey, s.ck AS ContractKey, i.tag AS ServiceItemNo,
    CASE WHEN i.is_group = 'Y' THEN N'' ELSE ISNULL(c.serial, N'') END AS SerialNumber,
    CASE WHEN i.is_group = 'Y' THEN N'GROUP ' + i.tag ELSE COALESCE(NULLIF(c.branch_name, N''), c.debtor_name) END AS [Description],
    CAST(NULL AS tinyint) AS BillingDayOverride, ISNULL(c.dept_raw, N'') AS DepartmentCode, ISNULL(c.job, N'') AS JobCode,
    ISNULL(c.location, N'') AS StockLocationCode, ISNULL(i.seq, 0) AS Pos, 'N' AS Inactive, GETDATE() AS LastModified,
    -- Expiry option 4 on the MACHINE too: the plug-in reads the machine's expiry before the contract's,
    -- and a prepaid machine past its expiry month stops paying rental (ScpBillingRows.ApplyRentalBasis).
    -- Phase 4: 00000742, 00001306 and others lost their October rental because only the contract had
    -- the provisional date. A machine V8 still billed in October gets the same provisional end.
    CASE WHEN c.expiry_date < '2026-11-01'
          AND EXISTS (SELECT 1 FROM dbo.stg_meter mo WHERE mo.target_tag = i.tag AND mo.oct_inv IS NOT NULL)
         THEN EOMONTH(GETDATE(), 2) ELSE c.expiry_date END AS ServiceExpiryDate,
    CASE WHEN i.is_group = 'Y' THEN N'' ELSE ISNULL(c.model, N'') END AS ItemCode,
    ISNULL(c.grade, N'') AS GradeCode, ISNULL(c.city, N'') AS City, ISNULL(c.postcode, N'') AS PostalCode,
    ISNULL(c.state, N'') AS [State], ISNULL(c.country, N'') AS Country, ISNULL(c.fax, N'') AS Fax,
    ISNULL(c.ref1, N'') AS Ref1, ISNULL(c.ref2, N'') AS Ref2, ISNULL(c.ref3, N'') AS Ref3, ISNULL(c.ref4, N'') AS Ref4,
    ISNULL(c.branch_code, N'') AS DelBranchCode, ISNULL(c.branch_name, N'') AS DelBranchName,
    ISNULL(CONCAT_WS(CHAR(13) + CHAR(10), NULLIF(c.do1, N''), NULLIF(c.do2, N''), NULLIF(c.do3, N''), NULLIF(c.do4, N'')), N'') AS DelAddress,
    ISNULL(c.docity, N'') AS DelCity, ISNULL(c.dopostcode, N'') AS DelPostalCode, ISNULL(c.dostate, N'') AS DelState,
    ISNULL(c.docountry, N'') AS DelCountry, ISNULL(c.dophone, N'') AS DelPhone, ISNULL(c.dofax, N'') AS DelFax,
    ISNULL(c.doemail, N'') AS DelEmail, ISNULL(c.docontact, N'') AS DelContactPerson,
    c.note AS Note, ISNULL(c.remark1, N'') AS Remark1, ISNULL(c.remark2, N'') AS Remark2,
    CASE WHEN c.pm_active IN ('T', 'Y', '1') THEN 'Y' ELSE 'N' END AS PMActive,
    COALESCE(NULLIF(UPPER(c.pm_type), N''), N'NONE') AS PMIntervalType, ISNULL(c.pm_value, 0) AS PMIntervalValue,
    c.pm_start AS PMStartDate, c.pm_last AS PMLastServiceDate, CAST(NULL AS date) AS PMNextServiceDate,
    N'' AS PMDept, N'' AS PMJob, N'' AS PMLocation, ISNULL(c.refno, N'') AS ReferenceNo, N'' AS ContractTypeCode,
    ISNULL(c.staff, N'') AS StaffCode, c.start_date AS ServiceStartDate,
    ISNULL(CONCAT_WS(CHAR(13) + CHAR(10), NULLIF(c.addr1, N''), NULLIF(c.addr2, N''), NULLIF(c.addr3, N''), NULLIF(c.addr4, N'')), N'') AS Address1,
    ISNULL(c.attention, N'') AS Attention, ISNULL(c.phone, N'') AS Phone, ISNULL(c.term, N'') AS TermCode,
    ISNULL(c.area, N'') AS AreaCode, 'N' AS MultiMachine, N'' AS OwnerDebtorCode, c.purchase_date AS PurchaseDate,
    N'' AS ServiceTypeCode, i.is_group AS IsGroupItem, '' AS MachineMode,
    -- A merged contract (several original CSSI) that V8 invoiced per CSSI keeps one invoice per CSSI:
    -- the plug-in puts every machine of a contract with the same Bill Group on one invoice
    -- (ScpInvoiceJobs.Build). Phase 4 found 77 merged contracts on 1 invoice where V8 had 2-52.
    -- Not when October had a single invoice for the whole contract (V8 already billed it together).
    CASE WHEN i.is_group = 'N' AND s.oct_invoices <> 1
          AND (SELECT COUNT(DISTINCT c2.base_tag) FROM dbo.stg_cssi c2 WHERE c2.contract_no = i.contract_no) > 1
         THEN LEFT(REPLACE(ISNULL(c.base_tag, i.tag), N' ', N''), 20) ELSE N'' END AS BillGroupCode,
    N'' AS LineGroupCode,
    CASE WHEN i.is_group = 'Y' THEN N'' WHEN md.r = 'A' THEN N'RENTAL' WHEN md.r = 'M' THEN UPPER(ISNULL(c.model, N'')) ELSE N'' END AS MergeGroupCode,
    CASE WHEN i.is_group = 'Y' THEN N'' WHEN md.m = 'A' THEN N'COPIES' WHEN md.m = 'M' THEN UPPER(ISNULL(c.model, N'')) ELSE N'' END AS MergeGroupCodeMeter,
    i.contract_no AS _contract, i.tag AS _tag
INTO dbo.src_Item
FROM dbo.stg_item i
JOIN dbo.stg_contract s ON s.contract_no = i.contract_no
JOIN dbo.stg_mode md ON md.mode = s.mode
LEFT JOIN dbo.stg_cssi c ON c.tag = i.tag;

-- the machine moved to a new CSSI in Master: stop the day before (stg_serial_move)
UPDATE m SET item_before = s.ServiceExpiryDate
FROM dbo.stg_serial_move m JOIN dbo.src_Item s ON s.ServiceItemNo = m.old_tag;
UPDATE s SET ServiceExpiryDate = m.old_end
FROM dbo.src_Item s JOIN dbo.stg_serial_move m ON m.old_tag = s.ServiceItemNo
WHERE m.old_end IS NOT NULL AND (s.ServiceExpiryDate IS NULL OR s.ServiceExpiryDate > m.old_end);
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'machine', m.old_contract, m.old_tag, m.new_tag, 'SERIAL_MOVED', 'WARN',
       N'serial ' + m.serial + N' 在 Master 开了新 CSSI ' + m.new_tag + N'（' + m.new_debtor + N'，合约 ' + m.new_contract
       + N'，' + ISNULL(CONVERT(nvarchar, m.new_start, 23), N'?') + N' 起' + CASE WHEN m.held = 1 THEN N'，还没 meter，在等 Master' ELSE N'' END + N'）'
       + CASE WHEN m.old_end IS NULL THEN N'；新 CSSI 比旧的早开始，没改，要人看'
              WHEN m.item_before IS NULL OR m.item_before > m.old_end
                   THEN N'；旧的 ' + m.old_tag + N' 改成 ' + CONVERT(nvarchar, m.old_end, 23) + N' 停（本来到 '
                        + ISNULL(CONVERT(nvarchar, m.item_before, 23), N'无期限') + N'）'
              ELSE N'；旧的 ' + m.old_tag + N' 本来就 ' + CONVERT(nvarchar, m.item_before, 23) + N' 停，不用改' END
FROM dbo.stg_serial_move m;

INSERT dbo.stg_flag (entity, contract_no, tag, flag, severity, detail)
SELECT 'machine', _contract, _tag, 'MODEL_NOT_IN_AC', 'ERROR', N'机型 ' + ItemCode + N' 不在 AutoCount 的 item'
FROM dbo.src_Item s WHERE ItemCode <> '' AND NOT EXISTS (SELECT 1 FROM dbo.raw_ac_item a WHERE a.ItemCode = s.ItemCode);
INSERT dbo.stg_flag (entity, contract_no, tag, flag, severity, detail)
SELECT 'machine', _contract, _tag, 'GRADE_UNKNOWN', 'WARN', N'等级 ' + GradeCode + N' 不在 V8 的等级表'
FROM dbo.src_Item s WHERE GradeCode <> '' AND NOT EXISTS (SELECT 1 FROM dbo.raw_v8_serviceitemgrade g WHERE g.serviceitemgradecode = s.GradeCode);
INSERT dbo.stg_flag (entity, contract_no, tag, flag, severity, detail)
SELECT 'machine', _contract, _tag, 'AREA_NOT_IN_AC', 'INFO', N'area ' + AreaCode
FROM dbo.src_Item s WHERE AreaCode <> '' AND NOT EXISTS (SELECT 1 FROM dbo.raw_ac_area a WHERE a.AreaCode = s.AreaCode);
INSERT dbo.stg_flag (entity, contract_no, tag, flag, severity, detail)
SELECT 'machine', _contract, _tag, 'STAFF_NOT_IN_AC', 'INFO', N'agent ' + StaffCode
FROM dbo.src_Item s WHERE StaffCode <> '' AND NOT EXISTS (SELECT 1 FROM dbo.raw_ac_agent a WHERE a.SalesAgent = s.StaffCode);
GO
/* ------------------------------------------------------------------ meter prices: the side that reproduces October */
DROP TABLE IF EXISTS dbo.stg_price;
SELECT m.meter_id, m.role, m.is_flat,
    -- V8 (16/11)
    CASE WHEN m.is_flat = 'Y' THEN CASE WHEN m.rate > m.min_chg THEN m.rate ELSE m.min_chg END ELSE m.rate END AS v8_price,
    -- what October billed with
    CASE WHEN m.oct_inv IS NULL THEN NULL
         WHEN m.is_flat = 'Y' THEN COALESCE(CASE WHEN m.oct_rate > m.oct_min THEN m.oct_rate ELSE m.oct_min END,
                                            CASE WHEN ISNULL(m.oct_amount, 0) <> 0 THEN m.oct_amount END)
         ELSE m.oct_rate END AS oct_price,
    -- the client's Excel
    CASE WHEN m.role = 'RENTAL' THEN u.rental_amt WHEN m.role = 'BK' THEN u.rate_bk WHEN m.role = 'CL' THEN u.rate_cl END AS xl_price,
    CASE WHEN m.role = 'BK' THEN u.foc_bk WHEN m.role = 'CL' THEN u.foc_cl END AS xl_foc,
    CAST(NULL AS decimal(19,6)) AS price, CAST(NULL AS varchar(20)) AS price_src
INTO dbo.stg_price
FROM dbo.stg_meter m LEFT JOIN dbo.stg_cust u ON u.tag = m.tag;

UPDATE dbo.stg_price SET
    price = CASE WHEN oct_price IS NULL THEN v8_price
                 WHEN oct_price = v8_price THEN v8_price
                 WHEN xl_price = oct_price THEN xl_price
                 ELSE v8_price END,
    price_src = CASE WHEN oct_price IS NULL THEN 'V8_NO_OCT'
                     WHEN oct_price = v8_price THEN 'V8=OCT'
                     WHEN xl_price = oct_price THEN 'EXCEL=OCT'
                     ELSE 'V8_CHANGED' END;

INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', m.contract_no, m.tag, CAST(m.meter_id AS nvarchar),
       CASE p.price_src WHEN 'EXCEL=OCT' THEN 'PRICE_FROM_EXCEL' ELSE 'PRICE_CHANGED_AFTER_OCT' END, 'WARN',
       m.v8_mtype + N'：V8 ' + CONVERT(nvarchar, CAST(p.v8_price AS decimal(18,4))) + N' / 10 月 ' + CONVERT(nvarchar, CAST(p.oct_price AS decimal(18,4)))
       + N' / Excel ' + ISNULL(CONVERT(nvarchar, CAST(p.xl_price AS decimal(18,4))), N'-') + N' → 用 ' + CONVERT(nvarchar, CAST(p.price AS decimal(18,4)))
FROM dbo.stg_price p JOIN dbo.stg_meter m ON m.meter_id = p.meter_id WHERE p.price_src IN ('EXCEL=OCT', 'V8_CHANGED');
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', m.contract_no, m.tag, CAST(m.meter_id AS nvarchar), 'PRICE_V8_NE_EXCEL', 'INFO',
       m.v8_mtype + N'：V8 ' + CONVERT(nvarchar, CAST(p.v8_price AS decimal(18,4))) + N' / Excel ' + CONVERT(nvarchar, CAST(p.xl_price AS decimal(18,4)))
FROM dbo.stg_price p JOIN dbo.stg_meter m ON m.meter_id = p.meter_id
WHERE p.price_src IN ('V8=OCT', 'V8_NO_OCT') AND p.xl_price IS NOT NULL AND p.xl_price <> p.price
  AND NOT (m.role = 'RENTAL' AND p.xl_price = 0);
GO
/* ------------------------------------------------------------------ one live meter per machine and role
   In a merged contract V8 keeps two copies of a machine's BK / CL / rental: the machine's own (dormant) and the
   per-machine one under the .C / .R (the one it bills). Keeping both would bill twice. Same machine + role:
   BK / CL: the copy Master billed last wins (follow Master, 04/12: CSSI 3800's 00001781.C was re-created on 16/11
   with new meters and MR2611.0379 billed those; the old set, renamed 00001781.C., was last billed in October);
   RENTAL: anything billed in October wins over anything that was not; with nothing billed, the .C / .R copy wins. */
DROP TABLE IF EXISTS dbo.stg_meter_drop;
-- A RENTAL counts as billed only when its October line carried money (phase 4): a V8 "(W)" rent meter sits
-- next to the machine's normal rental and prints 0.00 (MR2610.0393: RA-60 MONTH 150.00, RA-MONTH(W)-10K.60
-- 0.00) -- migrating both billed the rent twice. With neither billed, the normal rental beats the (W) one.
WITH lb AS (   -- the month Master last billed each meter
    SELECT TRY_CONVERT(bigint, t.serviceitemmetertypekey) AS v8_meter_key, EOMONTH(MAX(TRY_CONVERT(date, t.salesinvoicedate))) AS last_month
    FROM dbo.raw_v8_metertrans t WHERE ISNULL(t.salesinvoicecode, '') NOT IN ('', 'None') AND t.cancelled = 'N'
    GROUP BY TRY_CONVERT(bigint, t.serviceitemmetertypekey)),
g0 AS (
    SELECT m.*, lb.last_month, MAX(lb.last_month) OVER (PARTITION BY m.target_tag, m.role) AS group_last
    FROM dbo.stg_meter m LEFT JOIN lb ON lb.v8_meter_key = COALESCE(m.v8_meter_key, m.split_v8_key)
    WHERE m.role IN ('BK', 'CL', 'RENTAL') AND ISNULL(m.waive_kind, '') <> 'CONTRA'),
g AS (
    SELECT m.meter_id, m.contract_no, m.tag, m.target_tag, m.role, m.v8_mtype,
           CASE WHEN m.tag = m.target_tag THEN 'own' ELSE 'moved' END AS src,
           CASE WHEN m.role = 'RENTAL'
                THEN CASE WHEN EXISTS (SELECT 1 FROM dbo.stg_oct_link k WHERE k.v8_meter_key = m.v8_meter_key AND ISNULL(k.amount, 0) <> 0)
                          THEN 1 ELSE 0 END
                ELSE CASE WHEN m.last_month IS NOT NULL AND m.last_month = m.group_last THEN 1 ELSE 0 END END AS billed,
           CASE WHEN m.waive_kind = 'RENT' THEN 1 ELSE 0 END AS is_w
    FROM g0 m),
a AS (
    SELECT g.*, MAX(billed) OVER (PARTITION BY target_tag, role) AS any_billed,
           SUM(CASE WHEN src = 'moved' THEN 1 ELSE 0 END) OVER (PARTITION BY target_tag, role) AS moved_n,
           SUM(1 - is_w) OVER (PARTITION BY target_tag, role) AS normal_n,
           COUNT(*) OVER (PARTITION BY target_tag, role) AS n
    FROM g)
SELECT meter_id, contract_no, tag, target_tag, role, v8_mtype,
       CAST(CASE WHEN any_billed = 1 AND billed = 0 THEN CASE WHEN role = 'RENTAL' THEN 'NOT_BILLED_OCT' ELSE 'NOT_BILLED_LAST' END
                 WHEN is_w = 1 THEN 'W_RENT_DUPLICATE' ELSE 'OWN_DORMANT' END AS varchar(30)) AS reason
INTO dbo.stg_meter_drop
FROM a
WHERE n > 1 AND ((any_billed = 1 AND billed = 0) OR (any_billed = 0 AND src = 'own' AND moved_n > 0)
                 OR (any_billed = 0 AND is_w = 1 AND normal_n > 0));

-- Jean's sheet has "CSSI 00001781.C." next to "CSSI 00001781.C" (a typed extra dot): its meters are copies of
-- the real .C's and billed a second MIN 1764.00 on CSSI 3800 (phase 4). The dotted copy goes.
INSERT dbo.stg_meter_drop (meter_id, contract_no, tag, target_tag, role, v8_mtype, reason)
SELECT m.meter_id, m.contract_no, m.tag, m.target_tag, m.role, m.v8_mtype, 'JEAN_TYPO_DUPLICATE'
FROM dbo.stg_meter m
WHERE m.tag LIKE '%.' AND NOT EXISTS (SELECT 1 FROM dbo.stg_meter_drop d WHERE d.meter_id = m.meter_id)
  AND EXISTS (SELECT 1 FROM dbo.stg_meter x WHERE x.tag = LEFT(m.tag, LEN(m.tag) - 1) AND x.target_type = m.target_type);

-- A .C meter that 02a replaced by one meter per machine (free copies per machine, CSSI 3629 / 3906): the
-- machines' meters bill it, the summed one goes.
INSERT dbo.stg_meter_drop (meter_id, contract_no, tag, target_tag, role, v8_mtype, reason)
SELECT m.meter_id, m.contract_no, m.tag, m.target_tag, m.role, m.v8_mtype, 'SPLIT_PER_MACHINE'
FROM dbo.stg_meter m
WHERE m.split_rule = 'SPLIT_TO_MACHINES' AND NOT EXISTS (SELECT 1 FROM dbo.stg_meter_drop d WHERE d.meter_id = m.meter_id);

-- A machine's own rental that V8 did not bill in October, in a contract whose rental V8 billed as a lump on a
-- .R / .C (phase 4: CSSI 3770 billed 5,097.00 on 00002726.R while 00002726.02-.10 kept dormant rentals of
-- their own, 4,417.84 together). October is the answer: the lump stays, the dormant ones are not migrated.
INSERT dbo.stg_meter_drop (meter_id, contract_no, tag, target_tag, role, v8_mtype, reason)
SELECT m.meter_id, m.contract_no, m.tag, m.target_tag, m.role, m.v8_mtype, 'DORMANT_UNDER_LUMP'
FROM dbo.stg_meter m
WHERE m.role = 'RENTAL' AND m.oct_inv IS NULL AND m.tag NOT LIKE '%.[CR]' AND m.tag NOT LIKE '%.[CR].'
  AND NOT EXISTS (SELECT 1 FROM dbo.stg_meter_drop d WHERE d.meter_id = m.meter_id)
  AND EXISTS (SELECT 1 FROM dbo.stg_meter x
              WHERE x.contract_no = m.contract_no AND x.role = 'RENTAL' AND x.oct_inv IS NOT NULL
                AND (x.tag LIKE '%.[CR]' OR x.tag LIKE '%.[CR].'));

INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', contract_no, tag, CAST(meter_id AS nvarchar), 'DUP_DROPPED', 'INFO',
       v8_mtype + N'（' + role + N'）在 ' + target_tag + N' 上有另一份' +
       CASE reason WHEN 'NOT_BILLED_OCT' THEN N'，10 月 V8 开单的是另一份 → 这份不迁移'
                   WHEN 'NOT_BILLED_LAST' THEN N'，Master 最近一次开单的是另一份 → 这份不迁移'
                   WHEN 'W_RENT_DUPLICATE' THEN N'，这是同一台机器的 (W) rental，10 月两份都没收钱 → 留一般的 rental'
                   WHEN 'DORMANT_UNDER_LUMP' THEN N'：10 月 V8 用 .R / .C 整笔收这个合约的 rental，这台自己的 rental 没收 → 不迁移'
                   WHEN 'JEAN_TYPO_DUPLICATE' THEN N'：Jean 表的号码多了一个点，和没有点的那份重复 → 不迁移'
                   WHEN 'SPLIT_PER_MACHINE' THEN N'：合起来的 meter，FOC 是每台机器各自的 → 拆成每台机器自己的 meter，这份不迁移'
                   ELSE N'，两份 10 月都没开单 → 留 .C / .R 那份，机器自己的这份不迁移' END
FROM dbo.stg_meter_drop;
GO
/* ------------------------------------------------------------------ units in a V8 rental code
   "RA-34 UNIT" -> 34, "03.RA-HSA 8UNIT_EB2B" -> 8, "RA-5 UINT_EB2B" -> 5, "RA-24MTH_EB2B 13 UNIT" -> 13; NULL when
   the code names no units. The digits right before UNIT / UINT, spaces allowed in between. */
CREATE OR ALTER FUNCTION dbo.fn_units (@s nvarchar(400)) RETURNS int AS
BEGIN
    DECLARE @u nvarchar(400) = UPPER(ISNULL(@s, N''));
    DECLARE @p int = CHARINDEX(N'UNIT', @u);
    IF @p = 0 SET @p = CHARINDEX(N'UINT', @u);
    IF @p <= 1 RETURN NULL;
    DECLARE @i int = @p - 1;
    WHILE @i > 0 AND SUBSTRING(@u, @i, 1) = N' ' SET @i = @i - 1;
    DECLARE @e int = @i;
    WHILE @i > 0 AND SUBSTRING(@u, @i, 1) LIKE N'[0-9]' SET @i = @i - 1;
    IF @e = @i RETURN NULL;
    RETURN TRY_CONVERT(int, SUBSTRING(@u, @i + 1, @e - @i));
END
GO
/* ------------------------------------------------------------------ src_ItemMeter */
DROP TABLE IF EXISTS dbo.src_ItemMeter;
WITH base AS (
    SELECT m.*, i.ik, s.basis, p.price,
           CASE WHEN m.role = 'RENTAL' THEN
                CASE WHEN m.oct_printed_n IS NOT NULL AND m.oct_printed_n > 0
                     THEN DATEADD(month, -(m.oct_printed_n - CASE WHEN s.basis = 'P' THEN 2 ELSE 1 END), CAST('2026-10-01' AS date)) END END AS start_oct,
           CASE WHEN m.role = 'RENTAL' THEN
                (SELECT CASE WHEN DAY(d) >= 16 THEN DATEADD(month, 1, DATEFROMPARTS(YEAR(d), MONTH(d), 1)) ELSE DATEFROMPARTS(YEAR(d), MONTH(d), 1) END
                 FROM (SELECT COALESCE(u.start_date, c.start_date) AS d) z) END AS start_rule,
           -- V8 bills a MIN meter two ways (phase 4, Oct 2026): 57 as a flat "1 x 30.00" line every month,
           -- 18 as a reading-block line that bills only the shortfall (0.00 when BK + CL reach the minimum,
           -- e.g. MR2610.1529 MIN-400-24 at 0.00 under 2,239.22 of prints). The block on the October line is
           -- what tells them apart -- the V8 meter setup is identical. A top-up becomes the plug-in's
           -- committed minimum: MinimumCharges = the amount, rate 0.
           -- ...or an October MIN line for less than the minimum (MR2610 for 00001143: 2.69 of an 80.00 minimum,
           -- printed without a block). A line for the full minimum is flat, or a top-up with nothing printed --
           -- the same money either way.
           -- The October evidence may sit on another meter of the same machine and code: Master re-created
           -- CSSI 3800's MIN on 16/11 (MIN 1746, new meter; October billed the old one as a 73.09 top-up).
           CASE WHEN m.new_code LIKE 'MIN[_]%' AND EXISTS (SELECT 1 FROM dbo.stg_meter m2 JOIN dbo.stg_oct_link k ON k.v8_meter_key = m2.v8_meter_key
                     WHERE m2.target_tag = m.target_tag AND m2.new_code = m.new_code AND (k.has_block = 1 OR ISNULL(k.amount, 0) < p.price))
                THEN 1 ELSE 0 END AS topup,
           -- One V8 rental meter can bill several units: "RENTAL HSI - 13 UNIT MEDIUM DUTY", 13 x 441.75
           -- (MR2610.1333). Which machines the 13 are is not in V8 (CR_UNRESOLVED), so the meter keeps the
           -- whole amount until Jean names them. Billed in October: the October line's amount (rate x qty
           -- there -- never our price x qty, which double-counts when the price is already a total, CSSI 3628).
           -- Not billed through a meter (V8 typed the invoice, e.g. MR2610.0004 "RA-34 UNIT" 34 x 288.00):
           -- the units in the V8 code x the unit price.
           CASE WHEN m.role = 'RENTAL' THEN (SELECT MAX(k.amount) FROM dbo.stg_oct_link k
                     WHERE k.v8_meter_key = m.v8_meter_key AND k.qty > 1) END AS units_amt,
           CASE WHEN m.role = 'RENTAL' THEN (SELECT MAX(k.qty) FROM dbo.stg_oct_link k
                     WHERE k.v8_meter_key = m.v8_meter_key AND k.qty > 1) END AS units_oct,
           CASE WHEN m.role = 'RENTAL' AND m.oct_inv IS NULL
                THEN dbo.fn_units(ISNULL(m.v8_stock, N'') + N' ' + ISNULL(m.v8_mtype, N'')) END AS units_code
    FROM dbo.stg_meter m
    JOIN dbo.stg_item i ON i.tag = m.target_tag
    JOIN dbo.stg_contract s ON s.contract_no = m.contract_no
    JOIN dbo.stg_price p ON p.meter_id = m.meter_id
    LEFT JOIN dbo.stg_cust u ON u.tag = m.tag
    LEFT JOIN dbo.stg_cssi c ON c.tag = m.tag
    WHERE ISNULL(m.waive_kind, '') <> 'CONTRA'
      AND NOT EXISTS (SELECT 1 FROM dbo.stg_meter_drop x WHERE x.meter_id = m.meter_id)),
dup AS (
    SELECT b.*, ROW_NUMBER() OVER (PARTITION BY b.ik, b.target_type ORDER BY CASE WHEN b.tag = b.target_tag THEN 0 ELSE 1 END, b.meter_id) AS rn_type,
                ROW_NUMBER() OVER (PARTITION BY b.ik, CASE WHEN b.role IN ('BK', 'CL') THEN b.role ELSE CAST(b.meter_id AS varchar) END
                                   ORDER BY CASE WHEN b.tag = b.target_tag THEN 0 ELSE 1 END, b.meter_id) AS rn_role
    FROM base b)
SELECT d.meter_id AS ItemMeterKey, d.ik AS ItemKey, d.target_type AS MeterTypeCode, d.role AS MeterRole,
    CAST(CASE WHEN d.topup = 1 THEN d.price WHEN d.is_flat = 'Y' THEN 0 ELSE d.min_chg END AS decimal(19,6)) AS MinimumCharges,
    CAST(CASE WHEN d.topup = 1 THEN 0 WHEN d.units_amt IS NOT NULL THEN d.units_amt
              WHEN d.units_code > 1 THEN ROUND(d.price * d.units_code, 2) ELSE d.price END AS decimal(19,6)) AS ChargesRate,
    ISNULL(d.ladder, N'') AS MeterMultiPriceCode,
    CAST(d.rebate AS decimal(19,6)) AS RebateQtyInPercent,
    CAST(CASE WHEN d.is_flat = 'Y' THEN 0 ELSE d.foc END AS decimal(19,6)) AS FOCQty,
    CAST(d.initial_reading AS decimal(19,6)) AS InitialReading, GETDATE() AS LastModified,
    CASE WHEN d.rn_type > 1 OR d.rn_role > 1 THEN N'#' + CAST(d.meter_id AS nvarchar) ELSE N'' END AS MachineSerialNo,
    ISNULL(d.mname, N'') AS [Description],
    COALESCE(d.start_oct, d.start_rule) AS RentalStartDate,
    CASE WHEN d.role = 'RENTAL' THEN ISNULL(d.n_months, 0) ELSE 0 END AS RentalMonths,
    d.basis AS RentalBasis, 0 AS WaiveFirstNMonths, CAST(0 AS decimal(19,2)) AS WaiveTargetAmount,
    CAST(100 AS decimal(5,2)) AS WaivePartialPct, 'BKCL' AS WaiveScope, CAST(0 AS decimal(19,2)) AS WaivePartialThreshold,
    CAST(0 AS decimal(19,2)) AS WaivePartialAmount, 'S' AS CommitScope, 'T' AS TierMode,
    d.contract_no AS _contract, d.tag AS _tag, d.start_oct AS _start_oct, d.start_rule AS _start_rule,
    d.rn_type AS _rn_type, d.rn_role AS _rn_role, d.topup AS _topup,
    CASE WHEN d.units_amt IS NOT NULL THEN d.units_oct WHEN d.units_code > 1 THEN d.units_code END AS _units,
    d.price AS _unit_price
INTO dbo.src_ItemMeter
FROM dup d;
GO

INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', _contract, _tag, CAST(ItemMeterKey AS nvarchar), 'DUP_ON_ITEM', 'WARN',
       N'同一台机器已经有 ' + MeterTypeCode + N'（' + MeterRole + N'）：MachineSerialNo 设成 ' + MachineSerialNo + N' 来区分'
FROM dbo.src_ItemMeter WHERE MachineSerialNo <> N'';
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', _contract, _tag, CAST(ItemMeterKey AS nvarchar), 'RENTAL_START_DIFF', 'INFO',
       N'按 10 月印的 n 推出开始日 ' + CONVERT(nvarchar, _start_oct, 23) + N'，按规则是 ' + CONVERT(nvarchar, _start_rule, 23) + N'；用 10 月的'
FROM dbo.src_ItemMeter WHERE _start_oct IS NOT NULL AND _start_rule IS NOT NULL AND _start_oct <> _start_rule;
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', _contract, _tag, CAST(ItemMeterKey AS nvarchar), 'RENTAL_NO_START', 'WARN', N'没有 rental 开始日，n/N 印不出来'
FROM dbo.src_ItemMeter WHERE MeterRole = 'RENTAL' AND RentalStartDate IS NULL;
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', m.contract_no, m.tag, CAST(m.meter_id AS nvarchar), 'FLAT_FOC_DROPPED', 'WARN',
       m.v8_mtype + N' 在 V8 有 FOC ' + CONVERT(nvarchar, CAST(m.foc AS decimal(18,2))) + N'；plug-in 的固定收费 meter 把 FOC 当成「免几个月」，所以设 0'
FROM dbo.stg_meter m WHERE m.is_flat = 'Y' AND m.foc > 0;
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', m.contract_no, m.tag, CAST(m.meter_id AS nvarchar), 'MIN_FLAT_LINE', 'INFO',
       m.v8_mtype + N'：照 V8 每月固定收 ' + CONVERT(nvarchar, CAST(p.price AS decimal(18,2))) + N'（放 ChargesRate，MinimumCharges=0，不会变成补差额）'
FROM dbo.stg_meter m JOIN dbo.stg_price p ON p.meter_id = m.meter_id WHERE m.new_code LIKE 'MIN[_]%'
  AND NOT EXISTS (SELECT 1 FROM dbo.src_ItemMeter im WHERE im.ItemMeterKey = m.meter_id AND im._topup = 1);
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', _contract, _tag, CAST(ItemMeterKey AS nvarchar), 'MIN_TOPUP', 'INFO',
       MeterTypeCode + N'：10 月 V8 只收差额（发票行带读数区块）→ 设成补差额：MinimumCharges ' + CONVERT(nvarchar, CAST(MinimumCharges AS decimal(18,2))) + N'，单价 0'
FROM dbo.src_ItemMeter WHERE _topup = 1;
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', _contract, _tag, CAST(ItemMeterKey AS nvarchar), 'RENTAL_MULTI_UNIT', 'WARN',
       MeterTypeCode + N'：V8 一个 rental meter 收 ' + CONVERT(nvarchar, CAST(_units AS int)) + N' 台，共 '
       + CONVERT(nvarchar, CAST(ChargesRate AS decimal(18,2))) + N' → 先放在一个 meter 上；要 Jean 指定是哪几台机器，才能拆回每台'
FROM dbo.src_ItemMeter WHERE _units > 1;
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', contract_no, tag, CAST(meter_id AS nvarchar), 'LADDER_MISSING', 'ERROR', N'价格阶梯 ' + ladder + N' 不在 V8 的阶梯表'
FROM dbo.stg_meter m WHERE ISNULL(ladder, '') <> '' AND NOT EXISTS (SELECT 1 FROM dbo.raw_v8_metermultiprice p WHERE p.metermultipricecode = m.ladder);
GO
/* ------------------------------------------------------------------ waive: V8 "(W)" meters -> WAIVE-TARGET rules */
DROP TABLE IF EXISTS dbo.src_ContractStrategyRule;
WITH w AS (
    SELECT m.contract_no, m.tag, m.meter_id, m.v8_mtype, m.waive_kind, i.ik, s.ck,
           CASE WHEN UPPER(m.v8_mtype) LIKE '%10K%' THEN 'BK_PCS'
                WHEN m.v8_mtype LIKE '%(W)-300%' OR m.v8_mtype LIKE '%(W)-500%' THEN 'RM' ELSE 'UNKNOWN' END AS how,
           CASE WHEN UPPER(m.v8_mtype) LIKE '%10K%' THEN 10000
                WHEN m.v8_mtype LIKE '%(W)-300%' THEN 300 WHEN m.v8_mtype LIKE '%(W)-500%' THEN 500 END AS target
    FROM dbo.stg_meter m JOIN dbo.stg_item i ON i.tag = m.target_tag JOIN dbo.stg_contract s ON s.contract_no = m.contract_no
    WHERE m.waive_kind IS NOT NULL),
r AS (
    SELECT w.*, ROW_NUMBER() OVER (PARTITION BY w.ik ORDER BY CASE w.waive_kind WHEN 'RENT' THEN 0 ELSE 1 END, w.meter_id) AS rn,
           (SELECT TOP 1 im.ChargesRate FROM dbo.src_ItemMeter im WHERE im.ItemKey = w.ik AND im.MeterRole = 'BK') AS bk_rate
    FROM w WHERE w.how <> 'UNKNOWN')
SELECT ROW_NUMBER() OVER (ORDER BY r.ck, r.ik) AS ContractRuleKey, r.ck AS ContractKey, CAST(r.ik AS nvarchar(2000)) AS ServiceItemKeys,
    1 AS Seq, N'WAIVE-TARGET' AS RuleKind, CASE WHEN r.how = 'BK_PCS' THEN N'BK' ELSE N'BKCL' END AS Scope,
    CAST(CASE WHEN r.how = 'BK_PCS' THEN r.target * ISNULL(r.bk_rate, 0) ELSE r.target END AS decimal(19,6)) AS TargetAmount,
    CAST(0 AS decimal(19,6)) AS PartialPct, 0 AS FreeMonths, CAST(0 AS decimal(19,6)) AS CommitAmount,
    CAST(0 AS decimal(19,6)) AS FocCopies, CAST(0 AS decimal(19,6)) AS RebatePct, 'N' AS NetBilling, 'S' AS LimitScope,
    CAST(0 AS decimal(19,6)) AS LimitQty,
    N'MIGRATION from V8 ' + r.v8_mtype + CASE WHEN r.how = 'BK_PCS' THEN N' (10,000 BK pcs x BK rate)' ELSE N'' END AS Remark,
    N'' AS SeededFromCode, GETDATE() AS LastModified, r.contract_no AS _contract, r.tag AS _tag
INTO dbo.src_ContractStrategyRule
FROM r WHERE r.rn = 1;

INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', m.contract_no, m.tag, CAST(m.meter_id AS nvarchar),
       CASE WHEN m.waive_kind = 'CONTRA' THEN 'W_CONTRA_TO_RULE' ELSE 'W_RENT_WITH_RULE' END,
       CASE WHEN m.v8_mtype LIKE '%10K%' OR m.v8_mtype LIKE '%(W)-300%' OR m.v8_mtype LIKE '%(W)-500%' THEN 'INFO' ELSE 'WARN' END,
       m.v8_mtype + N'（' + CONVERT(nvarchar, CAST(m.min_chg AS decimal(18,2))) + N'）：' +
       CASE WHEN m.waive_kind = 'CONTRA' THEN N'V8 的扣回行不迁移，改成 WAIVE-TARGET 规则'
            ELSE N'当 rental 迁移，加 WAIVE-TARGET 规则' END +
       CASE WHEN m.v8_mtype LIKE '%10K%' OR m.v8_mtype LIKE '%(W)-300%' OR m.v8_mtype LIKE '%(W)-500%' THEN N''
            ELSE N'；看不出条件，没有加规则，要问 Jean' END
FROM dbo.stg_meter m WHERE m.waive_kind IS NOT NULL;

-- the client's Excel terms V8 does not carry: listed, not migrated (October did not bill them)
INSERT dbo.stg_flag (entity, contract_no, tag, flag, severity, detail)
SELECT 'machine', c.contract_no, c.tag, 'EXCEL_TERM_NOT_IN_V8', 'WARN',
       CONCAT_WS(N'；',
         CASE WHEN u.waive_rm > 0 THEN N'满 RM' + CONVERT(nvarchar, CAST(u.waive_rm AS decimal(18,2))) + N' 免 rental' END,
         CASE WHEN u.waive_bk_pcs > 0 THEN N'满 BK ' + CONVERT(nvarchar, CAST(u.waive_bk_pcs AS int)) + N' 张免 rental' END,
         CASE WHEN u.waive_cl_pcs > 0 THEN N'满 CL ' + CONVERT(nvarchar, CAST(u.waive_cl_pcs AS int)) + N' 张免 rental' END,
         CASE WHEN u.waive_months > 0 OR u.waive_until_month > 0 THEN N'前几个月免 rental' END,
         CASE WHEN u.waive_amount > 0 THEN N'扣 rental ' + CONVERT(nvarchar, CAST(u.waive_amount AS decimal(18,2))) END,
         CASE WHEN u.committed > 0 THEN N'committed print ' + CONVERT(nvarchar, CAST(u.committed AS decimal(18,2))) END)
       + N'：Excel 有、V8 没有这个条款，没有迁移（10 月 V8 没有照这个算）'
FROM dbo.stg_cssi c JOIN dbo.stg_cust u ON u.tag = c.tag
WHERE (u.waive_rm > 0 OR u.waive_bk_pcs > 0 OR u.waive_cl_pcs > 0 OR u.waive_months > 0 OR u.waive_until_month > 0 OR u.waive_amount > 0 OR u.committed > 0)
  AND NOT EXISTS (SELECT 1 FROM dbo.stg_meter m WHERE m.tag = c.tag AND (m.waive_kind IS NOT NULL OR m.new_code LIKE 'MIN[_]%'));
GO
/* ------------------------------------------------------------------ meter types, ladders, grades */
DROP TABLE IF EXISTS dbo.src_MeterType;
SELECT ROW_NUMBER() OVER (ORDER BY t.code) AS MeterTypeKey, t.code AS MeterTypeCode,
    CASE WHEN t.code LIKE 'RA[_]%' THEN N'MONTHLY RENTAL ( /' + SUBSTRING(t.code, 4, 10) + N')'
         WHEN t.code LIKE 'MIN[_]%' THEN N'MINIMUM COMMITTED PRINT CHARGES'
         WHEN t.code = 'MR_PLO' THEN N'PLOTTER COPY + PRINT' ELSE t.code END AS [Description],
    t.code AS StockCode, CAST(0 AS decimal(19,6)) AS MinimumCharges, CAST(0 AS decimal(19,6)) AS ChargesRate,
    N'' AS MeterMultiPriceCode, CAST(0 AS decimal(19,6)) AS RebateQtyInPercent, CAST(0 AS decimal(19,6)) AS FOCQty,
    N'' AS ACItemCode, 'N' AS Inactive, GETDATE() AS LastModified,
    CASE WHEN t.code LIKE 'RA[_]%' OR t.code LIKE 'MIN[_]%' THEN 'Y' ELSE 'N' END AS IsFlatCharge, 'N' AS IsRentalWaive,
    CASE WHEN t.code LIKE 'RA[_]%' THEN 'RENTAL' ELSE 'NA' END AS DefaultRole, t.code AS _tag
INTO dbo.src_MeterType
FROM (SELECT DISTINCT target_type AS code FROM dbo.stg_meter WHERE target_type NOT IN ('BK', 'CL')) t;

-- the plug-in's own BK / CL types get Jean's item codes (an UPDATE in phase 3, not an insert)
DROP TABLE IF EXISTS dbo.src_MeterType_update;
SELECT MeterTypeCode, CASE MeterTypeCode WHEN 'BK' THEN N'MR_BK' ELSE N'MR_CL' END AS ACItemCode,
       CASE MeterTypeCode WHEN 'BK' THEN N'MR_BK' ELSE N'MR_CL' END AS StockCode
INTO dbo.src_MeterType_update
FROM (VALUES ('BK'), ('CL')) v(MeterTypeCode);

DROP TABLE IF EXISTS dbo.src_MeterMultiPrice;
SELECT ROW_NUMBER() OVER (ORDER BY metermultipricecode) AS MeterMultiPriceKey, dbo.fn_s(metermultipricecode) AS MeterMultiPriceCode,
       dbo.fn_s(descr) AS [Description], GETDATE() AS LastModified, dbo.fn_s(metermultipricecode) AS _tag
INTO dbo.src_MeterMultiPrice FROM dbo.raw_v8_metermultiprice;
DROP TABLE IF EXISTS dbo.src_MeterMultiPriceItem;
SELECT ROW_NUMBER() OVER (ORDER BY metermultipricecode, dbo.fn_n(meterreading)) AS MeterMultiPriceItemKey,
       dbo.fn_s(metermultipricecode) AS MeterMultiPriceCode, CAST(dbo.fn_n(meterreading) AS decimal(20,2)) AS MeterReading,
       CAST(dbo.fn_n(unitprice) AS decimal(19,6)) AS UnitPrice, dbo.fn_s(metermultipricecode) AS _tag
INTO dbo.src_MeterMultiPriceItem FROM dbo.raw_v8_metermultipriceitem;
DROP TABLE IF EXISTS dbo.src_Grade;
SELECT ROW_NUMBER() OVER (ORDER BY serviceitemgradecode) AS ServiceItemGradeKey, dbo.fn_s(serviceitemgradecode) AS ServiceItemGradeCode,
       dbo.fn_s(descr) AS [Description], CASE WHEN inactive IN ('T', 'Y') THEN 'Y' ELSE 'N' END AS Inactive, GETDATE() AS LastModified
INTO dbo.src_Grade FROM dbo.raw_v8_serviceitemgrade;
GO
/* ------------------------------------------------------------------ readings */
-- opening reading for go-live: the last reading V8 billed, per metered (non-flat) meter
DROP TABLE IF EXISTS dbo.src_MeterTrans;
-- "Last" = the last INVOICE that billed the meter, not the latest reading date: V8 holds readings
-- dated 1899, 2222, 3023, 4286 and 8024 (phase 4, 25/11). Ordering by the reading date made a 2024
-- reading stamped 8024-08-26 the opening reading of meters V8 billed every month since. A reading
-- date outside 2000..2027 is replaced by its invoice's date, so the plug-in's "latest reading
-- before the period" baseline finds it.
WITH b AS (
    SELECT TRY_CONVERT(bigint, t.serviceitemmetertypekey) AS v8k,
           CASE WHEN TRY_CONVERT(datetime2, t.metertransdate) BETWEEN '2000-01-01' AND '2027-12-31'
                THEN TRY_CONVERT(datetime2, t.metertransdate) ELSE TRY_CONVERT(datetime2, t.salesinvoicedate) END AS d,
           dbo.fn_n(t.metertransreading) AS r, t.salesinvoicecode AS inv,
           ROW_NUMBER() OVER (PARTITION BY t.serviceitemmetertypekey
                              ORDER BY TRY_CONVERT(datetime2, t.salesinvoicedate) DESC, TRY_CONVERT(bigint, t.salesinvoicekey) DESC,
                                       TRY_CONVERT(bigint, t.serviceitemmetertranskey) DESC) AS rn
    FROM dbo.raw_v8_metertrans t WHERE TRY_CONVERT(bigint, t.salesinvoicekey) > 0 AND t.cancelled = 'N')
SELECT ROW_NUMBER() OVER (ORDER BY im.ItemMeterKey) AS MeterTransKey, im.ItemMeterKey AS ServiceItemMeterTypeKey,
       im.ItemKey AS ServiceItemKey, im.MeterTypeCode, b.d AS MeterTransDate, CAST(b.r AS decimal(19,6)) AS MeterTransReading,
       CAST(NULL AS bigint) AS SalesInvoiceDocKey, N'MIGRATION opening reading, V8 ' + b.inv AS Remark, GETDATE() AS LastModified,
       CAST(NULL AS bigint) AS CNDocKey, N'' AS CNDocNo, CAST(NULL AS bigint) AS CorrectedInvoiceDocKey,
       im._contract, im._tag
INTO dbo.src_MeterTrans
FROM dbo.src_ItemMeter im
JOIN dbo.stg_meter m ON m.meter_id = im.ItemMeterKey
JOIN b ON b.v8k = m.v8_meter_key AND b.rn = 1
WHERE m.is_flat = 'N';

-- A machine meter split off a combined .C (02a, PER_MACHINE_FOC) has no V8 reading of its own: its opening reading
-- is the machine's October PUMS reading -- the one ATP's October invoice was worked out from.
INSERT dbo.src_MeterTrans (MeterTransKey, ServiceItemMeterTypeKey, ServiceItemKey, MeterTypeCode, MeterTransDate, MeterTransReading,
    SalesInvoiceDocKey, Remark, LastModified, CNDocKey, CNDocNo, CorrectedInvoiceDocKey, _contract, _tag)
SELECT (SELECT ISNULL(MAX(MeterTransKey), 0) FROM dbo.src_MeterTrans) + ROW_NUMBER() OVER (ORDER BY im.ItemMeterKey),
       im.ItemMeterKey, im.ItemKey, im.MeterTypeCode, CAST(TRY_CONVERT(date, p.oct_date) AS datetime2), CAST(m.oct_curr AS decimal(19,6)),
       NULL, N'MIGRATION opening reading, PUMS ' + ISNULL(p.oct_voucher, N'') + N' (V8 ' + ISNULL(m.oct_inv, N'') + N')', GETDATE(),
       NULL, N'', NULL, im._contract, im._tag
FROM dbo.src_ItemMeter im
JOIN dbo.stg_meter m ON m.meter_id = im.ItemMeterKey
JOIN dbo.raw_cust_pums p ON p.tag = m.tag
WHERE m.split_rule = 'PER_MACHINE_FOC' AND m.oct_curr IS NOT NULL;

-- Same machine on a new CSSI in Master (stg_serial_move): a BK / CL meter with no billed reading of its own whose
-- initial reading is below what the old CSSI last billed starts from the old CSSI's last billed reading. 00003640
-- (G0030, from 1/12) has initial 0, but MR2611.0412 billed the machine 2JR02374 to BK 19,892 / CL 914 under
-- 00002620: from 0 the first invoice would bill every copy the machine ever made. (00003710 / 00003711: Master
-- already set the initial reading to the old CSSI's last one; nothing to do.)
WITH lr AS (
    SELECT TRY_CONVERT(bigint, t.serviceitemmetertypekey) AS v8k, dbo.fn_n(t.metertransreading) AS r, t.salesinvoicecode AS inv,
           CASE WHEN TRY_CONVERT(datetime2, t.metertransdate) BETWEEN '2000-01-01' AND '2027-12-31'
                THEN TRY_CONVERT(datetime2, t.metertransdate) ELSE TRY_CONVERT(datetime2, t.salesinvoicedate) END AS d,
           ROW_NUMBER() OVER (PARTITION BY t.serviceitemmetertypekey
                              ORDER BY TRY_CONVERT(datetime2, t.salesinvoicedate) DESC, TRY_CONVERT(bigint, t.salesinvoicekey) DESC,
                                       TRY_CONVERT(bigint, t.serviceitemmetertranskey) DESC) AS rn
    FROM dbo.raw_v8_metertrans t WHERE TRY_CONVERT(bigint, t.salesinvoicekey) > 0 AND t.cancelled = 'N'),
om AS (
    SELECT mv.new_tag, mv.old_tag, o.role, lr.r, lr.d, lr.inv,
           ROW_NUMBER() OVER (PARTITION BY mv.new_tag, o.role ORDER BY lr.d DESC, lr.r DESC) AS rn
    FROM dbo.stg_serial_move mv
    JOIN dbo.stg_meter o ON o.target_tag = mv.old_tag AND o.role IN ('BK', 'CL')
    JOIN lr ON lr.v8k = o.v8_meter_key AND lr.rn = 1
    WHERE mv.held = 0)
INSERT dbo.src_MeterTrans (MeterTransKey, ServiceItemMeterTypeKey, ServiceItemKey, MeterTypeCode, MeterTransDate, MeterTransReading,
    SalesInvoiceDocKey, Remark, LastModified, CNDocKey, CNDocNo, CorrectedInvoiceDocKey, _contract, _tag)
SELECT (SELECT ISNULL(MAX(MeterTransKey), 0) FROM dbo.src_MeterTrans) + ROW_NUMBER() OVER (ORDER BY im.ItemMeterKey),
       im.ItemMeterKey, im.ItemKey, im.MeterTypeCode, om.d, CAST(om.r AS decimal(19,6)),
       NULL, N'MIGRATION opening reading, same machine as ' + om.old_tag + N', V8 ' + om.inv, GETDATE(),
       NULL, N'', NULL, im._contract, im._tag
FROM dbo.src_ItemMeter im
JOIN dbo.stg_meter m ON m.meter_id = im.ItemMeterKey
JOIN om ON om.new_tag = m.target_tag AND om.role = m.role AND om.rn = 1
WHERE m.is_flat = 'N' AND im.InitialReading < om.r
  AND NOT EXISTS (SELECT 1 FROM dbo.src_MeterTrans t WHERE t.ServiceItemMeterTypeKey = im.ItemMeterKey);

INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', t._contract, t._tag, CAST(t.ServiceItemMeterTypeKey AS nvarchar), 'SERIAL_MOVED_OPENING', 'WARN',
       t.MeterTypeCode + N'：Master 的 initial reading ' + CONVERT(nvarchar, CAST(im.InitialReading AS decimal(18,0)))
       + N' 比同一台机器在旧 CSSI 最后开单的读数低 → 起始读数用 ' + CONVERT(nvarchar, CAST(t.MeterTransReading AS decimal(18,0)))
       + N'（' + SUBSTRING(t.Remark, 28, 200) + N'）'
       + CASE WHEN mv.old_end > '2026-11-30' THEN N'；旧的 ' + mv.old_tag + N' 到 ' + CONVERT(nvarchar, mv.old_end, 23)
                   + N' 还会由 plug-in 开单：新的第一次开单前，起始读数要换成旧的最后一次开单的读数' ELSE N'' END
FROM dbo.src_MeterTrans t JOIN dbo.src_ItemMeter im ON im.ItemMeterKey = t.ServiceItemMeterTypeKey
LEFT JOIN dbo.stg_serial_move mv ON mv.new_tag = t._tag
WHERE t.Remark LIKE N'MIGRATION opening reading, same machine%';

INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', im._contract, im._tag, CAST(im.ItemMeterKey AS nvarchar), 'NO_V8_READING', 'WARN',
       im.MeterTypeCode + N'：V8 没有开过单的读数；起始读数用 InitialReading ' + CONVERT(nvarchar, CAST(im.InitialReading AS decimal(18,0)))
FROM dbo.src_ItemMeter im JOIN dbo.stg_meter m ON m.meter_id = im.ItemMeterKey
WHERE m.is_flat = 'N' AND NOT EXISTS (SELECT 1 FROM dbo.src_MeterTrans t WHERE t.ServiceItemMeterTypeKey = im.ItemMeterKey);

-- the October replay pack for phase 4: previous / current reading and what October billed, per meter.
-- prev_reading is the last reading in the V8 data block of the October line (stg_meter.oct_prev, 02a blk_last).
-- A line V8 billed at 0.00 carries no block: CSSI 00000601 BK on MR2610.0775 (812 copies under its FOC of 1,000) had
-- no previous reading, so the replay billed from InitialReading 96 (75,114 - 96 - 1,000 = 2,072.50; 27/11). A METERED
-- meter without a block now falls back to the reading V8 billed on the invoice BEFORE October: the meter's latest
-- meter trans that is not cancelled, is linked to an invoice that is not cancelled and is dated before 1/10/2026
-- (for 00000601: 74,302 on MR2609.0917). prev_src says where the value came from (BLOCK / V8_TRANS), prev_inv the
-- invoice of a V8_TRANS one. REPLAY PACK ONLY: the go-live opening readings above are not touched by this.
DROP TABLE IF EXISTS dbo.stg_replay;
SELECT im.ItemMeterKey, im.ItemKey, i.ContractKey, m.contract_no, m.tag, m.target_tag, m.role, m.target_type,
       m.oct_inv, COALESCE(m.oct_prev, pv.reading) AS prev_reading, m.oct_curr AS curr_reading, m.oct_rate, m.oct_min, m.oct_foc, m.oct_rebate,
       m.oct_charge, m.oct_amount, m.oct_printed_n, m.oct_tax, m.v8_stock AS oct_stock, m.oct_link,
       CAST(CASE WHEN m.oct_prev IS NOT NULL THEN 'BLOCK' WHEN pv.reading IS NOT NULL THEN 'V8_TRANS' END AS varchar(10)) AS prev_src,
       CAST(CASE WHEN m.oct_prev IS NULL THEN pv.inv END AS nvarchar(40)) AS prev_inv
INTO dbo.stg_replay
FROM dbo.src_ItemMeter im JOIN dbo.stg_meter m ON m.meter_id = im.ItemMeterKey JOIN dbo.src_Item i ON i.ItemKey = im.ItemKey
OUTER APPLY (
    SELECT TOP 1 dbo.fn_n(t.metertransreading) AS reading, t.salesinvoicecode AS inv
    FROM dbo.raw_v8_metertrans t
    JOIN dbo.raw_v8_inv h ON h.salesinvoicekey = t.salesinvoicekey AND h.cancelled = 'N'
    WHERE m.oct_prev IS NULL AND m.is_flat = 'N' AND m.v8_meter_key IS NOT NULL
      AND TRY_CAST(t.serviceitemmetertypekey AS bigint) = m.v8_meter_key
      AND t.cancelled = 'N' AND ISNULL(t.salesinvoicecode, '') <> ''
      AND TRY_CAST(h.salesinvoicedate AS date) < '20261001'
    ORDER BY TRY_CAST(t.metertransdate AS datetime2) DESC, TRY_CAST(t.serviceitemmetertranskey AS bigint) DESC) pv
WHERE m.oct_inv IS NOT NULL;
GO
/* ------------------------------------------------------------------ tgt_*: AED_ATPNEW's exact layout, then fill */
DROP TABLE IF EXISTS dbo.tgt_ContractStrategyRule, dbo.tgt_MeterTrans, dbo.tgt_ItemMeter, dbo.tgt_Item, dbo.tgt_Contract,
                     dbo.tgt_MeterType, dbo.tgt_MeterMultiPriceItem, dbo.tgt_MeterMultiPrice, dbo.tgt_Grade;
SELECT TOP 0 * INTO dbo.tgt_Contract FROM AED_ATPNEW.dbo.zSCP2_Contract;
SELECT TOP 0 * INTO dbo.tgt_Item FROM AED_ATPNEW.dbo.zSCP2_Item;
SELECT TOP 0 * INTO dbo.tgt_ItemMeter FROM AED_ATPNEW.dbo.zSCP2_ItemMeter;
SELECT TOP 0 * INTO dbo.tgt_ContractStrategyRule FROM AED_ATPNEW.dbo.zSCP2_ContractStrategyRule;
SELECT TOP 0 * INTO dbo.tgt_MeterType FROM AED_ATPNEW.dbo.zSCP_MeterType;
SELECT TOP 0 * INTO dbo.tgt_MeterMultiPrice FROM AED_ATPNEW.dbo.zSCP_MeterMultiPrice;
SELECT TOP 0 * INTO dbo.tgt_MeterMultiPriceItem FROM AED_ATPNEW.dbo.zSCP_MeterMultiPriceItem;
SELECT TOP 0 * INTO dbo.tgt_MeterTrans FROM AED_ATPNEW.dbo.zSCP_MeterTrans;
SELECT TOP 0 * INTO dbo.tgt_Grade FROM AED_ATPNEW.dbo.zSCP_LK_ServiceItemGrade;
GO
EXEC dbo.usp_fill 'dbo.src_Contract', 'dbo.tgt_Contract', 'ContractKey';
EXEC dbo.usp_fill 'dbo.src_Item', 'dbo.tgt_Item', 'ItemKey';
EXEC dbo.usp_fill 'dbo.src_ItemMeter', 'dbo.tgt_ItemMeter', 'ItemMeterKey';
EXEC dbo.usp_fill 'dbo.src_ContractStrategyRule', 'dbo.tgt_ContractStrategyRule', 'ContractRuleKey';
EXEC dbo.usp_fill 'dbo.src_MeterType', 'dbo.tgt_MeterType', 'MeterTypeKey';
EXEC dbo.usp_fill 'dbo.src_MeterMultiPrice', 'dbo.tgt_MeterMultiPrice', 'MeterMultiPriceKey';
EXEC dbo.usp_fill 'dbo.src_MeterMultiPriceItem', 'dbo.tgt_MeterMultiPriceItem', 'MeterMultiPriceItemKey';
EXEC dbo.usp_fill 'dbo.src_MeterTrans', 'dbo.tgt_MeterTrans', 'MeterTransKey';
EXEC dbo.usp_fill 'dbo.src_Grade', 'dbo.tgt_Grade', 'ServiceItemGradeKey';
GO
/* ------------------------------------------------------------------ contracts whose customer is not in the book
   CSSI 00003595 (3000-P0103, a November machine) was the only one on 25/11: the debtor was created after the
   24/11 backup. Nothing is invented in the customer's book -- the contract waits for a backup that has the
   customer (DEBTOR_NOT_IN_AC stays on the flag list). Children first. */
DECLARE @c TABLE (k bigint PRIMARY KEY);
INSERT @c SELECT ContractKey FROM dbo.tgt_Contract t
WHERE NOT EXISTS (SELECT 1 FROM dbo.raw_ac_debtor d WHERE d.AccNo = t.DebtorCode);
DECLARE @i TABLE (k bigint PRIMARY KEY);
INSERT @i SELECT ItemKey FROM dbo.tgt_Item WHERE ContractKey IN (SELECT k FROM @c);
DECLARE @m TABLE (k bigint PRIMARY KEY);
INSERT @m SELECT ItemMeterKey FROM dbo.tgt_ItemMeter WHERE ItemKey IN (SELECT k FROM @i);
DELETE FROM dbo.tgt_MeterTrans WHERE ServiceItemMeterTypeKey IN (SELECT k FROM @m);
DELETE FROM dbo.tgt_ContractStrategyRule WHERE ContractKey IN (SELECT k FROM @c);
DELETE FROM dbo.tgt_ItemMeter WHERE ItemKey IN (SELECT k FROM @i);
DELETE FROM dbo.tgt_Item WHERE ContractKey IN (SELECT k FROM @c);
DELETE FROM dbo.tgt_Contract WHERE ContractKey IN (SELECT k FROM @c);
SELECT COUNT(*) AS contracts_left_out_debtor_missing FROM @c;
GO
/* ------------------------------------------------------------------ rental tax exemptions: follow Master (05/12)
   phase3\03_taxexemption.sql writes TaxExemption (debtor + RA_n -> tax code) from this table, not straight from the
   workbook. The workbook's TaxExemption sheet is the start; Master's latest monthly run decides the code:
     - per customer, the rental lines of its LATEST MR month (raw_ac_rentaltax = the last three months);
       the RA_n comes from Master's item code (RA-60MTH_E -> RA_60); one code on that customer's RA-<n>MTH lines
       wins, else one code on all its rental lines, else Master gives no answer and the workbook stays.
     - a workbook row whose code differs from Master's -> Master's code (A0045, G0028 to SV-E6; AT0082 RA_14 to
       SV-EB2B6); a blank one -> Master's (P0098 RA_24).
     - a debtor + RA_n the migration uses with no workbook row, where Master's code is not what AutoCount would put
       without a row (Debtor.TaxCode, else the item's SV-6) -> a new row (AT0082 RA_15, CSSI 00003638).
     - two workbook rows for one debtor + RA_n (TaxExemption is unique on it): Master's code, else SV-E6 (26/11).
   The user agreed on 05/12: rental tax codes follow Master. */
DROP TABLE IF EXISTS dbo.stg_taxex;
WITH ln AS (
    SELECT LTRIM(RTRIM(r.DebtorCode)) AS acc, r.TaxCode AS tax, r.DocNo,
           CASE WHEN r.ItemCode LIKE 'RA-[0-9]%MTH%' AND SUBSTRING(r.ItemCode, 4, CHARINDEX('MTH', r.ItemCode) - 4) NOT LIKE '%[^0-9]%'
                THEN 'RA_' + SUBSTRING(r.ItemCode, 4, CHARINDEX('MTH', r.ItemCode) - 4) END AS code,
           DENSE_RANK() OVER (PARTITION BY LTRIM(RTRIM(r.DebtorCode)) ORDER BY LEFT(r.DocNo, 6) DESC) AS dr
    FROM dbo.raw_ac_rentaltax r),
by_code AS (SELECT acc, code, MIN(tax) AS tax, MAX(DocNo) AS doc FROM ln WHERE dr = 1 AND code IS NOT NULL
            GROUP BY acc, code HAVING COUNT(DISTINCT tax) = 1),
by_acc AS (SELECT acc, MIN(tax) AS tax, MAX(DocNo) AS doc, COUNT(DISTINCT tax) AS kinds FROM ln WHERE dr = 1 GROUP BY acc),
wb AS (
    SELECT TRY_CONVERT(int, x.src_row) AS src_row, LTRIM(RTRIM(x.AccNo)) AS acc, LTRIM(RTRIM(x.Item_Code)) AS code,
           NULLIF(LTRIM(RTRIM(x.TaxCode)), '') AS tax, LEFT(ISNULL(LTRIM(RTRIM(x.SalesExemptionNo)), N''), 60) AS exno
    FROM dbo.raw_map_taxex x WHERE ISNULL(LTRIM(RTRIM(x.AccNo)), '') <> '' AND ISNULL(LTRIM(RTRIM(x.Item_Code)), '') <> ''),
mig AS (
    SELECT t.DebtorCode AS acc, m.new_code AS code, MIN(t.ContractNo) AS contract_no
    FROM dbo.stg_meter m JOIN dbo.tgt_Contract t ON t.ContractNo = m.contract_no
    WHERE m.new_code LIKE 'RA[_]%' AND NOT EXISTS (SELECT 1 FROM dbo.stg_meter_drop d WHERE d.meter_id = m.meter_id)
    GROUP BY t.DebtorCode, m.new_code),
k AS (SELECT acc, code FROM wb UNION SELECT acc, code FROM mig),
j AS (
    SELECT k.acc, k.code, w.src_row, w.tax AS wb_tax, w.exno,
           COALESCE(bc.tax, CASE WHEN ba.kinds = 1 THEN ba.tax END) AS master_tax,
           COALESCE(bc.doc, CASE WHEN ba.kinds = 1 THEN ba.doc END) AS master_doc,
           CASE WHEN bc.tax IS NOT NULL THEN 'CODE' WHEN ba.kinds = 1 THEN 'CUSTOMER' WHEN ba.kinds > 1 THEN 'MIXED' END AS master_how,
           COALESCE(NULLIF(d.TaxCode, ''), NULLIF(i.TaxCode, ''), CASE WHEN k.code LIKE 'RA[_]%' THEN 'SV-6' END) AS default_tax,
           CASE WHEN mg.acc IS NOT NULL THEN 1 ELSE 0 END AS migrated, mg.contract_no,
           (SELECT MAX(w2.exno) FROM wb w2 WHERE w2.acc = k.acc AND w2.exno <> '') AS acc_exno, d.ExemptNo
    FROM k
    LEFT JOIN wb w ON w.acc = k.acc AND w.code = k.code
    LEFT JOIN mig mg ON mg.acc = k.acc AND mg.code = k.code
    LEFT JOIN by_code bc ON bc.acc = k.acc AND bc.code = k.code
    LEFT JOIN by_acc ba ON ba.acc = k.acc
    LEFT JOIN dbo.raw_ac_debtor d ON d.AccNo = k.acc
    LEFT JOIN dbo.raw_ac_item i ON i.ItemCode = k.code)
SELECT acc AS AccNo, code AS ItemCode, src_row, wb_tax, master_tax, master_doc, master_how, default_tax, migrated, contract_no,
       COALESCE(master_tax, wb_tax) AS TaxCode,
       CASE WHEN src_row IS NOT NULL THEN exno ELSE LEFT(COALESCE(acc_exno, NULLIF(ExemptNo, ''), N''), 60) END AS SalesExemptionNo,
       CASE WHEN src_row IS NULL THEN 'MASTER_ADD'
            WHEN wb_tax IS NULL AND master_tax IS NOT NULL THEN 'MASTER_FILL'
            WHEN master_tax IS NOT NULL AND master_tax <> wb_tax THEN 'MASTER_CHANGE'
            ELSE 'WORKBOOK' END AS src,
       CASE WHEN src_row IS NOT NULL OR (migrated = 1 AND master_tax IS NOT NULL AND master_tax <> ISNULL(default_tax, ''))
            THEN 1 ELSE 0 END AS keep,
       ROW_NUMBER() OVER (PARTITION BY acc, code ORDER BY CASE WHEN wb_tax = master_tax THEN 0 WHEN wb_tax = 'SV-E6' THEN 1 ELSE 2 END, src_row) AS rn
INTO dbo.stg_taxex
FROM j;
GO
/* keep = 1 AND rn = 1 is what 03_taxexemption.sql writes; the rest stays here for the report */
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'tax', contract_no, NULL, AccNo + N' ' + ItemCode, 'TAX_FOLLOW_MASTER', 'INFO',
       AccNo + N' ' + ItemCode + N'：' +
       CASE src WHEN 'MASTER_CHANGE' THEN N'工作簿 ' + wb_tax + N' → 照 Master 改 ' + master_tax
                WHEN 'MASTER_FILL' THEN N'工作簿空白 → 照 Master 填 ' + master_tax
                ELSE N'工作簿没有这一行 → 照 Master 加 ' + master_tax + N'（不加的话会收 ' + ISNULL(default_tax, N'?') + N'）' END
       + N'（' + master_doc + N'）'
FROM dbo.stg_taxex WHERE keep = 1 AND rn = 1 AND src <> 'WORKBOOK';
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'tax', contract_no, NULL, AccNo + N' ' + ItemCode, 'TAX_MASTER_MIXED', 'WARN',
       AccNo + N' ' + ItemCode + N'：Master 最近一个月的租金有两种以上税码，' +
       CASE WHEN keep = 1 THEN N'用 ' + TaxCode + N'（工作簿）' ELSE N'没有行，会收 ' + ISNULL(default_tax, N'?') END
FROM dbo.stg_taxex WHERE migrated = 1 AND master_how = 'MIXED' AND rn = 1;
GO
