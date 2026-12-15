/* Undo of 13_segamat_zones.sql (same book, holding the write lock): Pos / LineText of the PPD SEGAMAT members back from
   the FIRST backup of this book in ATP_MIG.dbo.fix20261215_zone. The consolidation Note keeps its added sentence. */
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET CONCAT_NULL_YIELDS_NULL ON; SET ARITHABORT ON;
SET NOCOUNT ON;
DECLARE @at datetime = (SELECT MIN(BackupAt) FROM ATP_MIG.dbo.fix20261215_zone WHERE Book = DB_NAME());
IF @at IS NULL BEGIN RAISERROR('no backup of this book in ATP_MIG.dbo.fix20261215_zone', 16, 1); RETURN; END
BEGIN TRAN;
UPDATE ci SET Pos = b.Pos, LineText = b.LineText
FROM dbo.zSCP2_RentalConsolItem ci JOIN ATP_MIG.dbo.fix20261215_zone b ON b.ConsolKey = ci.ConsolKey AND b.ItemKey = ci.ItemKey
WHERE b.BackupAt = @at AND b.Book = DB_NAME();
COMMIT;
PRINT 'undone';
