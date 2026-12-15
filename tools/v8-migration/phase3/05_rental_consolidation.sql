/* Phase 3, step 8: Rental Consolidation. ONLY after the plug-in build that has Rental Consolidation is installed in
   the book (its migrations add dbo.zSCP2_RentalConsol / zSCP2_RentalConsolItem), and after step 7
   (04_after_1_5_0_17.sql). RE-RUN IT AFTER EVERY PHASE-3 RELOAD: 03b re-creates the migrated contracts, items and
   meters, which takes the rental meters below away again and brings the two fake contracts back.
   27/11: run on the copy AED_ATPNEW_REPLAYRC. 15/12/2026: run on AED_ATPNEW_TEST and AED_ATPNEW (12:56, user "please proceed";
   60 rental meters added, both fake contracts inactive, 2 consolidations / 60 members; what it made is listed in
   ATP_MIG.dbo.fix20261215_rc; undo: 05_rental_consolidation_undo.sql).

   Why: two CSSI in Master Accounting are not machines. Their serial in the client Excel is "RENTAL". Each stands for
   the monthly rental of a fleet of real school machines, billed by hand as ONE rental invoice to the district office,
   while every machine's black / colour copies are billed to its own school:

   * CSSI 00002136 "PPD MERSING" -> 3000-A0150 (PEJABAT PENDIDIKAN DAERAH MERSING). MR2610.0003 (20/10/2026):
     26 lines "MONTHLY RENTAL (20/24) <school>" x 240.78 = 6,260.28, RA-24MTH, SV-EB2B6. The 26 machines are
     CSSI 00002103 - 00002128: 24 single contracts (debtors 3000-A0151 ... A0174) and CSSI 3639 (00002117 +
     00002118, debtor A0150). Agreement PDPMDG.IP.400-6/2/2 (SO 00001543, DO 2726-2751), 1/3/2025 - 28/2/2027,
     24 months, accrual (MR2503.0169 is 1/24, so October 2026 is 20/24).
   * CSSI 00002135 "ZONE C / ZONE D" -> 3000-A0113 (PEJABAT PENDIDIKAN DAERAH SEGAMAT). MR2610.0002 (20/10/2026):
     "MONTHLY RENTAL (21/36) ZONE D" 19 x 131.0679 = 2,490.29 and "... ZONE C" 15 x 131.0679 = 1,966.02,
     4,456.31, RA-36MTH, SV-EB2B6. The 34 machines are agreement PPDSGMT.SP.400-5/8/6 (SO 00001525, DO 2683-2717):
     CSSI 00002051 - 00002085 without 00002053 (terminated, replaced by 00003205 in contract CSSI 3635) and without
     00002076 (another customer), plus 00003205. 1/2/2025 - 31/1/2028, 36 months, accrual (Oct 2026 = 21/36).
     Which machine is in which zone is recorded nowhere, so this consolidation prints ONE total line (34 x 131.0679
     = 4,456.31) instead of Master Accounting's two zone lines. The 240.78 on the fake 00002135 meter is the Mersing
     price copied by mistake in Master Accounting (meter 5516, made 13 minutes before Mersing's 5517).
   Neither the machines nor anything else in Master Accounting holds a rental per machine -- only the invoice does.

   What it does, per consolidation:
     1. gives each member machine its rental meter (the existing meter type: RA_24 at 240.78 from 1/3/2025 for 24
        months; RA_36 at 131.0679 from 1/2/2025 for 36 months; accrual). A machine that already has that rental meter
        is set to those terms; one that has a DIFFERENT rental meter stops the script (check it by hand);
     2. deactivates the fake contract and its item (CSSI 00002136 / CSSI 00002135) -- kept for the trail, not billed;
     3. creates / updates the consolidation (code = the fake CSSI, so it traces to Master Accounting; the customer; the
        agreement as Ref; billing day 20 like the Master Accounting invoices) and replaces its members, in Master
        Accounting's line order with Master Accounting's own line text for Mersing;
     4. checks that the customer's Tax Exemption for the rental item gives SV-EB2B6, as on the Master Accounting
        invoices, and stops if it does not.
   The 24 Mersing / 33 Segamat single contracts and CSSI 3639 / CSSI 3635 stay as they are: their copies are billed
   to their own customers. Only the rental moves to the consolidation's invoice (ScpRentalConsol.Consolidate).

   Run (sqlcmd; BOOK must be the database you connect to; -I for the meter indexes):
     sqlcmd -S localhost -U sa -P ... -d AED_ATPNEW -v BOOK=AED_ATPNEW -I -b -i phase3\05_rental_consolidation.sql
   Refuses unless DB_NAME() = BOOK, BOOK is AED_ATPNEW or a copy of it (AED_ATPNEW_*), and the Rental Consolidation
   tables exist. One transaction; running it twice changes nothing the second time.
*/
:on error exit
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET ARITHABORT ON; SET CONCAT_NULL_YIELDS_NULL ON;   -- sqlcmd defaults QUOTED_IDENTIFIER OFF; the meter tables have indexes that need these
IF DB_NAME() <> N'$(BOOK)'
    THROW 50000, 'Wrong book: connect (-d) to the book you name in -v BOOK=...', 1;
