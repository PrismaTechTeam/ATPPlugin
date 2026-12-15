/* 09_serial_moved_2XP14061.sql -- run on AED_ATPNEW (or a copy) with sqlcmd -I -b, holding C:\Dev\ATPNEW_WRITE_LOCK.txt.

   15/12/2026, user ("ok follow u first", report 09 serial-duplicate check): serial 2XP14061 is on two active CSSI.
   Checked on the customer's LIVE Master (read only, 15/12 12:5x): the same machine moved.
     CSSI 00001862  UPPPJ 3000-J0068, Master expiry 31/10/2026, last reading 03/11/2026 12:30:02 BK 111,226 / colour 72,460,
                    last invoice MR2611.0102 (18/11/2026)
     CSSI 00003579  DIKABATAS 3000-D0025, from 01/12/2026, Master initial readings 0, no reading yet
   The migration's own rule for a machine that moved (02b_target.sql, stg_serial_move; done for XZS02653 = CSSI 00001836 ->
   00003659) was not applied here: the old one stops the day before the new one starts, and the new one opens at the old
   one's last billed reading (Master's initial 0 would bill all 111,226 / 72,460 copies on the first invoice).
   Fix (one transaction):
     - CSSI 00001862 machine + its own contract CSSI 00001862: expiry 28/02/2027 (the migration's "for now") -> 30/11/2026,
       and inactive from 30/11/2026 (reason: moved to CSSI 00003579), so the Inquiry shows it stopped
     - CSSI 00003579: MIGRATION opening readings BK 111,226 / CL 72,460 dated 03/11/2026 12:30:02 (like CSSI 00003659's)
     - zSCP2_ContractAudit rows, ChangeSource MIGRATION-FIX
   Backup of every row it changes: ATP_MIG.dbo.fix20261215_2xp (one row per changed value). Re-runnable ("already done").
   Undo: 09_serial_moved_2XP14061_undo.sql */
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET CONCAT_NULL_YIELDS_NULL ON; SET ARITHABORT ON;
SET NOCOUNT ON;

DECLARE @old nvarchar(50) = N'CSSI 00001862', @new nvarchar(50) = N'CSSI 00003579', @end date = '2026-11-30',
        @rdate datetime = '2026-11-03 12:30:02', @bk decimal(18, 2) = 111226, @cl decimal(18, 2) = 72460,
        @remark nvarchar(200) = N'MIGRATION opening reading, same machine as CSSI 00001862, V8 MR2611.0102',
        @src nvarchar(20) = N'MIGRATION-FIX', @by nvarchar(60) = N'MIGRATION';
DECLARE @oi bigint = (SELECT ItemKey FROM dbo.zSCP2_Item WHERE ServiceItemNo = @old);
DECLARE @oc bigint = (SELECT ContractKey FROM dbo.zSCP2_Item WHERE ItemKey = @oi);
DECLARE @ni bigint = (SELECT ItemKey FROM dbo.zSCP2_Item WHERE ServiceItemNo = @new);
DECLARE @nc bigint = (SELECT ContractKey FROM dbo.zSCP2_Item WHERE ItemKey = @ni);
DECLARE @bkm bigint = (SELECT ItemMeterKey FROM dbo.zSCP2_ItemMeter WHERE ItemKey = @ni AND MeterTypeCode = N'BK');
DECLARE @clm bigint = (SELECT ItemMeterKey FROM dbo.zSCP2_ItemMeter WHERE ItemKey = @ni AND MeterTypeCode = N'CL');

IF @oi IS NULL OR @ni IS NULL OR @bkm IS NULL OR @clm IS NULL
BEGIN RAISERROR('CSSI 00001862 / CSSI 00003579 (with BK and CL meters) not found - check by hand', 16, 1); RETURN; END
IF (SELECT COUNT(*) FROM dbo.zSCP2_Item WHERE ContractKey = @oc) <> 1
BEGIN RAISERROR('contract of CSSI 00001862 has more than this one machine - check by hand', 16, 1); RETURN; END
IF (SELECT SerialNumber FROM dbo.zSCP2_Item WHERE ItemKey = @oi) <> N'2XP14061'
   OR (SELECT SerialNumber FROM dbo.zSCP2_Item WHERE ItemKey = @ni) <> N'2XP14061'
BEGIN RAISERROR('serials are no longer both 2XP14061 - check by hand', 16, 1); RETURN; END
IF EXISTS (SELECT 1 FROM dbo.zSCP_MeterTrans WHERE ServiceItemKey = @ni AND (SalesInvoiceDocKey IS NOT NULL OR Remark NOT LIKE N'MIGRATION%'))
   OR EXISTS (SELECT 1 FROM dbo.zSCP2_MeterEntry e WHERE e.ItemMeterKey IN (@bkm, @clm))
