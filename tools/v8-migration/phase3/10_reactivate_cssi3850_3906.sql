/* 10_reactivate_cssi3850_3906.sql -- run on AED_ATPNEW (or a copy) with sqlcmd -I -b, holding C:\Dev\ATPNEW_WRITE_LOCK.txt.

   15/12/2026, user ("1 ok", report 09 group "Stopped but still billed"):
     CSSI 3850  PUSAT JAGAAN TAMAN PELANGI INDAH 3000-P0006, 1 machine (CSSI 00001472, JMC07122)
     CSSI 3906  SKY ACTIVE 3000-S0148, 14 machines (CSSI 00002281.01-.14, rental 5,975.50 a month via [CSSI 00002281.R])
   Both have Master expiry 14/11/2026. The plug-in's expiry auto-retire (ScpMigrations_Cls: a contract whose expiry month
   is over turns inactive) stopped them on 01/12/2026 ("Expired (auto)"). In Master the service items are still ACTIVE
   (serviceitem.inactive = N, expiry still 14/11/2026) and Master billed all of November after the expiry date
   (MR2611.1171 28/11 incl. rental 100; MR2611.0142 20/11 rental 5,975.50; MR2611.1731 07/12 the November copies).
   Fix = the migration's own "expiry option 4" (02b_target.sql: expired but still billed -> provisional expiry, cut-over
   month + 2, on the contract AND its machines, original date kept in the contract Note):
     - contract + machines: ServiceExpiryDate 14/11/2026 -> 28/02/2027
     - contract: Inactive Y -> N, InactiveDate / InactiveReason cleared
     - contract Note: the original expiry and why (same wording style as the migration)
     - zSCP2_ContractAudit rows, ChangeSource MIGRATION-FIX
   If the customer did NOT renew, stop the contract again in the plug-in (or let 28/02/2027 retire it).
   Backup of every value it changes: ATP_MIG.dbo.fix20261215_react (one row per value). Re-runnable ("already done").
   Undo: 10_reactivate_cssi3850_3906_undo.sql */
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET CONCAT_NULL_YIELDS_NULL ON; SET ARITHABORT ON;
SET NOCOUNT ON;

DECLARE @orig date = '2026-11-14', @exp date = '2027-02-28', @src nvarchar(20) = N'MIGRATION-FIX', @by nvarchar(60) = N'MIGRATION';
DECLARE @note nvarchar(400) = N'MIGRATION-FIX 15/12/2026: original expiry 2026-11-14 had passed (plug-in auto-stopped it 01/12/2026) but the Master service items are still active and Master billed November; provisional expiry set, to be renewed.';
DECLARE @c TABLE (ContractKey bigint PRIMARY KEY, ContractNo nvarchar(100));
INSERT @c SELECT ContractKey, ContractNo FROM dbo.zSCP2_Contract WHERE ContractNo IN (N'CSSI 3850', N'CSSI 3906');
IF (SELECT COUNT(*) FROM @c) <> 2 BEGIN RAISERROR('CSSI 3850 / CSSI 3906 not both found - check by hand', 16, 1); RETURN; END

IF NOT EXISTS (SELECT 1 FROM dbo.zSCP2_Contract x JOIN @c c ON c.ContractKey = x.ContractKey WHERE x.Inactive <> 'N' OR x.ServiceExpiryDate <> @exp)
   AND NOT EXISTS (SELECT 1 FROM dbo.zSCP2_Item i JOIN @c c ON c.ContractKey = i.ContractKey WHERE i.ServiceExpiryDate <> @exp)
BEGIN PRINT 'already done: CSSI 3850 and CSSI 3906 active to 2027-02-28'; RETURN; END

IF EXISTS (SELECT 1 FROM dbo.zSCP2_Contract x JOIN @c c ON c.ContractKey = x.ContractKey
           WHERE x.ServiceExpiryDate <> @orig OR x.Inactive <> 'Y' OR ISNULL(x.InactiveReason, N'') <> N'Expired (auto)')
   OR EXISTS (SELECT 1 FROM dbo.zSCP2_Item i JOIN @c c ON c.ContractKey = i.ContractKey WHERE i.ServiceExpiryDate <> @orig OR i.Inactive <> 'N')
BEGIN RAISERROR('CSSI 3850 / CSSI 3906 are no longer the auto-expired contracts of 01/12/2026 - check by hand', 16, 1); RETURN; END

