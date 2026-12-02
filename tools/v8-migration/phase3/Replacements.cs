using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using AutoCount.Data;
using ServiceContractPhotocopier.Classes;

/// <summary>
/// Phase 3, step 10 (07_replacements): machine swaps Master Accounting made before go-live, recorded in the book with
/// the plug-in's own Replace Machine logic (ScpMachineReplace.RecordPast -- the class the contract screen's
/// "Replace Machine..." uses): the OLD machine, which Jean's list left out because it is inactive, is created INACTIVE
/// inside the contract of the machine that replaced it, right above it, with its own Master Accounting terms and its
/// last billed readings, and linked (zSCP2_Item.ReplacesItemKey / ReplacedDate). The new machine's meters and terms
/// are NOT touched: it is already billing (and may have been renewed since -- CSSI 00003208 is). The billing rule
/// then keeps the old machine off every period after its replace month.
///
/// ONLY after the plug-in build with Replace Machine is installed in the book (its migrations add the zSCP2_Item
/// columns, 02_Update_zSCP2_Item_v15_Replace.sql), after steps 7-9. RE-RUN IT AFTER EVERY PHASE-3 RELOAD (03b
/// re-creates the migrated machines). NOT RUN ON AED_ATPNEW (27/11: run on the copy AED_ATPNEW_REPLAYRM only).
///
/// The list is deliberately ONE pair until the user has reviewed reports\换机清单-20261127.xlsx:
///   CSSI 00001292 (S/N WSR01810, iR-ADV C3530, Ref RAJAN/288, 3000-B0025 BEEANTAH; inactive in V8 and Jean's list,
///   TERMINATED in the client Excel) replaced on 19/6/2026 by CSSI 00003208 (S/N 2KF01014, iR-ADV C5535i, RAKHL/034).
///   Evidence: MR2606.0923 = A/WSR01810, final reading 19/06/2026, "MONTHLY RENTAL (34/36)"; DO2606/031 19/06/2026
///   delivers 2KF01014; MR2607.1227 = A/2KF01014, previous reading 18/06/2026 : 3, "(35/36)"; same agreement dates
///   1/10/2023 - 30/9/2026, RM130 x 36 prepaid.
/// The old machine's terms and readings come from the V8 staging copy in ATP_MIG (raw_v8_serviceitem /
/// raw_v8_serviceitemmetertype / raw_v8_metertrans); each V8 meter type is mapped the way 02a mapped the same type on
/// the NEW machine (stg_meter: target type, role, flat, N, name). A type the new machine does not have stops the pair.
///
/// Usage:  replacements.exe BOOK              check + what would be written, nothing is written
///         replacements.exe BOOK --apply      record (one transaction per pair); running it twice changes nothing
/// Refuses unless DB_NAME() = BOOK, BOOK is AED_ATPNEW or a copy of it (AED_ATPNEW_*), and the columns exist.
/// Build:  csc /nologo /target:exe /platform:x64 /out:replacements.exe /r:"&lt;plug-in dir&gt;\ServiceContractPhotocopier.dll"
///             /r:"&lt;AC&gt;\AutoCount.dll" /r:"&lt;AC&gt;\AutoCount.Accounting.dll" /r:System.Data.dll Replacements.cs
///         The plug-in folder is REPLACE_PLUGIN_DIR (default ServiceContractPhotocopier\bin\RM).
/// </summary>
internal static class Replacements
{
    private const string AC = @"C:\Program Files\AutoCount\Accounting 2.2";
    private static readonly string PLUGIN_DIR = Environment.GetEnvironmentVariable("REPLACE_PLUGIN_DIR")
        ?? @"C:\Dev\Plugin\ATP\ServiceContractPhotocopier\bin\RM";
    private const string MIG = "Data Source=localhost,1433;Initial Catalog=ATP_MIG;User ID=sa;Password=rs6663;";

    private sealed class Pair
    {
        public string OldTag, NewTag, Evidence;
        public DateTime Date;
    }