IF N'$(BOOK)' <> N'AED_ATPNEW' AND N'$(BOOK)' NOT LIKE N'AED[_]ATPNEW[_]%'
    THROW 50001, 'BOOK must be AED_ATPNEW or a copy of it (AED_ATPNEW_...)', 1;
IF OBJECT_ID('dbo.zSCP2_RentalConsol', 'U') IS NULL OR OBJECT_ID('dbo.zSCP2_RentalConsolItem', 'U') IS NULL
    THROW 50002, 'No Rental Consolidation tables: install the plug-in build with Rental Consolidation (its migrations) first', 1;
GO
-- Every batch checks the book again (a client that ignores ":on error exit" goes on to the next batch).
SET XACT_ABORT ON;
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET ARITHABORT ON; SET CONCAT_NULL_YIELDS_NULL ON;
IF DB_NAME() <> N'$(BOOK)' OR (N'$(BOOK)' <> N'AED_ATPNEW' AND N'$(BOOK)' NOT LIKE N'AED[_]ATPNEW[_]%')
    THROW 50000, 'Wrong book', 1;
IF OBJECT_ID('dbo.zSCP2_RentalConsol', 'U') IS NULL OR OBJECT_ID('dbo.zSCP2_RentalConsolItem', 'U') IS NULL
    THROW 50002, 'install the plug-in build with Rental Consolidation first', 1;

DECLARE @c TABLE (code nvarchar(30) PRIMARY KEY, name nvarchar(100), debtor nvarchar(12), refno nvarchar(30), billing_day int,
                  line_mode char(1), note nvarchar(500), meter_type nvarchar(40), rate decimal(18,6), start_date date,
                  months int, basis char(1), tax nvarchar(14));
INSERT @c VALUES
 (N'CSSI 00002136', N'PPD MERSING', N'3000-A0150', N'PDPMDG.IP.400-6/2/2', 20, 'M',
  N'Master Accounting CSSI 00002136 (serial RENTAL, not a machine): MR2610.0003, 26 x 240.78. Phase 3 step 05.',
  N'RA_24', 240.78, '2025-03-01', 24, 'A', N'SV-EB2B6'),
 (N'CSSI 00002135', N'PPD SEGAMAT (ZONE C & D)', N'3000-A0113', N'PPDSGMT.SP.400-5/8/6', 20, 'T',
  N'Master Accounting CSSI 00002135 (serial RENTAL, not a machine): MR2610.0002, ZONE D 19 + ZONE C 15 x 131.0679. Zones not recorded per machine: one total line. Phase 3 step 05.',
  N'RA_36', 131.0679, '2025-02-01', 36, 'A', N'SV-EB2B6');

-- the members, in Master Accounting's line order; Mersing's line text is MR2610.0003's own (incl. its "JAMALUANG")
DECLARE @m TABLE (code nvarchar(30), tag nvarchar(50), pos int, line_text nvarchar(60) NULL, ItemKey bigint NULL,
                  PRIMARY KEY (code, tag));
