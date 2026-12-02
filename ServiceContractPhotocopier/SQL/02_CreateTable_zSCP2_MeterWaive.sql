SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

-- 1.5.0.17: copies of a meter's usage that are NOT to be billed, recorded as dated entries the
-- moment the technician reports them -- not typed at billing time, when admin has forgotten and a
-- credit note follows.
--
-- The customer's example: billed 30/9 at 10,000; on 18/10 the technician reports 20 test prints;
-- admin records "20, test print" against the meter that day; on 31/10 the meter reads 11,000; the
-- invoice prints Current 11,000 / Previous 10,000 / Waive Meter Usage : 20 / Meter Charges Usage : 980.
--
-- Rules (ScpMeterWaive):
--   * OPEN = not cancelled and not yet on an invoice. Billing takes every open entry of the meter
--     dated on or before the period's reading date; later ones wait for the next billing.
--   * Generating the invoice links the entries it used (InvoicedDocKey/No/At, AppliedQty, period).
--     Deleting the invoice releases them (open again).
--   * More waived than the usage: the usage is waived in full and the remainder stays open for the
--     next period -- the entry that crosses the line is split, the rest becomes a CARRY entry.
--   * Entries are never deleted. A wrong one is CANCELLED, with who, when and why.
IF OBJECT_ID('dbo.zSCP2_MeterWaive', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.zSCP2_MeterWaive (
        WaiveKey        BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_zSCP2_MeterWaive PRIMARY KEY,
        ItemMeterKey    BIGINT         NOT NULL,
        WaiveDate       DATE           NOT NULL,
        Qty             DECIMAL(20,2)  NOT NULL CONSTRAINT CK_zSCP2_MeterWaive_Qty CHECK (Qty > 0),
        Reason          NVARCHAR(200)  NOT NULL CONSTRAINT CK_zSCP2_MeterWaive_Reason CHECK (LEN(LTRIM(RTRIM(Reason))) > 0),
        Source          NVARCHAR(10)   NOT NULL CONSTRAINT DF_zSCP2_MeterWaive_Source DEFAULT('METER'),   -- METER / BILLING / CARRY
        CarriedFromKey  BIGINT         NULL,          -- CARRY: the entry whose unused remainder this is
        CreatedBy       NVARCHAR(40)   NOT NULL CONSTRAINT DF_zSCP2_MeterWaive_CreatedBy DEFAULT(''),
        CreatedAt       DATETIME       NOT NULL CONSTRAINT DF_zSCP2_MeterWaive_CreatedAt DEFAULT(GETDATE()),
        AppliedQty      DECIMAL(20,2)  NULL,          -- what the linked invoice actually waived
        PeriodYear      INT            NULL,
        PeriodMonth     INT            NULL,
        InvoicedDocKey  BIGINT         NULL,
        InvoicedDocNo   NVARCHAR(30)   NULL,
        InvoicedAt      DATETIME       NULL,
        Cancelled       CHAR(1)        NOT NULL CONSTRAINT DF_zSCP2_MeterWaive_Cancelled DEFAULT('N')
                                       CONSTRAINT CK_zSCP2_MeterWaive_Cancelled CHECK (Cancelled IN ('Y','N')),
        CancelledBy     NVARCHAR(40)   NULL,
        CancelledAt     DATETIME       NULL,
        CancelReason    NVARCHAR(200)  NULL
    );
    CREATE INDEX IX_zSCP2_MeterWaive_Meter ON dbo.zSCP2_MeterWaive (ItemMeterKey, Cancelled, WaiveDate);
    CREATE INDEX IX_zSCP2_MeterWaive_Doc ON dbo.zSCP2_MeterWaive (InvoicedDocKey);
END
GO
