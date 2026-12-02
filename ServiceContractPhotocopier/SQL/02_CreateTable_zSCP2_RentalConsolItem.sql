SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

-- Rental Consolidation (members): the machines whose rental bills on the consolidation's invoice.
-- A machine can be in ONE consolidation only (unique ItemKey) -- its rent cannot go out on two
-- invoices. Members may come from different contracts and different customers.
--
--   Pos       print order on the invoice
--   LineText  what the machine's rental line says after "MONTHLY RENTAL (n/N)" -- Master Accounting's
--             own wording ("SK TENGGAROH 3"). NULL / '' = the machine's own customer's name.
--
-- Deleting the consolidation removes its members; deleting a machine removes its membership.
IF OBJECT_ID('dbo.zSCP2_RentalConsolItem', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.zSCP2_RentalConsolItem (
        ConsolKey   BIGINT         NOT NULL,
        ItemKey     BIGINT         NOT NULL,
        Pos         INT            NOT NULL CONSTRAINT DF_zSCP2_RentalConsolItem_Pos DEFAULT(0),
        LineText    NVARCHAR(60)   NULL,
        CONSTRAINT PK_zSCP2_RentalConsolItem PRIMARY KEY (ConsolKey, ItemKey),
        CONSTRAINT FK_zSCP2_RentalConsolItem_Consol FOREIGN KEY (ConsolKey)
            REFERENCES dbo.zSCP2_RentalConsol (ConsolKey) ON DELETE CASCADE,
        CONSTRAINT FK_zSCP2_RentalConsolItem_Item FOREIGN KEY (ItemKey)
            REFERENCES dbo.zSCP2_Item (ItemKey) ON DELETE CASCADE
    );
    CREATE UNIQUE INDEX UX_zSCP2_RentalConsolItem_Item ON dbo.zSCP2_RentalConsolItem (ItemKey);
END
GO