BEGIN RAISERROR('CSSI 00003579 already has readings / billing of its own - check by hand', 16, 1); RETURN; END

DECLARE @reason nvarchar(200) = N'Machine moved to CSSI 00003579 (DIKABATAS) from 01/12/2026; last Master bill MR2611.0102';
DECLARE @done_exp bit = CASE WHEN (SELECT ServiceExpiryDate FROM dbo.zSCP2_Item WHERE ItemKey = @oi) = @end
                              AND (SELECT ServiceExpiryDate FROM dbo.zSCP2_Contract WHERE ContractKey = @oc) = @end
                              AND (SELECT Inactive FROM dbo.zSCP2_Contract WHERE ContractKey = @oc) = 'Y'
                              AND (SELECT Inactive FROM dbo.zSCP2_Item WHERE ItemKey = @oi) = 'Y' THEN 1 ELSE 0 END;
DECLARE @done_rd bit = CASE WHEN EXISTS (SELECT 1 FROM dbo.zSCP_MeterTrans WHERE ServiceItemKey = @ni AND MeterTypeCode = N'BK' AND Remark = @remark)
                             AND EXISTS (SELECT 1 FROM dbo.zSCP_MeterTrans WHERE ServiceItemKey = @ni AND MeterTypeCode = N'CL' AND Remark = @remark)
                            THEN 1 ELSE 0 END;
IF @done_exp = 1 AND @done_rd = 1 BEGIN PRINT 'already done'; RETURN; END

IF OBJECT_ID('ATP_MIG.dbo.fix20261215_2xp') IS NULL
    CREATE TABLE ATP_MIG.dbo.fix20261215_2xp (BackupAt datetime NOT NULL, Book sysname NOT NULL, TableName sysname NOT NULL,
                                              KeyValue bigint NOT NULL, ColumnName sysname NOT NULL, OldValue nvarchar(100) NULL);
DECLARE @at datetime = GETDATE();
INSERT ATP_MIG.dbo.fix20261215_2xp
SELECT @at, DB_NAME(), N'zSCP2_Item', ItemKey, N'ServiceExpiryDate', CONVERT(nvarchar(30), ServiceExpiryDate, 23) FROM dbo.zSCP2_Item WHERE ItemKey = @oi
UNION ALL SELECT @at, DB_NAME(), N'zSCP2_Contract', ContractKey, N'ServiceExpiryDate', CONVERT(nvarchar(30), ServiceExpiryDate, 23) FROM dbo.zSCP2_Contract WHERE ContractKey = @oc
UNION ALL SELECT @at, DB_NAME(), N'zSCP2_Contract', ContractKey, N'Inactive', Inactive FROM dbo.zSCP2_Contract WHERE ContractKey = @oc
UNION ALL SELECT @at, DB_NAME(), N'zSCP2_Contract', ContractKey, N'InactiveDate', CONVERT(nvarchar(30), InactiveDate, 23) FROM dbo.zSCP2_Contract WHERE ContractKey = @oc
UNION ALL SELECT @at, DB_NAME(), N'zSCP2_Contract', ContractKey, N'InactiveReason', LEFT(InactiveReason, 100) FROM dbo.zSCP2_Contract WHERE ContractKey = @oc
UNION ALL SELECT @at, DB_NAME(), N'zSCP2_Item', ItemKey, N'Inactive', Inactive FROM dbo.zSCP2_Item WHERE ItemKey = @oi
UNION ALL SELECT @at, DB_NAME(), N'zSCP2_Item', ItemKey, N'InactiveDate', CONVERT(nvarchar(30), InactiveDate, 23) FROM dbo.zSCP2_Item WHERE ItemKey = @oi
UNION ALL SELECT @at, DB_NAME(), N'zSCP2_Item', ItemKey, N'InactiveReason', LEFT(InactiveReason, 100) FROM dbo.zSCP2_Item WHERE ItemKey = @oi;