INSERT @m (code, tag, pos, line_text) VALUES
 (N'CSSI 00002136', N'CSSI 00002117',  1, N'PPD MERSING'),
 (N'CSSI 00002136', N'CSSI 00002118',  2, N'PPD MERSING'),
 (N'CSSI 00002136', N'CSSI 00002115',  3, N'SJKC JAMALUANG'),
 (N'CSSI 00002136', N'CSSI 00002104',  4, N'SK TENGGAROH 3'),
 (N'CSSI 00002136', N'CSSI 00002112',  5, N'SK TENGGAROH 5'),
 (N'CSSI 00002136', N'CSSI 00002103',  6, N'SK TENGGAROH 6'),
 (N'CSSI 00002136', N'CSSI 00002114',  7, N'SK TENGGAROH 2'),
 (N'CSSI 00002136', N'CSSI 00002128',  8, N'SK BANDAR ENDAU'),
 (N'CSSI 00002136', N'CSSI 00002121',  9, N'SK NITAR 2'),
 (N'CSSI 00002136', N'CSSI 00002110', 10, N'SK SRI MERSING'),
 (N'CSSI 00002136', N'CSSI 00002107', 11, N'SK KEM ISKANDAR'),
 (N'CSSI 00002136', N'CSSI 00002119', 12, N'SK BANDAR MERSING'),
 (N'CSSI 00002136', N'CSSI 00002120', 13, N'SK PENYABONG'),
 (N'CSSI 00002136', N'CSSI 00002126', 14, N'SK PUSAT AIR TAWAR'),
 (N'CSSI 00002136', N'CSSI 00002125', 15, N'SK SAWAH DATO'),
 (N'CSSI 00002136', N'CSSI 00002123', 16, N'SK MERSING KANAN'),
 (N'CSSI 00002136', N'CSSI 00002106', 17, N'SK SRI PANTAI'),
 (N'CSSI 00002136', N'CSSI 00002109', 18, N'PEJABAT SEKOLAH-SEKOLAH PULAU & PENDALAMAN'),
 (N'CSSI 00002136', N'CSSI 00002124', 19, N'SMK MERSING'),
 (N'CSSI 00002136', N'CSSI 00002108', 20, N'SMK SRI MERSING'),
 (N'CSSI 00002136', N'CSSI 00002116', 21, N'SMK ANJUNG BATU'),
 (N'CSSI 00002136', N'CSSI 00002127', 22, N'SMK UNGKU HUSIN'),
 (N'CSSI 00002136', N'CSSI 00002113', 23, N'SMK TAN SRI ABDUL KADIR'),
 (N'CSSI 00002136', N'CSSI 00002105', 24, N'SMK FELDA TENGGAROH'),
 (N'CSSI 00002136', N'CSSI 00002122', 25, N'SMK NITAR'),
 (N'CSSI 00002136', N'CSSI 00002111', 26, N'SM AGAMA AL-KHAIRAH');
INSERT @m (code, tag, pos) VALUES
 (N'CSSI 00002135', N'CSSI 00002051',  1), (N'CSSI 00002135', N'CSSI 00002052',  2), (N'CSSI 00002135', N'CSSI 00003205',  3),
 (N'CSSI 00002135', N'CSSI 00002054',  4), (N'CSSI 00002135', N'CSSI 00002055',  5), (N'CSSI 00002135', N'CSSI 00002056',  6),
 (N'CSSI 00002135', N'CSSI 00002057',  7), (N'CSSI 00002135', N'CSSI 00002058',  8), (N'CSSI 00002135', N'CSSI 00002059',  9),
 (N'CSSI 00002135', N'CSSI 00002060', 10), (N'CSSI 00002135', N'CSSI 00002061', 11), (N'CSSI 00002135', N'CSSI 00002062', 12),
 (N'CSSI 00002135', N'CSSI 00002063', 13), (N'CSSI 00002135', N'CSSI 00002064', 14), (N'CSSI 00002135', N'CSSI 00002065', 15),
 (N'CSSI 00002135', N'CSSI 00002066', 16), (N'CSSI 00002135', N'CSSI 00002067', 17), (N'CSSI 00002135', N'CSSI 00002068', 18),
 (N'CSSI 00002135', N'CSSI 00002069', 19), (N'CSSI 00002135', N'CSSI 00002070', 20), (N'CSSI 00002135', N'CSSI 00002071', 21),
 (N'CSSI 00002135', N'CSSI 00002072', 22), (N'CSSI 00002135', N'CSSI 00002073', 23), (N'CSSI 00002135', N'CSSI 00002074', 24),
 (N'CSSI 00002135', N'CSSI 00002075', 25), (N'CSSI 00002135', N'CSSI 00002077', 26), (N'CSSI 00002135', N'CSSI 00002078', 27),
 (N'CSSI 00002135', N'CSSI 00002079', 28), (N'CSSI 00002135', N'CSSI 00002080', 29), (N'CSSI 00002135', N'CSSI 00002081', 30),
 (N'CSSI 00002135', N'CSSI 00002082', 31), (N'CSSI 00002135', N'CSSI 00002083', 32), (N'CSSI 00002135', N'CSSI 00002084', 33),
 (N'CSSI 00002135', N'CSSI 00002085', 34);

