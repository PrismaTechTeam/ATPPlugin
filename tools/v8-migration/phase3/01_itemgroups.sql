/* Phase 3, step 1 -- the two item groups the new charge items post through (run in AED_ATPNEW; NOT run yet).
   AutoCount takes a line's sales account from the item group's SalesCode; without one it falls back to 5000.
   V8 posted meter lines to 5002 and rentals to 5005 (MR2610: 3,081 + 1,309 lines). Group codes are max 8 chars;
   M001 and R004 are free in AED_ATPNEW (it has C001 D001 I001 P001 P002 R001 R002 R003 S001 T001 T002). */
IF DB_NAME() NOT IN ('AED_ATPNEW') THROW 50000, 'Run in AED_ATPNEW', 1;
IF NOT EXISTS (SELECT 1 FROM dbo.ItemGroup WHERE ItemGroup = 'M001')
    INSERT dbo.ItemGroup (ItemGroup, Description, SalesCode, LastUpdate, Guid)
    VALUES ('M001', N'METER READING (PLUG-IN)', '5002', 0, NEWID());
IF NOT EXISTS (SELECT 1 FROM dbo.ItemGroup WHERE ItemGroup = 'R004')
    INSERT dbo.ItemGroup (ItemGroup, Description, SalesCode, LastUpdate, Guid)
    VALUES ('R004', N'RENTAL (PLUG-IN)', '5005', 0, NEWID());
SELECT ItemGroup, Description, SalesCode FROM dbo.ItemGroup WHERE ItemGroup IN ('M001', 'R004');
