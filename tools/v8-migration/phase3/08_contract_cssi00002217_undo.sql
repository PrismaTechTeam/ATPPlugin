/* Undo of 08_contract_cssi00002217.sql -- run on AED_ATPNEW, holding C:\Dev\ATPNEW_WRITE_LOCK.txt.
   Puts back the last backup (ATP_MIG.dbo.fix20261215_*, newest BackupAt): contract CSSI 00002217 -> CSSI 3643, the
   contract CSSI 00002217.14 re-created with its old key, machine .14 back in it, Pos and ownership ContractNo as before.
   Writes MIGRATION-UNDO audit rows. Only for the state the fix left (stops if CSSI 00002217 is not that contract). */
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET ARITHABORT ON;
SET NOCOUNT ON;

DECLARE @at datetime = (SELECT MAX(BackupAt) FROM ATP_MIG.dbo.fix20261215_contract);
DECLARE @ck bigint = (SELECT ContractKey FROM ATP_MIG.dbo.fix20261215_contract WHERE BackupAt = @at AND ContractNo = N'CSSI 3643');
DECLARE @sk bigint = (SELECT ContractKey FROM ATP_MIG.dbo.fix20261215_contract WHERE BackupAt = @at AND ContractNo = N'CSSI 00002217.14');
IF @ck IS NULL OR NOT EXISTS (SELECT 1 FROM dbo.zSCP2_Contract WHERE ContractKey = @ck AND ContractNo = N'CSSI 00002217')
BEGIN RAISERROR('nothing to undo: CSSI 00002217 is not the contract the fix renamed', 16, 1); RETURN; END
IF EXISTS (SELECT 1 FROM dbo.zSCP2_Contract WHERE ContractNo IN (N'CSSI 3643', N'CSSI 00002217.14'))
BEGIN RAISERROR('CSSI 3643 or CSSI 00002217.14 exists again - check by hand', 16, 1); RETURN; END

DECLARE @cols nvarchar(max) = (SELECT STRING_AGG(CAST(QUOTENAME(name) AS nvarchar(max)), N',') WITHIN GROUP (ORDER BY column_id)
                               FROM sys.columns WHERE object_id = OBJECT_ID('dbo.zSCP2_Contract'));
DECLARE @sql nvarchar(max) = N'SET IDENTITY_INSERT dbo.zSCP2_Contract ON; INSERT dbo.zSCP2_Contract (' + @cols + N') SELECT ' + @cols
    + N' FROM ATP_MIG.dbo.fix20261215_contract WHERE BackupAt = @at AND ContractKey = @sk; SET IDENTITY_INSERT dbo.zSCP2_Contract OFF;';
DECLARE @cs uniqueidentifier = NEWID();

BEGIN TRAN;
IF @sk IS NOT NULL EXEC sp_executesql @sql, N'@at datetime, @sk bigint', @at, @sk;

UPDATE c SET ContractNo = b.ContractNo, Modified = b.Modified, ModifiedBy = b.ModifiedBy, LastModified = GETDATE()
FROM dbo.zSCP2_Contract c JOIN ATP_MIG.dbo.fix20261215_contract b ON b.ContractKey = c.ContractKey AND b.BackupAt = @at
WHERE c.ContractKey = @ck;

UPDATE i SET ContractKey = b.ContractKey, Pos = b.Pos, LastModified = GETDATE()
FROM dbo.zSCP2_Item i JOIN ATP_MIG.dbo.fix20261215_item b ON b.ItemKey = i.ItemKey AND b.BackupAt = @at;

UPDATE h SET ContractNo = b.ContractNo, LastModified = GETDATE()
FROM dbo.zSCP2_ItemDebtorHistory h JOIN ATP_MIG.dbo.fix20261215_hist b ON b.HistoryKey = h.HistoryKey AND b.BackupAt = @at;

INSERT dbo.zSCP2_ContractAudit (ContractKey, ContractNo, ItemKey, ItemMeterKey, ChangeSetId, ChangeSource, FieldName, OldValue, NewValue, ChangedBy)
VALUES (@ck, N'CSSI 3643', NULL, NULL, @cs, N'MIGRATION-UNDO', N'ContractNo', N'CSSI 00002217', N'CSSI 3643', N'MIGRATION');
COMMIT;

PRINT 'undone, ChangeSetId ' + CAST(@cs AS nvarchar(40));
SELECT c.ContractKey, c.ContractNo, i.Pos, i.ServiceItemNo FROM dbo.zSCP2_Contract c JOIN dbo.zSCP2_Item i ON i.ContractKey = c.ContractKey
WHERE c.ContractKey IN (@ck, @sk) ORDER BY c.ContractKey, i.Pos;
