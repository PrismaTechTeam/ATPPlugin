/* 14_alor_gajah_rental.sql -- run on AED_ATPNEW (or a copy) with sqlcmd -I -b, holding C:\Dev\ATPNEW_WRITE_LOCK.txt.
   Needs the Rental Consolidation tables (step 8 build).

   15/12/2026, user ("then please solve too", after the PPD sheet \\192.168.1.191\Shared\Pejabatan Pendidikan Daerah (PPD).xlsx,
   sheet PPD ALOR GAJAH: "CSSI 00002504.R ... 12693.9 MR2611.0119.R - PLS FOLLOW MR2611.0119.R METHOD BY ITEM").
   SKY ACTIVE (PPD ALOR GAJAH) 3000-S0154, plug-in contract CSSI 3909 = CSSI 00002504.01-.31. Master Accounting has ONE
   rental meter (CSSI 00002504.R, RA-36MTH_EB2B 12,693.90) but its invoice prints one line per machine:
   MR2611.0119.R / MR2612.0060 "MONTHLY RENTAL (15/36) - PPD ALOR GAJAH BILIK UTILITI" 609.90 + 30 x "... - SK ..." 402.80,
   SV-EB2B6, Ref RENTAL, its own invoice (copies are billed apart). The migration put the 12,693.90 on CSSI 00002504.01 as
   one meter (one line). This step, like step 05 (PPD MERSING):
     1. the existing RA_36 meter of .01 becomes 609.90; .02-.31 each get an RA_36 meter of 402.80 with the same terms
        (start 01/10/2025, 36 months, accrual - Dec 2026 = 15/36 as MR2612.0060)
     2. a consolidation "CSSI 00002504.R" PPD ALOR GAJAH (3000-S0154, Ref RENTAL, billing day 1 = the contract's,
        one line per machine) with the 31 machines in Master's order and Master's own line text ("- SK DEMANF TAHA"
        as printed)
     3. zSCP2_ContractAudit rows on CSSI 3909, ChangeSource MIGRATION-FIX
   Guards: contract CSSI 3909 has exactly the 31 machines, only .01 carries a rental meter (12,693.90, nothing refers to
   it), the Tax Exemption gives SV-EB2B6 for 3000-S0154 / RA_36, the consolidation code is free.
   Backup: ATP_MIG.dbo.fix20261215_ag (the .01 meter row before). Re-runnable ("already done"). Undo: ..._undo.sql */
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET CONCAT_NULL_YIELDS_NULL ON; SET ARITHABORT ON;
SET NOCOUNT ON;
IF OBJECT_ID('dbo.zSCP2_RentalConsol', 'U') IS NULL BEGIN RAISERROR('no Rental Consolidation tables in this book', 16, 1); RETURN; END
DECLARE @code nvarchar(30) = N'CSSI 00002504.R', @debtor nvarchar(12) = N'3000-S0154', @total decimal(18, 2) = 12693.90,
        @src nvarchar(20) = N'MIGRATION-FIX', @by nvarchar(60) = N'MIGRATION';
