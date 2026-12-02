SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

-- v9 (1.5.0.17): a period's reading carries a REMARK -- and when a typed reading replaced the one
-- PUMS gave, that remark is the mandatory override reason, kept beside the PUMS value.
-- (Waives are NOT here: they are dated entries of their own, zSCP2_MeterWaive.)
--
--   EntryRemark  the operator's remark; the override reason when a PUMS reading was replaced
--   PumsReading  the reading PUMS gave, kept when someone typed a different one (NULL = never overridden)
--   EditedBy / EditedAt  who last changed the remark / override, and when
IF COL_LENGTH('dbo.zSCP2_MeterEntry', 'EntryRemark') IS NULL
    ALTER TABLE dbo.zSCP2_MeterEntry ADD EntryRemark NVARCHAR(200) NOT NULL
        CONSTRAINT DF_zSCP2_MeterEntry_EntryRemark DEFAULT('');
GO
IF COL_LENGTH('dbo.zSCP2_MeterEntry', 'PumsReading') IS NULL
    ALTER TABLE dbo.zSCP2_MeterEntry ADD PumsReading DECIMAL(20,2) NULL;
GO
IF COL_LENGTH('dbo.zSCP2_MeterEntry', 'EditedBy') IS NULL
    ALTER TABLE dbo.zSCP2_MeterEntry ADD EditedBy NVARCHAR(40) NULL;
GO
IF COL_LENGTH('dbo.zSCP2_MeterEntry', 'EditedAt') IS NULL
    ALTER TABLE dbo.zSCP2_MeterEntry ADD EditedAt DATETIME NULL;
GO