DECLARE @n int, @msg nvarchar(2000);

/* checks first: nothing is written unless every machine, customer, meter type and tax code is as expected */
IF (SELECT COUNT(*) FROM @m WHERE code = N'CSSI 00002136') <> 26 OR (SELECT COUNT(*) FROM @m WHERE code = N'CSSI 00002135') <> 34
    THROW 50003, 'member list: expected 26 Mersing and 34 Segamat machines', 1;
UPDATE m SET ItemKey = i.ItemKey
FROM @m m
JOIN dbo.zSCP2_Item i ON i.ServiceItemNo = m.tag
JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey
WHERE c.CreatedBy = N'MIGRATION' AND ISNULL(i.Inactive,'N') = 'N' AND ISNULL(c.Inactive,'N') = 'N';
SELECT @msg = STRING_AGG(tag, N', ') FROM @m WHERE ItemKey IS NULL;
IF @msg IS NOT NULL
    BEGIN SET @msg = N'machine(s) not found as one active migrated machine: ' + @msg; THROW 50004, @msg, 1; END;
IF EXISTS (SELECT ItemKey FROM @m GROUP BY ItemKey HAVING COUNT(*) > 1)
    THROW 50005, 'a machine is listed twice', 1;
IF EXISTS (SELECT tag FROM @m m JOIN dbo.zSCP2_Item i ON i.ServiceItemNo = m.tag GROUP BY tag HAVING COUNT(*) > 1)
    THROW 50006, 'a member CSSI exists more than once in the book', 1;
SELECT @msg = STRING_AGG(c.debtor, N', ') FROM @c c WHERE NOT EXISTS (SELECT 1 FROM dbo.Debtor d WHERE d.AccNo = c.debtor);
IF @msg IS NOT NULL BEGIN SET @msg = N'customer(s) missing: ' + @msg; THROW 50007, @msg, 1; END;
SELECT @msg = STRING_AGG(c.meter_type, N', ') FROM @c c
WHERE NOT EXISTS (SELECT 1 FROM dbo.zSCP_MeterType t WHERE t.MeterTypeCode = c.meter_type AND t.IsFlatCharge = 'Y'
                  AND ISNULL(t.IsRentalWaive,'N') = 'N' AND t.DefaultRole = 'RENTAL' AND t.Inactive = 'N'
                  AND ISNULL(NULLIF(t.ACItemCode, N''), t.StockCode) = c.meter_type);
