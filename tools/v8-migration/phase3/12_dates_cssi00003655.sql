/* 12_dates_cssi00003655.sql -- run on AED_ATPNEW (or a copy) with sqlcmd -I -b, holding C:\Dev\ATPNEW_WRITE_LOCK.txt.

   15/12/2026, user ("两个都做", report 09 group "Expiry date differs from Master"): CSSI 00003655 (V.S. INDUSTRY 3000-VS002,
   22U02092, PLANT 18 3DX). Master created it 26/11/2026 with the dates of the machine it replaced (CSSI 00000946,
   23/06/2022 - 22/06/2027) - the migration took those - and on 07/12/2026 changed it to the new agreement RAYK/2026/001:
   start 01/09/2026, expiry 31/08/2031. Machine and its own contract follow Master. No billing yet (Master has no reading).
   The other two contracts of that report group (CSSI 3713, CSSI 3748) are NOT changed: their plug-in dates are the
   migration's SERIAL_MOVED ends (the machines moved to CSSI 00003656.xxx / 00003659), Master's old dates are stale.
   Backup: ATP_MIG.dbo.fix20261215_dates (one row per value). Re-runnable ("already done"). Undo: ..._undo.sql */
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET CONCAT_NULL_YIELDS_NULL ON; SET ARITHABORT ON;
SET NOCOUNT ON;
DECLARE @no nvarchar(50) = N'CSSI 00003655', @st date = '2026-09-01', @ex date = '2031-08-31',
        @src nvarchar(20) = N'MIGRATION-FIX', @by nvarchar(60) = N'MIGRATION';
DECLARE @ik bigint = (SELECT ItemKey FROM dbo.zSCP2_Item WHERE ServiceItemNo = @no);
DECLARE @ck bigint = (SELECT ContractKey FROM dbo.zSCP2_Item WHERE ItemKey = @ik);
IF @ik IS NULL BEGIN RAISERROR('CSSI 00003655 not found - check by hand', 16, 1); RETURN; END
IF (SELECT COUNT(*) FROM dbo.zSCP2_Item WHERE ContractKey = @ck) <> 1
   OR (SELECT SerialNumber FROM dbo.zSCP2_Item WHERE ItemKey = @ik) <> N'22U02092'
BEGIN RAISERROR('CSSI 00003655 is no longer the one-machine contract with serial 22U02092 - check by hand', 16, 1); RETURN; END
IF (SELECT ServiceStartDate FROM dbo.zSCP2_Item WHERE ItemKey = @ik) = @st AND (SELECT ServiceExpiryDate FROM dbo.zSCP2_Item WHERE ItemKey = @ik) = @ex
   AND (SELECT ServiceStartDate FROM dbo.zSCP2_Contract WHERE ContractKey = @ck) = @st AND (SELECT ServiceExpiryDate FROM dbo.zSCP2_Contract WHERE ContractKey = @ck) = @ex
BEGIN PRINT 'already done: CSSI 00003655 2026-09-01 - 2031-08-31'; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.zSCP_MeterTrans WHERE ServiceItemKey = @ik AND SalesInvoiceDocKey IS NOT NULL)
BEGIN RAISERROR('CSSI 00003655 has been billed in the plug-in - check by hand', 16, 1); RETURN; END

IF OBJECT_ID('ATP_MIG.dbo.fix20261215_dates') IS NULL
    CREATE TABLE ATP_MIG.dbo.fix20261215_dates (BackupAt datetime NOT NULL, Book sysname NOT NULL, TableName sysname NOT NULL,
                                                KeyValue bigint NOT NULL, ColumnName sysname NOT NULL, OldValue nvarchar(100) NULL);
DECLARE @at datetime = GETDATE();
INSERT ATP_MIG.dbo.fix20261215_dates
SELECT @at, DB_NAME(), N'zSCP2_Item', ItemKey, N'ServiceStartDate', CONVERT(nvarchar(30), ServiceStartDate, 23) FROM dbo.zSCP2_Item WHERE ItemKey = @ik
UNION ALL SELECT @at, DB_NAME(), N'zSCP2_Item', ItemKey, N'ServiceExpiryDate', CONVERT(nvarchar(30), ServiceExpiryDate, 23) FROM dbo.zSCP2_Item WHERE ItemKey = @ik
UNION ALL SELECT @at, DB_NAME(), N'zSCP2_Contract', ContractKey, N'ServiceStartDate', CONVERT(nvarchar(30), ServiceStartDate, 23) FROM dbo.zSCP2_Contract WHERE ContractKey = @ck
UNION ALL SELECT @at, DB_NAME(), N'zSCP2_Contract', ContractKey, N'ServiceExpiryDate', CONVERT(nvarchar(30), ServiceExpiryDate, 23) FROM dbo.zSCP2_Contract WHERE ContractKey = @ck;

BEGIN TRAN;
DECLARE @cs uniqueidentifier = NEWID();
INSERT dbo.zSCP2_ContractAudit (ContractKey, ContractNo, ItemKey, ItemMeterKey, ChangeSetId, ChangeSource, FieldName, OldValue, NewValue, ChangedBy)
SELECT @ck, c.ContractNo, NULL, NULL, @cs, @src, N'ServiceStartDate', CONVERT(nvarchar(30), c.ServiceStartDate, 23), CONVERT(nvarchar(30), @st, 23) + N' (Master RAYK/2026/001)', @by
FROM dbo.zSCP2_Contract c WHERE c.ContractKey = @ck
UNION ALL SELECT @ck, c.ContractNo, NULL, NULL, @cs, @src, N'ServiceExpiryDate', CONVERT(nvarchar(30), c.ServiceExpiryDate, 23), CONVERT(nvarchar(30), @ex, 23) + N' (Master RAYK/2026/001)', @by
FROM dbo.zSCP2_Contract c WHERE c.ContractKey = @ck
UNION ALL SELECT @ck, c.ContractNo, @ik, NULL, @cs, @src, N'Item.ServiceStartDate', CONVERT(nvarchar(30), i.ServiceStartDate, 23), CONVERT(nvarchar(30), @st, 23), @by
FROM dbo.zSCP2_Item i JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey WHERE i.ItemKey = @ik
UNION ALL SELECT @ck, c.ContractNo, @ik, NULL, @cs, @src, N'Item.ServiceExpiryDate', CONVERT(nvarchar(30), i.ServiceExpiryDate, 23), CONVERT(nvarchar(30), @ex, 23), @by
FROM dbo.zSCP2_Item i JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey WHERE i.ItemKey = @ik;
UPDATE dbo.zSCP2_Item SET ServiceStartDate = @st, ServiceExpiryDate = @ex, LastModified = GETDATE() WHERE ItemKey = @ik;
UPDATE dbo.zSCP2_Contract SET ServiceStartDate = @st, ServiceExpiryDate = @ex, Modified = GETDATE(), ModifiedBy = @by, LastModified = GETDATE()
WHERE ContractKey = @ck;
COMMIT;
PRINT 'done, ChangeSetId ' + CAST(@cs AS nvarchar(40));
SELECT c.ContractNo, CONVERT(char(10), c.ServiceStartDate, 120) AS c_start, CONVERT(char(10), c.ServiceExpiryDate, 120) AS c_exp,
       CONVERT(char(10), i.ServiceStartDate, 120) AS i_start, CONVERT(char(10), i.ServiceExpiryDate, 120) AS i_exp
FROM dbo.zSCP2_Item i JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey WHERE i.ItemKey = @ik;
