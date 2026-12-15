/* Undo of 14_alor_gajah_rental.sql (same book, holding the write lock): the consolidation CSSI 00002504.R and its members
   deleted, the 30 RA_36 meters of CSSI 00002504.02-.31 deleted, the .01 meter back to its backed-up rate (12,693.90).
   Stops if any of those meters has readings / entries / logs (billed since). */
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET CONCAT_NULL_YIELDS_NULL ON; SET ARITHABORT ON;
SET NOCOUNT ON;
DECLARE @at datetime = (SELECT MIN(BackupAt) FROM ATP_MIG.dbo.fix20261215_ag WHERE Book = DB_NAME());
IF @at IS NULL BEGIN RAISERROR('no backup of this book in ATP_MIG.dbo.fix20261215_ag', 16, 1); RETURN; END
DECLARE @mk bigint = (SELECT ItemMeterKey FROM ATP_MIG.dbo.fix20261215_ag WHERE BackupAt = @at AND Book = DB_NAME());
DECLARE @ck bigint = (SELECT ContractKey FROM dbo.zSCP2_Contract WHERE ContractNo = N'CSSI 3909');
DECLARE @new TABLE (ItemMeterKey bigint PRIMARY KEY);
INSERT @new SELECT m.ItemMeterKey FROM dbo.zSCP2_ItemMeter m JOIN dbo.zSCP2_Item i ON i.ItemKey = m.ItemKey
WHERE i.ContractKey = @ck AND m.MeterRole = N'RENTAL' AND m.ItemMeterKey <> @mk;
IF EXISTS (SELECT 1 FROM dbo.zSCP_MeterTrans t WHERE t.ServiceItemMeterTypeKey IN (SELECT ItemMeterKey FROM @new UNION SELECT @mk))
   OR EXISTS (SELECT 1 FROM dbo.zSCP2_MeterEntry e WHERE e.ItemMeterKey IN (SELECT ItemMeterKey FROM @new UNION SELECT @mk))
   OR EXISTS (SELECT 1 FROM dbo.zSCP2_MeterReadingLog l WHERE l.ItemMeterKey IN (SELECT ItemMeterKey FROM @new UNION SELECT @mk))
BEGIN RAISERROR('the rental meters have been billed since - undo by hand', 16, 1); RETURN; END
DECLARE @cs uniqueidentifier = NEWID();
BEGIN TRAN;
DELETE ci FROM dbo.zSCP2_RentalConsolItem ci JOIN dbo.zSCP2_RentalConsol c ON c.ConsolKey = ci.ConsolKey WHERE c.ConsolCode = N'CSSI 00002504.R';
DELETE FROM dbo.zSCP2_RentalConsol WHERE ConsolCode = N'CSSI 00002504.R';
DELETE FROM dbo.zSCP2_ItemMeter WHERE ItemMeterKey IN (SELECT ItemMeterKey FROM @new);
UPDATE m SET ChargesRate = b.ChargesRate, LastModified = GETDATE()
FROM dbo.zSCP2_ItemMeter m JOIN ATP_MIG.dbo.fix20261215_ag b ON b.ItemMeterKey = m.ItemMeterKey WHERE b.BackupAt = @at AND b.Book = DB_NAME();
INSERT dbo.zSCP2_ContractAudit (ContractKey, ContractNo, ItemKey, ItemMeterKey, ChangeSetId, ChangeSource, FieldName, OldValue, NewValue, ChangedBy)
VALUES (@ck, N'CSSI 3909', NULL, NULL, @cs, N'MIGRATION-UNDO', N'14_alor_gajah_rental undone', NULL, NULL, N'MIGRATION');
COMMIT;
PRINT 'undone';
