-- MODE-01 .. MODE-13 -- one contract per billing mode, all with the SAME six machines' shape, so the
-- invoices can be laid side by side and the only difference is the mode.
--
--   sqlcmd -S "localhost,1433" -U sa -P "rs6663" -d AED_ATPTEST -I -i tests\seed-contracts\seed-mode-all.sql
--
-- The fleet (every contract): 6 colour machines, 3 models x 2, every machine on the same rates --
-- rental 300.00, black 0.030, colour 0.300 -- so a merge is never split by price and each mode
-- shows exactly its own shape:
--
--   mode  invoices          rental              BK & CL
--    1    one               all on one line     all on one line
--    2    one               per model           all on one line
--    3    one               all on one line     per machine
--    4    one               per model           per model
--    5    rental + meter    all on one line     all on one line
--    6    rental + meter    per model           all on one line
--    7    rental + meter    all on one line     per machine
--    8    rental + meter    per model           per machine
--    9    rental + meter    per machine         per machine
--   10    rental + meter    per machine         all on one line
--   11    one per machine   -                   -
--   12    one               lump sum (1 MTH)    all on one line
--   13    rental + meter    lump sum (1 MTH)    all on one line
--
-- Set exactly the way the Billing mode dropdown on Meters & Pricing sets them, so each one opens
-- there showing its own mode. Re-runnable: MODE-01..13 are removed and rebuilt.

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

DECLARE @old TABLE (ContractKey BIGINT);
INSERT INTO @old SELECT ContractKey FROM dbo.zSCP2_Contract WHERE ContractNo LIKE N'MODE-[0-9][0-9]';
DELETE e FROM dbo.zSCP2_MeterEntry e
  JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = e.ItemMeterKey
  JOIN dbo.zSCP2_Item i ON i.ItemKey = m.ItemKey WHERE i.ContractKey IN (SELECT ContractKey FROM @old);
DELETE l FROM dbo.zSCP2_MeterReadingLog l
  JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = l.ItemMeterKey
  JOIN dbo.zSCP2_Item i ON i.ItemKey = m.ItemKey WHERE i.ContractKey IN (SELECT ContractKey FROM @old);
DELETE t FROM dbo.zSCP_MeterTrans t
  JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = t.ServiceItemMeterTypeKey
  JOIN dbo.zSCP2_Item i ON i.ItemKey = m.ItemKey WHERE i.ContractKey IN (SELECT ContractKey FROM @old);
DELETE m FROM dbo.zSCP2_ItemMeter m
  JOIN dbo.zSCP2_Item i ON i.ItemKey = m.ItemKey WHERE i.ContractKey IN (SELECT ContractKey FROM @old);
DELETE FROM dbo.zSCP2_Item WHERE ContractKey IN (SELECT ContractKey FROM @old);
DELETE FROM dbo.zSCP2_ContractRentalPrice WHERE ContractKey IN (SELECT ContractKey FROM @old);
DELETE FROM dbo.zSCP2_Contract WHERE ContractKey IN (SELECT ContractKey FROM @old);

-- Split: ONE / RS / PM.  Rental and BK&CL: A all on one line, M per model, P per machine, L lump sum.
DECLARE @modes TABLE (Mode INT, Split CHAR(3), R CHAR(1), M CHAR(1), Descr NVARCHAR(200));
INSERT INTO @modes VALUES
 ( 1, 'ONE', 'A', 'A', N'Mode 1 - one invoice; rental all on one line; BK & CL all on one line'),
 ( 2, 'ONE', 'M', 'A', N'Mode 2 - one invoice; rental per model; BK & CL all on one line'),
 ( 3, 'ONE', 'A', 'P', N'Mode 3 - one invoice; rental all on one line; BK & CL per machine'),
 ( 4, 'ONE', 'M', 'M', N'Mode 4 - one invoice; rental per model; BK & CL per model'),
 ( 5, 'RS',  'A', 'A', N'Mode 5 - rental + meter invoice; rental all on one line; BK & CL all on one line'),
 ( 6, 'RS',  'M', 'A', N'Mode 6 - rental + meter invoice; rental per model; BK & CL all on one line'),
 ( 7, 'RS',  'A', 'P', N'Mode 7 - rental + meter invoice; rental all on one line; BK & CL per machine'),
 ( 8, 'RS',  'M', 'P', N'Mode 8 - rental + meter invoice; rental per model; BK & CL per machine'),
 ( 9, 'RS',  'P', 'P', N'Mode 9 - rental + meter invoice; rental per machine; BK & CL per machine'),
 (10, 'RS',  'P', 'A', N'Mode 10 - rental + meter invoice; rental per machine; BK & CL all on one line'),
 (11, 'PM',  'P', 'P', N'Mode 11 - one invoice per machine'),
 (12, 'ONE', 'L', 'A', N'Mode 12 - one invoice; rental one lump-sum line (1 MTH); BK & CL all on one line'),
 (13, 'RS',  'L', 'A', N'Mode 13 - rental + meter invoice; rental one lump-sum line (1 MTH); BK & CL all on one line');

