using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using AutoCount.Data;

// Where an invoice document's build time goes (AED_ATPNEW_REPLAY only; nothing is saved).
internal static class Prof
{
    private const string AC = @"C:\Program Files\AutoCount\Accounting 2.2";
    private const string PLUGIN_DIR = @"C:\Dev\Plugin\ATP\ServiceContractPhotocopier\bin\Debug";

    [STAThread]
    private static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object s, ResolveEventArgs a)
        {
            string n = new AssemblyName(a.Name).Name;
            string p = Path.Combine(PLUGIN_DIR, n + ".dll");
            if (File.Exists(p)) return Assembly.LoadFrom(p);
            p = Path.Combine(AC, n + ".dll");
            return File.Exists(p) ? Assembly.LoadFrom(p) : null;
        };
        try { Run(); return 0; } catch (Exception ex) { Console.WriteLine("FATAL " + ex); return 2; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run()
    {
        DBSetting db = new DBSetting(DBServerType.SQL2000, "localhost,1433", "sa", "rs6663", "AED_ATPNEW_REPLAY", false);
        new AutoCount.Authentication.UserSession(db);
        AutoCount.Authentication.UserSession.CurrentUserSession.Login("ADMIN", "ADMIN");
        AutoCount.Invoicing.Sales.Invoice.InvoiceCommand shared =
            AutoCount.Invoicing.Sales.Invoice.InvoiceCommand.Create(AutoCount.Authentication.UserSession.CurrentUserSession, db);
        for (int i = 0; i < 3; i++)
        {
            Stopwatch sw = Stopwatch.StartNew();
            AutoCount.Invoicing.Sales.Invoice.InvoiceCommand cmd =
                AutoCount.Invoicing.Sales.Invoice.InvoiceCommand.Create(AutoCount.Authentication.UserSession.CurrentUserSession, db);
            long tCreate = sw.ElapsedMilliseconds;
            AutoCount.Invoicing.Sales.Invoice.Invoice doc = cmd.AddNew();
            long tAdd = sw.ElapsedMilliseconds;
            doc.DebtorCode = "3000-C0011";
            long tDeb = sw.ElapsedMilliseconds;
            doc.DocDate = new DateTime(2026, 10, 28);
            long tDate = sw.ElapsedMilliseconds;
            AutoCount.Invoicing.Sales.Invoice.InvoiceDetail d = doc.AddDetail();
            d.ItemCode = "MR_BK"; d.Description = "BK"; d.Qty = 100; d.UnitPrice = 0.03m;
            long tLine = sw.ElapsedMilliseconds;
            for (int k = 0; k < 10; k++) { AutoCount.Invoicing.Sales.Invoice.InvoiceDetail t = doc.AddDetail(); t.Description = "text " + k; t.AccNo = null; t.AddToSubTotal = false; }
            long tText = sw.ElapsedMilliseconds;
            Stopwatch s2 = Stopwatch.StartNew();
            AutoCount.Invoicing.Sales.Invoice.Invoice doc2 = shared.AddNew();
            doc2.DebtorCode = "3000-C0011";
            long tShared = s2.ElapsedMilliseconds;
            Console.WriteLine("create=" + tCreate + " addnew=" + (tAdd - tCreate) + " debtor=" + (tDeb - tAdd) + " date=" + (tDate - tDeb) +
                              " chargeLine=" + (tLine - tDate) + " 10text=" + (tText - tLine) + "  | shared AddNew+debtor=" + tShared);
        }
    }
}
