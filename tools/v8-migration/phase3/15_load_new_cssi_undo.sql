SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET CONCAT_NULL_YIELDS_NULL ON; SET ARITHABORT ON;
SET NOCOUNT ON;
IF DB_NAME() <> N'AED_ATPNEW' AND DB_NAME() NOT LIKE N'AED[_]ATPNEW[_]%' BEGIN RAISERROR('run in AED_ATPNEW or a copy of it', 16, 1); RETURN; END
/* Undo of 15_load_new_cssi.sql (same book, holding the write lock): deletes what it added (key map ATP_MIG.dbo.map_keys_new_20261216),
   children first, and puts the old machines' end dates back (first backup). Stops when a new machine has readings, entries or
   bills other than its MIGRATION opening readings. */
IF OBJECT_ID('ATP_MIG.dbo.map_keys_new_20261216') IS NULL BEGIN RAISERROR('nothing to undo in this book', 16, 1); RETURN; END
IF NOT EXISTS (SELECT 1 FROM ATP_MIG.dbo.map_keys_new_20261216 WHERE Book = DB_NAME()) BEGIN RAISERROR('nothing to undo in this book', 16, 1); RETURN; END
DECLARE @C TABLE (k bigint PRIMARY KEY); INSERT @C SELECT new_key FROM ATP_MIG.dbo.map_keys_new_20261216 WHERE Book = DB_NAME() AND kind = 'C';
DECLARE @I TABLE (k bigint PRIMARY KEY); INSERT @I SELECT new_key FROM ATP_MIG.dbo.map_keys_new_20261216 WHERE Book = DB_NAME() AND kind = 'I';
DECLARE @M TABLE (k bigint PRIMARY KEY); INSERT @M SELECT new_key FROM ATP_MIG.dbo.map_keys_new_20261216 WHERE Book = DB_NAME() AND kind = 'M';
IF EXISTS (SELECT 1 FROM dbo.zSCP_MeterTrans WHERE ServiceItemMeterTypeKey IN (SELECT k FROM @M) AND (SalesInvoiceDocKey IS NOT NULL OR ISNULL(Remark, N'') NOT LIKE N'MIGRATION%'))
   OR EXISTS (SELECT 1 FROM dbo.zSCP2_MeterEntry WHERE ItemMeterKey IN (SELECT k FROM @M))
   OR EXISTS (SELECT 1 FROM dbo.zSCP2_MeterReadingLog WHERE ItemMeterKey IN (SELECT k FROM @M))
   OR EXISTS (SELECT 1 FROM dbo.zSCP2_RentalConsolItem WHERE ItemKey IN (SELECT k FROM @I))
   OR EXISTS (SELECT 1 FROM dbo.zSCP2_Item WHERE ContractKey IN (SELECT k FROM @C) AND ItemKey NOT IN (SELECT k FROM @I))
BEGIN RAISERROR('the new machines have been read / billed / consolidated, or a new contract got other machines - undo by hand', 16, 1); RETURN; END
DECLARE @at datetime = (SELECT MIN(BackupAt) FROM ATP_MIG.dbo.fix20261216_newcssi_old WHERE Book = DB_NAME());
DECLARE @cs uniqueidentifier = NEWID();
BEGIN TRAN;
DELETE FROM dbo.zSCP_MeterTrans WHERE ServiceItemMeterTypeKey IN (SELECT k FROM @M);
DELETE FROM dbo.zSCP2_ItemMeterPrice WHERE ItemMeterKey IN (SELECT k FROM @M);
DELETE FROM dbo.zSCP2_ItemMeter WHERE ItemMeterKey IN (SELECT k FROM @M);
DELETE FROM dbo.zSCP2_ItemCode WHERE ItemKey IN (SELECT k FROM @I);
DELETE FROM dbo.zSCP2_ItemDebtorHistory WHERE ItemKey IN (SELECT k FROM @I);
DELETE FROM dbo.zSCP2_ContractAudit WHERE ContractKey IN (SELECT k FROM @C);
DELETE FROM dbo.zSCP2_Item WHERE ItemKey IN (SELECT k FROM @I);
DELETE FROM dbo.zSCP2_Contract WHERE ContractKey IN (SELECT k FROM @C);
UPDATE b SET ServiceExpiryDate = o.ServiceExpiryDate, LastModified = GETDATE()
FROM dbo.zSCP2_Item b JOIN ATP_MIG.dbo.fix20261216_newcssi_old o ON o.ItemKey = b.ItemKey AND o.BackupAt = @at AND o.Book = DB_NAME();
INSERT dbo.zSCP2_ContractAudit (ContractKey, ContractNo, ItemKey, ItemMeterKey, ChangeSetId, ChangeSource, FieldName, OldValue, NewValue, ChangedBy)
SELECT DISTINCT b.ContractKey, c.ContractNo, b.ItemKey, NULL, @cs, N'MIGRATION-UNDO', N'15_load_new_cssi undone', NULL, NULL, N'MIGRATION'
FROM ATP_MIG.dbo.fix20261216_newcssi_old o JOIN dbo.zSCP2_Item b ON b.ItemKey = o.ItemKey JOIN dbo.zSCP2_Contract c ON c.ContractKey = b.ContractKey
WHERE o.BackupAt = @at AND o.Book = DB_NAME();
DELETE FROM ATP_MIG.dbo.map_keys_new_20261216 WHERE Book = DB_NAME();
DELETE FROM ATP_MIG.dbo.fix20261216_newcssi_old WHERE Book = DB_NAME();
COMMIT;
PRINT 'undone';
