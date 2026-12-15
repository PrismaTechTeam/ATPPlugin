/* 13_segamat_zones.sql -- run on AED_ATPNEW (or a copy) with sqlcmd -I -b, holding C:\Dev\ATPNEW_WRITE_LOCK.txt. After step 8 (05).

   15/12/2026, user: "\\192.168.1.191\Shared - please read the Pejabat PPD excel, please assign the zone"
   (Pejabatan Pendidikan Daerah (PPD).xlsx, sheet PPD SEGAMAT: Branch "ZON D_..." / "ZON C_...").
   Master bills the PPD SEGAMAT rental (CSSI 00002135) on ONE invoice with TWO lines: MR2612.0002
   "MONTHLY RENTAL (23/36) ZONE D" 19 x 131.0679 = 2,490.29 and "... ZONE C" 15 x 131.0679 = 1,966.02. Step 05 made the
   consolidation one total line (zones were not known per machine). The sheet lists 33 machines (18 D, 15 C); the 34th,
   CSSI 00003205 SK KAMPUNG TENANG (XZL02057), replaced CSSI 00002053 (Zone D, terminated 09/2026) -> ZONE D, giving
   Master's 19 / 15.
   Sets each member's LineText = its zone and Pos = ZONE D first (Master's order), each zone by CSSI. With the plug-in
   build that folds a 'T' consolidation per line text (ScpInvoiceLayout.FoldKey + ConsolLineGroup, 15/12/2026) the
   invoice prints the two zone lines; an older build ignores LineText in 'T' mode (still one total line, same amount).
   Guards: the consolidation exists, its members are exactly these 34 machines with these serials.
   Backup: ATP_MIG.dbo.fix20261215_zone (Book, ItemKey, old Pos, old LineText). Re-runnable. Undo: 13_segamat_zones_undo.sql */
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET CONCAT_NULL_YIELDS_NULL ON; SET ARITHABORT ON;
SET NOCOUNT ON;
DECLARE @z TABLE (ServiceItemNo nvarchar(100) PRIMARY KEY, Serial nvarchar(50), Zone nvarchar(60), Pos int);
INSERT @z VALUES
    (N'CSSI 00002051', N'XLA01947', N'ZONE D', 1),
    (N'CSSI 00002052', N'WHJ04880', N'ZONE D', 2),
    (N'CSSI 00002054', N'WHJ02611', N'ZONE D', 3),
    (N'CSSI 00002055', N'XVB01057', N'ZONE D', 4),
    (N'CSSI 00002056', N'WHJ02613', N'ZONE D', 5),
    (N'CSSI 00002057', N'WHJ04862', N'ZONE D', 6),
    (N'CSSI 00002058', N'XLA02048', N'ZONE D', 7),
    (N'CSSI 00002059', N'WHL11415', N'ZONE D', 8),
    (N'CSSI 00002060', N'WHL02119', N'ZONE D', 9),
    (N'CSSI 00002061', N'WHL02843', N'ZONE D', 10),
    (N'CSSI 00002062', N'WHL00637', N'ZONE D', 11),
    (N'CSSI 00002063', N'WHL02612', N'ZONE D', 12),
    (N'CSSI 00002064', N'XME06166', N'ZONE D', 13),
    (N'CSSI 00002065', N'2JC05585', N'ZONE D', 14),
    (N'CSSI 00002066', N'XVC00701', N'ZONE D', 15),
    (N'CSSI 00002067', N'XME02179', N'ZONE D', 16),
    (N'CSSI 00002068', N'WHL00544', N'ZONE D', 17),
    (N'CSSI 00002069', N'2JC13058', N'ZONE D', 18),
    (N'CSSI 00003205', N'XZL02057', N'ZONE D', 19),
    (N'CSSI 00002070', N'2JC07596', N'ZONE C', 20),
    (N'CSSI 00002071', N'XVC04341', N'ZONE C', 21),
    (N'CSSI 00002072', N'WHL09131', N'ZONE C', 22),
    (N'CSSI 00002073', N'XME02171', N'ZONE C', 23),
    (N'CSSI 00002074', N'WHL09266', N'ZONE C', 24),
    (N'CSSI 00002075', N'XVC12412', N'ZONE C', 25),
    (N'CSSI 00002077', N'WHL09341', N'ZONE C', 26),
    (N'CSSI 00002078', N'WHL11958', N'ZONE C', 27),
    (N'CSSI 00002079', N'XVC02919', N'ZONE C', 28),
    (N'CSSI 00002080', N'XVC04541', N'ZONE C', 29),
    (N'CSSI 00002081', N'XVC04383', N'ZONE C', 30),
    (N'CSSI 00002082', N'WHL09318', N'ZONE C', 31),
    (N'CSSI 00002083', N'XVC04241', N'ZONE C', 32),
    (N'CSSI 00002084', N'2JC01839', N'ZONE C', 33),
    (N'CSSI 00002085', N'XME05107', N'ZONE C', 34);
