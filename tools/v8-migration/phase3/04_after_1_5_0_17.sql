/* Phase 3, step 7: ONLY after plug-in 1.5.0.17 is installed in the book, so that its migrations have added
   zSCP_MeterType.UsageDivisor / UsageDivisorRounding. Run it again after every 03b reload: 03b re-creates
   the migrated meters on the meter types staging gives them (MR_PLO).

   Why: machine CSSI 00001554 (BLESSPLUS, Canon TM-5300 plotter, contract CSSI 3752) is billed per A1 sheet
   while its meter counts A4. Master Accounting staff divided the reading by 8 by hand every month:
   MR2610.1577 "678 (5423/8)", 100 free, 578 x 3.00 = 1,734.00. The customer agreed on 26/11 that the system
   should do it. 1.5.0.17 divides a meter type's usage by its UsageDivisor (rounding R half up / U up / D down)
   before FOC, ladder, rebate and minimum.

   What it does:
     1. adds meter type MR_PLO_A1 as a copy of MR_PLO (same item: StockCode MR_PLO, ACItemCode as MR_PLO's,
        so the invoice item stays MR_PLO), with UsageDivisor 8 and rounding R;
     2. moves that one machine's plotter meter from MR_PLO to MR_PLO_A1 (and the migration's own opening
        reading row of it). The meter keeps its own price: ladder COPY+PRINT FOC100 = 100 free, then 3.00.
   The other plotter meters stay on MR_PLO.

   Run (sqlcmd; BOOK must be the database you connect to):
     sqlcmd -S localhost -U sa -P ... -d AED_ATPNEW -v BOOK=AED_ATPNEW -b -i phase3\04_after_1_5_0_17.sql
   Refuses unless DB_NAME() = BOOK, BOOK is AED_ATPNEW or a copy of it (AED_ATPNEW_*), and the 1.5.0.17
   columns exist. One transaction; running it twice changes nothing the second time.
   26/11: run on the copy AED_ATPNEW_REPLAY17 only -- NOT on AED_ATPNEW (1.5.0.17 is not installed there).
*/
:on error exit
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET ARITHABORT ON; SET CONCAT_NULL_YIELDS_NULL ON;   -- sqlcmd defaults QUOTED_IDENTIFIER OFF; the meter tables have indexes that need these
IF DB_NAME() <> N'$(BOOK)'
    THROW 50000, 'Wrong book: connect (-d) to the book you name in -v BOOK=...', 1;
IF N'$(BOOK)' <> N'AED_ATPNEW' AND N'$(BOOK)' NOT LIKE N'AED[_]ATPNEW[_]%'
    THROW 50001, 'BOOK must be AED_ATPNEW or a copy of it (AED_ATPNEW_...)', 1;
IF COL_LENGTH('dbo.zSCP_MeterType', 'UsageDivisor') IS NULL OR COL_LENGTH('dbo.zSCP_MeterType', 'UsageDivisorRounding') IS NULL
    THROW 50002, 'zSCP_MeterType has no UsageDivisor columns: install plug-in 1.5.0.17 (its migrations) first', 1;
GO
-- Every batch checks the book again (a client that ignores ":on error exit" goes on to the next batch).
SET XACT_ABORT ON;
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET ARITHABORT ON; SET CONCAT_NULL_YIELDS_NULL ON;   -- sqlcmd defaults QUOTED_IDENTIFIER OFF; the meter tables have indexes that need these
IF DB_NAME() <> N'$(BOOK)' OR (N'$(BOOK)' <> N'AED_ATPNEW' AND N'$(BOOK)' NOT LIKE N'AED[_]ATPNEW[_]%')
    THROW 50000, 'Wrong book', 1;
IF COL_LENGTH('dbo.zSCP_MeterType', 'UsageDivisor') IS NULL
    THROW 50002, 'install plug-in 1.5.0.17 first', 1;

DECLARE @type nvarchar(20) = N'MR_PLO_A1', @from nvarchar(20) = N'MR_PLO', @machine nvarchar(40) = N'CSSI 00001554',
        @div decimal(18,4) = 8, @rnd char(1) = 'R';
DECLARE @mk bigint, @n int;

BEGIN TRAN;

