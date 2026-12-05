/* Phase 2c -- prove the target rows would load into AED_ATPNEW (ATP_MIG only, nothing written to the book).
   Every CHECK constraint and UNIQUE index on the real tables is re-created on the tgt_* copies here; a rule
   that cannot be created means rows break it. Foreign keys and the book's own references are checked by query.
   Results: stg_check (one row per rule) + stg_flag (one row per offending record where it can be named).
*/
IF DB_NAME() <> 'ATP_MIG' THROW 50000, 'Run this only in ATP_MIG', 1;
GO
DROP TABLE IF EXISTS dbo.stg_check;
CREATE TABLE dbo.stg_check (check_id int IDENTITY PRIMARY KEY, kind varchar(20), tbl sysname, rule_name nvarchar(200),
                            status varchar(10), bad_rows int NULL, detail nvarchar(2000) NULL);
GO
DECLARE @map TABLE (real_t sysname, tgt_t sysname);
INSERT @map VALUES ('zSCP2_Contract', 'tgt_Contract'), ('zSCP2_Item', 'tgt_Item'), ('zSCP2_ItemMeter', 'tgt_ItemMeter'),
    ('zSCP2_ContractStrategyRule', 'tgt_ContractStrategyRule'), ('zSCP_MeterType', 'tgt_MeterType'),
    ('zSCP_MeterMultiPrice', 'tgt_MeterMultiPrice'), ('zSCP_MeterMultiPriceItem', 'tgt_MeterMultiPriceItem'),
    ('zSCP_MeterTrans', 'tgt_MeterTrans'), ('zSCP_LK_ServiceItemGrade', 'tgt_Grade');

-- CHECK constraints
DECLARE @t sysname, @r sysname, @n sysname, @def nvarchar(max), @sql nvarchar(max), @bad int;
DECLARE c CURSOR LOCAL FAST_FORWARD FOR
    SELECT m.tgt_t, m.real_t, cc.name, cc.definition
    FROM AED_ATPNEW.sys.check_constraints cc
    JOIN AED_ATPNEW.sys.tables tb ON tb.object_id = cc.parent_object_id
    JOIN @map m ON m.real_t = tb.name;
OPEN c; FETCH NEXT FROM c INTO @t, @r, @n, @def;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @sql = N'SELECT @b = COUNT(*) FROM dbo.' + @t + N' WHERE NOT (' + @def + N')';
    BEGIN TRY
        EXEC sp_executesql @sql, N'@b int OUTPUT', @b = @bad OUTPUT;
        INSERT dbo.stg_check (kind, tbl, rule_name, status, bad_rows, detail)
        VALUES ('CHECK', @r, @n, CASE WHEN @bad = 0 THEN 'PASS' ELSE 'FAIL' END, @bad, @def);
    END TRY
    BEGIN CATCH
        INSERT dbo.stg_check (kind, tbl, rule_name, status, bad_rows, detail) VALUES ('CHECK', @r, @n, 'ERROR', NULL, ERROR_MESSAGE());
    END CATCH
    FETCH NEXT FROM c INTO @t, @r, @n, @def;
END
CLOSE c; DEALLOCATE c;

-- UNIQUE indexes (incl. filtered ones), primary keys excluded: their keys are ours
DECLARE @cols nvarchar(max), @filt nvarchar(max);
DECLARE u CURSOR LOCAL FAST_FORWARD FOR
    SELECT m.tgt_t, m.real_t, i.name,
           STRING_AGG(QUOTENAME(col.name), ',') WITHIN GROUP (ORDER BY ic.key_ordinal), MAX(i.filter_definition)
    FROM AED_ATPNEW.sys.indexes i
    JOIN AED_ATPNEW.sys.tables tb ON tb.object_id = i.object_id
    JOIN @map m ON m.real_t = tb.name
    JOIN AED_ATPNEW.sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.is_included_column = 0
    JOIN AED_ATPNEW.sys.columns col ON col.object_id = ic.object_id AND col.column_id = ic.column_id
    WHERE i.is_unique = 1 AND i.is_primary_key = 0
    GROUP BY m.tgt_t, m.real_t, i.name;