DECLARE @v TABLE (ServiceItemNo nvarchar(50) PRIMARY KEY, Pos int, LineText nvarchar(60), Rate decimal(18, 6), ItemKey bigint NULL);
INSERT @v (ServiceItemNo, Pos, LineText, Rate) VALUES
    (N'CSSI 00002504.01', 1, N'- PPD ALOR GAJAH BILIK UTILITI', 609.90),
    (N'CSSI 00002504.02', 2, N'- PPD ALOR GAJAH BPK', 402.80),
    (N'CSSI 00002504.03', 3, N'- PPD ALOR GAJAH KAUNTER UTAMA', 402.80),
    (N'CSSI 00002504.04', 4, N'- PPD ALOR GAJAH RUANG KERJA USTP', 402.80),
    (N'CSSI 00002504.05', 5, N'- SJK(T) PULAU SEBANG', 402.80),
    (N'CSSI 00002504.06', 6, N'- SK PULAU SEBANG', 402.80),
    (N'CSSI 00002504.07', 7, N'- SK PADANG SEBANG', 402.80),
    (N'CSSI 00002504.08', 8, N'- SK HUTAN PERCHA', 402.80),
    (N'CSSI 00002504.09', 9, N'- SK KEMUNING', 402.80),
    (N'CSSI 00002504.10', 10, N'- SK GANGSA', 402.80),
    (N'CSSI 00002504.11', 11, N'- SJK(C) SIN WAH', 402.80),
    (N'CSSI 00002504.12', 12, N'- SK BELIMBING DALAM', 402.80),
    (N'CSSI 00002504.13', 13, N'- SK PARIT MELANA', 402.80),
    (N'CSSI 00002504.14', 14, N'- SK RUMBIA', 402.80),
    (N'CSSI 00002504.15', 15, N'- SK LENDU', 402.80),
    (N'CSSI 00002504.16', 16, N'- SK DATO NANING', 402.80),
    (N'CSSI 00002504.17', 17, N'- SK ALOR GAJAH 1', 402.80),
    (N'CSSI 00002504.18', 18, N'- SK LESONG BATU', 402.80),
    (N'CSSI 00002504.19', 19, N'- SK DEMANF TAHA', 402.80),
    (N'CSSI 00002504.20', 20, N'- SK RAMUAN CHINA BESAR', 402.80),
    (N'CSSI 00002504.21', 21, N'- SK AYER LIMAU', 402.80),
    (N'CSSI 00002504.22', 22, N'- SK DATUK TAMBICHIK KARIM', 402.80),
    (N'CSSI 00002504.23', 23, N'- SK SRI LAKSAMANA', 402.80),
    (N'CSSI 00002504.24', 24, N'- SK PENGKALAN BALAK', 402.80),
    (N'CSSI 00002504.25', 25, N'- SK LUBOK REDAN', 402.80),
    (N'CSSI 00002504.26', 26, N'- SK TELOK BEREMBANG', 402.80),
    (N'CSSI 00002504.27', 27, N'- SK BERISU', 402.80),
    (N'CSSI 00002504.28', 28, N'- SK OTHMAN SYAWAL', 402.80),
    (N'CSSI 00002504.29', 29, N'- SK SIMPANG EMPAT', 402.80),
    (N'CSSI 00002504.30', 30, N'- SK CHERANA PUTEH', 402.80),
    (N'CSSI 00002504.31', 31, N'- SJK(T) ALOR GAJAH', 402.80);
DECLARE @ck bigint = (SELECT ContractKey FROM dbo.zSCP2_Contract WHERE ContractNo = N'CSSI 3909' AND DebtorCode = @debtor);
UPDATE v SET ItemKey = i.ItemKey FROM @v v JOIN dbo.zSCP2_Item i ON i.ServiceItemNo = v.ServiceItemNo AND i.ContractKey = @ck;
DECLARE @k01 bigint = (SELECT ItemKey FROM @v WHERE Pos = 1);
IF @ck IS NULL OR EXISTS (SELECT 1 FROM @v WHERE ItemKey IS NULL) OR (SELECT COUNT(*) FROM dbo.zSCP2_Item WHERE ContractKey = @ck) <> 31
BEGIN RAISERROR('contract CSSI 3909 (3000-S0154) does not hold exactly CSSI 00002504.01-.31 - check by hand', 16, 1); RETURN; END
IF (SELECT SUM(Rate) FROM @v) <> @total BEGIN RAISERROR('line rates do not add up to 12,693.90', 16, 1); RETURN; END

