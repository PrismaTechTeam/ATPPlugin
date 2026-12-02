SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

-- Rental Consolidation (header). One invoice for the RENTAL of several machines that otherwise
-- bill their copies to their own customers.
--
-- Why: Master Accounting bills "PPD MERSING" (CSSI 00002136, serial "RENTAL" -- not a machine) as ONE
-- rental invoice to 3000-A0150: 26 lines x 240.78 (MR2610.0003), one per school machine. Each school's
-- black / colour copies are billed to the school itself (3000-A0151 ... A0174). One contract = one
-- debtor, so without this the 26 rentals would become 26 invoices.
--
-- How it bills (ScpRentalConsol.Consolidate, the last step of ScpInvoiceJobs.Build): every rental rule
-- still follows the machine's own contract (price, n/N, accrual / prepayment, free months, waive
-- target, expiry). Only the finished RENTAL lines -- and the WAIVE lines that give that rent back --
-- of the member machines move onto one invoice per consolidation:
--   DebtorCode  the invoice's customer
--   RefNo       the invoice's Ref ('' = the ConsolCode)
--   BillingDay  the invoice date's day in the billed month (NULL = the first machine's own rental date)
--   LineMode    'M' one rental line per machine (default) / 'T' one total line
-- Black / colour usage and committed minimums stay on the machine's own contract invoice.
IF OBJECT_ID('dbo.zSCP2_RentalConsol', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.zSCP2_RentalConsol (
        ConsolKey   BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_zSCP2_RentalConsol PRIMARY KEY,
        ConsolCode  NVARCHAR(30)   NOT NULL,
        ConsolName  NVARCHAR(100)  NOT NULL CONSTRAINT DF_zSCP2_RentalConsol_Name DEFAULT(''),
        DebtorCode  NVARCHAR(12)   NOT NULL,
        RefNo       NVARCHAR(30)   NOT NULL CONSTRAINT DF_zSCP2_RentalConsol_RefNo DEFAULT(''),
        BillingDay  INT            NULL
                    CONSTRAINT CK_zSCP2_RentalConsol_BillingDay CHECK (BillingDay IS NULL OR BillingDay BETWEEN 1 AND 31),
        LineMode    CHAR(1)        NOT NULL CONSTRAINT DF_zSCP2_RentalConsol_LineMode DEFAULT('M')
                    CONSTRAINT CK_zSCP2_RentalConsol_LineMode CHECK (LineMode IN ('M','T')),
        Active      CHAR(1)        NOT NULL CONSTRAINT DF_zSCP2_RentalConsol_Active DEFAULT('Y')
                    CONSTRAINT CK_zSCP2_RentalConsol_Active CHECK (Active IN ('Y','N')),
        Note        NVARCHAR(500)  NULL,
        CreatedBy   NVARCHAR(40)   NOT NULL CONSTRAINT DF_zSCP2_RentalConsol_CreatedBy DEFAULT(''),
        CreatedAt   DATETIME       NOT NULL CONSTRAINT DF_zSCP2_RentalConsol_CreatedAt DEFAULT(GETDATE()),
        ModifiedBy  NVARCHAR(40)   NULL,
        ModifiedAt  DATETIME       NULL
    );
    CREATE UNIQUE INDEX UX_zSCP2_RentalConsol_Code ON dbo.zSCP2_RentalConsol (ConsolCode);
END
GO
