using System;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;

// Phase 3, step 2 -- the charge items of decision B (34 on the sheet, 35 with RA_15) (Jean's Migration Stock Codes + MIN_n / MR_PLO), created
// through AutoCount's own ItemDataAccess so every Item / ItemUOM row is what AutoCount itself would write.
// The list comes from ATP_MIG.dbo.stg_newitem: the "要新建的item" sheet, plus any RA_n a Master meter needs
// that the sheet lacks (02a_stage.sql; RA_15 on 05/12).
//   METER items -> group M001 (SalesCode 5002), no tax code (V8 meter lines carry none)
//   RA_n        -> group R004 (SalesCode 5005), tax SV-6 (exempt debtors get theirs from TaxExemption)
//   all         -> e-Invoice classification 022, not stock-controlled, no serial
// Re-runnable: an item that exists is left alone.
//
// Build:  csc /nologo /target:exe /platform:x64 /out:createitems.exe /r:"<AC>\AutoCount.dll"
//             /r:"<AC>\AutoCount.Accounting.dll" /r:System.Data.dll CreateItems.cs
// Run:    createitems.exe AED_ATPNEW --confirm        (needs 01_itemgroups.sql first)
static class CreateItems
{
    const string AC = @"C:\Program Files\AutoCount\Accounting 2.2";

    static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (s, a) =>
        {
            string p = Path.Combine(AC, new AssemblyName(a.Name).Name + ".dll");
            return File.Exists(p) ? Assembly.LoadFrom(p) : null;
        };
        if (args.Length < 2 || args[1] != "--confirm")
        {
            Console.WriteLine("usage: createitems.exe <book> --confirm");
            return 1;
        }
        try { return Run(args[0]); }
        catch (Exception ex) { Console.WriteLine("FATAL: " + ex); return 2; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Run(string book)
    {
        AutoCount.Data.DBSetting db = new AutoCount.Data.DBSetting(AutoCount.Data.DBServerType.SQL2000,
            "localhost,1433", "sa", "rs6663", book, false);
        AutoCount.Authentication.UserSession ses = new AutoCount.Authentication.UserSession(db);
        if (!AutoCount.Authentication.UserSession.CurrentUserSession.Login("ADMIN", "ADMIN"))
            throw new Exception("AutoCount login failed.");
        ses = AutoCount.Authentication.UserSession.CurrentUserSession;
        foreach (string g in new[] { "M001", "R004" })
            if (db.ExecuteScalar("SELECT ItemGroup FROM dbo.ItemGroup WHERE ItemGroup = ?", g) == null)
                throw new Exception("Item group " + g + " is missing -- run 01_itemgroups.sql first.");

        DataTable list = new DataTable();
        using (SqlConnection cn = new SqlConnection("Server=localhost,1433;Database=ATP_MIG;User Id=sa;Password=rs6663;"))
        using (SqlDataAdapter da = new SqlDataAdapter(
            "SELECT code, col AS descr, item_group, UOM AS uom, " +
            "Item_Type AS itype FROM dbo.stg_newitem ORDER BY src_row", cn))
            da.Fill(list);

        int made = 0, kept = 0;
        foreach (DataRow r in list.Rows)
        {
            string code = (string)r["code"];
            if (db.ExecuteScalar("SELECT ItemCode FROM dbo.Item WHERE ItemCode = ?", code) != null)
            { Console.WriteLine("  kept " + code); kept++; continue; }
            bool rental = code.StartsWith("RA_");
            string uom = r["uom"] == DBNull.Value || ((string)r["uom"]).Length == 0 ? (rental ? "MTH" : "PCS") : (string)r["uom"];
            string itype = r["itype"] == DBNull.Value ? "" : (string)r["itype"];

            AutoCount.Stock.Item.ItemDataAccess da = AutoCount.Stock.Item.ItemDataAccess.Create(ses, db);
            AutoCount.Stock.Item.ItemEntity it = da.NewItem();
            it.ItemCode = code;
            // No "( /36)" placeholder: the plug-in prints the ITEM's description on the line and adds its
            // own "(n/N)" counter, so the placeholder came out as "MONTHLY RENTAL ( /60) (36/60)" (phase 4).
            it.Description = System.Text.RegularExpressions.Regex.Replace((string)r["descr"], @"\s*\(\s*/\s*\d+\s*\)\s*$", "");
            it.ItemGroup = rental ? "R004" : "M001";
            if (itype.Length > 0 && db.ExecuteScalar("SELECT ItemType FROM dbo.ItemType WHERE ItemType = ?", itype) != null)
                it.ItemType = itype;
            if (it.UomCount > 0) it.GetUom(0).Uom = uom; else it.NewUom(uom, 1m);
            it.BaseUom = uom; it.SalesUom = uom; it.PurchaseUom = uom; it.ReportUom = uom;
            it.StockControl = false;
            it.HasSerialNo = false;
            it.IsActive = true;
            it.Classification = "022";
            if (rental) it.TaxCode = "SV-6";
            da.SaveData(it, "ADMIN");
            Console.WriteLine("  new  " + code.PadRight(8) + " " + it.ItemGroup + "  " + uom + "  " + (rental ? "SV-6" : "(no tax)"));
            made++;
        }
        Console.WriteLine(made + " created, " + kept + " already there.");
        return 0;
    }
}