IF @msg IS NOT NULL BEGIN SET @msg = N'rental meter type(s) missing or not a flat rental billed on its own item: ' + @msg; THROW 50008, @msg, 1; END;
-- the line tax the plug-in will use (ScpLineTax: the customer's Tax Exemption for the item first)
SELECT @msg = STRING_AGG(c.debtor + N' / ' + c.meter_type + N' = ' + ISNULL(x.TaxCode, N'(no Tax Exemption row)'), N', ')
FROM @c c LEFT JOIN dbo.TaxExemption x ON x.AccNo = c.debtor AND x.ItemCode = c.meter_type
WHERE ISNULL(x.TaxCode, N'') <> c.tax;
IF @msg IS NOT NULL BEGIN SET @msg = N'Tax Exemption does not give SV-EB2B6 (as Master Accounting): ' + @msg; THROW 50009, @msg, 1; END;
-- a machine with another rental meter than the one it should get: by hand
SELECT @msg = STRING_AGG(m.tag + N' (' + im.MeterTypeCode + N')', N', ')
FROM @m m JOIN @c c ON c.code = m.code
JOIN dbo.zSCP2_ItemMeter im ON im.ItemKey = m.ItemKey
JOIN dbo.zSCP_MeterType t ON t.MeterTypeCode = im.MeterTypeCode
WHERE t.IsFlatCharge = 'Y' AND ISNULL(t.IsRentalWaive,'N') = 'N' AND UPPER(ISNULL(im.MeterRole,'')) IN ('RENTAL','NA','')
  AND (UPPER(im.MeterRole) = 'RENTAL' OR im.MeterTypeCode LIKE N'RA%') AND im.MeterTypeCode <> c.meter_type;
IF @msg IS NOT NULL BEGIN SET @msg = N'member machine(s) already have another rental meter: ' + @msg; THROW 50010, @msg, 1; END;
-- the machine is in another consolidation
SELECT @msg = STRING_AGG(m.tag + N' in ' + rc.ConsolCode, N', ')
FROM @m m JOIN dbo.zSCP2_RentalConsolItem ci ON ci.ItemKey = m.ItemKey
JOIN dbo.zSCP2_RentalConsol rc ON rc.ConsolKey = ci.ConsolKey
WHERE rc.ConsolCode <> m.code;
IF @msg IS NOT NULL BEGIN SET @msg = N'member machine(s) already in another consolidation: ' + @msg; THROW 50011, @msg, 1; END;

BEGIN TRAN;

/* 1. each member machine's rental meter */
UPDATE im SET ChargesRate = c.rate, MinimumCharges = 0, MeterRole = 'RENTAL', RentalStartDate = c.start_date,
              RentalMonths = c.months, RentalBasis = c.basis, FOCQty = 0, RebateQtyInPercent = 0, MeterMultiPriceCode = N'',
              LastModified = GETDATE()
FROM dbo.zSCP2_ItemMeter im
JOIN @m m ON m.ItemKey = im.ItemKey
JOIN @c c ON c.code = m.code AND c.meter_type = im.MeterTypeCode
WHERE NOT (im.ChargesRate = c.rate AND im.MinimumCharges = 0 AND im.MeterRole = 'RENTAL' AND im.RentalStartDate = c.start_date
           AND im.RentalMonths = c.months AND im.RentalBasis = c.basis AND im.FOCQty = 0 AND im.RebateQtyInPercent = 0
           AND im.MeterMultiPriceCode = N'');
PRINT CONCAT('rental meters set to the agreed terms: ', @@ROWCOUNT);
INSERT dbo.zSCP2_ItemMeter (ItemKey, MeterTypeCode, MeterRole, MinimumCharges, ChargesRate, MeterMultiPriceCode, RebateQtyInPercent,
                            FOCQty, InitialReading, LastModified, MachineSerialNo, Description, RentalStartDate, RentalMonths, RentalBasis)
SELECT m.ItemKey, c.meter_type, 'RENTAL', 0, c.rate, N'', 0, 0, 0, GETDATE(), N'',
       REPLACE(t.Description, N'( /', N'(   /'), c.start_date, c.months, c.basis
FROM @m m JOIN @c c ON c.code = m.code
JOIN dbo.zSCP_MeterType t ON t.MeterTypeCode = c.meter_type
WHERE NOT EXISTS (SELECT 1 FROM dbo.zSCP2_ItemMeter im WHERE im.ItemKey = m.ItemKey AND im.MeterTypeCode = c.meter_type);
PRINT CONCAT('rental meters added: ', @@ROWCOUNT);

/* 2. the fake contracts: kept for the trail, not billed */
UPDATE ct SET Inactive = 'Y', InactiveDate = CAST(GETDATE() AS date),
              InactiveReason = N'Not a machine: rental of consolidation ' + c.code + N' ' + c.name + N' (phase 3 step 05)'
FROM dbo.zSCP2_Contract ct JOIN @c c ON c.code = ct.ContractNo
WHERE ct.CreatedBy = N'MIGRATION' AND ISNULL(ct.Inactive,'N') <> 'Y';
PRINT CONCAT('fake contracts deactivated: ', @@ROWCOUNT);
UPDATE i SET Inactive = 'Y'
FROM dbo.zSCP2_Item i JOIN dbo.zSCP2_Contract ct ON ct.ContractKey = i.ContractKey JOIN @c c ON c.code = ct.ContractNo
WHERE ct.CreatedBy = N'MIGRATION' AND i.ServiceItemNo = c.code AND ISNULL(i.Inactive,'N') <> 'Y';
PRINT CONCAT('fake items deactivated: ', @@ROWCOUNT);

/* 3. the consolidations and their members */
UPDATE rc SET ConsolName = c.name, DebtorCode = c.debtor, RefNo = c.refno, BillingDay = c.billing_day, LineMode = c.line_mode,
              Active = 'Y', Note = c.note, ModifiedBy = N'MIGRATION', ModifiedAt = GETDATE()
FROM dbo.zSCP2_RentalConsol rc JOIN @c c ON c.code = rc.ConsolCode
WHERE NOT (rc.ConsolName = c.name AND rc.DebtorCode = c.debtor AND rc.RefNo = c.refno AND ISNULL(rc.BillingDay, -1) = c.billing_day
           AND rc.LineMode = c.line_mode AND rc.Active = 'Y' AND ISNULL(rc.Note, N'') = c.note);
PRINT CONCAT('consolidations updated: ', @@ROWCOUNT);
INSERT dbo.zSCP2_RentalConsol (ConsolCode, ConsolName, DebtorCode, RefNo, BillingDay, LineMode, Active, Note, CreatedBy, CreatedAt)
SELECT c.code, c.name, c.debtor, c.refno, c.billing_day, c.line_mode, 'Y', c.note, N'MIGRATION', GETDATE()
FROM @c c WHERE NOT EXISTS (SELECT 1 FROM dbo.zSCP2_RentalConsol rc WHERE rc.ConsolCode = c.code);
PRINT CONCAT('consolidations added: ', @@ROWCOUNT);
-- members: exactly the list (a re-run leaves them as they are)
DELETE ci FROM dbo.zSCP2_RentalConsolItem ci JOIN dbo.zSCP2_RentalConsol rc ON rc.ConsolKey = ci.ConsolKey
JOIN @c c ON c.code = rc.ConsolCode
WHERE NOT EXISTS (SELECT 1 FROM @m m WHERE m.code = rc.ConsolCode AND m.ItemKey = ci.ItemKey
                  AND m.pos = ci.Pos AND ISNULL(m.line_text, N'') = ISNULL(ci.LineText, N''));
PRINT CONCAT('members removed / changed: ', @@ROWCOUNT);
INSERT dbo.zSCP2_RentalConsolItem (ConsolKey, ItemKey, Pos, LineText)
SELECT rc.ConsolKey, m.ItemKey, m.pos, m.line_text
FROM @m m JOIN dbo.zSCP2_RentalConsol rc ON rc.ConsolCode = m.code
WHERE NOT EXISTS (SELECT 1 FROM dbo.zSCP2_RentalConsolItem ci WHERE ci.ConsolKey = rc.ConsolKey AND ci.ItemKey = m.ItemKey);
PRINT CONCAT('members added: ', @@ROWCOUNT);

COMMIT;

/* 4. the result: what each consolidation will bill for October 2026 */
SELECT rc.ConsolCode, rc.ConsolName, rc.DebtorCode, rc.RefNo, rc.BillingDay, rc.LineMode,
       COUNT(*) AS machines, COUNT(DISTINCT i.ContractKey) AS contracts, MIN(im.MeterTypeCode) AS meter_type,
       SUM(im.ChargesRate) AS monthly_rental, x.TaxCode,
       MIN(DATEDIFF(MONTH, im.RentalStartDate, '2026-10-01') + 1) AS oct_n, MAX(im.RentalMonths) AS N
FROM dbo.zSCP2_RentalConsol rc
JOIN dbo.zSCP2_RentalConsolItem ci ON ci.ConsolKey = rc.ConsolKey
JOIN dbo.zSCP2_Item i ON i.ItemKey = ci.ItemKey
JOIN dbo.zSCP2_ItemMeter im ON im.ItemKey = i.ItemKey AND im.MeterRole = 'RENTAL'
LEFT JOIN dbo.TaxExemption x ON x.AccNo = rc.DebtorCode AND x.ItemCode = im.MeterTypeCode
WHERE rc.ConsolCode IN (N'CSSI 00002136', N'CSSI 00002135')
GROUP BY rc.ConsolCode, rc.ConsolName, rc.DebtorCode, rc.RefNo, rc.BillingDay, rc.LineMode, x.TaxCode;
SELECT ContractNo, DebtorCode, Inactive, InactiveReason FROM dbo.zSCP2_Contract WHERE ContractNo IN (N'CSSI 00002136', N'CSSI 00002135');
GO