DECLARE @fleet TABLE (Pos INT, Model NVARCHAR(60));
INSERT INTO @fleet VALUES
 (1, N'IR ADV DX C3935I'), (2, N'IR ADV DX C3935I'),
 (3, N'iR-ADV C5550i'),    (4, N'iR-ADV C5550i'),
 (5, N'iR-ADV C5560i'),    (6, N'iR-ADV C5560i');

DECLARE @mode INT, @split CHAR(3), @r CHAR(1), @mm CHAR(1), @descr NVARCHAR(200);
DECLARE @ct NVARCHAR(20), @ck BIGINT, @ik BIGINT, @imk BIGINT, @pos INT, @model NVARCHAR(60);
DECLARE @no NVARCHAR(30), @open DECIMAL(18,2), @rg NVARCHAR(40), @mg NVARCHAR(40);

DECLARE mc CURSOR LOCAL FAST_FORWARD FOR SELECT Mode, Split, R, M, Descr FROM @modes ORDER BY Mode;
OPEN mc;
FETCH NEXT FROM mc INTO @mode, @split, @r, @mm, @descr;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @ct = N'MODE-' + RIGHT('0' + CAST(@mode AS VARCHAR), 2);
    INSERT INTO dbo.zSCP2_Contract
     (ContractNo, ContractTypeCode, DebtorCode, [Description], BillingFormatCode, UseNewLayout,
      MachineLineShows, RentalLineMode, MeterLineMode, BillingMode, BillingDay, ContractDate,
      ServiceStartDate, ServiceExpiryDate, RentalSeparateInvoice, RentalLumpSum, Inactive,
      CreatedBy, ModifiedBy, Created, Modified, LastModified)
    VALUES (@ct, N'RA+MR', N'3000-A0011', @descr,
            '', 'Y', 'B', 'A', 'A',
            CASE WHEN @split = 'PM' THEN 'S' ELSE 'G' END, 1, GETDATE(), '2026-01-01', '2028-12-31',
            CASE WHEN @split = 'RS' THEN 'Y' ELSE 'N' END,
            CASE WHEN @r = 'L' THEN 'Y' ELSE 'N' END, 'N',
            'ADMIN', 'ADMIN', GETDATE(), GETDATE(), GETDATE());
    SET @ck = SCOPE_IDENTITY();

    DECLARE fc CURSOR LOCAL FAST_FORWARD FOR SELECT Pos, Model FROM @fleet ORDER BY Pos;
    OPEN fc;
    FETCH NEXT FROM fc INTO @pos, @model;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        SET @no = @ct + N'-' + RIGHT('00' + CAST(@pos AS VARCHAR), 2);
        -- The group names are what the dropdown writes: RENTAL / COPIES for "all on one line",
        -- the model for "per model", nothing for "per machine" and for the lump sum.
        SET @rg = CASE @r  WHEN 'A' THEN N'RENTAL' WHEN 'M' THEN UPPER(@model) ELSE N'' END;
        SET @mg = CASE @mm WHEN 'A' THEN N'COPIES' WHEN 'M' THEN UPPER(@model) ELSE N'' END;

        INSERT INTO dbo.zSCP2_Item
         (ContractKey, ServiceItemNo, ItemCode, SerialNumber, [Description], Pos, MergeGroupCode,
          MergeGroupCodeMeter, BillGroupCode, LineGroupCode, Inactive, IsGroupItem, MachineMode,
          ServiceStartDate, ServiceExpiryDate, LastModified)
        VALUES (@ck, @no, @model, N'SN-M' + RIGHT('0' + CAST(@mode AS VARCHAR), 2) + RIGHT('00' + CAST(@pos AS VARCHAR), 2),
                @model, @pos, @rg, @mg, '', '', 'N', 'N', 'ONLINE', '2026-01-01', '2028-12-31', GETDATE());
        SET @ik = SCOPE_IDENTITY();

        INSERT INTO dbo.zSCP2_ItemMeter
         (ItemKey, MeterTypeCode, [Description], MeterRole, MachineSerialNo, MinimumCharges, ChargesRate,
          MeterMultiPriceCode, RebateQtyInPercent, FOCQty, InitialReading, RentalStartDate, RentalMonths,
          RentalBasis, WaiveFirstNMonths, WaiveTargetAmount, WaivePartialPct, WaiveScope,
          WaivePartialThreshold, WaivePartialAmount, CommitScope, LastModified)
        VALUES (@ik, N'RENTAL', N'MONTHLY RENTAL', N'RENTAL', '', 0, 300, '', 0, 0, 0,
                '2026-01-01', 36, 'A', 0, 0, 100, 'S', 0, 0, 'S', GETDATE());

        -- The same counters and the same September readings on every contract, so every mode bills
        -- the same money and only the layout differs.
        SET @open = 100000 + @pos * 7300;
        INSERT INTO dbo.zSCP2_ItemMeter
         (ItemKey, MeterTypeCode, [Description], MeterRole, MachineSerialNo, MinimumCharges, ChargesRate,
          MeterMultiPriceCode, RebateQtyInPercent, FOCQty, InitialReading, RentalStartDate, RentalMonths,
          RentalBasis, WaiveFirstNMonths, WaiveTargetAmount, WaivePartialPct, WaiveScope,
          WaivePartialThreshold, WaivePartialAmount, CommitScope, LastModified)
        VALUES (@ik, N'BK', N'BLACK COPY', N'BK', '', 0, 0.030, '', 0, 0, @open,
                NULL, 0, 'A', 0, 0, 100, 'S', 0, 0, 'S', GETDATE());
        SET @imk = SCOPE_IDENTITY();
        INSERT INTO dbo.zSCP2_MeterEntry
         (ItemMeterKey, PeriodYear, PeriodMonth, CurrentReading, ReadingDate, Source, Invoiced, LastModified)
        VALUES (@imk, 2026, 9, @open + 1000 + @pos * 150, '2026-09-30', 'MANUAL', 'N', GETDATE());

        SET @open = 5000 + @pos * 410;
        INSERT INTO dbo.zSCP2_ItemMeter
         (ItemKey, MeterTypeCode, [Description], MeterRole, MachineSerialNo, MinimumCharges, ChargesRate,
          MeterMultiPriceCode, RebateQtyInPercent, FOCQty, InitialReading, RentalStartDate, RentalMonths,
          RentalBasis, WaiveFirstNMonths, WaiveTargetAmount, WaivePartialPct, WaiveScope,
          WaivePartialThreshold, WaivePartialAmount, CommitScope, LastModified)
        VALUES (@ik, N'CL', N'COLOUR COPY', N'CL', '', 0, 0.300, '', 0, 0, @open,
                NULL, 0, 'A', 0, 0, 100, 'S', 0, 0, 'S', GETDATE());
        SET @imk = SCOPE_IDENTITY();
        INSERT INTO dbo.zSCP2_MeterEntry
         (ItemMeterKey, PeriodYear, PeriodMonth, CurrentReading, ReadingDate, Source, Invoiced, LastModified)
        VALUES (@imk, 2026, 9, @open + 200 + @pos * 30, '2026-09-30', 'MANUAL', 'N', GETDATE());

        FETCH NEXT FROM fc INTO @pos, @model;
    END
    CLOSE fc; DEALLOCATE fc;

    FETCH NEXT FROM mc INTO @mode, @split, @r, @mm, @descr;
END
CLOSE mc; DEALLOCATE mc;

SELECT c.ContractNo, c.BillingMode, c.RentalSeparateInvoice AS RentalApart, c.RentalLumpSum AS Lump,
       COUNT(DISTINCT i.ItemKey) AS Machines,
       COUNT(DISTINCT NULLIF(i.MergeGroupCode, '')) AS RentalGroups,
       COUNT(DISTINCT NULLIF(i.MergeGroupCodeMeter, '')) AS CopyGroups
  FROM dbo.zSCP2_Contract c
  JOIN dbo.zSCP2_Item i ON i.ContractKey = c.ContractKey
 WHERE c.ContractNo LIKE N'MODE-[0-9][0-9]'
 GROUP BY c.ContractNo, c.BillingMode, c.RentalSeparateInvoice, c.RentalLumpSum
 ORDER BY c.ContractNo;
GO
