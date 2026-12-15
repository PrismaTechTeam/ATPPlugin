/* 11_merge_split_contracts.sql -- run on AED_ATPNEW (or a copy) with sqlcmd -I -b, holding C:\Dev\ATPNEW_WRITE_LOCK.txt.

   15/12/2026, user ("2 ok", report 09 groups "Machines split from their group" / "No billing items"): four Master billing
   groups were split by Jean's 18/11 contract list (ATP_MIG.dbo.raw_jean_cssi) into two plug-in contracts each. Master bills
   each group on ONE invoice, so the machines go back together -- the same fix as 08_contract_cssi00002217.sql:

     CSSI 00002165.2 (2GF01415, no meters)     -> CSSI 3882   Master "Billing- [CSSI 00002165.C]" (RA-60 250 + BK + CL)
     CSSI 00002471.1 (4WE00857, no meters)     -> CSSI 3870   Master "Billing- [CSSI 00002471.C]" (its BK / CL already on .3)
     CSSI 3688 (CSSI 00002935.2 / .3)          -> CSSI 3687   Master "[CSSI 00002935.R]" 2 x 779 + "[CSSI 00002935.C]" 6 meters
     CSSI 3798 (KENSINGTON, 18 machines)       -> CSSI 3800   Master "Billing- [CSSI 00001781.C] COMBINE METER" (MIN 1,746
                                                              + BK + CL, on CSSI 00003506 in the plug-in)

   CSSI 3688 also carries 6 meters (RA_36 779 + BK + CL on each of .2 / .3) made from the two machines' OWN V8 meter types.
   Master never bills those (no invoice names CSSI 00002935.2 / .3; all readings are on .C / .R since 04/2026); the same
   billing is already on CSSI 3687 (rental 2 x 779 = MR2612.0092 1,558.00, the 6 meters = .C). Left in place they would
   bill the rental twice, so they are deleted (no readings, no billing, nothing refers to them).

   Per group (one transaction for all):
     - the machines move into the target contract (zSCP2_Item.ContractKey), the emptied contract is deleted
     - ownership rows (zSCP2_ItemDebtorHistory.ContractNo) follow; Pos = CSSI order in the target
     - zSCP2_ContractAudit rows on the target, ChangeSource MIGRATION-FIX (Change History tab)
   Backups of every row it changes or deletes: ATP_MIG.dbo.fix20261215m_contract / _item / _hist / _meter (BackupAt, Book).
   Re-runnable ("already done"). Undo: 11_merge_split_contracts_undo.sql */
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET CONCAT_NULL_YIELDS_NULL ON; SET ARITHABORT ON;
SET NOCOUNT ON;

DECLARE @src nvarchar(20) = N'MIGRATION-FIX', @by nvarchar(60) = N'MIGRATION';
DECLARE @p TABLE (SrcNo nvarchar(100) PRIMARY KEY, TgtNo nvarchar(100), MasterGroup nvarchar(60), Items int);
INSERT @p VALUES (N'CSSI 00002165.2', N'CSSI 3882', N'[CSSI 00002165.C]', 1),
                 (N'CSSI 00002471.1', N'CSSI 3870', N'[CSSI 00002471.C]', 1),
                 (N'CSSI 3688',       N'CSSI 3687', N'[CSSI 00002935.R] / [CSSI 00002935.C]', 2),
                 (N'CSSI 3798',       N'CSSI 3800', N'[CSSI 00001781.C]', 18);
-- the machines each source contract must hold (so nothing else is swept along)
DECLARE @m TABLE (SrcNo nvarchar(100), ServiceItemNo nvarchar(100) PRIMARY KEY);
INSERT @m VALUES (N'CSSI 00002165.2', N'CSSI 00002165.2'), (N'CSSI 00002471.1', N'CSSI 00002471.1'),
                 (N'CSSI 3688', N'CSSI 00002935.2'), (N'CSSI 3688', N'CSSI 00002935.3');
INSERT @m SELECT N'CSSI 3798', N'CSSI ' + v FROM (VALUES (N'00000227'), (N'00000232'), (N'00000258'), (N'00000278'), (N'00000279'), (N'00000280'),
    (N'00000283'), (N'00000284'), (N'00000285'), (N'00000298'), (N'00000973'), (N'00001782'), (N'00001783'), (N'00001784'), (N'00001785'),
    (N'00002536'), (N'00002537'), (N'00002538')) x(v);
