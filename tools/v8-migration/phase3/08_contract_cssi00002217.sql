/* 08_contract_cssi00002217.sql -- run on AED_ATPNEW (sqlcmd -d AED_ATPNEW -b), holding C:\Dev\ATPNEW_WRITE_LOCK.txt.

   15/12/2026, user (Contract Card Inquiry screenshot): "change the Contract No to CSSI 00002217, not 3643 ... this is together".

   Why it was CSSI 3643: Jean's 18/11 list (ATP_MIG.dbo.raw_jean_cssi, Proposed_Contract_CSSI) put CSSI 00002217.01-.13
   and .C (plus 12 older machines CSSI 00002186C-00002201, inactive, not migrated) under her proposed number "CSSI 3643",
   and CSSI 00002217.14 (iR-ADV DX 8905 LICENSE/E, PO ATPPO2025216) alone as contract "CSSI 00002217.14". 02a_stage
   takes Jean's grouping as it is.
   Master: one invoice a month "Billing- [CSSI 00002217.C]" for all 14 (RENTAL 13 UNIT MEDIUM DUTY 5,742.75 + RENTAL 1 UNIT
   HIGH HEAVY DUTY 1,377.50 + BK meters 0.0285 and 0.019), e.g. MR2611.1651. The migration already has those four
   billing lines on CSSI 3643 (machine .02); contract CSSI 00002217.14 has the machine only, no meters.

   Fix (one transaction):
     - contract CSSI 3643 -> CSSI 00002217
     - machine CSSI 00002217.14 moves into it; the empty contract CSSI 00002217.14 is deleted
     - Pos = CSSI order (.01 = 1 ... .14 = 14; was Jean's 14-26 with .01 last, .14 = 1 in its own contract)
     - the opening ownership rows (zSCP2_ItemDebtorHistory.ContractNo) follow
     - zSCP2_ContractAudit rows, ChangeSource MIGRATION-FIX (the contract's Change History tab shows them)
   Every row it touches is copied first to ATP_MIG.dbo.fix20261215_contract / _item / _hist (BackupAt = run time).
   Re-runnable: prints "already done" once in place. Run again after every 03b reload. Undo: 08_contract_cssi00002217_undo.sql */
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET ARITHABORT ON;
SET NOCOUNT ON;

DECLARE @old nvarchar(100) = N'CSSI 3643', @new nvarchar(100) = N'CSSI 00002217', @solo nvarchar(100) = N'CSSI 00002217.14';
DECLARE @src nvarchar(20) = N'MIGRATION-FIX', @by nvarchar(60) = N'MIGRATION';
DECLARE @ck bigint = (SELECT ContractKey FROM dbo.zSCP2_Contract WHERE ContractNo = @old);
DECLARE @sk bigint = (SELECT ContractKey FROM dbo.zSCP2_Contract WHERE ContractNo = @solo);
DECLARE @si bigint = (SELECT ItemKey FROM dbo.zSCP2_Item WHERE ServiceItemNo = @solo);

IF @ck IS NULL
BEGIN
    IF @sk IS NULL AND EXISTS (SELECT 1 FROM dbo.zSCP2_Contract c JOIN dbo.zSCP2_Item i ON i.ContractKey = c.ContractKey
                               WHERE c.ContractNo = @new AND i.ServiceItemNo = @solo)
        PRINT 'already done: CSSI 00002217 holds CSSI 00002217.01-.14';
    ELSE
        RAISERROR('CSSI 3643 not found and the fix is not in place - check by hand', 16, 1);
    RETURN;
END
IF EXISTS (SELECT 1 FROM dbo.zSCP2_Contract WHERE ContractNo = @new)
BEGIN RAISERROR('a contract CSSI 00002217 already exists - check by hand', 16, 1); RETURN; END

IF @sk IS NOT NULL AND (
       (SELECT COUNT(*) FROM dbo.zSCP2_Item WHERE ContractKey = @sk) <> 1
    OR NOT EXISTS (SELECT 1 FROM dbo.zSCP2_Item WHERE ContractKey = @sk AND ItemKey = @si)
    OR EXISTS (SELECT 1 FROM dbo.zSCP2_ItemMeter WHERE ItemKey = @si)
    OR EXISTS (SELECT 1 FROM dbo.zSCP2_ContractPeriodSkip WHERE ContractKey = @sk)
    OR EXISTS (SELECT 1 FROM dbo.zSCP2_ContractRentalPrice WHERE ContractKey = @sk)
    OR EXISTS (SELECT 1 FROM dbo.zSCP2_ContractSparePart WHERE ContractKey = @sk)
    OR EXISTS (SELECT 1 FROM dbo.zSCP2_ContractStrategyRule WHERE ContractKey = @sk)
    OR EXISTS (SELECT 1 FROM dbo.zSCP2_ContractRenewal WHERE ContractKey = @sk)
    OR EXISTS (SELECT 1 FROM dbo.zSCP2_ContractSnapshot WHERE ContractKey = @sk)
    OR EXISTS (SELECT 1 FROM dbo.zSCP2_InterBillLink WHERE RootContractKey = @sk)
    OR EXISTS (SELECT 1 FROM dbo.zSCP2_ContractAudit WHERE ContractKey = @sk))
BEGIN RAISERROR('contract CSSI 00002217.14 is no longer the empty one-machine contract of the migration - check by hand', 16, 1); RETURN; END