OPEN u; FETCH NEXT FROM u INTO @t, @r, @n, @cols, @filt;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @sql = N'SELECT @b = ISNULL(SUM(k - 1), 0) FROM (SELECT COUNT(*) k FROM dbo.' + @t
             + CASE WHEN @filt IS NOT NULL THEN N' WHERE ' + @filt ELSE N'' END
             + N' GROUP BY ' + @cols + N' HAVING COUNT(*) > 1) x';
    EXEC sp_executesql @sql, N'@b int OUTPUT', @b = @bad OUTPUT;
    INSERT dbo.stg_check (kind, tbl, rule_name, status, bad_rows, detail)
    VALUES ('UNIQUE', @r, @n, CASE WHEN @bad = 0 THEN 'PASS' ELSE 'FAIL' END, @bad, @cols + ISNULL(N' WHERE ' + @filt, N''));
    FETCH NEXT FROM u INTO @t, @r, @n, @cols, @filt;
END
CLOSE u; DEALLOCATE u;
GO
/* ------------------------------------------------------------------ foreign keys + references into the book */
DECLARE @chk TABLE (kind varchar(20), tbl sysname, rule_name nvarchar(200), bad int, detail nvarchar(2000));
INSERT @chk SELECT 'FK', 'zSCP2_Item', 'FK_zSCP2_Item_Contract', COUNT(*), 'Item.ContractKey -> Contract'
    FROM dbo.tgt_Item i WHERE i.ContractKey IS NULL OR NOT EXISTS (SELECT 1 FROM dbo.tgt_Contract c WHERE c.ContractKey = i.ContractKey);
INSERT @chk SELECT 'FK', 'zSCP2_ItemMeter', 'FK_zSCP2_ItemMeter_Item', COUNT(*), 'ItemMeter.ItemKey -> Item'
    FROM dbo.tgt_ItemMeter m WHERE NOT EXISTS (SELECT 1 FROM dbo.tgt_Item i WHERE i.ItemKey = m.ItemKey);
INSERT @chk SELECT 'FK', 'zSCP2_ItemMeter', 'FK_zSCP2_ItemMeter_MeterType', COUNT(*), 'ItemMeter.MeterTypeCode -> new types + the book''s own'
    FROM dbo.tgt_ItemMeter m WHERE NOT EXISTS (SELECT 1 FROM dbo.tgt_MeterType t WHERE t.MeterTypeCode = m.MeterTypeCode)
                               AND NOT EXISTS (SELECT 1 FROM AED_ATPNEW.dbo.zSCP_MeterType t WHERE t.MeterTypeCode = m.MeterTypeCode);
INSERT @chk SELECT 'FK', 'zSCP_MeterTrans', 'FK_zSCP_MeterTrans_zSCP2_ItemMeter', COUNT(*), 'MeterTrans -> ItemMeter'
    FROM dbo.tgt_MeterTrans t WHERE NOT EXISTS (SELECT 1 FROM dbo.tgt_ItemMeter m WHERE m.ItemMeterKey = t.ServiceItemMeterTypeKey);
INSERT @chk SELECT 'FK', 'zSCP_MeterMultiPriceItem', 'FK_zSCP_MeterMultiPriceItem_zSCP_MeterMultiPrice', COUNT(*), 'ladder rows -> ladder'
    FROM dbo.tgt_MeterMultiPriceItem i WHERE NOT EXISTS (SELECT 1 FROM dbo.tgt_MeterMultiPrice p WHERE p.MeterMultiPriceCode = i.MeterMultiPriceCode);
INSERT @chk SELECT 'FK', 'zSCP2_ContractStrategyRule', 'FK_zSCP2_ContractStrategyRule_Contract', COUNT(*), 'rule -> contract'
    FROM dbo.tgt_ContractStrategyRule r WHERE NOT EXISTS (SELECT 1 FROM dbo.tgt_Contract c WHERE c.ContractKey = r.ContractKey);
INSERT @chk SELECT 'REF', 'zSCP2_ItemMeter', 'ladder exists', COUNT(*), 'ItemMeter.MeterMultiPriceCode -> ladders'
    FROM dbo.tgt_ItemMeter m WHERE m.MeterMultiPriceCode <> '' AND NOT EXISTS (SELECT 1 FROM dbo.tgt_MeterMultiPrice p WHERE p.MeterMultiPriceCode = m.MeterMultiPriceCode);
-- clashes with what the book already holds
INSERT @chk SELECT 'BOOK', 'zSCP2_Contract', 'ContractNo already in AED_ATPNEW', COUNT(*), ''
    FROM dbo.tgt_Contract c WHERE EXISTS (SELECT 1 FROM AED_ATPNEW.dbo.zSCP2_Contract x WHERE x.ContractNo = c.ContractNo);
INSERT @chk SELECT 'BOOK', 'zSCP2_Item', 'ServiceItemNo already in AED_ATPNEW', COUNT(*), ''
    FROM dbo.tgt_Item i WHERE EXISTS (SELECT 1 FROM AED_ATPNEW.dbo.zSCP2_Item x WHERE x.ServiceItemNo = i.ServiceItemNo);
