using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using AutoCount.Data;

namespace ServiceContractPhotocopier.Classes
{
    /// <summary>
    /// 1.5.0.17: dated waive entries against a meter (zSCP2_MeterWaive) -- copies the technician
    /// reports as not billable (test prints after a part change, a jam run...), recorded by admin the
    /// day they hear of it, from the machine's Readings &amp; Waives window, and taken off the next
    /// bill automatically.
    ///
    /// <para>The counter and the usage stay the truth; the waive only decides what is billed. Billing
    /// takes every OPEN entry (not cancelled, not on an invoice) dated on or before the period's
    /// reading date; generating links the entries to the invoice; deleting the invoice releases them.
    /// More waived than used: the usage is waived in full and the rest stays open -- the entry that
    /// crosses the line is split and its remainder becomes a CARRY entry for the next period.</para>
    ///
    /// <para>Entries are never deleted. A wrong one is cancelled with a reason.</para>
    /// </summary>
    public static class ScpMeterWaive
    {
        public const string SOURCE_METER = "METER";     // entered against the machine's meter
        public const string SOURCE_BILLING = "BILLING"; // added on the billing screen
        public const string SOURCE_CARRY = "CARRY";     // the unused remainder of an entry, carried forward

        /// <summary>One open entry, as billing sees it.</summary>
        public class Open
        {
            public long Key;
            public long ItemMeterKey;
            public DateTime Date;
            public decimal Qty;
            public string Reason = "";
            public string CreatedBy = "";
        }

        /// <summary>May the logged-in user enter or cancel a waive? (Access right "WAIVE METER USAGE".)</summary>
        public static bool CanWaive()
        {
            try
            {
                AutoCount.Authentication.UserSession s = AutoCount.Authentication.UserSession.CurrentUserSession;
                return s != null && s.AccessRight != null
                       && s.AccessRight.IsAccessible(AccessRightsConsts.CMD_SCP_WAIVE_METER_USAGE);
            }
            catch { return false; }
        }

        /// <summary>"" when a new entry is acceptable, else what is wrong with it.</summary>
        public static string Validate(decimal qty, string reason)
        {
            if (qty <= 0m) return "Waive Qty must be more than 0.";
            if (qty != Math.Floor(qty)) return "Waive Qty must be whole copies.";
            if (string.IsNullOrWhiteSpace(reason)) return "A reason is required for every waive.";
            if (reason.Trim().Length > 200) return "The reason is longer than 200 characters.";
            return "";
        }

        private static string Who()
        {
            try
            {
                AutoCount.Authentication.UserSession s = AutoCount.Authentication.UserSession.CurrentUserSession;
                string u = s != null ? (s.LoginUserID ?? "") : "";
                return u.Length > 40 ? u.Substring(0, 40) : u;
            }
            catch { return ""; }
        }

        /// <summary>Records a waive. Throws ArgumentException when <see cref="Validate"/> refuses it.</summary>
        public static long Add(SqlConnection cn, SqlTransaction tx, long itemMeterKey, DateTime date,
                               decimal qty, string reason, string source)
        {
            string why = Validate(qty, reason);
            if (why.Length > 0) throw new ArgumentException(why);
            using (SqlCommand c = new SqlCommand(
                "INSERT INTO dbo.zSCP2_MeterWaive (ItemMeterKey, WaiveDate, Qty, Reason, Source, CreatedBy) " +
                "VALUES (@k, @d, @q, @r, @s, @by); SELECT CAST(SCOPE_IDENTITY() AS bigint);", cn, tx))
            {
                c.Parameters.AddWithValue("@k", itemMeterKey);
                c.Parameters.AddWithValue("@d", date.Date);
                c.Parameters.AddWithValue("@q", qty);
                c.Parameters.AddWithValue("@r", reason.Trim());
                c.Parameters.AddWithValue("@s", string.IsNullOrEmpty(source) ? SOURCE_METER : source);
                c.Parameters.AddWithValue("@by", Who());
                return Convert.ToInt64(c.ExecuteScalar());
            }
        }

        /// <summary>Same, on its own connection and transaction.</summary>
        public static long Add(DBSetting db, long itemMeterKey, DateTime date, decimal qty, string reason, string source)
        {
            using (SqlConnection cn = new SqlConnection(db.ConnectionString))
            {
                cn.Open();
                using (SqlTransaction tx = cn.BeginTransaction())
                {
                    long k = Add(cn, tx, itemMeterKey, date, qty, reason, source);
                    tx.Commit();
                    return k;
                }
            }
        }

