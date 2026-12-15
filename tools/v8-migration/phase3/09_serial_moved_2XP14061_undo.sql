/* Undo of 09_serial_moved_2XP14061.sql (same book, holding the write lock): the expiry dates back from
   ATP_MIG.dbo.fix20261215_2xp (newest backup of this book), the two opening readings of CSSI 00003579 removed (only while
   nothing has been billed from them), MIGRATION-UNDO audit rows. */
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET CONCAT_NULL_YIELDS_NULL ON; SET ARITHABORT ON;
SET NOCOUNT ON;
DECLARE @remark nvarchar(200) = N'MIGRATION opening reading, same machine as CSSI 00001862, V8 MR2611.0102';
DECLARE @at datetime = (SELECT MAX(BackupAt) FROM ATP_MIG.dbo.fix20261215_2xp WHERE Book = DB_NAME());
IF @at IS NULL BEGIN RAISERROR('no backup of this book in ATP_MIG.dbo.fix20261215_2xp', 16, 1); RETURN; END
DECLARE @ni bigint = (SELECT ItemKey FROM dbo.zSCP2_Item WHERE ServiceItemNo = N'CSSI 00003579');
IF EXISTS (SELECT 1 FROM dbo.zSCP2_MeterEntry e JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = e.ItemMeterKey WHERE m.ItemKey = @ni)
BEGIN RAISERROR('CSSI 00003579 has meter entries now - undo by hand', 16, 1); RETURN; END
DECLARE @cs uniqueidentifier = NEWID();
BEGIN TRAN;
DECLARE @b TABLE (TableName sysname, KeyValue bigint, ColumnName sysname, OldValue nvarchar(100) NULL);
-- each value as it was before the FIRST run of the fix (a later run backs up values the earlier run had already changed)
INSERT @b SELECT TableName, KeyValue, ColumnName, OldValue
FROM (SELECT *, ROW_NUMBER() OVER (PARTITION BY TableName, KeyValue, ColumnName ORDER BY BackupAt) AS rn
      FROM ATP_MIG.dbo.fix20261215_2xp WHERE Book = DB_NAME()) x WHERE rn = 1;
UPDATE i SET ServiceExpiryDate = CONVERT(date, (SELECT OldValue FROM @b WHERE TableName = N'zSCP2_Item' AND KeyValue = i.ItemKey AND ColumnName = N'ServiceExpiryDate')),
             Inactive = ISNULL((SELECT OldValue FROM @b WHERE TableName = N'zSCP2_Item' AND KeyValue = i.ItemKey AND ColumnName = N'Inactive'), i.Inactive),
             InactiveDate = CONVERT(date, (SELECT OldValue FROM @b WHERE TableName = N'zSCP2_Item' AND KeyValue = i.ItemKey AND ColumnName = N'InactiveDate')),
             InactiveReason = (SELECT OldValue FROM @b WHERE TableName = N'zSCP2_Item' AND KeyValue = i.ItemKey AND ColumnName = N'InactiveReason'),
             LastModified = GETDATE()
FROM dbo.zSCP2_Item i WHERE i.ItemKey IN (SELECT KeyValue FROM @b WHERE TableName = N'zSCP2_Item');
UPDATE c SET ServiceExpiryDate = CONVERT(date, (SELECT OldValue FROM @b WHERE TableName = N'zSCP2_Contract' AND KeyValue = c.ContractKey AND ColumnName = N'ServiceExpiryDate')),
             Inactive = ISNULL((SELECT OldValue FROM @b WHERE TableName = N'zSCP2_Contract' AND KeyValue = c.ContractKey AND ColumnName = N'Inactive'), c.Inactive),
             InactiveDate = CONVERT(date, (SELECT OldValue FROM @b WHERE TableName = N'zSCP2_Contract' AND KeyValue = c.ContractKey AND ColumnName = N'InactiveDate')),
             InactiveReason = (SELECT OldValue FROM @b WHERE TableName = N'zSCP2_Contract' AND KeyValue = c.ContractKey AND ColumnName = N'InactiveReason'),
             Modified = GETDATE(), LastModified = GETDATE()
FROM dbo.zSCP2_Contract c WHERE c.ContractKey IN (SELECT KeyValue FROM @b WHERE TableName = N'zSCP2_Contract');
DELETE FROM dbo.zSCP_MeterTrans WHERE ServiceItemKey = @ni AND Remark = @remark AND SalesInvoiceDocKey IS NULL;
INSERT dbo.zSCP2_ContractAudit (ContractKey, ContractNo, ItemKey, ItemMeterKey, ChangeSetId, ChangeSource, FieldName, OldValue, NewValue, ChangedBy)
SELECT c.ContractKey, c.ContractNo, NULL, NULL, @cs, N'MIGRATION-UNDO', N'09_serial_moved_2XP14061 undone', NULL, NULL, N'MIGRATION'
FROM dbo.zSCP2_Contract c JOIN ATP_MIG.dbo.fix20261215_2xp b ON b.TableName = N'zSCP2_Contract' AND b.KeyValue = c.ContractKey
WHERE b.BackupAt = @at AND b.Book = DB_NAME();
COMMIT;
PRINT 'undone';
