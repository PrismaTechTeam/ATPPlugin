SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

-- v5 (1.5.0.17): the history keeps the actual usage, what was WAIVED and why, what was BILLED,
-- the operator's remark (the override reason when a PUMS reading was replaced) and who made the
-- waive / remark. [Usage] stays the true usage (divided when the meter type divides).
IF COL_LENGTH('dbo.zSCP2_MeterReadingLog', 'WaiveQty') IS NULL
    ALTER TABLE dbo.zSCP2_MeterReadingLog ADD WaiveQty DECIMAL(20,2) NULL;
GO
IF COL_LENGTH('dbo.zSCP2_MeterReadingLog', 'WaiveReason') IS NULL
    ALTER TABLE dbo.zSCP2_MeterReadingLog ADD WaiveReason NVARCHAR(200) NULL;
GO
IF COL_LENGTH('dbo.zSCP2_MeterReadingLog', 'EntryRemark') IS NULL
    ALTER TABLE dbo.zSCP2_MeterReadingLog ADD EntryRemark NVARCHAR(200) NULL;
GO
IF COL_LENGTH('dbo.zSCP2_MeterReadingLog', 'BilledQty') IS NULL
    ALTER TABLE dbo.zSCP2_MeterReadingLog ADD BilledQty DECIMAL(20,2) NULL;
GO
IF COL_LENGTH('dbo.zSCP2_MeterReadingLog', 'EditedBy') IS NULL
    ALTER TABLE dbo.zSCP2_MeterReadingLog ADD EditedBy NVARCHAR(40) NULL;
GO