IF OBJECT_ID('ATP_MIG.dbo.fix20261215_react') IS NULL
    CREATE TABLE ATP_MIG.dbo.fix20261215_react (BackupAt datetime NOT NULL, Book sysname NOT NULL, TableName sysname NOT NULL,
                                                KeyValue bigint NOT NULL, ColumnName sysname NOT NULL, OldValue nvarchar(max) NULL);
DECLARE @at datetime = GETDATE();
INSERT ATP_MIG.dbo.fix20261215_react
SELECT @at, DB_NAME(), N'zSCP2_Contract', x.ContractKey, v.col, v.val
FROM dbo.zSCP2_Contract x JOIN @c c ON c.ContractKey = x.ContractKey
CROSS APPLY (VALUES (N'ServiceExpiryDate', CONVERT(nvarchar(30), x.ServiceExpiryDate, 23)), (N'Inactive', CAST(x.Inactive AS nvarchar(5))),
                    (N'InactiveDate', CONVERT(nvarchar(30), x.InactiveDate, 23)), (N'InactiveReason', CAST(x.InactiveReason AS nvarchar(max))),
                    (N'Note', CAST(x.Note AS nvarchar(max)))) v(col, val)
UNION ALL
SELECT @at, DB_NAME(), N'zSCP2_Item', i.ItemKey, N'ServiceExpiryDate', CONVERT(nvarchar(30), i.ServiceExpiryDate, 23)
FROM dbo.zSCP2_Item i JOIN @c c ON c.ContractKey = i.ContractKey;

BEGIN TRAN;
DECLARE @cs uniqueidentifier = NEWID();
INSERT dbo.zSCP2_ContractAudit (ContractKey, ContractNo, ItemKey, ItemMeterKey, ChangeSetId, ChangeSource, FieldName, OldValue, NewValue, ChangedBy)
SELECT c.ContractKey, c.ContractNo, NULL, NULL, @cs, @src, N'ServiceExpiryDate', CONVERT(nvarchar(30), @orig, 23),
       CONVERT(nvarchar(30), @exp, 23) + N' (provisional: Master still active and billed November)', @by FROM @c c
UNION ALL
SELECT c.ContractKey, c.ContractNo, NULL, NULL, @cs, @src, N'Inactive', N'Y (Expired (auto) 2026-11-14)', N'N (user 15/12/2026, report 09)', @by FROM @c c
UNION ALL
SELECT c.ContractKey, c.ContractNo, i.ItemKey, NULL, @cs, @src, N'Item.ServiceExpiryDate', CONVERT(nvarchar(30), @orig, 23), CONVERT(nvarchar(30), @exp, 23), @by
FROM @c c JOIN dbo.zSCP2_Item i ON i.ContractKey = c.ContractKey;

UPDATE x SET ServiceExpiryDate = @exp, Inactive = 'N', InactiveDate = NULL, InactiveReason = NULL,
             Note = CASE WHEN NULLIF(CAST(x.Note AS nvarchar(max)), N'') IS NULL THEN @note ELSE CAST(x.Note AS nvarchar(max)) + CHAR(13) + CHAR(10) + @note END,
             Modified = GETDATE(), ModifiedBy = @by, LastModified = GETDATE()
FROM dbo.zSCP2_Contract x JOIN @c c ON c.ContractKey = x.ContractKey;
UPDATE i SET ServiceExpiryDate = @exp, LastModified = GETDATE()
FROM dbo.zSCP2_Item i JOIN @c c ON c.ContractKey = i.ContractKey;
COMMIT;

PRINT 'done, ChangeSetId ' + CAST(@cs AS nvarchar(40));
SELECT x.ContractNo, x.Inactive, CONVERT(char(10), x.ServiceExpiryDate, 120) AS contract_expiry,
       (SELECT COUNT(*) FROM dbo.zSCP2_Item i WHERE i.ContractKey = x.ContractKey) AS machines,
       (SELECT COUNT(*) FROM dbo.zSCP2_Item i WHERE i.ContractKey = x.ContractKey AND i.ServiceExpiryDate = @exp AND i.Inactive = 'N') AS machines_active_to_exp
FROM dbo.zSCP2_Contract x JOIN @c c ON c.ContractKey = x.ContractKey;