-- the only meters allowed on a source machine: CSSI 3688's own-meter copies (deleted)
DECLARE @dupm TABLE (ServiceItemNo nvarchar(100), MeterTypeCode nvarchar(30), MeterRole nvarchar(20));
INSERT @dupm VALUES (N'CSSI 00002935.2', N'RA_36', N'RENTAL'), (N'CSSI 00002935.2', N'BK', N'BK'), (N'CSSI 00002935.2', N'CL', N'CL'),
                    (N'CSSI 00002935.3', N'RA_36', N'RENTAL'), (N'CSSI 00002935.3', N'BK', N'BK'), (N'CSSI 00002935.3', N'CL', N'CL');

-- already done?
IF NOT EXISTS (SELECT 1 FROM dbo.zSCP2_Contract c JOIN @p p ON p.SrcNo = c.ContractNo)
   AND NOT EXISTS (SELECT 1 FROM @m m JOIN @p p ON p.SrcNo = m.SrcNo
                   LEFT JOIN dbo.zSCP2_Item i ON i.ServiceItemNo = m.ServiceItemNo
                   LEFT JOIN dbo.zSCP2_Contract t ON t.ContractKey = i.ContractKey
                   WHERE ISNULL(t.ContractNo, N'') <> p.TgtNo)
   AND NOT EXISTS (SELECT 1 FROM dbo.zSCP2_ItemMeter im JOIN dbo.zSCP2_Item i ON i.ItemKey = im.ItemKey
                   WHERE i.ServiceItemNo IN (N'CSSI 00002935.2', N'CSSI 00002935.3'))
BEGIN PRINT 'already done: the four groups are merged'; RETURN; END

-- guards
IF (SELECT COUNT(*) FROM dbo.zSCP2_Contract c JOIN @p p ON p.SrcNo = c.ContractNo) <> 4
   OR (SELECT COUNT(*) FROM dbo.zSCP2_Contract c JOIN @p p ON p.TgtNo = c.ContractNo) <> 4
BEGIN RAISERROR('not all eight contracts found (a group is half merged?) - check by hand', 16, 1); RETURN; END
IF EXISTS (SELECT 1 FROM @p p JOIN dbo.zSCP2_Contract s ON s.ContractNo = p.SrcNo JOIN dbo.zSCP2_Contract t ON t.ContractNo = p.TgtNo
           WHERE s.DebtorCode <> t.DebtorCode OR s.Inactive <> 'N' OR t.Inactive <> 'N')
BEGIN RAISERROR('a pair has different customers or an inactive contract - check by hand', 16, 1); RETURN; END
IF EXISTS (SELECT 1 FROM @p p JOIN dbo.zSCP2_Contract s ON s.ContractNo = p.SrcNo
           WHERE (SELECT COUNT(*) FROM dbo.zSCP2_Item i WHERE i.ContractKey = s.ContractKey) <> p.Items)
   OR EXISTS (SELECT 1 FROM dbo.zSCP2_Item i JOIN dbo.zSCP2_Contract s ON s.ContractKey = i.ContractKey JOIN @p p ON p.SrcNo = s.ContractNo
              WHERE NOT EXISTS (SELECT 1 FROM @m m WHERE m.SrcNo = p.SrcNo AND m.ServiceItemNo = i.ServiceItemNo))
BEGIN RAISERROR('a source contract no longer holds exactly its listed machines - check by hand', 16, 1); RETURN; END
IF EXISTS (SELECT 1 FROM @p p JOIN dbo.zSCP2_Contract s ON s.ContractNo = p.SrcNo WHERE
       EXISTS (SELECT 1 FROM dbo.zSCP2_ContractPeriodSkip x WHERE x.ContractKey = s.ContractKey)
    OR EXISTS (SELECT 1 FROM dbo.zSCP2_ContractRentalPrice x WHERE x.ContractKey = s.ContractKey)
    OR EXISTS (SELECT 1 FROM dbo.zSCP2_ContractSparePart x WHERE x.ContractKey = s.ContractKey)
    OR EXISTS (SELECT 1 FROM dbo.zSCP2_ContractStrategyRule x WHERE x.ContractKey = s.ContractKey)
    OR EXISTS (SELECT 1 FROM dbo.zSCP2_ContractRenewal x WHERE x.ContractKey = s.ContractKey)
    OR EXISTS (SELECT 1 FROM dbo.zSCP2_ContractSnapshot x WHERE x.ContractKey = s.ContractKey)
    OR EXISTS (SELECT 1 FROM dbo.zSCP2_InterBillLink x WHERE x.RootContractKey = s.ContractKey)
    OR EXISTS (SELECT 1 FROM dbo.zSCP2_ContractAudit x WHERE x.ContractKey = s.ContractKey
               AND x.ChangeSource NOT IN (N'MIGRATION-FIX', N'MIGRATION-UNDO')))
