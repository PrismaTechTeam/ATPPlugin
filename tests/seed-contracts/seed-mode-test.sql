-- MODE-T1 .. MODE-T3 -- three fresh contracts for trying the Billing mode dropdown on Meters & Pricing.
--
--   sqlcmd -S "localhost,1433" -U sa -P "rs6663" -d AED_ATPTEST -I -i tests\seed-contracts\seed-mode-test.sql
--
-- Nothing on them is grouped or agreed: no rental / BK+CL groups, no bill groups, no line prices, no
-- minimums or waives, one invoice. Meters & Pricing opens on them as "set nothing yet" -- the
-- dropdown is where the test starts. Each machine carries its own rates, the way a new contract does.
--
--   MODE-T1  6 machines, 3 models, every machine on the SAME rates (300 / 0.030 / 0.300)
--            -> "all on one line" really prints one line; 2 mono machines have no colour counter
--   MODE-T2  5 machines, 2 models, each model on its own rates
--            -> "all on one line" still prints one line per price; "per model" is the natural fit
--   MODE-T3  8 machines, 4 models, two models sharing rates, one machine with no rental
--
-- Re-runnable: MODE-T* contracts are removed and rebuilt.

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

DECLARE @old TABLE (ContractKey BIGINT);
INSERT INTO @old SELECT ContractKey FROM dbo.zSCP2_Contract WHERE ContractNo LIKE N'MODE-T%';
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

-- contract, machine no, model, rental (NULL = no rental meter), BK rate, CL rate (NULL = mono)
DECLARE @m TABLE (Ct NVARCHAR(20), Pos INT, Model NVARCHAR(60), Rent DECIMAL(18,2),
                  Bk DECIMAL(18,6), Cl DECIMAL(18,6));
INSERT INTO @m VALUES
 (N'MODE-T1', 1, N'IR ADV DX C3935I', 300, 0.030, 0.300),
 (N'MODE-T1', 2, N'IR ADV DX C3935I', 300, 0.030, 0.300),
 (N'MODE-T1', 3, N'iR-ADV C5550i',    300, 0.030, 0.300),
 (N'MODE-T1', 4, N'iR-ADV C5550i',    300, 0.030, 0.300),
 (N'MODE-T1', 5, N'IRADV DX 4935I',   300, 0.030, NULL),
 (N'MODE-T1', 6, N'IRADV DX 4935I',   300, 0.030, NULL),

 (N'MODE-T2', 1, N'iR-ADV C5235',     250, 0.025, 0.250),
 (N'MODE-T2', 2, N'iR-ADV C5235',     250, 0.025, 0.250),
 (N'MODE-T2', 3, N'iR-ADV C5235',     250, 0.025, 0.250),
 (N'MODE-T2', 4, N'iR-ADV C5560i',    400, 0.020, 0.200),
 (N'MODE-T2', 5, N'iR-ADV C5560i',    400, 0.020, 0.200),

 (N'MODE-T3', 1, N'IR ADV DX C3930i', 200, 0.030, 0.300),
 (N'MODE-T3', 2, N'IR ADV DX C3930i', 200, 0.030, 0.300),
 (N'MODE-T3', 3, N'iR-ADV C3530',     200, 0.030, 0.300),
 (N'MODE-T3', 4, N'iR-ADV C3530',     200, 0.030, 0.300),
 (N'MODE-T3', 5, N'iR-ADV DX C5860I', 450, 0.020, 0.200),
 (N'MODE-T3', 6, N'iR-ADV DX C5860I', 450, 0.020, 0.200),
 (N'MODE-T3', 7, N'IRADV DX 4945I',   300, 0.025, NULL),
 (N'MODE-T3', 8, N'IRADV DX 4945I',   NULL, 0.025, NULL);

DECLARE @c TABLE (Ct NVARCHAR(20), Descr NVARCHAR(200));
INSERT INTO @c VALUES
 (N'MODE-T1', N'Mode test 1 - 6 machines, 3 models, all on the same rates'),
 (N'MODE-T2', N'Mode test 2 - 5 machines, 2 models, each model its own rates'),
 (N'MODE-T3', N'Mode test 3 - 8 machines, 4 models, one without rental');

DECLARE @ct NVARCHAR(20), @descr NVARCHAR(200), @ck BIGINT, @ik BIGINT, @imk BIGINT;
DECLARE @pos INT, @model NVARCHAR(60), @rent DECIMAL(18,2), @bk DECIMAL(18,6), @cl DECIMAL(18,6);
DECLARE @no NVARCHAR(30), @open DECIMAL(18,2);