-- already done?
IF EXISTS (SELECT 1 FROM dbo.zSCP2_RentalConsol WHERE ConsolCode = @code)
   AND (SELECT COUNT(*) FROM dbo.zSCP2_RentalConsolItem ci JOIN dbo.zSCP2_RentalConsol c ON c.ConsolKey = ci.ConsolKey
        JOIN @v v ON v.ItemKey = ci.ItemKey AND v.Pos = ci.Pos AND v.LineText = ci.LineText WHERE c.ConsolCode = @code) = 31
   AND (SELECT COUNT(*) FROM dbo.zSCP2_ItemMeter m JOIN @v v ON v.ItemKey = m.ItemKey AND m.ChargesRate = v.Rate
        WHERE m.MeterRole = N'RENTAL' AND m.MeterTypeCode = N'RA_36') = 31
BEGIN PRINT 'already done: CSSI 00002504.R PPD ALOR GAJAH, 31 machines'; RETURN; END

DECLARE @mk bigint = (SELECT ItemMeterKey FROM dbo.zSCP2_ItemMeter WHERE ItemKey = @k01 AND MeterRole = N'RENTAL');
IF @mk IS NULL OR (SELECT ChargesRate FROM dbo.zSCP2_ItemMeter WHERE ItemMeterKey = @mk) <> @total
   OR (SELECT COUNT(*) FROM dbo.zSCP2_ItemMeter m JOIN @v v ON v.ItemKey = m.ItemKey WHERE m.MeterRole = N'RENTAL') <> 1
BEGIN RAISERROR('CSSI 00002504.01 is no longer the one rental meter of 12,693.90 - check by hand', 16, 1); RETURN; END
IF EXISTS (SELECT 1 FROM dbo.zSCP_MeterTrans WHERE ServiceItemMeterTypeKey = @mk) OR EXISTS (SELECT 1 FROM dbo.zSCP2_MeterEntry WHERE ItemMeterKey = @mk)
   OR EXISTS (SELECT 1 FROM dbo.zSCP2_MeterReadingLog WHERE ItemMeterKey = @mk) OR EXISTS (SELECT 1 FROM dbo.zSCP2_MeterWaive WHERE ItemMeterKey = @mk)
   OR EXISTS (SELECT 1 FROM dbo.zSCP2_ItemMeterPrice WHERE ItemMeterKey = @mk) OR EXISTS (SELECT 1 FROM dbo.zSCP2_ContractRenewal WHERE ItemMeterKey = @mk)
BEGIN RAISERROR('the 12,693.90 rental meter has been billed / used in the plug-in - check by hand', 16, 1); RETURN; END
IF EXISTS (SELECT 1 FROM dbo.zSCP2_RentalConsol WHERE ConsolCode = @code)
   OR EXISTS (SELECT 1 FROM dbo.zSCP2_RentalConsolItem ci JOIN @v v ON v.ItemKey = ci.ItemKey)
BEGIN RAISERROR('a consolidation CSSI 00002504.R exists, or a machine is already consolidated - check by hand', 16, 1); RETURN; END
IF ISNULL((SELECT TOP 1 TaxCode FROM dbo.TaxExemption WHERE AccNo = @debtor AND ItemCode = N'RA_36'), N'') <> N'SV-EB2B6'
BEGIN RAISERROR('Tax Exemption 3000-S0154 / RA_36 is not SV-EB2B6 (Master invoices use SV-EB2B6) - check by hand', 16, 1); RETURN; END

IF OBJECT_ID('ATP_MIG.dbo.fix20261215_ag') IS NULL
    SELECT * INTO ATP_MIG.dbo.fix20261215_ag FROM (
        SELECT CAST(NULL AS datetime) AS BackupAt, CAST(NULL AS sysname) AS Book, m.* FROM dbo.zSCP2_ItemMeter m WHERE 1 = 0
        UNION ALL SELECT NULL, NULL, m.* FROM dbo.zSCP2_ItemMeter m WHERE 1 = 0) q;
