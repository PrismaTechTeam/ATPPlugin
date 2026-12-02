SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

-- v15 (27/11/2026): Replace Machine. A machine swapped for another one stays in the contract.
--
-- Why: swapping a machine used to DETACH the old one (ContractKey = NULL), so it vanished from the contract,
-- with its readings, invoices and Billing History. Master Accounting swapped CSSI 00001292 (S/N WSR01810) for
-- CSSI 00003208 (S/N 2KF01014) on 19/6/2026: June was still the old machine at 34/36, July the new one at 35/36.
-- ScpMachineReplace now keeps the old machine in the contract, inactive from the replace date, and puts the new
-- one right below it with the link.
--
--   InactiveDate      the date the machine stopped (the replace date). NULL = not set.
--   InactiveReason    why ("Replaced by CSSI 00003208"). NULL = not set.
--   ReplacesItemKey   on the NEW machine: the ItemKey of the machine it replaced. NULL = not a replacement.
--   ReplacedDate      on the NEW machine: the replace date. The old machine bills up to and including the
--                     month of this date (its final copies and that month's rental); the new one bills from
--                     the next month, and its rental carries on the old one's count.
--
--   ReplaceFromPeriod on the NEW machine: yyyymm of its first billing period. The old machine bills every period
--                     before it -- the month of the replace date when the date is on or before the machine's
--                     billing day (that month's invoice still has its final reading), else the month after (that
--                     month's invoice was billed before the swap, so the final copies go on the next one).
--                     CSSI 00003208: 19/6/2026, billing day 28 -> 202607.
--
-- No foreign key on ReplacesItemKey on purpose: SQL Server does not allow ON DELETE SET NULL on a
-- self-reference, and the link is history (the zSCP2_ContractAudit precedent). Idempotent.
IF COL_LENGTH('dbo.zSCP2_Item', 'InactiveDate') IS NULL
    ALTER TABLE dbo.zSCP2_Item ADD InactiveDate DATE NULL;
GO
IF COL_LENGTH('dbo.zSCP2_Item', 'InactiveReason') IS NULL
    ALTER TABLE dbo.zSCP2_Item ADD InactiveReason NVARCHAR(200) NULL;
GO
IF COL_LENGTH('dbo.zSCP2_Item', 'ReplacesItemKey') IS NULL
    ALTER TABLE dbo.zSCP2_Item ADD ReplacesItemKey BIGINT NULL;
GO
IF COL_LENGTH('dbo.zSCP2_Item', 'ReplacedDate') IS NULL
    ALTER TABLE dbo.zSCP2_Item ADD ReplacedDate DATE NULL;
GO
IF COL_LENGTH('dbo.zSCP2_Item', 'ReplaceFromPeriod') IS NULL
    ALTER TABLE dbo.zSCP2_Item ADD ReplaceFromPeriod INT NULL;
GO
-- a link written before ReplaceFromPeriod existed: the same rule, from the old machine's billing day
UPDATE n SET n.ReplaceFromPeriod =
    YEAR(DATEADD(MONTH, CASE WHEN DAY(n.ReplacedDate) <= ISNULL(COALESCE(o.BillingDayOverride, c.BillingDay), 31) THEN 1 ELSE 2 END, n.ReplacedDate)) * 100 +
    MONTH(DATEADD(MONTH, CASE WHEN DAY(n.ReplacedDate) <= ISNULL(COALESCE(o.BillingDayOverride, c.BillingDay), 31) THEN 1 ELSE 2 END, n.ReplacedDate))
FROM dbo.zSCP2_Item n
JOIN dbo.zSCP2_Item o ON o.ItemKey = n.ReplacesItemKey
LEFT JOIN dbo.zSCP2_Contract c ON c.ContractKey = o.ContractKey
WHERE n.ReplacesItemKey IS NOT NULL AND n.ReplacedDate IS NOT NULL AND n.ReplaceFromPeriod IS NULL;
GO
-- one machine is replaced by one machine
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_zSCP2_Item_ReplacesItemKey' AND object_id = OBJECT_ID('dbo.zSCP2_Item'))
    CREATE UNIQUE NONCLUSTERED INDEX UX_zSCP2_Item_ReplacesItemKey ON dbo.zSCP2_Item (ReplacesItemKey)
        INCLUDE (ReplacedDate) WHERE ReplacesItemKey IS NOT NULL;
GO
