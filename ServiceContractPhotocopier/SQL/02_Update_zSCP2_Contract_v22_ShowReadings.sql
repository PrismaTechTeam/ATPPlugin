-- zSCP2_Contract v22 -- the meter readings become a question too.
--
-- Under a meter charge the invoice prints the Current and Previous readings, the serials the
-- charge merges, the FOC and the usage. Some customers only want the charge itself: the line
-- still says 38,073 copies at 0.03, it just stops showing how the 38,073 was worked out.
--
-- Default 'Y': every contract keeps printing what it printed.

IF NOT EXISTS (SELECT 1 FROM sys.columns
                WHERE object_id = OBJECT_ID(N'[dbo].[zSCP2_Contract]') AND name = 'ShowReadingsOnLine')
BEGIN
    ALTER TABLE [dbo].[zSCP2_Contract]
        ADD [ShowReadingsOnLine] [char](1) NOT NULL CONSTRAINT DF_zSCP2_Contract_ShowReadingsOnLine DEFAULT ('Y');
END
GO