DECLARE @ck bigint = (SELECT ConsolKey FROM dbo.zSCP2_RentalConsol WHERE ConsolCode = N'CSSI 00002135');
IF @ck IS NULL BEGIN RAISERROR('consolidation CSSI 00002135 (PPD SEGAMAT) not found - run step 05 first', 16, 1); RETURN; END
DECLARE @m TABLE (ItemKey bigint PRIMARY KEY, ServiceItemNo nvarchar(100), Serial nvarchar(50), Pos int, LineText nvarchar(200));
INSERT @m SELECT ci.ItemKey, i.ServiceItemNo, i.SerialNumber, ci.Pos, ci.LineText
FROM dbo.zSCP2_RentalConsolItem ci JOIN dbo.zSCP2_Item i ON i.ItemKey = ci.ItemKey WHERE ci.ConsolKey = @ck;
IF (SELECT COUNT(*) FROM @m) <> 34 OR (SELECT COUNT(*) FROM @m m JOIN @z z ON z.ServiceItemNo = m.ServiceItemNo AND z.Serial = m.Serial) <> 34
BEGIN RAISERROR('PPD SEGAMAT members are not exactly the 34 machines of the zone list - check by hand', 16, 1); RETURN; END
IF NOT EXISTS (SELECT 1 FROM @m m JOIN @z z ON z.ServiceItemNo = m.ServiceItemNo WHERE ISNULL(m.LineText, N'') <> z.Zone OR m.Pos <> z.Pos)
BEGIN PRINT 'already done: PPD SEGAMAT members carry ZONE D (19) / ZONE C (15)'; RETURN; END

IF OBJECT_ID('ATP_MIG.dbo.fix20261215_zone') IS NULL
    CREATE TABLE ATP_MIG.dbo.fix20261215_zone (BackupAt datetime NOT NULL, Book sysname NOT NULL, ConsolKey bigint NOT NULL,
                                               ItemKey bigint NOT NULL, Pos int NULL, LineText nvarchar(200) NULL);
INSERT ATP_MIG.dbo.fix20261215_zone SELECT GETDATE(), DB_NAME(), @ck, ItemKey, Pos, LineText FROM @m;

BEGIN TRAN;
UPDATE ci SET Pos = z.Pos, LineText = z.Zone
FROM dbo.zSCP2_RentalConsolItem ci JOIN @m m ON m.ItemKey = ci.ItemKey JOIN @z z ON z.ServiceItemNo = m.ServiceItemNo
WHERE ci.ConsolKey = @ck;
UPDATE dbo.zSCP2_RentalConsol SET ModifiedBy = N'MIGRATION', ModifiedAt = GETDATE(),
       Note = CAST(Note AS nvarchar(max)) + N' 15/12/2026: zones per machine from the customer sheet (Pejabatan Pendidikan Daerah (PPD).xlsx; CSSI 00003205 = ZONE D, replaces 00002053): ZONE D 19, ZONE C 15, one total line per zone as MR2612.0002.'
WHERE ConsolKey = @ck AND CAST(Note AS nvarchar(max)) NOT LIKE N'%zones per machine%';
COMMIT;
PRINT 'done';
SELECT ci.LineText AS Zone, COUNT(*) AS machines, MIN(ci.Pos) AS first_pos, MAX(ci.Pos) AS last_pos
FROM dbo.zSCP2_RentalConsolItem ci WHERE ci.ConsolKey = @ck GROUP BY ci.LineText ORDER BY MIN(ci.Pos);