INSERT ATP_MIG.dbo.fix20261215_ag SELECT GETDATE(), DB_NAME(), m.* FROM dbo.zSCP2_ItemMeter m WHERE m.ItemMeterKey = @mk;

BEGIN TRAN;
DECLARE @cs uniqueidentifier = NEWID();
UPDATE dbo.zSCP2_ItemMeter SET ChargesRate = (SELECT Rate FROM @v WHERE Pos = 1), LastModified = GETDATE() WHERE ItemMeterKey = @mk;
INSERT dbo.zSCP2_ItemMeter (ItemKey, MeterTypeCode, MeterRole, MinimumCharges, ChargesRate, MeterMultiPriceCode, RebateQtyInPercent, FOCQty,
       InitialReading, LastModified, MachineSerialNo, Description, RentalStartDate, RentalMonths, RentalBasis, WaiveFirstNMonths,
       WaiveTargetAmount, WaivePartialPct, WaiveScope, WaivePartialThreshold, WaivePartialAmount, CommitScope, TierMode)
SELECT v.ItemKey, m.MeterTypeCode, m.MeterRole, m.MinimumCharges, v.Rate, m.MeterMultiPriceCode, m.RebateQtyInPercent, m.FOCQty,
       m.InitialReading, GETDATE(), m.MachineSerialNo, m.Description, m.RentalStartDate, m.RentalMonths, m.RentalBasis, m.WaiveFirstNMonths,
       m.WaiveTargetAmount, m.WaivePartialPct, m.WaiveScope, m.WaivePartialThreshold, m.WaivePartialAmount, m.CommitScope, m.TierMode
FROM @v v CROSS JOIN dbo.zSCP2_ItemMeter m WHERE m.ItemMeterKey = @mk AND v.Pos > 1;
INSERT dbo.zSCP2_RentalConsol (ConsolCode, ConsolName, DebtorCode, RefNo, BillingDay, LineMode, Active, Note, CreatedBy, CreatedAt)
VALUES (@code, N'PPD ALOR GAJAH', @debtor, N'RENTAL', 1, 'M', 'Y',
        N'Master Accounting CSSI 00002504.R (one rental meter 12,693.90, printed one line per machine: MR2611.0119.R / MR2612.0060; customer sheet "PLS FOLLOW MR2611.0119.R METHOD BY ITEM"). 15/12/2026 phase3 step 14.',
        @by, GETDATE());
DECLARE @rk bigint = SCOPE_IDENTITY();
INSERT dbo.zSCP2_RentalConsolItem (ConsolKey, ItemKey, Pos, LineText) SELECT @rk, ItemKey, Pos, LineText FROM @v;
INSERT dbo.zSCP2_ContractAudit (ContractKey, ContractNo, ItemKey, ItemMeterKey, ChangeSetId, ChangeSource, FieldName, OldValue, NewValue, ChangedBy)
VALUES (@ck, N'CSSI 3909', @k01, NULL, @cs, @src, N'Rental split per machine', N'RA_36 12,693.90 on CSSI 00002504.01',
        N'RA_36 per machine: .01 609.90, .02-.31 402.80 (Master MR2612.0060); consolidation CSSI 00002504.R PPD ALOR GAJAH', @by);
COMMIT;
PRINT 'done, ChangeSetId ' + CAST(@cs AS nvarchar(40));
SELECT c.ConsolCode, c.ConsolName, c.LineMode, c.BillingDay, COUNT(*) AS machines, SUM(m.ChargesRate) AS rental_a_month
FROM dbo.zSCP2_RentalConsol c JOIN dbo.zSCP2_RentalConsolItem ci ON ci.ConsolKey = c.ConsolKey
JOIN dbo.zSCP2_ItemMeter m ON m.ItemKey = ci.ItemKey AND m.MeterRole = N'RENTAL' WHERE c.ConsolCode = @code
GROUP BY c.ConsolCode, c.ConsolName, c.LineMode, c.BillingDay;
