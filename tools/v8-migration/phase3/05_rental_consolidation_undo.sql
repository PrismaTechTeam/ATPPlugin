/* Undo of 05_rental_consolidation.sql on AED_ATPNEW (run 15/12/2026 12:56; holding the write lock; sqlcmd -I -b).
   ATP_MIG.dbo.fix20261215_rc lists what that run made: the 2 consolidations, their 60 members and the 60 rental meters it
   added (ItemMeterKey). Stops if any of those meters or consolidations has been billed (zSCP2_MeterEntry rows). Then: members
   and consolidations deleted, the 60 rental meters deleted, the fake contracts / items CSSI 00002135 and CSSI 00002136
   active again (as they were: InactiveDate / InactiveReason empty). */
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET CONCAT_NULL_YIELDS_NULL ON; SET ARITHABORT ON;
SET NOCOUNT ON;
IF DB_NAME() <> N'AED_ATPNEW' BEGIN RAISERROR('this undo is for AED_ATPNEW (the keys in ATP_MIG.dbo.fix20261215_rc are its keys)', 16, 1); RETURN; END
IF EXISTS (SELECT 1 FROM dbo.zSCP2_MeterEntry e JOIN ATP_MIG.dbo.fix20261215_rc r ON r.ItemMeterKey = e.ItemMeterKey)
BEGIN RAISERROR('the consolidation rentals have been billed already - undo by hand', 16, 1); RETURN; END
BEGIN TRAN;
DELETE ci FROM dbo.zSCP2_RentalConsolItem ci WHERE ci.ConsolKey IN (SELECT DISTINCT ConsolKey FROM ATP_MIG.dbo.fix20261215_rc);
DELETE FROM dbo.zSCP2_RentalConsol WHERE ConsolKey IN (SELECT DISTINCT ConsolKey FROM ATP_MIG.dbo.fix20261215_rc);
DELETE FROM dbo.zSCP2_ItemMeter WHERE ItemMeterKey IN (SELECT ItemMeterKey FROM ATP_MIG.dbo.fix20261215_rc);
UPDATE dbo.zSCP2_Contract SET Inactive = 'N', InactiveDate = NULL, InactiveReason = NULL
WHERE ContractNo IN (N'CSSI 00002135', N'CSSI 00002136') AND CreatedBy = N'MIGRATION';
UPDATE i SET Inactive = 'N' FROM dbo.zSCP2_Item i JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey
WHERE c.ContractNo IN (N'CSSI 00002135', N'CSSI 00002136') AND i.ServiceItemNo = c.ContractNo;
COMMIT;
PRINT 'undone';