DECLARE cc CURSOR LOCAL FAST_FORWARD FOR SELECT Ct, Descr FROM @c ORDER BY Ct;
OPEN cc;
FETCH NEXT FROM cc INTO @ct, @descr;
WHILE @@FETCH_STATUS = 0
BEGIN
    INSERT INTO dbo.zSCP2_Contract
     (ContractNo, ContractTypeCode, DebtorCode, [Description], BillingFormatCode, UseNewLayout,
      MachineLineShows, RentalLineMode, MeterLineMode, BillingMode, BillingDay, ContractDate,
      ServiceStartDate, ServiceExpiryDate, RentalSeparateInvoice, Inactive, CreatedBy, ModifiedBy,
      Created, Modified, LastModified)
    VALUES (@ct, N'RA+MR', N'3000-A0011', @descr,
            '', 'Y', 'B', 'A', 'A', 'G', 1, GETDATE(), '2026-01-01', '2028-12-31', 'N', 'N',
            'ADMIN', 'ADMIN', GETDATE(), GETDATE(), GETDATE());
    SET @ck = SCOPE_IDENTITY();

    DECLARE mc CURSOR LOCAL FAST_FORWARD FOR
        SELECT Pos, Model, Rent, Bk, Cl FROM @m WHERE Ct = @ct ORDER BY Pos;
    OPEN mc;
    FETCH NEXT FROM mc INTO @pos, @model, @rent, @bk, @cl;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        SET @no = @ct + N'-' + RIGHT('00' + CAST(@pos AS VARCHAR), 2);
        INSERT INTO dbo.zSCP2_Item
         (ContractKey, ServiceItemNo, ItemCode, SerialNumber, [Description], Pos, MergeGroupCode,
          MergeGroupCodeMeter, BillGroupCode, LineGroupCode, Inactive, IsGroupItem, MachineMode,
          ServiceStartDate, ServiceExpiryDate, LastModified)
        VALUES (@ck, @no, @model, N'SN-' + REPLACE(@ct, N'MODE-', N'') + RIGHT('00' + CAST(@pos AS VARCHAR), 2),
                @model, @pos, '', '', '', '', 'N', 'N', 'ONLINE', '2026-01-01', '2028-12-31', GETDATE());
        SET @ik = SCOPE_IDENTITY();

        IF @rent IS NOT NULL
            INSERT INTO dbo.zSCP2_ItemMeter
             (ItemKey, MeterTypeCode, [Description], MeterRole, MachineSerialNo, MinimumCharges, ChargesRate,
              MeterMultiPriceCode, RebateQtyInPercent, FOCQty, InitialReading, RentalStartDate, RentalMonths,
              RentalBasis, WaiveFirstNMonths, WaiveTargetAmount, WaivePartialPct, WaiveScope,
              WaivePartialThreshold, WaivePartialAmount, CommitScope, LastModified)
            VALUES (@ik, N'RENTAL', N'MONTHLY RENTAL', N'RENTAL', '', 0, @rent, '', 0, 0, 0,
                    '2026-01-01', 36, 'A', 0, 0, 100, 'S', 0, 0, 'S', GETDATE());

        -- Every counter opens somewhere different and has a September reading, so the Sample
        -- Invoice has copies to show.
        SET @open = 100000 + @pos * 7300;
        INSERT INTO dbo.zSCP2_ItemMeter
         (ItemKey, MeterTypeCode, [Description], MeterRole, MachineSerialNo, MinimumCharges, ChargesRate,
          MeterMultiPriceCode, RebateQtyInPercent, FOCQty, InitialReading, RentalStartDate, RentalMonths,
          RentalBasis, WaiveFirstNMonths, WaiveTargetAmount, WaivePartialPct, WaiveScope,
          WaivePartialThreshold, WaivePartialAmount, CommitScope, LastModified)
        VALUES (@ik, N'BK', N'BLACK COPY', N'BK', '', 0, @bk, '', 0, 0, @open,
                NULL, 0, 'A', 0, 0, 100, 'S', 0, 0, 'S', GETDATE());
        SET @imk = SCOPE_IDENTITY();
        INSERT INTO dbo.zSCP2_MeterEntry
         (ItemMeterKey, PeriodYear, PeriodMonth, CurrentReading, ReadingDate, Source, Invoiced, LastModified)
        VALUES (@imk, 2026, 9, @open + 1000 + @pos * 150, '2026-09-30', 'MANUAL', 'N', GETDATE());

        IF @cl IS NOT NULL
        BEGIN
            SET @open = 5000 + @pos * 410;
            INSERT INTO dbo.zSCP2_ItemMeter
             (ItemKey, MeterTypeCode, [Description], MeterRole, MachineSerialNo, MinimumCharges, ChargesRate,
              MeterMultiPriceCode, RebateQtyInPercent, FOCQty, InitialReading, RentalStartDate, RentalMonths,
              RentalBasis, WaiveFirstNMonths, WaiveTargetAmount, WaivePartialPct, WaiveScope,
              WaivePartialThreshold, WaivePartialAmount, CommitScope, LastModified)
            VALUES (@ik, N'CL', N'COLOUR COPY', N'CL', '', 0, @cl, '', 0, 0, @open,
                    NULL, 0, 'A', 0, 0, 100, 'S', 0, 0, 'S', GETDATE());
            SET @imk = SCOPE_IDENTITY();
            INSERT INTO dbo.zSCP2_MeterEntry
             (ItemMeterKey, PeriodYear, PeriodMonth, CurrentReading, ReadingDate, Source, Invoiced, LastModified)
            VALUES (@imk, 2026, 9, @open + 200 + @pos * 30, '2026-09-30', 'MANUAL', 'N', GETDATE());
        END

        FETCH NEXT FROM mc INTO @pos, @model, @rent, @bk, @cl;
    END
    CLOSE mc; DEALLOCATE mc;

    FETCH NEXT FROM cc INTO @ct, @descr;
END
CLOSE cc; DEALLOCATE cc;

SELECT c.ContractNo, COUNT(DISTINCT i.ItemKey) AS Machines, COUNT(m.ItemMeterKey) AS Meters,
       SUM(CASE WHEN i.MergeGroupCode <> '' OR i.MergeGroupCodeMeter <> '' THEN 1 ELSE 0 END) AS Grouped
  FROM dbo.zSCP2_Contract c
  JOIN dbo.zSCP2_Item i ON i.ContractKey = c.ContractKey
  JOIN dbo.zSCP2_ItemMeter m ON m.ItemKey = i.ItemKey
 WHERE c.ContractNo LIKE N'MODE-T%'
 GROUP BY c.ContractNo ORDER BY c.ContractNo;
GO