INSERT @chk SELECT 'BOOK', 'zSCP_MeterType', 'MeterTypeCode already in AED_ATPNEW', COUNT(*), ''
    FROM dbo.tgt_MeterType t WHERE EXISTS (SELECT 1 FROM AED_ATPNEW.dbo.zSCP_MeterType x WHERE x.MeterTypeCode = t.MeterTypeCode);
INSERT @chk SELECT 'BOOK', 'zSCP_MeterMultiPrice', 'ladder code already in AED_ATPNEW', COUNT(*), ''
    FROM dbo.tgt_MeterMultiPrice t WHERE EXISTS (SELECT 1 FROM AED_ATPNEW.dbo.zSCP_MeterMultiPrice x WHERE x.MeterMultiPriceCode = t.MeterMultiPriceCode);
INSERT @chk SELECT 'BOOK', 'zSCP_LK_ServiceItemGrade', 'grade already in AED_ATPNEW', COUNT(*), ''
    FROM dbo.tgt_Grade t WHERE EXISTS (SELECT 1 FROM AED_ATPNEW.dbo.zSCP_LK_ServiceItemGrade x WHERE x.ServiceItemGradeCode = t.ServiceItemGradeCode);
INSERT @chk SELECT 'AUTOCOUNT', 'Debtor', 'Contract.DebtorCode in Debtor', COUNT(*), ''
    FROM dbo.tgt_Contract c WHERE NOT EXISTS (SELECT 1 FROM AED_ATPNEW.dbo.Debtor d WHERE d.AccNo = c.DebtorCode);
INSERT @chk SELECT 'AUTOCOUNT', 'Item', 'Item.ItemCode (model) in Item', COUNT(*), ''
    FROM dbo.tgt_Item i WHERE i.ItemCode <> '' AND NOT EXISTS (SELECT 1 FROM AED_ATPNEW.dbo.Item a WHERE a.ItemCode = i.ItemCode);
INSERT @chk SELECT 'AUTOCOUNT', 'Dept', 'Contract.DeptNo in Dept', COUNT(*), ''
    FROM dbo.tgt_Contract c WHERE c.DeptNo <> '' AND NOT EXISTS (SELECT 1 FROM AED_ATPNEW.dbo.Dept d WHERE d.DeptNo = c.DeptNo);
INSERT @chk SELECT 'AUTOCOUNT', 'Project', 'Contract.ProjNo in Project', COUNT(*), ''
    FROM dbo.tgt_Contract c WHERE c.ProjNo <> '' AND NOT EXISTS (SELECT 1 FROM AED_ATPNEW.dbo.Project p WHERE p.ProjNo = c.ProjNo);
INSERT @chk SELECT 'AUTOCOUNT', 'Item', 'meter type item code exists now or is on the list to create (stg_newitem)', COUNT(*), ''
    FROM (SELECT StockCode AS code FROM dbo.tgt_MeterType UNION SELECT ACItemCode FROM dbo.src_MeterType_update) t
    WHERE NOT EXISTS (SELECT 1 FROM AED_ATPNEW.dbo.Item a WHERE a.ItemCode = t.code)
      AND NOT EXISTS (SELECT 1 FROM dbo.stg_newitem n WHERE n.code = t.code);
INSERT @chk SELECT 'SHAPE', 'zSCP2_Contract', 'every contract has an item', COUNT(*), ''
    FROM dbo.tgt_Contract c WHERE NOT EXISTS (SELECT 1 FROM dbo.tgt_Item i WHERE i.ContractKey = c.ContractKey);
INSERT @chk SELECT 'SHAPE', 'zSCP2_Contract', 'every contract has a meter', COUNT(*), ''
    FROM dbo.tgt_Contract c WHERE NOT EXISTS (SELECT 1 FROM dbo.tgt_Item i JOIN dbo.tgt_ItemMeter m ON m.ItemKey = i.ItemKey WHERE i.ContractKey = c.ContractKey);
INSERT @chk SELECT 'SHAPE', 'zSCP2_ItemMeter', 'rental with no price', COUNT(*), ''
    FROM dbo.tgt_ItemMeter m WHERE m.MeterRole = 'RENTAL' AND m.ChargesRate = 0 AND m.MinimumCharges = 0;
