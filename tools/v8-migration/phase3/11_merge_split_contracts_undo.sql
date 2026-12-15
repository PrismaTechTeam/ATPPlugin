/* Undo of 11_merge_split_contracts.sql (same book, holding the write lock). From the FIRST backup of this book in
   ATP_MIG.dbo.fix20261215m_*: the deleted source contracts come back with their old keys, the machines go back to them with
   their old Pos, ownership ContractNo as before, CSSI 3688's six meters come back with their old keys. MIGRATION-UNDO audit
   rows on the target contracts. */
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET CONCAT_NULL_YIELDS_NULL ON; SET ARITHABORT ON;
SET NOCOUNT ON;
DECLARE @at datetime = (SELECT MIN(BackupAt) FROM ATP_MIG.dbo.fix20261215m_contract WHERE Book = DB_NAME());
IF @at IS NULL BEGIN RAISERROR('no backup of this book in ATP_MIG.dbo.fix20261215m_contract', 16, 1); RETURN; END
IF NOT EXISTS (SELECT 1 FROM ATP_MIG.dbo.fix20261215m_contract b WHERE b.BackupAt = @at AND b.Book = DB_NAME()
               AND NOT EXISTS (SELECT 1 FROM dbo.zSCP2_Contract c WHERE c.ContractKey = b.ContractKey))
BEGIN RAISERROR('nothing to undo: every backed-up contract still exists', 16, 1); RETURN; END
IF EXISTS (SELECT 1 FROM dbo.zSCP2_Contract c JOIN ATP_MIG.dbo.fix20261215m_contract b ON b.ContractNo = c.ContractNo AND b.ContractKey <> c.ContractKey
           WHERE b.BackupAt = @at AND b.Book = DB_NAME())
BEGIN RAISERROR('a source contract number exists again under another key - undo by hand', 16, 1); RETURN; END

DECLARE @cc nvarchar(max) = (SELECT STRING_AGG(CAST(QUOTENAME(name) AS nvarchar(max)), N',') WITHIN GROUP (ORDER BY column_id)
                             FROM sys.columns WHERE object_id = OBJECT_ID('dbo.zSCP2_Contract'));
DECLARE @mc nvarchar(max) = (SELECT STRING_AGG(CAST(QUOTENAME(name) AS nvarchar(max)), N',') WITHIN GROUP (ORDER BY column_id)
                             FROM sys.columns WHERE object_id = OBJECT_ID('dbo.zSCP2_ItemMeter'));
DECLARE @s1 nvarchar(max) = N'SET IDENTITY_INSERT dbo.zSCP2_Contract ON; INSERT dbo.zSCP2_Contract (' + @cc + N') SELECT ' + @cc
    + N' FROM ATP_MIG.dbo.fix20261215m_contract b WHERE b.BackupAt = @at AND b.Book = DB_NAME()'
    + N' AND NOT EXISTS (SELECT 1 FROM dbo.zSCP2_Contract c WHERE c.ContractKey = b.ContractKey); SET IDENTITY_INSERT dbo.zSCP2_Contract OFF;';
DECLARE @s2 nvarchar(max) = N'SET IDENTITY_INSERT dbo.zSCP2_ItemMeter ON; INSERT dbo.zSCP2_ItemMeter (' + @mc + N') SELECT ' + @mc
    + N' FROM ATP_MIG.dbo.fix20261215m_meter b WHERE b.BackupAt = @at AND b.Book = DB_NAME()'
    + N' AND NOT EXISTS (SELECT 1 FROM dbo.zSCP2_ItemMeter m WHERE m.ItemMeterKey = b.ItemMeterKey); SET IDENTITY_INSERT dbo.zSCP2_ItemMeter OFF;';
DECLARE @cs uniqueidentifier = NEWID();

BEGIN TRAN;
EXEC sp_executesql @s1, N'@at datetime', @at;
UPDATE i SET ContractKey = b.ContractKey, Pos = b.Pos, LastModified = GETDATE()
FROM dbo.zSCP2_Item i JOIN ATP_MIG.dbo.fix20261215m_item b ON b.ItemKey = i.ItemKey AND b.BackupAt = @at AND b.Book = DB_NAME();
UPDATE h SET ContractNo = b.ContractNo, LastModified = GETDATE()
FROM dbo.zSCP2_ItemDebtorHistory h JOIN ATP_MIG.dbo.fix20261215m_hist b ON b.HistoryKey = h.HistoryKey AND b.BackupAt = @at AND b.Book = DB_NAME();
EXEC sp_executesql @s2, N'@at datetime', @at;
INSERT dbo.zSCP2_ContractAudit (ContractKey, ContractNo, ItemKey, ItemMeterKey, ChangeSetId, ChangeSource, FieldName, OldValue, NewValue, ChangedBy)
SELECT c.ContractKey, c.ContractNo, NULL, NULL, @cs, N'MIGRATION-UNDO', N'11_merge_split_contracts undone', NULL, NULL, N'MIGRATION'
FROM dbo.zSCP2_Contract c WHERE c.ContractNo IN (N'CSSI 3882', N'CSSI 3870', N'CSSI 3687', N'CSSI 3800');
COMMIT;
PRINT 'undone, ChangeSetId ' + CAST(@cs AS nvarchar(40));
SELECT c.ContractNo, COUNT(i.ItemKey) AS machines FROM dbo.zSCP2_Contract c LEFT JOIN dbo.zSCP2_Item i ON i.ContractKey = c.ContractKey
WHERE c.ContractKey IN (SELECT ContractKey FROM ATP_MIG.dbo.fix20261215m_contract WHERE BackupAt = @at AND Book = DB_NAME())
GROUP BY c.ContractNo ORDER BY c.ContractNo;