/* 1. the meter type */
IF NOT EXISTS (SELECT 1 FROM dbo.zSCP_MeterType WHERE MeterTypeCode = @from)
    THROW 50003, 'meter type MR_PLO is missing: run the phase 3 load (03b) first', 1;
IF NOT EXISTS (SELECT 1 FROM dbo.zSCP_MeterType WHERE MeterTypeCode = @type)
    INSERT dbo.zSCP_MeterType ([MeterTypeCode], [Description], [StockCode], [MinimumCharges], [ChargesRate], [MeterMultiPriceCode],
                               [RebateQtyInPercent], [FOCQty], [ACItemCode], [Inactive], [LastModified], [IsFlatCharge], [IsRentalWaive],
                               [DefaultRole], [UsageDivisor], [UsageDivisorRounding])
    SELECT @type, N'COPY + PRINT A4/8 PCS', [StockCode], [MinimumCharges], [ChargesRate], [MeterMultiPriceCode],
           [RebateQtyInPercent], [FOCQty], [ACItemCode], 'N', GETDATE(), [IsFlatCharge], [IsRentalWaive],
           [DefaultRole], @div, @rnd
    FROM dbo.zSCP_MeterType WHERE MeterTypeCode = @from;
-- an MR_PLO_A1 someone set up differently is not overwritten
IF NOT EXISTS (SELECT 1 FROM dbo.zSCP_MeterType t JOIN dbo.zSCP_MeterType f ON f.MeterTypeCode = @from
               WHERE t.MeterTypeCode = @type AND t.UsageDivisor = @div AND t.UsageDivisorRounding = @rnd
                 AND ISNULL(NULLIF(t.ACItemCode, N''), t.StockCode) = ISNULL(NULLIF(f.ACItemCode, N''), f.StockCode)
                 AND t.IsFlatCharge = f.IsFlatCharge AND t.DefaultRole = f.DefaultRole AND t.Inactive = 'N')
    THROW 50004, 'MR_PLO_A1 exists with other settings (item / divisor / rounding / role): check it by hand', 1;

/* 2. the machine's plotter meter */
SELECT @n = COUNT(*), @mk = MAX(m.ItemMeterKey)
FROM dbo.zSCP2_ItemMeter m
JOIN dbo.zSCP2_Item i ON i.ItemKey = m.ItemKey
JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey
WHERE c.CreatedBy = N'MIGRATION' AND i.ServiceItemNo = @machine AND m.MeterTypeCode IN (@from, @type);
IF @n <> 1
    THROW 50005, 'expected exactly one migrated plotter meter (MR_PLO / MR_PLO_A1) on machine CSSI 00001554', 1;

UPDATE dbo.zSCP2_ItemMeter SET MeterTypeCode = @type, LastModified = GETDATE()
WHERE ItemMeterKey = @mk AND MeterTypeCode <> @type;
PRINT CONCAT('meter ', @mk, ' moved to ', @type, ': ', @@ROWCOUNT, ' row(s)');
-- the opening reading the migration wrote for it says which type it was read on
UPDATE dbo.zSCP_MeterTrans SET MeterTypeCode = @type
WHERE ServiceItemMeterTypeKey = @mk AND MeterTypeCode = @from AND Remark LIKE N'MIGRATION%';
PRINT CONCAT('opening reading rows: ', @@ROWCOUNT);

COMMIT;

/* 3. the result */
SELECT c.ContractNo, i.ServiceItemNo, m.ItemMeterKey, m.MeterTypeCode, t.UsageDivisor, t.UsageDivisorRounding,
       ISNULL(NULLIF(t.ACItemCode, N''), t.StockCode) AS InvoiceItem, m.MeterMultiPriceCode, m.ChargesRate, m.FOCQty,
       (SELECT COUNT(*) FROM dbo.zSCP2_ItemMeter x WHERE x.MeterTypeCode = @from) AS other_MR_PLO_meters
FROM dbo.zSCP2_ItemMeter m
JOIN dbo.zSCP2_Item i ON i.ItemKey = m.ItemKey
JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey
JOIN dbo.zSCP_MeterType t ON t.MeterTypeCode = m.MeterTypeCode
WHERE m.ItemMeterKey = @mk;
GO