INSERT @chk SELECT 'SHAPE', 'zSCP2_ItemMeter', 'BK/CL with no rate and no ladder', COUNT(*), ''
    FROM dbo.tgt_ItemMeter m WHERE m.MeterRole IN ('BK', 'CL') AND m.ChargesRate = 0 AND m.MeterMultiPriceCode = '';

INSERT dbo.stg_check (kind, tbl, rule_name, status, bad_rows, detail)
SELECT kind, tbl, rule_name, CASE WHEN bad = 0 THEN 'PASS' WHEN kind = 'SHAPE' THEN 'WARN' ELSE 'FAIL' END, bad, detail FROM @chk;

INSERT dbo.stg_check (kind, tbl, rule_name, status, bad_rows, detail)
SELECT 'LENGTH/NULL', entity, flag, CASE WHEN flag = 'NULL_IN_NOT_NULL' THEN 'FAIL' ELSE 'WARN' END, COUNT(*), MIN(detail)
FROM dbo.stg_flag WHERE flag IN ('TOO_LONG', 'NULL_IN_NOT_NULL') GROUP BY entity, flag;
GO
/* ------------------------------------------------------------------ named offenders for the SHAPE warnings */
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', m._contract, m._tag, CAST(m.ItemMeterKey AS nvarchar), 'RENTAL_ZERO', 'WARN', m.MeterTypeCode + N' 的 rental 是 0'
FROM dbo.src_ItemMeter m WHERE m.MeterRole = 'RENTAL' AND m.ChargesRate = 0 AND m.MinimumCharges = 0;
INSERT dbo.stg_flag (entity, contract_no, tag, flag, severity, detail)
SELECT 'contract', c.ContractNo, NULL, 'NO_METER', 'WARN', N'合约里的机器一个 meter 都没有（V8 / Jean 都没有），开不出单'
FROM dbo.tgt_Contract c WHERE NOT EXISTS (SELECT 1 FROM dbo.tgt_Item i JOIN dbo.tgt_ItemMeter m ON m.ItemKey = i.ItemKey WHERE i.ContractKey = c.ContractKey);
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT 'meter', m._contract, m._tag, CAST(m.ItemMeterKey AS nvarchar), 'RATE_ZERO', 'INFO', m.MeterTypeCode + N' 单价是 0，也没有价格阶梯（FOC / 不收钱的 meter？）'
FROM dbo.src_ItemMeter m WHERE m.MeterRole IN ('BK', 'CL') AND m.ChargesRate = 0 AND m.MeterMultiPriceCode = '';
GO
/* ------------------------------------------------------------------ October: what each contract billed, and what is not reproducible */
DROP TABLE IF EXISTS dbo.stg_oct_contract;
WITH inv_c AS (   -- invoices touching each contract (through its meters)
    SELECT DISTINCT m.contract_no, m.oct_inv FROM dbo.stg_meter m WHERE m.oct_inv IS NOT NULL),
lines AS (
    SELECT l.inv_no, l.pos, l.amount, CASE WHEN k.inv_key IS NULL THEN 0 ELSE 1 END AS linked
    FROM dbo.stg_oct_line l LEFT JOIN (SELECT DISTINCT inv_key, pos FROM dbo.stg_oct_link) k ON k.inv_key = l.inv_key AND k.pos = l.pos)
SELECT c.contract_no,
       COUNT(DISTINCT c.oct_inv) AS oct_invoices,
       SUM(l.amount) AS oct_amount,
       SUM(CASE WHEN l.linked = 1 THEN l.amount ELSE 0 END) AS linked_amount,
       SUM(CASE WHEN l.linked = 0 THEN l.amount ELSE 0 END) AS unlinked_amount
INTO dbo.stg_oct_contract
FROM inv_c c JOIN lines l ON l.inv_no = c.oct_inv
GROUP BY c.contract_no;

INSERT dbo.stg_flag (entity, contract_no, flag, severity, detail)
SELECT 'contract', contract_no, 'OCT_UNLINKED_LINES', 'WARN',
       N'10 月发票上有 ' + CONVERT(nvarchar, CAST(unlinked_amount AS decimal(18,2))) + N' 不是 meter 算出来的（人手加的行），plug-in 不会开'
FROM dbo.stg_oct_contract WHERE ISNULL(unlinked_amount, 0) <> 0;

-- October invoices whose meters are not in Jean's active list at all
INSERT dbo.stg_flag (entity, contract_no, tag, ref, flag, severity, detail)
SELECT DISTINCT 'invoice', NULL, s.serviceitemcode, t.salesinvoicecode, 'OCT_BILLED_NOT_MIGRATED', 'WARN',
       N'10 月 V8 开了单，但 Jean 的表里不是 active：' + s.serviceitemcode