    private static readonly Pair[] LIST = new Pair[]
    {
        new Pair
        {
            OldTag = "CSSI 00001292", NewTag = "CSSI 00003208", Date = new DateTime(2026, 6, 19),
            Evidence = "Master Accounting swap: MR2606.0923 (A/WSR01810, final reading 19/06/2026, 34/36), DO2606/031 19/06/2026 " +
                       "(2KF01014), MR2607.1227 (A/2KF01014, previous 18/06/2026 : 3, 35/36). Phase 3 step 07 (replacements.exe)."
        },
    };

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
        if (args.Length < 1) { Console.WriteLine("usage: replacements.exe BOOK [--apply]"); return 1; }
        try { return Run(args[0], args.Length > 1 && args[1] == "--apply"); }
        catch (Exception ex) { Console.WriteLine("FATAL: " + ex); return 2; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Run(string book, bool apply)
    {
        if (!book.Equals("AED_ATPNEW", StringComparison.OrdinalIgnoreCase)
            && !book.StartsWith("AED_ATPNEW_", StringComparison.OrdinalIgnoreCase))
            throw new Exception("BOOK must be AED_ATPNEW or a copy of it (AED_ATPNEW_...)");
        DBSetting db = new DBSetting(DBServerType.SQL2000, "localhost,1433", "sa", "rs6663", book, false);
        string actual = Convert.ToString(db.ExecuteScalar("SELECT DB_NAME()"));
        if (!actual.Equals(book, StringComparison.OrdinalIgnoreCase)) throw new Exception("Wrong book: connected to " + actual);
        if (!ScpMachineReplace.HasColumns(db))
            throw new Exception("No zSCP2_Item.ReplacesItemKey / ReplacedDate: install the plug-in build with Replace Machine (its migrations) first");
        Console.WriteLine("book " + actual + ", plug-in " + typeof(ScpMachineReplace).Assembly.Location + (apply ? ", APPLY" : ", check only"));

        int done = 0, kept = 0, stop = 0;
        using (SqlConnection mig = new SqlConnection(MIG))
        {
            mig.Open();
            foreach (Pair p in LIST)
            {
                Console.WriteLine();
                Console.WriteLine("=== " + p.OldTag + " replaced by " + p.NewTag + " on " + p.Date.ToString("dd/MM/yyyy"));
                DataTable nw = db.GetDataTable("SELECT i.ItemKey, i.ContractKey, c.ContractNo FROM dbo.zSCP2_Item i JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey " +
                                               "WHERE i.ServiceItemNo = ?", false, p.NewTag);
                if (nw.Rows.Count != 1) { Console.WriteLine("  STOP: " + p.NewTag + " is not (once) in a contract of the book"); stop++; continue; }
                ReplacePastRequest q = new ReplacePastRequest();
                q.NewItemKey = Convert.ToInt64(nw.Rows[0]["ItemKey"]);
                q.ContractKey = Convert.ToInt64(nw.Rows[0]["ContractKey"]);
                q.ReplaceDate = p.Date;
                q.Remark = p.Evidence;
                q.User = "MIGRATION";
                string why = FromV8(mig, p, q);
                if (why.Length > 0) { Console.WriteLine("  STOP: " + why); stop++; continue; }
                Console.WriteLine("  contract " + nw.Rows[0]["ContractNo"] + " (key " + q.ContractKey + "), new machine key " + q.NewItemKey);
                Console.WriteLine("  old machine: " + q.OldServiceItemNo + " S/N " + q.OldSerial + " " + q.OldItemCode + " Ref " + q.OldRefNo + " dept " + q.OldDepartment +
                                  ", " + D(q.OldStart) + " - " + D(q.OldExpiry) + ", inactive from " + D(q.ReplaceDate) + " (Replaced by " + p.NewTag + ")");
                foreach (ReplacePastMeter m in q.Meters)
                    Console.WriteLine("    meter " + m.MeterTypeCode + " " + m.MeterRole + " rate " + m.Rate + " min " + m.MinCharges + " FOC " + m.Foc + " rebate " + m.RebatePct +
                                      (m.Ladder.Length > 0 ? " ladder " + m.Ladder : "") + " initial " + m.InitialReading +
                                      (m.RentalMonths > 0 ? " rental " + D(m.RentalStart) + " x " + m.RentalMonths + " " + m.RentalBasis : "") +
                                      (m.LastReading.HasValue ? "; last billed " + m.LastReading.Value + " on " + D(m.LastReadingDate) + " (" + m.LastReadingRemark + ")" : ""));
                if (!apply) continue;
                bool already;
                List<string> log = new List<string>();
                long oldKey = ScpMachineReplace.RecordPast(db, q, out already, log);
                foreach (string l in log) Console.WriteLine("  " + l);
                if (already) kept++; else done++;
                // what the contract screen shows now
                foreach (MachineReplaceLink l in ScpMachineReplace.Links(db, q.ContractKey))
                    Console.WriteLine("  link: " + ScpMachineReplace.OldText(l) + " | " + ScpMachineReplace.NewText(l) +
                                      "  (old bills up to " + ScpMachineReplace.MonthLabel(l.LastOldPeriod) + ", new from " + ScpMachineReplace.MonthLabel(l.FirstNewPeriod) + ")");
                foreach (DataRow r in db.GetDataTable("SELECT Pos, ServiceItemNo, SerialNumber, Inactive, ISNULL(InactiveReason,'') AS InactiveReason FROM dbo.zSCP2_Item WHERE ContractKey = " +
                                                      q.ContractKey + " ORDER BY Pos, ItemKey", false).Rows)
                    Console.WriteLine("  machine " + r["Pos"] + ": " + r["ServiceItemNo"] + " " + r["SerialNumber"] + " inactive " + r["Inactive"] + " " + r["InactiveReason"]);
                Console.WriteLine("  old machine key " + oldKey);
            }
        }
        Console.WriteLine();
        Console.WriteLine((apply ? "recorded " + done + ", " : "") + "already done " + kept + ", stopped " + stop);
        return stop > 0 ? 3 : 0;
    }

    /// <summary>The old machine from the V8 staging copy, its meter types mapped as the new machine's were. "" = fine.</summary>
    private static string FromV8(SqlConnection mig, Pair p, ReplacePastRequest q)
    {
        DataTable s = Get(mig, "SELECT serviceitemkey, serviceitemcode, LTRIM(RTRIM(stockcode)) AS stockcode, ISNULL(refno,'') AS refno, ISNULL(departmentcode,'') AS dept, " +
                               "TRY_CAST(servicestartdate AS date) AS st, TRY_CAST(serviceexpirydate AS date) AS ex, ISNULL(inactive,'N') AS inactive " +
                               "FROM dbo.raw_v8_serviceitem WHERE serviceitemcode = @t", "@t", p.OldTag);
        if (s.Rows.Count != 1) return p.OldTag + " is not (once) in the V8 copy";
        DataRow o = s.Rows[0];
        if (Convert.ToString(o["inactive"]) != "Y") return p.OldTag + " is still active in V8 -- not a finished swap";
        DataTable cust = Get(mig, "SELECT TOP 1 ISNULL(Serial_No,'') AS Serial_No, ISNULL(Customer_Name,'') AS Customer_Name FROM dbo.raw_cust_detail WHERE Code = @t", "@t", p.OldTag);
        DataTable nItem = Get(mig, "SELECT TOP 1 Description FROM dbo.src_Item WHERE ServiceItemNo = @t", "@t", p.NewTag);
        string dept = Convert.ToString(o["dept"]).Trim();
        string serial = cust.Rows.Count > 0 ? Convert.ToString(cust.Rows[0]["Serial_No"]).Trim() : "";
        if (serial.Length == 0 && dept.StartsWith("A/")) serial = dept.Substring(2);
        if (serial.Length == 0) return p.OldTag + " has no serial number in V8 or the client Excel";
        q.OldServiceItemNo = p.OldTag;
        q.OldSerial = serial;
        q.OldItemCode = Convert.ToString(o["stockcode"]);
        q.OldRefNo = Convert.ToString(o["refno"]).Trim();
        q.OldDepartment = dept;
        q.OldDescription = nItem.Rows.Count > 0 ? Convert.ToString(nItem.Rows[0]["Description"]) : (cust.Rows.Count > 0 ? Convert.ToString(cust.Rows[0]["Customer_Name"]) : "");
        q.OldStart = o["st"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(o["st"]);
        q.OldExpiry = o["ex"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(o["ex"]);
        // the contract's rental basis (the old machine billed on the same contract terms)
        DataTable bt = Get(mig, "SELECT TOP 1 ISNULL(c.RentalBasis,'A') AS RentalBasis FROM dbo.src_Contract c JOIN dbo.stg_meter m ON m.contract_no = c.ContractNo WHERE m.tag = @t", "@t", p.NewTag);
        if (bt.Rows.Count == 0) return "no contract for " + p.NewTag + " in staging";
        char rb = Convert.ToString(bt.Rows[0]["RentalBasis"]).Trim().ToUpperInvariant() == "P" ? 'P' : 'A';

        DataTable m8 = Get(mig,
            "SELECT TRY_CAST(v.serviceitemmetertypekey AS bigint) AS k, LTRIM(RTRIM(v.metertypecode)) AS mtype, dbo.fn_n(v.minimumcharges) AS min_chg, " +
            "dbo.fn_n(v.chargesrate) AS rate, ISNULL(v.metermultipricecode,'') AS ladder, dbo.fn_n(v.rebateqtyinpercent) AS rebate, dbo.fn_n(v.focqty) AS foc, " +
            "dbo.fn_n(v.initialreading) AS init, map.target_type, map.role, map.is_flat, map.n_months, map.mname, " +
            "lr.reading AS last_r, lr.read_at AS last_d, lr.inv AS last_inv " +
            "FROM dbo.raw_v8_serviceitemmetertype v " +
            "OUTER APPLY (SELECT TOP 1 m.target_type, m.role, m.is_flat, m.n_months, m.mname FROM dbo.stg_meter m WHERE m.tag = @n AND m.v8_mtype = v.metertypecode ORDER BY m.meter_id) map " +
            "OUTER APPLY (SELECT TOP 1 dbo.fn_n(t.metertransreading) AS reading, TRY_CAST(t.metertransdate AS datetime2) AS read_at, t.salesinvoicecode AS inv " +
            "             FROM dbo.raw_v8_metertrans t WHERE TRY_CAST(t.serviceitemmetertypekey AS bigint) = TRY_CAST(v.serviceitemmetertypekey AS bigint) " +
            "               AND t.cancelled = 'N' AND ISNULL(t.salesinvoicecode,'') <> '' " +
            "             ORDER BY TRY_CAST(t.metertransdate AS datetime2) DESC, TRY_CAST(t.serviceitemmetertranskey AS bigint) DESC) lr " +
            "WHERE v.serviceitemkey = @k ORDER BY TRY_CAST(v.serviceitemmetertypekey AS bigint)",
            "@n", p.NewTag, "@k", Convert.ToString(o["serviceitemkey"]));
        foreach (DataRow r in m8.Rows)
        {
            if (r["target_type"] == DBNull.Value)
                return "V8 meter type " + r["mtype"] + " of " + p.OldTag + " is not on " + p.NewTag + " -- no mapping to follow; check by hand";
            ReplacePastMeter m = new ReplacePastMeter();
            bool flat = Convert.ToString(r["is_flat"]) == "Y";
            m.MeterTypeCode = Convert.ToString(r["target_type"]);
            m.MeterRole = Convert.ToString(r["role"]) == "NA" ? "NA" : Convert.ToString(r["role"]);
            m.Description = Convert.ToString(r["mname"]);
            decimal rate = Dec(r["rate"]), min = Dec(r["min_chg"]);
            // as 02b: a flat (rental) meter carries its price in ChargesRate
            m.Rate = flat ? Math.Max(rate, min) : rate;
            m.MinCharges = flat ? 0m : min;
            m.Foc = Dec(r["foc"]);
            m.RebatePct = Dec(r["rebate"]);
            m.Ladder = Convert.ToString(r["ladder"]).Trim();
            m.InitialReading = flat ? 0m : Dec(r["init"]);
            if (Convert.ToString(r["role"]) == "RENTAL")
            {
                m.RentalStart = q.OldStart;
                m.RentalMonths = r["n_months"] == DBNull.Value ? 0 : Convert.ToInt32(r["n_months"]);
            }
            m.RentalBasis = rb;
            if (!flat && r["last_r"] != DBNull.Value && r["last_d"] != DBNull.Value)
            {
                m.LastReading = Dec(r["last_r"]);
                m.LastReadingDate = Convert.ToDateTime(r["last_d"]).Date;
                m.LastReadingRemark = "MIGRATION last reading, V8 " + Convert.ToString(r["last_inv"]) + " (replaced " + p.Date.ToString("dd/MM/yyyy") + ")";
            }
            q.Meters.Add(m);
        }
        return "";
    }

    private static DataTable Get(SqlConnection cn, string sql, params object[] nv)
    {
        DataTable t = new DataTable();
        using (SqlCommand cmd = new SqlCommand(sql, cn))
        {
            for (int i = 0; i + 1 < nv.Length; i += 2) cmd.Parameters.AddWithValue((string)nv[i], nv[i + 1] ?? DBNull.Value);
            using (SqlDataAdapter da = new SqlDataAdapter(cmd)) da.Fill(t);
        }
        return t;
    }

    private static decimal Dec(object o) { return o == null || o == DBNull.Value ? 0m : Convert.ToDecimal(o); }
    private static string D(DateTime? d) { return d.HasValue ? d.Value.ToString("dd/MM/yyyy") : "-"; }
}