        /// <summary>Cancels an OPEN entry (one already on an invoice is the invoice's; delete or credit
        /// the invoice instead). Returns "" on success, else why not.</summary>
        public static string Cancel(DBSetting db, long waiveKey, string reason)
        {
            if (string.IsNullOrWhiteSpace(reason)) return "A reason is required to cancel a waive.";
            using (SqlConnection cn = new SqlConnection(db.ConnectionString))
            {
                cn.Open();
                using (SqlCommand c = new SqlCommand(
                    "UPDATE dbo.zSCP2_MeterWaive SET Cancelled='Y', CancelledBy=@by, CancelledAt=GETDATE(), CancelReason=@r " +
                    "WHERE WaiveKey=@k AND Cancelled='N' AND ISNULL(InvoicedDocNo,'') = ''", cn))
                {
                    c.Parameters.AddWithValue("@by", Who());
                    c.Parameters.AddWithValue("@r", reason.Trim().Length > 200 ? reason.Trim().Substring(0, 200) : reason.Trim());
                    c.Parameters.AddWithValue("@k", waiveKey);
                    return c.ExecuteNonQuery() == 1 ? "" : "Only an open waive can be cancelled -- this one is already on an invoice, or cancelled.";
                }
            }
        }

        /// <summary>Every open entry of the book, by meter, oldest first.</summary>
        public static Dictionary<long, List<Open>> LoadOpen(DBSetting db)
        {
            Dictionary<long, List<Open>> map = new Dictionary<long, List<Open>>();
            if (db == null) return map;
            DataTable t;
            try
            {
                t = db.GetDataTable(
                    "SELECT WaiveKey, ItemMeterKey, WaiveDate, Qty, Reason, CreatedBy FROM dbo.zSCP2_MeterWaive " +
                    "WHERE Cancelled = 'N' AND ISNULL(InvoicedDocNo,'') = '' ORDER BY ItemMeterKey, WaiveDate, WaiveKey", false);
            }
            catch { return map; }   // a book that has not run the 1.5.0.17 migration yet has no waives
            foreach (DataRow r in t.Rows)
            {
                Open o = new Open();
                o.Key = Convert.ToInt64(r["WaiveKey"]);
                o.ItemMeterKey = Convert.ToInt64(r["ItemMeterKey"]);
                o.Date = Convert.ToDateTime(r["WaiveDate"]);
                o.Qty = Convert.ToDecimal(r["Qty"]);
                o.Reason = Convert.ToString(r["Reason"]).Trim();
                o.CreatedBy = Convert.ToString(r["CreatedBy"]).Trim();
                List<Open> l;
                if (!map.TryGetValue(o.ItemMeterKey, out l)) { l = new List<Open>(); map[o.ItemMeterKey] = l; }
                l.Add(o);
            }
            return map;
        }

        /// <summary>The open entries a reading dated <paramref name="cutoff"/> bills: their total, their
        /// reasons ("; "-joined, distinct) and who entered them.</summary>
        public static decimal Due(List<Open> entries, DateTime cutoff, out string reasons, out string by)
        {
            decimal q = 0m;
            List<string> rs = new List<string>(), bs = new List<string>();
            if (entries != null)
                foreach (Open o in entries)
                {
                    if (o.Date.Date > cutoff.Date) continue;   // reported after this reading: next bill
                    q += o.Qty;
                    if (o.Reason.Length > 0 && !rs.Contains(o.Reason)) rs.Add(o.Reason);
                    if (o.CreatedBy.Length > 0 && !bs.Contains(o.CreatedBy)) bs.Add(o.CreatedBy);
                }
            reasons = string.Join("; ", rs.ToArray());
            by = string.Join(", ", bs.ToArray());
            return q;
        }

