SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

-- Renew a contract in place (same contract, same machines, new rental terms).
--
-- Why: the plug-in can change a machine on a contract, but not renew the SAME contract. Master Accounting
-- renewed CSSI 00003208 (BEEANTAH, RA-36 x 130 from 1/10/2023) by hand on its October 2026 invoice
-- (MR2610.1033: "MONTHLY RENTAL (1/60)" 150.00, RA-60MTH). A new contract is the better way, but this
-- rare case needs the old terms kept and the new ones billed. ScpContractRenewal.Apply updates the rental
-- meter IN PLACE (same ItemMeterKey, so its period stamps, reading log and invoices stay linked) and keeps
-- what it was here.
--
-- One row per renewal per meter: RenewalId groups the rows of one renewal (and is the ChangeSetId of its
-- zSCP2_ContractAudit rows, ChangeSource RENEWAL). ItemMeterKey NULL = a machine without a rental meter
-- whose own expiry was carried to the new one; ItemKey NULL = a contract-level row (no machine row was written).
-- Old* hold what the rows held (OldRentalMonths 0 / OldRentalStart NULL = the meter used the contract's term /
-- the machine's service start, as the invoice does). Append-only; NO foreign keys on purpose -- the record
-- outlives its masters (zSCP2_ContractAudit / zSCP2_MeterReadingLog precedent).
--   LastBilledPeriod  yyyymm of the meter's last invoiced period when it was renewed (0 = none)
--   PaidUpTo          yyyymm of the last rental month that invoice paid for (prepayment = the month after)
--   Reactivated       'Y' = the contract had been set inactive by the expiry auto-retire and Renew undid it
IF OBJECT_ID('dbo.zSCP2_ContractRenewal', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.zSCP2_ContractRenewal (
        RenewalKey         BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_zSCP2_ContractRenewal PRIMARY KEY,
        RenewalId          UNIQUEIDENTIFIER NOT NULL,
        ContractKey        BIGINT          NOT NULL,
        ContractNo         NVARCHAR(50)    NOT NULL CONSTRAINT DF_zSCP2_ContractRenewal_No DEFAULT(''),
        ItemKey            BIGINT          NULL,
        ServiceItemNo      NVARCHAR(50)    NOT NULL CONSTRAINT DF_zSCP2_ContractRenewal_Item DEFAULT(''),
        ItemMeterKey       BIGINT          NULL,
        OldMeterTypeCode   NVARCHAR(20)    NULL,
        NewMeterTypeCode   NVARCHAR(20)    NULL,
        OldChargesRate     DECIMAL(20,6)   NULL,
        OldMinimumCharges  DECIMAL(20,2)   NULL,
        NewChargesRate     DECIMAL(20,6)   NULL,
        OldRentalMonths    INT             NULL,
        NewRentalMonths    INT             NULL,
        OldRentalStart     DATE            NULL,
        NewRentalStart     DATE            NULL,
        RentalBasis        CHAR(1)         NULL,
        OldItemExpiry      DATE            NULL,
        NewItemExpiry      DATE            NULL,
        OldContractExpiry  DATE            NULL,
        NewContractExpiry  DATE            NULL,
        OldRefNo           NVARCHAR(80)    NULL,
        NewRefNo           NVARCHAR(80)    NULL,
        LastBilledPeriod   INT             NOT NULL CONSTRAINT DF_zSCP2_ContractRenewal_LastBilled DEFAULT(0),
        PaidUpTo           INT             NOT NULL CONSTRAINT DF_zSCP2_ContractRenewal_PaidUpTo DEFAULT(0),
        Reactivated        CHAR(1)         NOT NULL CONSTRAINT DF_zSCP2_ContractRenewal_React DEFAULT('N')
                           CONSTRAINT CK_zSCP2_ContractRenewal_React CHECK (Reactivated IN ('Y','N')),
        Remark             NVARCHAR(500)   NULL,
        RenewedBy          NVARCHAR(60)    NOT NULL CONSTRAINT DF_zSCP2_ContractRenewal_By DEFAULT(''),
        RenewedAt          DATETIME        NOT NULL CONSTRAINT DF_zSCP2_ContractRenewal_At DEFAULT(GETDATE())
    );
    CREATE INDEX IX_zSCP2_ContractRenewal_Contract ON dbo.zSCP2_ContractRenewal (ContractKey, RenewedAt);
    CREATE INDEX IX_zSCP2_ContractRenewal_Meter ON dbo.zSCP2_ContractRenewal (ItemMeterKey);
END
GO
