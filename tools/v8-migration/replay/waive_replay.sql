/* Replay only -- NOT a migration step. After go-live admins enter waives themselves (Maintain Service Item >
   Meters > Readings & Waives..., access right WAIVE METER USAGE).

   The waives Master Accounting made by hand in October, entered on a replay copy the way the plug-in keeps them
   (zSCP2_MeterWaive, the row ScpMeterWaive.Add writes: Source METER, CreatedBy = the user), so the October
   replay bills what the plug-in would have billed:

   * CSSI 3856, machine CSSI 00001833, CL: the customer locked colour on this machine, so the colour the
     technician prints when testing is not billed. Master Accounting: MR2610.0303 "Waive Meter Usage : 32 / 0"
     (September was waived too). 32 copies, dated 15/10/2026 -- between the September reading (19/09) and
     October's (20/10); the replay's October reading is dated 25/10.

   Run on a replay copy that has the 1.5.0.17 schema (after the phase 3 step 04_after_1_5_0_17.sql):
     sqlcmd -S localhost -U sa -P ... -d AED_ATPNEW_REPLAY17 -v BOOK=AED_ATPNEW_REPLAY17 -b -i replay\waive_replay.sql
   Running it twice adds nothing the second time.
*/
:on error exit
SET XACT_ABORT ON;
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET ARITHABORT ON; SET CONCAT_NULL_YIELDS_NULL ON;   -- sqlcmd defaults QUOTED_IDENTIFIER OFF; the meter tables have indexes that need these
IF DB_NAME() <> N'$(BOOK)' OR DB_NAME() NOT LIKE N'AED[_]ATPNEW[_]REPLAY%'
    THROW 50000, 'Replay copies only (AED_ATPNEW_REPLAY*), and -v BOOK= must name the database you connect to', 1;
IF OBJECT_ID('dbo.zSCP2_MeterWaive', 'U') IS NULL
    THROW 50001, 'zSCP2_MeterWaive is missing: apply the 1.5.0.17 schema to the copy first', 1;

DECLARE @w TABLE (machine nvarchar(40), meter_type nvarchar(20), waive_date date, qty decimal(20,2), reason nvarchar(200),
                  ItemMeterKey bigint NULL, n int NULL);
INSERT @w (machine, meter_type, waive_date, qty, reason) VALUES
    (N'CSSI 00001833', N'CL', '2026-10-15', 32, N'Colour locked by customer - technician test prints');

UPDATE w SET ItemMeterKey = x.k, n = x.n
FROM @w w
CROSS APPLY (SELECT MAX(m.ItemMeterKey) AS k, COUNT(*) AS n
             FROM dbo.zSCP2_ItemMeter m
             JOIN dbo.zSCP2_Item i ON i.ItemKey = m.ItemKey
             JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey
             WHERE c.CreatedBy = N'MIGRATION' AND i.ServiceItemNo = w.machine AND m.MeterTypeCode = w.meter_type) x;
IF EXISTS (SELECT 1 FROM @w WHERE ISNULL(n, 0) <> 1)
    THROW 50002, 'a waive''s machine / meter type does not name exactly one migrated meter', 1;

BEGIN TRAN;
INSERT dbo.zSCP2_MeterWaive (ItemMeterKey, WaiveDate, Qty, Reason, Source, CreatedBy)
SELECT w.ItemMeterKey, w.waive_date, w.qty, w.reason, N'METER', N'ADMIN'
FROM @w w
WHERE NOT EXISTS (SELECT 1 FROM dbo.zSCP2_MeterWaive x
                  WHERE x.ItemMeterKey = w.ItemMeterKey AND x.WaiveDate = w.waive_date AND x.Qty = w.qty
                    AND x.Reason = w.reason AND x.Cancelled = 'N');
PRINT CONCAT('waive entries added: ', @@ROWCOUNT);
COMMIT;

SELECT c.ContractNo, i.ServiceItemNo, m.MeterTypeCode, v.WaiveKey, v.ItemMeterKey, v.WaiveDate, v.Qty, v.Reason, v.Source,
       v.CreatedBy, v.Cancelled, ISNULL(v.InvoicedDocNo, '') AS InvoicedDocNo
FROM dbo.zSCP2_MeterWaive v
JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = v.ItemMeterKey
JOIN dbo.zSCP2_Item i ON i.ItemKey = m.ItemKey
JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey
ORDER BY v.WaiveKey;