BEGIN RAISERROR('a source contract has its own settings / history now - check by hand', 16, 1); RETURN; END
DECLARE @dk TABLE (ItemMeterKey bigint PRIMARY KEY);
INSERT @dk SELECT im.ItemMeterKey FROM dbo.zSCP2_ItemMeter im JOIN dbo.zSCP2_Item i ON i.ItemKey = im.ItemKey
           JOIN @m m ON m.ServiceItemNo = i.ServiceItemNo;
IF EXISTS (SELECT 1 FROM dbo.zSCP2_ItemMeter im JOIN dbo.zSCP2_Item i ON i.ItemKey = im.ItemKey JOIN @dk k ON k.ItemMeterKey = im.ItemMeterKey
           WHERE NOT EXISTS (SELECT 1 FROM @dupm d WHERE d.ServiceItemNo = i.ServiceItemNo AND d.MeterTypeCode = im.MeterTypeCode AND d.MeterRole = im.MeterRole))
   OR (SELECT COUNT(*) FROM @dk) NOT IN (0, 6)
   OR EXISTS (SELECT 1 FROM dbo.zSCP_MeterTrans x JOIN @dk k ON k.ItemMeterKey = x.ServiceItemMeterTypeKey)
   OR EXISTS (SELECT 1 FROM dbo.zSCP2_MeterEntry x JOIN @dk k ON k.ItemMeterKey = x.ItemMeterKey)
   OR EXISTS (SELECT 1 FROM dbo.zSCP2_MeterReadingLog x JOIN @dk k ON k.ItemMeterKey = x.ItemMeterKey)
   OR EXISTS (SELECT 1 FROM dbo.zSCP2_MeterWaive x JOIN @dk k ON k.ItemMeterKey = x.ItemMeterKey)
   OR EXISTS (SELECT 1 FROM dbo.zSCP2_ItemMeterPrice x JOIN @dk k ON k.ItemMeterKey = x.ItemMeterKey)
   OR EXISTS (SELECT 1 FROM dbo.zSCP2_ContractRenewal x JOIN @dk k ON k.ItemMeterKey = x.ItemMeterKey)
   OR EXISTS (SELECT 1 FROM dbo.zSCP2_ContractAudit x JOIN @dk k ON k.ItemMeterKey = x.ItemMeterKey)
BEGIN RAISERROR('a source machine has meters other than CSSI 3688''s six copies, or they have readings now - check by hand', 16, 1); RETURN; END

-- backups (UNION ALL so SELECT INTO does not copy the IDENTITY property)
IF OBJECT_ID('ATP_MIG.dbo.fix20261215m_contract') IS NULL
    SELECT * INTO ATP_MIG.dbo.fix20261215m_contract FROM (
        SELECT CAST(NULL AS datetime) AS BackupAt, CAST(NULL AS sysname) AS Book, c.* FROM dbo.zSCP2_Contract c WHERE 1 = 0
        UNION ALL SELECT NULL, NULL, c.* FROM dbo.zSCP2_Contract c WHERE 1 = 0) q;
IF OBJECT_ID('ATP_MIG.dbo.fix20261215m_item') IS NULL
    SELECT * INTO ATP_MIG.dbo.fix20261215m_item FROM (
        SELECT CAST(NULL AS datetime) AS BackupAt, CAST(NULL AS sysname) AS Book, i.* FROM dbo.zSCP2_Item i WHERE 1 = 0
        UNION ALL SELECT NULL, NULL, i.* FROM dbo.zSCP2_Item i WHERE 1 = 0) q;