        /// <summary>
        /// Links the entries an invoice (or a NO-CHARGE stamp, <paramref name="docKey"/> null) used:
        /// <paramref name="applied"/> copies, taken from the meter's open entries oldest first. The
        /// entry that crosses the line is linked for what it gave and its remainder becomes a new open
        /// CARRY entry -- so a waive bigger than the month's usage waits for the next month.
        /// </summary>
        public static void LinkToInvoice(SqlConnection cn, SqlTransaction tx, long itemMeterKey, decimal applied,
                                         long? docKey, string docNo, int year, int month)
        {
            if (applied <= 0m || itemMeterKey <= 0) return;
            List<long> keys = new List<long>();
            List<decimal> qtys = new List<decimal>();
            using (SqlCommand c = new SqlCommand(
                "SELECT WaiveKey, Qty FROM dbo.zSCP2_MeterWaive WITH (UPDLOCK) " +
                "WHERE ItemMeterKey=@k AND Cancelled='N' AND ISNULL(InvoicedDocNo,'') = '' ORDER BY WaiveDate, WaiveKey", cn, tx))
            {
                c.Parameters.AddWithValue("@k", itemMeterKey);
                using (SqlDataReader r = c.ExecuteReader())
                    while (r.Read()) { keys.Add(r.GetInt64(0)); qtys.Add(r.GetDecimal(1)); }
            }
            decimal left = applied;
            for (int i = 0; i < keys.Count && left > 0m; i++)
            {
                decimal take = qtys[i] <= left ? qtys[i] : left;
                left -= take;
                using (SqlCommand u = new SqlCommand(
                    "UPDATE dbo.zSCP2_MeterWaive SET AppliedQty=@a, PeriodYear=@y, PeriodMonth=@m, " +
                    "InvoicedDocKey=@dk, InvoicedDocNo=@dn, InvoicedAt=GETDATE() WHERE WaiveKey=@w", cn, tx))
                {
                    u.Parameters.AddWithValue("@a", take);
                    u.Parameters.AddWithValue("@y", year);
                    u.Parameters.AddWithValue("@m", month);
                    u.Parameters.AddWithValue("@dk", docKey.HasValue ? (object)docKey.Value : DBNull.Value);
                    u.Parameters.AddWithValue("@dn", docNo ?? "");
                    u.Parameters.AddWithValue("@w", keys[i]);
                    u.ExecuteNonQuery();
                }
                if (take < qtys[i])
                {
                    // The rest of this entry waits for the next period, as its own open entry.
                    using (SqlCommand carry = new SqlCommand(
                        "INSERT INTO dbo.zSCP2_MeterWaive (ItemMeterKey, WaiveDate, Qty, Reason, Source, CarriedFromKey, CreatedBy) " +
                        "SELECT ItemMeterKey, WaiveDate, @rest, Reason, @src, WaiveKey, CreatedBy " +
                        "FROM dbo.zSCP2_MeterWaive WHERE WaiveKey=@w", cn, tx))
                    {
                        carry.Parameters.AddWithValue("@rest", qtys[i] - take);
                        carry.Parameters.AddWithValue("@src", SOURCE_CARRY);
                        carry.Parameters.AddWithValue("@w", keys[i]);
                        carry.ExecuteNonQuery();
                    }
                }
            }
        }

        /// <summary>
        /// Releases the entries of invoices that no longer stand (deleted, or cancelled in AutoCount):
        /// the carry entries split off them -- still open -- are cancelled, and the entries themselves
        /// go back to open with their full quantity. Called from the plug-in's invoice reconcile.
        /// (A month only comes off after the months behind it, so a carry is never already billed.)
        /// </summary>
        public static void ReleaseDeletedInvoices(DBSetting db)
        {
            const string DEAD =
                "w.InvoicedDocKey IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.IV iv " +
                "  WHERE iv.DocKey = w.InvoicedDocKey AND ISNULL(iv.Cancelled,'F') <> 'T')";
            try
            {
                db.ExecuteNonQuery(
                    "UPDATE c SET Cancelled='Y', CancelledBy=N'SYSTEM', CancelledAt=GETDATE(), " +
                    "  CancelReason = LEFT(N'Invoice ' + ISNULL(w.InvoicedDocNo,'') + N' deleted: the whole waive is open again', 200) " +
                    "FROM dbo.zSCP2_MeterWaive c JOIN dbo.zSCP2_MeterWaive w ON w.WaiveKey = c.CarriedFromKey " +
                    "WHERE c.Cancelled='N' AND ISNULL(c.InvoicedDocNo,'') = '' AND " + DEAD);
                db.ExecuteNonQuery(
                    "UPDATE w SET AppliedQty=NULL, PeriodYear=NULL, PeriodMonth=NULL, " +
                    "  InvoicedDocKey=NULL, InvoicedDocNo=NULL, InvoicedAt=NULL " +
                    "FROM dbo.zSCP2_MeterWaive w WHERE " + DEAD);
            }
            catch { }   // best-effort, like the rest of the reconcile; a book without the table has nothing to release
        }

        /// <summary>Every entry of one machine's meters, newest first -- the history window.</summary>
        public static DataTable ForItem(DBSetting db, long itemKey)
        {
            return db.GetDataTable(
                "SELECT w.WaiveKey, w.ItemMeterKey, im.MeterTypeCode, im.MeterRole, w.WaiveDate, w.Qty, w.Reason, w.Source, " +
                "w.CreatedBy, w.CreatedAt, w.AppliedQty, w.InvoicedDocNo, w.InvoicedAt, w.Cancelled, w.CancelledBy, " +
                "w.CancelledAt, w.CancelReason, " +
                "CASE WHEN w.Cancelled='Y' THEN 'CANCELLED' WHEN ISNULL(w.InvoicedDocNo,'') <> '' THEN 'ON ' + w.InvoicedDocNo ELSE 'OPEN' END AS Status " +
                "FROM dbo.zSCP2_MeterWaive w JOIN dbo.zSCP2_ItemMeter im ON im.ItemMeterKey = w.ItemMeterKey " +
                "WHERE im.ItemKey = " + itemKey + " ORDER BY w.WaiveDate DESC, w.WaiveKey DESC", false);
        }
    }
}