FROM dbo.raw_v8_metertrans t
JOIN dbo.raw_v8_serviceitemmetertype m ON m.serviceitemmetertypekey = t.serviceitemmetertypekey
JOIN dbo.raw_v8_serviceitem s ON s.serviceitemkey = m.serviceitemkey
WHERE t.salesinvoicecode LIKE 'MR2610%' AND t.cancelled = 'N'
  AND NOT EXISTS (SELECT 1 FROM dbo.stg_cssi c WHERE c.tag = s.serviceitemcode);

-- a special algorithm the plug-in has no setting for
INSERT dbo.stg_flag (entity, contract_no, tag, flag, severity, detail)
SELECT 'machine', contract_no, tag, 'SPECIAL_ALGORITHM', 'WARN',
       N'V8 把 BK + CL 合并当 BK 收，plug-in 没有这个设定；POC 对答案时排除'
FROM dbo.stg_cssi WHERE tag LIKE 'CSSI 00002904%';
-- the plotter whose reading V8 staff divided by 8 by hand (MR2610.1577 "678 (5423/8)"): since 1.5.0.17 the
-- meter type does it (UsageDivisor). The meter moves to MR_PLO_A1 in phase3\04_after_1_5_0_17.sql, run after
-- the 1.5.0.17 install and after every 03b reload (26/11, customer agreed).
INSERT dbo.stg_flag (entity, contract_no, tag, flag, severity, detail)
SELECT 'machine', contract_no, tag, 'USAGE_DIVISOR', 'INFO',
       N'V8 人手把读数 ÷ 8 再收：装了 1.5.0.17 后跑 phase3\04_after_1_5_0_17.sql，meter 改用 MR_PLO_A1（UsageDivisor 8，四舍五入）'
FROM dbo.stg_cssi WHERE tag LIKE 'CSSI 00001554%';
GO
/* ------------------------------------------------------------------ per-contract replay outlook */
DROP TABLE IF EXISTS dbo.stg_replay_risk;
SELECT s.ck, s.contract_no, s.debtor, s.mode, s.mode_src, s.machines, s.oct_meters, s.oct_invoices,
       o.oct_amount, o.unlinked_amount,
       (SELECT STRING_AGG(f.flag, ', ') WITHIN GROUP (ORDER BY f.flag) FROM (
            SELECT DISTINCT flag FROM dbo.stg_flag f
            WHERE f.contract_no = s.contract_no AND f.flag IN (
              'CR_UNRESOLVED', 'PRICE_CHANGED_AFTER_OCT', 'PRICE_FROM_EXCEL', 'W_RENT_WITH_RULE', 'W_CONTRA_TO_RULE',
              'OCT_UNLINKED_LINES', 'MODE_OCT_CONFLICT', 'OCT_READING_BELOW_LAST', 'OCT_NO_LINE', 'DUP_ON_ITEM',
              'SPECIAL_ALGORITHM', 'FLAT_FOC_DROPPED', 'MULTI_DEBTOR', 'MAP_ASK_JEAN', 'MAP_TERM_CONFIRM', 'GROUP_ITEM',
              'RENTAL_ZERO', 'DEPT_MIXED')) f) AS risks,
       CASE WHEN s.oct_meters = 0 THEN 'NOT_BILLED_OCT'
            WHEN EXISTS (SELECT 1 FROM dbo.stg_flag f WHERE f.contract_no = s.contract_no AND f.flag IN
                 ('PRICE_CHANGED_AFTER_OCT', 'W_RENT_WITH_RULE', 'W_CONTRA_TO_RULE', 'OCT_UNLINKED_LINES', 'SPECIAL_ALGORITHM',
                  'OCT_READING_BELOW_LAST', 'OCT_NO_LINE', 'FLAT_FOC_DROPPED', 'MULTI_DEBTOR', 'RENTAL_ZERO')) THEN 'AMOUNT_AT_RISK'
            WHEN EXISTS (SELECT 1 FROM dbo.stg_flag f WHERE f.contract_no = s.contract_no AND f.flag IN
                 ('CR_UNRESOLVED', 'MODE_OCT_CONFLICT', 'DUP_ON_ITEM', 'GROUP_ITEM', 'DEPT_MIXED')) THEN 'LAYOUT_AT_RISK'
            ELSE 'CLEAN' END AS outlook
INTO dbo.stg_replay_risk
FROM dbo.stg_contract s LEFT JOIN dbo.stg_oct_contract o ON o.contract_no = s.contract_no;
GO
