SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

-- v4 (1.5.0.17): "divide usage by N" on a meter type. A plotter counts A4 sheets and the deal is
-- priced per A1 (8 x A4): Master Accounting's invoice MR2610.1577 billed 5,423 counted sheets as
-- 678 (5423/8), and the staff typed that by hand every month. With the divisor set on the meter
-- type the engine does it: usage = Round((current - last) / N), and FOC, tiers, rebate and the
-- minimum then work on that usage exactly as they did before.
--
--   UsageDivisor          NULL, 0 or 1 = no divide (every existing meter type).
--   UsageDivisorRounding  R = round half up (default), U = round up, D = round down.
IF COL_LENGTH('dbo.zSCP_MeterType', 'UsageDivisor') IS NULL
    ALTER TABLE dbo.zSCP_MeterType ADD UsageDivisor DECIMAL(18,4) NULL;
GO
IF COL_LENGTH('dbo.zSCP_MeterType', 'UsageDivisorRounding') IS NULL
    ALTER TABLE dbo.zSCP_MeterType ADD UsageDivisorRounding CHAR(1) NOT NULL
        CONSTRAINT DF_zSCP_MeterType_UsageDivisorRounding DEFAULT('R');
GO
