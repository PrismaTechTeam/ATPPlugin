/* Undo of 10_reactivate_cssi3850_3906.sql (same book, holding the write lock): every value back from
   ATP_MIG.dbo.fix20261215_react as it was before the FIRST run (expiry 14/11/2026, inactive "Expired (auto)", Note),
   MIGRATION-UNDO audit rows. Stops if either contract has billed meter readings since the fix. */
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET CONCAT_NULL_YIELDS_NULL ON; SET ARITHABORT ON;
SET NOCOUNT ON;
DECLARE @first datetime = (SELECT MIN(BackupAt) FROM ATP_MIG.dbo.fix20261215_react WHERE Book = DB_NAME());
IF @first IS NULL BEGIN RAISERROR('no backup of this book in ATP_MIG.dbo.fix20261215_react', 16, 1); RETURN; END
DECLARE @b TABLE (TableName sysname, KeyValue bigint, ColumnName sysname, OldValue nvarchar(max) NULL);
INSERT @b SELECT TableName, KeyValue, ColumnName, OldValue
FROM (SELECT *, ROW_NUMBER() OVER (PARTITION BY TableName, KeyValue, ColumnName ORDER BY BackupAt) AS rn
      FROM ATP_MIG.dbo.fix20261215_react WHERE Book = DB_NAME()) x WHERE rn = 1;
IF EXISTS (SELECT 1 FROM dbo.zSCP_MeterTrans t JOIN dbo.zSCP2_Item i ON i.ItemKey = t.ServiceItemKey
           WHERE i.ContractKey IN (SELECT KeyValue FROM @b WHERE TableName = N'zSCP2_Contract') AND t.SalesInvoiceDocKey IS NOT NULL
             AND t.MeterTransDate >= @first)
BEGIN RAISERROR('the contracts have billed readings since the fix - undo by hand', 16, 1); RETURN; END
DECLARE @cs uniqueidentifier = NEWID();
BEGIN TRAN;
UPDATE c SET ServiceExpiryDate = CONVERT(date, (SELECT OldValue FROM @b WHERE TableName = N'zSCP2_Contract' AND KeyValue = c.ContractKey AND ColumnName = N'ServiceExpiryDate')),
             Inactive = (SELECT OldValue FROM @b WHERE TableName = N'zSCP2_Contract' AND KeyValue = c.ContractKey AND ColumnName = N'Inactive'),
             InactiveDate = CONVERT(date, (SELECT OldValue FROM @b WHERE TableName = N'zSCP2_Contract' AND KeyValue = c.ContractKey AND ColumnName = N'InactiveDate')),
             InactiveReason = (SELECT OldValue FROM @b WHERE TableName = N'zSCP2_Contract' AND KeyValue = c.ContractKey AND ColumnName = N'InactiveReason'),
             Note = (SELECT OldValue FROM @b WHERE TableName = N'zSCP2_Contract' AND KeyValue = c.ContractKey AND ColumnName = N'Note'),
             Modified = GETDATE(), LastModified = GETDATE()
FROM dbo.zSCP2_Contract c WHERE c.ContractKey IN (SELECT KeyValue FROM @b WHERE TableName = N'zSCP2_Contract');
UPDATE i SET ServiceExpiryDate = CONVERT(date, (SELECT OldValue FROM @b WHERE TableName = N'zSCP2_Item' AND KeyValue = i.ItemKey AND ColumnName = N'ServiceExpiryDate')),
             LastModified = GETDATE()
FROM dbo.zSCP2_Item i WHERE i.ItemKey IN (SELECT KeyValue FROM @b WHERE TableName = N'zSCP2_Item');
INSERT dbo.zSCP2_ContractAudit (ContractKey, ContractNo, ItemKey, ItemMeterKey, ChangeSetId, ChangeSource, FieldName, OldValue, NewValue, ChangedBy)
SELECT c.ContractKey, c.ContractNo, NULL, NULL, @cs, N'MIGRATION-UNDO', N'10_reactivate undone', NULL, NULL, N'MIGRATION'
FROM dbo.zSCP2_Contract c WHERE c.ContractKey IN (SELECT KeyValue FROM @b WHERE TableName = N'zSCP2_Contract');
COMMIT;
PRINT 'undone';