IF OBJECT_ID('ATP_MIG.dbo.fix20261215m_hist') IS NULL
    SELECT * INTO ATP_MIG.dbo.fix20261215m_hist FROM (
        SELECT CAST(NULL AS datetime) AS BackupAt, CAST(NULL AS sysname) AS Book, h.* FROM dbo.zSCP2_ItemDebtorHistory h WHERE 1 = 0
        UNION ALL SELECT NULL, NULL, h.* FROM dbo.zSCP2_ItemDebtorHistory h WHERE 1 = 0) q;
IF OBJECT_ID('ATP_MIG.dbo.fix20261215m_meter') IS NULL
    SELECT * INTO ATP_MIG.dbo.fix20261215m_meter FROM (
        SELECT CAST(NULL AS datetime) AS BackupAt, CAST(NULL AS sysname) AS Book, m.* FROM dbo.zSCP2_ItemMeter m WHERE 1 = 0
        UNION ALL SELECT NULL, NULL, m.* FROM dbo.zSCP2_ItemMeter m WHERE 1 = 0) q;

DECLARE @ck TABLE (ContractKey bigint PRIMARY KEY);
INSERT @ck SELECT c.ContractKey FROM dbo.zSCP2_Contract c WHERE c.ContractNo IN (SELECT SrcNo FROM @p UNION SELECT TgtNo FROM @p);
DECLARE @at datetime = GETDATE();
INSERT ATP_MIG.dbo.fix20261215m_contract SELECT @at, DB_NAME(), c.* FROM dbo.zSCP2_Contract c WHERE c.ContractKey IN (SELECT ContractKey FROM @ck);
INSERT ATP_MIG.dbo.fix20261215m_item SELECT @at, DB_NAME(), i.* FROM dbo.zSCP2_Item i WHERE i.ContractKey IN (SELECT ContractKey FROM @ck);
INSERT ATP_MIG.dbo.fix20261215m_hist SELECT @at, DB_NAME(), h.* FROM dbo.zSCP2_ItemDebtorHistory h
    JOIN dbo.zSCP2_Item i ON i.ItemKey = h.ItemKey WHERE i.ContractKey IN (SELECT ContractKey FROM @ck);
INSERT ATP_MIG.dbo.fix20261215m_meter SELECT @at, DB_NAME(), m.* FROM dbo.zSCP2_ItemMeter m WHERE m.ItemMeterKey IN (SELECT ItemMeterKey FROM @dk);

BEGIN TRAN;
DECLARE @cs uniqueidentifier = NEWID();
DECLARE @mv TABLE (ItemKey bigint PRIMARY KEY, SrcKey bigint, SrcNo nvarchar(100), TgtKey bigint, TgtNo nvarchar(100), MasterGroup nvarchar(60));
INSERT @mv SELECT i.ItemKey, s.ContractKey, s.ContractNo, t.ContractKey, t.ContractNo, p.MasterGroup
FROM @p p JOIN dbo.zSCP2_Contract s ON s.ContractNo = p.SrcNo JOIN dbo.zSCP2_Contract t ON t.ContractNo = p.TgtNo
JOIN dbo.zSCP2_Item i ON i.ContractKey = s.ContractKey;

-- CSSI 3688's own-meter copies
INSERT dbo.zSCP2_ContractAudit (ContractKey, ContractNo, ItemKey, ItemMeterKey, ChangeSetId, ChangeSource, FieldName, OldValue, NewValue, ChangedBy)
SELECT v.TgtKey, v.TgtNo, im.ItemKey, NULL, @cs, @src, N'Meter deleted',
       N'#' + CAST(im.ItemMeterKey AS nvarchar(20)) + N' ' + im.MeterTypeCode + N' ' + im.MeterRole + N' rate ' + CAST(CAST(im.ChargesRate AS decimal(18, 4)) AS nvarchar(30)),
       N'not billed in Master (billed on CSSI 00002935.1 via [CSSI 00002935.R] / [.C])', @by
FROM dbo.zSCP2_ItemMeter im JOIN @dk k ON k.ItemMeterKey = im.ItemMeterKey JOIN @mv v ON v.ItemKey = im.ItemKey;
DELETE dbo.zSCP2_ItemMeter WHERE ItemMeterKey IN (SELECT ItemMeterKey FROM @dk);