/* backups (UNION ALL so SELECT INTO does not copy the IDENTITY property) */
IF OBJECT_ID('ATP_MIG.dbo.fix20261215_contract') IS NULL
    SELECT * INTO ATP_MIG.dbo.fix20261215_contract FROM (
        SELECT CAST(NULL AS datetime) AS BackupAt, c.* FROM dbo.zSCP2_Contract c WHERE 1 = 0
        UNION ALL SELECT CAST(NULL AS datetime), c.* FROM dbo.zSCP2_Contract c WHERE 1 = 0) q;
IF OBJECT_ID('ATP_MIG.dbo.fix20261215_item') IS NULL
    SELECT * INTO ATP_MIG.dbo.fix20261215_item FROM (
        SELECT CAST(NULL AS datetime) AS BackupAt, i.* FROM dbo.zSCP2_Item i WHERE 1 = 0
        UNION ALL SELECT CAST(NULL AS datetime), i.* FROM dbo.zSCP2_Item i WHERE 1 = 0) q;
IF OBJECT_ID('ATP_MIG.dbo.fix20261215_hist') IS NULL
    SELECT * INTO ATP_MIG.dbo.fix20261215_hist FROM (
        SELECT CAST(NULL AS datetime) AS BackupAt, h.* FROM dbo.zSCP2_ItemDebtorHistory h WHERE 1 = 0
        UNION ALL SELECT CAST(NULL AS datetime), h.* FROM dbo.zSCP2_ItemDebtorHistory h WHERE 1 = 0) q;

DECLARE @at datetime = GETDATE();
INSERT ATP_MIG.dbo.fix20261215_contract SELECT @at, c.* FROM dbo.zSCP2_Contract c WHERE c.ContractKey IN (@ck, @sk);
INSERT ATP_MIG.dbo.fix20261215_item SELECT @at, i.* FROM dbo.zSCP2_Item i WHERE i.ContractKey IN (@ck, @sk);
INSERT ATP_MIG.dbo.fix20261215_hist SELECT @at, h.* FROM dbo.zSCP2_ItemDebtorHistory h
    JOIN dbo.zSCP2_Item i ON i.ItemKey = h.ItemKey WHERE i.ContractKey IN (@ck, @sk);

BEGIN TRAN;
DECLARE @cs uniqueidentifier = NEWID();

UPDATE dbo.zSCP2_Contract SET ContractNo = @new, Modified = GETDATE(), ModifiedBy = @by, LastModified = GETDATE()
WHERE ContractKey = @ck;
INSERT dbo.zSCP2_ContractAudit (ContractKey, ContractNo, ItemKey, ItemMeterKey, ChangeSetId, ChangeSource, FieldName, OldValue, NewValue, ChangedBy)
VALUES (@ck, @new, NULL, NULL, @cs, @src, N'ContractNo', @old, @new, @by);

IF @sk IS NOT NULL
BEGIN
    UPDATE dbo.zSCP2_Item SET ContractKey = @ck, LastModified = GETDATE() WHERE ItemKey = @si;
    INSERT dbo.zSCP2_ContractAudit (ContractKey, ContractNo, ItemKey, ItemMeterKey, ChangeSetId, ChangeSource, FieldName, OldValue, NewValue, ChangedBy)
    VALUES (@ck, @new, @si, NULL, @cs, @src, N'Contract', @solo + N' (contract deleted: billed with this group in Master)', @new, @by);
    DELETE dbo.zSCP2_Contract WHERE ContractKey = @sk;
END

UPDATE h SET ContractNo = @new, LastModified = GETDATE()
FROM dbo.zSCP2_ItemDebtorHistory h JOIN dbo.zSCP2_Item i ON i.ItemKey = h.ItemKey
WHERE i.ContractKey = @ck AND h.ContractNo IN (@old, @solo);

WITH p AS (SELECT ItemKey, Pos, ROW_NUMBER() OVER (ORDER BY ServiceItemNo) AS NewPos FROM dbo.zSCP2_Item WHERE ContractKey = @ck)
INSERT dbo.zSCP2_ContractAudit (ContractKey, ContractNo, ItemKey, ItemMeterKey, ChangeSetId, ChangeSource, FieldName, OldValue, NewValue, ChangedBy)
SELECT @ck, @new, ItemKey, NULL, @cs, @src, N'Pos', CAST(Pos AS nvarchar(20)), CAST(NewPos AS nvarchar(20)), @by FROM p WHERE Pos <> NewPos;

WITH p AS (SELECT ItemKey, Pos, ROW_NUMBER() OVER (ORDER BY ServiceItemNo) AS NewPos FROM dbo.zSCP2_Item WHERE ContractKey = @ck)
UPDATE i SET Pos = p.NewPos, LastModified = GETDATE()
FROM dbo.zSCP2_Item i JOIN p ON p.ItemKey = i.ItemKey WHERE p.Pos <> p.NewPos;

COMMIT;

PRINT 'done, ChangeSetId ' + CAST(@cs AS nvarchar(40));
SELECT c.ContractKey, c.ContractNo, i.Pos, i.ServiceItemNo, i.SerialNumber, i.ItemCode,
       (SELECT COUNT(*) FROM dbo.zSCP2_ItemMeter m WHERE m.ItemKey = i.ItemKey) AS Meters,
       (SELECT MAX(h.ContractNo) FROM dbo.zSCP2_ItemDebtorHistory h WHERE h.ItemKey = i.ItemKey) AS OwnershipContractNo
FROM dbo.zSCP2_Contract c JOIN dbo.zSCP2_Item i ON i.ContractKey = c.ContractKey
WHERE c.ContractKey = @ck ORDER BY i.Pos;