BEGIN TRAN;
DECLARE @cs uniqueidentifier = NEWID();
DECLARE @oldno nvarchar(100) = (SELECT ContractNo FROM dbo.zSCP2_Contract WHERE ContractKey = @oc);
DECLARE @newno nvarchar(100) = (SELECT ContractNo FROM dbo.zSCP2_Contract WHERE ContractKey = @nc);
IF @done_exp = 0
BEGIN
    INSERT dbo.zSCP2_ContractAudit (ContractKey, ContractNo, ItemKey, ItemMeterKey, ChangeSetId, ChangeSource, FieldName, OldValue, NewValue, ChangedBy)
    SELECT @oc, @oldno, NULL, NULL, @cs, @src, N'ServiceExpiryDate', CONVERT(nvarchar(30), ServiceExpiryDate, 23), CONVERT(nvarchar(30), @end, 23), @by
    FROM dbo.zSCP2_Contract WHERE ContractKey = @oc AND ServiceExpiryDate <> @end
    UNION ALL
    SELECT @oc, @oldno, @oi, NULL, @cs, @src, N'Item.ServiceExpiryDate',
           CONVERT(nvarchar(30), ServiceExpiryDate, 23), CONVERT(nvarchar(30), @end, 23) + N' (machine moved to CSSI 00003579 from 2026-12-01)', @by
    FROM dbo.zSCP2_Item WHERE ItemKey = @oi AND ServiceExpiryDate <> @end;
    UPDATE dbo.zSCP2_Item SET ServiceExpiryDate = @end, LastModified = GETDATE() WHERE ItemKey = @oi;
    UPDATE dbo.zSCP2_Contract SET ServiceExpiryDate = @end, Modified = GETDATE(), ModifiedBy = @by, LastModified = GETDATE() WHERE ContractKey = @oc;
    INSERT dbo.zSCP2_ContractAudit (ContractKey, ContractNo, ItemKey, ItemMeterKey, ChangeSetId, ChangeSource, FieldName, OldValue, NewValue, ChangedBy)
    SELECT @oc, @oldno, NULL, NULL, @cs, @src, N'Inactive', Inactive, N'Y (' + @reason + N')', @by
    FROM dbo.zSCP2_Contract WHERE ContractKey = @oc AND Inactive <> 'Y';
    UPDATE dbo.zSCP2_Contract SET Inactive = 'Y', InactiveDate = @end, InactiveReason = @reason, LastModified = GETDATE()
    WHERE ContractKey = @oc AND Inactive <> 'Y';
    UPDATE dbo.zSCP2_Item SET Inactive = 'Y', InactiveDate = @end, InactiveReason = @reason, LastModified = GETDATE()
    WHERE ItemKey = @oi AND Inactive <> 'Y';
END
IF @done_rd = 0
BEGIN
    INSERT dbo.zSCP_MeterTrans (ServiceItemMeterTypeKey, ServiceItemKey, MeterTypeCode, MeterTransDate, MeterTransReading, Remark, LastModified)
    SELECT @bkm, @ni, N'BK', @rdate, @bk, @remark, GETDATE()
    WHERE NOT EXISTS (SELECT 1 FROM dbo.zSCP_MeterTrans WHERE ServiceItemKey = @ni AND MeterTypeCode = N'BK' AND Remark = @remark)
    UNION ALL
    SELECT @clm, @ni, N'CL', @rdate, @cl, @remark, GETDATE()
    WHERE NOT EXISTS (SELECT 1 FROM dbo.zSCP_MeterTrans WHERE ServiceItemKey = @ni AND MeterTypeCode = N'CL' AND Remark = @remark);
    INSERT dbo.zSCP2_ContractAudit (ContractKey, ContractNo, ItemKey, ItemMeterKey, ChangeSetId, ChangeSource, FieldName, OldValue, NewValue, ChangedBy)
    VALUES (@nc, @newno, @ni, @bkm, @cs, @src, N'Opening reading BK', N'(none)', N'111226 (same machine as CSSI 00001862, V8 MR2611.0102)', @by),
           (@nc, @newno, @ni, @clm, @cs, @src, N'Opening reading CL', N'(none)', N'72460 (same machine as CSSI 00001862, V8 MR2611.0102)', @by);
END
COMMIT;
PRINT 'done, ChangeSetId ' + CAST(@cs AS nvarchar(40));
SELECT i.ServiceItemNo, c.ContractNo, CONVERT(char(10), i.ServiceExpiryDate, 120) AS item_expiry, CONVERT(char(10), c.ServiceExpiryDate, 120) AS contract_expiry,
       c.Inactive AS contract_inactive, i.Inactive AS item_inactive, CONVERT(char(10), c.InactiveDate, 120) AS inactive_date
FROM dbo.zSCP2_Item i JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey WHERE i.ItemKey IN (@oi, @ni);
SELECT t.MeterTypeCode, CONVERT(varchar(19), t.MeterTransDate, 120) AS reading_date, t.MeterTransReading, t.Remark
FROM dbo.zSCP_MeterTrans t WHERE t.ServiceItemKey = @ni;