-- machines move (before the source contract is deleted: zSCP2_Item cascades from it)
INSERT dbo.zSCP2_ContractAudit (ContractKey, ContractNo, ItemKey, ItemMeterKey, ChangeSetId, ChangeSource, FieldName, OldValue, NewValue, ChangedBy)
SELECT v.TgtKey, v.TgtNo, v.ItemKey, NULL, @cs, @src, N'Contract',
       v.SrcNo + N' (contract deleted: billed with this group in Master, ' + v.MasterGroup + N')', v.TgtNo, @by FROM @mv v;
UPDATE i SET ContractKey = v.TgtKey, LastModified = GETDATE() FROM dbo.zSCP2_Item i JOIN @mv v ON v.ItemKey = i.ItemKey;
UPDATE h SET ContractNo = v.TgtNo, LastModified = GETDATE()
FROM dbo.zSCP2_ItemDebtorHistory h JOIN @mv v ON v.ItemKey = h.ItemKey WHERE h.ContractNo = v.SrcNo;
DELETE dbo.zSCP2_Contract WHERE ContractKey IN (SELECT DISTINCT SrcKey FROM @mv)
    AND NOT EXISTS (SELECT 1 FROM dbo.zSCP2_Item i WHERE i.ContractKey = zSCP2_Contract.ContractKey);

-- Pos = CSSI order in each target
DECLARE @tk TABLE (ContractKey bigint PRIMARY KEY, ContractNo nvarchar(100));
INSERT @tk SELECT DISTINCT TgtKey, TgtNo FROM @mv;
WITH q AS (SELECT i.ItemKey, i.ContractKey, i.Pos, ROW_NUMBER() OVER (PARTITION BY i.ContractKey ORDER BY i.ServiceItemNo) AS NewPos
           FROM dbo.zSCP2_Item i WHERE i.ContractKey IN (SELECT ContractKey FROM @tk))
INSERT dbo.zSCP2_ContractAudit (ContractKey, ContractNo, ItemKey, ItemMeterKey, ChangeSetId, ChangeSource, FieldName, OldValue, NewValue, ChangedBy)
SELECT q.ContractKey, t.ContractNo, q.ItemKey, NULL, @cs, @src, N'Pos', CAST(q.Pos AS nvarchar(20)), CAST(q.NewPos AS nvarchar(20)), @by
FROM q JOIN @tk t ON t.ContractKey = q.ContractKey WHERE q.Pos <> q.NewPos;
WITH q AS (SELECT i.ItemKey, i.Pos, ROW_NUMBER() OVER (PARTITION BY i.ContractKey ORDER BY i.ServiceItemNo) AS NewPos
           FROM dbo.zSCP2_Item i WHERE i.ContractKey IN (SELECT ContractKey FROM @tk))
UPDATE i SET Pos = q.NewPos, LastModified = GETDATE() FROM dbo.zSCP2_Item i JOIN q ON q.ItemKey = i.ItemKey WHERE q.Pos <> q.NewPos;
UPDATE c SET Modified = GETDATE(), ModifiedBy = @by, LastModified = GETDATE() FROM dbo.zSCP2_Contract c JOIN @tk t ON t.ContractKey = c.ContractKey;
COMMIT;

PRINT 'done, ChangeSetId ' + CAST(@cs AS nvarchar(40));
SELECT c.ContractNo,
       (SELECT COUNT(*) FROM dbo.zSCP2_Item j WHERE j.ContractKey = c.ContractKey) AS machines,
       (SELECT COUNT(*) FROM dbo.zSCP2_ItemMeter m JOIN dbo.zSCP2_Item j ON j.ItemKey = m.ItemKey WHERE j.ContractKey = c.ContractKey) AS meters,
       (SELECT SUM(m.ChargesRate) FROM dbo.zSCP2_ItemMeter m JOIN dbo.zSCP2_Item j ON j.ItemKey = m.ItemKey
        WHERE j.ContractKey = c.ContractKey AND m.MeterRole = N'RENTAL') AS rental_a_month,
       (SELECT STRING_AGG(CAST(j.Pos AS nvarchar(5)), N',') WITHIN GROUP (ORDER BY j.ServiceItemNo) FROM dbo.zSCP2_Item j WHERE j.ContractKey = c.ContractKey) AS pos_in_cssi_order
FROM dbo.zSCP2_Contract c WHERE c.ContractNo IN (SELECT TgtNo FROM @p) ORDER BY c.ContractNo;
