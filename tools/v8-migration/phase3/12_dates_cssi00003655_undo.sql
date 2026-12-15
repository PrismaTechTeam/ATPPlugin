/* Undo of 12_dates_cssi00003655.sql (same book, holding the write lock): dates back from ATP_MIG.dbo.fix20261215_dates as
   they were before the FIRST run, MIGRATION-UNDO audit row. */
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET CONCAT_NULL_YIELDS_NULL ON; SET ARITHABORT ON;
SET NOCOUNT ON;
IF NOT EXISTS (SELECT 1 FROM ATP_MIG.dbo.fix20261215_dates WHERE Book = DB_NAME())
BEGIN RAISERROR('no backup of this book in ATP_MIG.dbo.fix20261215_dates', 16, 1); RETURN; END
DECLARE @b TABLE (TableName sysname, KeyValue bigint, ColumnName sysname, OldValue nvarchar(100) NULL);
INSERT @b SELECT TableName, KeyValue, ColumnName, OldValue
FROM (SELECT *, ROW_NUMBER() OVER (PARTITION BY TableName, KeyValue, ColumnName ORDER BY BackupAt) AS rn
      FROM ATP_MIG.dbo.fix20261215_dates WHERE Book = DB_NAME()) x WHERE rn = 1;
DECLARE @cs uniqueidentifier = NEWID();
BEGIN TRAN;
UPDATE i SET ServiceStartDate = CONVERT(date, (SELECT OldValue FROM @b WHERE TableName = N'zSCP2_Item' AND KeyValue = i.ItemKey AND ColumnName = N'ServiceStartDate')),
             ServiceExpiryDate = CONVERT(date, (SELECT OldValue FROM @b WHERE TableName = N'zSCP2_Item' AND KeyValue = i.ItemKey AND ColumnName = N'ServiceExpiryDate')),
             LastModified = GETDATE()
FROM dbo.zSCP2_Item i WHERE i.ItemKey IN (SELECT KeyValue FROM @b WHERE TableName = N'zSCP2_Item');
UPDATE c SET ServiceStartDate = CONVERT(date, (SELECT OldValue FROM @b WHERE TableName = N'zSCP2_Contract' AND KeyValue = c.ContractKey AND ColumnName = N'ServiceStartDate')),
             ServiceExpiryDate = CONVERT(date, (SELECT OldValue FROM @b WHERE TableName = N'zSCP2_Contract' AND KeyValue = c.ContractKey AND ColumnName = N'ServiceExpiryDate')),
             Modified = GETDATE(), LastModified = GETDATE()
FROM dbo.zSCP2_Contract c WHERE c.ContractKey IN (SELECT KeyValue FROM @b WHERE TableName = N'zSCP2_Contract');
INSERT dbo.zSCP2_ContractAudit (ContractKey, ContractNo, ItemKey, ItemMeterKey, ChangeSetId, ChangeSource, FieldName, OldValue, NewValue, ChangedBy)
SELECT c.ContractKey, c.ContractNo, NULL, NULL, @cs, N'MIGRATION-UNDO', N'12_dates_cssi00003655 undone', NULL, NULL, N'MIGRATION'
FROM dbo.zSCP2_Contract c WHERE c.ContractKey IN (SELECT KeyValue FROM @b WHERE TableName = N'zSCP2_Contract');
COMMIT;
PRINT 'undone';
