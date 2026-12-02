SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

-- v21: the rental as ONE lump-sum line (user, 21/10).
--
--   RentalLumpSum = 'N'  every rental line prints as it does today: machines x the monthly rate.
--   RentalLumpSum = 'Y'  all of an invoice's rentals print as one line, Qty 1, UOM MTH, at the
--                        total of the machines' own rentals -- 3 machines at 300, 300 and 450
--                        print "1 MTH @ 1,050.00". Prices no longer split the line, because the
--                        line carries the total, not a rate.
--
-- Only on the new layout (UseNewLayout = 'Y'). Per contract; every existing contract is 'N' and
-- prints exactly as before.
--
-- Idempotent: guarded on the column.

IF NOT EXISTS (SELECT 1 FROM sys.columns
                WHERE object_id = OBJECT_ID(N'[dbo].[zSCP2_Contract]') AND name = 'RentalLumpSum')
BEGIN
    ALTER TABLE [dbo].[zSCP2_Contract]
        ADD [RentalLumpSum] CHAR(1) NOT NULL
            CONSTRAINT [DF_zSCP2_Contract_RentalLumpSum] DEFAULT 'N';
END
GO
