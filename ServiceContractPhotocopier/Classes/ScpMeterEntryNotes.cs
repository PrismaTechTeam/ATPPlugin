using System;
using System.Data.SqlClient;

namespace ServiceContractPhotocopier.Classes
{
    /// <summary>
    /// 1.5.0.17: what an operator adds to a period's reading besides the number itself -- a WAIVE
    /// (copies not billed this period, with a reason) and a REMARK (mandatory as the reason when a
    /// PUMS reading is replaced by a typed one). Kept on the period's staged reading
    /// (zSCP2_MeterEntry), so it survives deleting and regenerating the invoice, and written to the
    /// immutable reading log with who did it.
    ///
    /// <para>Why it exists: CSSI 00001833 (PENINSULA GLOBAL) has colour locked; the only colour copies
    /// are the technician's test prints after a part change. Master Accounting billed them as
    /// "Waive Meter Usage : 32 / Meter Charges Usage : 0" by hand (MR2610.0303). The counter and the
    /// usage stay the truth -- the system knows 32 copies were printed -- and the waive is the
    /// separate, explained, permission-checked decision not to bill them.</para>
    ///
    /// <para>One place for the rules so the Meter Reading screen and its contract detail dialog
    /// cannot disagree.</para>
    /// </summary>
    public static class ScpMeterEntryNotes
    {
        /// <summary>Reading-log source for a PUMS reading replaced by a typed one (with its reason).</summary>
        public const string SOURCE_OVERRIDE = "OVERRIDE";
        /// <summary>Reading-log source for a remark set or changed on its own.</summary>
        public const string SOURCE_REMARK = "REMARK";

        /// <summary>The PUMS value a typed reading would replace: the staged reading when PUMS put it
        /// there (ONLINE / OFFLINE), else a PUMS value kept from an earlier override, else the value the
        /// screen fetched this session. 0 = there is no PUMS reading to replace (a plain manual entry,
        /// where a remark is optional).</summary>
        public static decimal PumsValue(SqlConnection cn, SqlTransaction tx, long itemMeterKey, int year, int month,
                                        decimal fetchedThisSession)
        {
            using (SqlCommand c = new SqlCommand(
                "SELECT CurrentReading, Source, ISNULL(PumsReading,0) AS PumsReading FROM dbo.zSCP2_MeterEntry " +
                "WHERE ItemMeterKey=@imk AND PeriodYear=@yr AND PeriodMonth=@mo", cn, tx))
            {
                c.Parameters.AddWithValue("@imk", itemMeterKey);
                c.Parameters.AddWithValue("@yr", year);
                c.Parameters.AddWithValue("@mo", month);
                using (SqlDataReader r = c.ExecuteReader())
                {
                    if (r.Read())
                    {
                        string src = Convert.ToString(r["Source"]).Trim().ToUpperInvariant();
                        if (src == "ONLINE" || src == "OFFLINE") return Convert.ToDecimal(r["CurrentReading"]);
                        decimal kept = Convert.ToDecimal(r["PumsReading"]);
                        if (kept > 0m) return kept;
                    }
                }
            }
            return fetchedThisSession > 0m ? fetchedThisSession : 0m;
        }

        /// <summary>
        /// Writes the period's waive and/or remark onto its staged reading and appends the event to
        /// the reading log. Null arguments leave that column as it is. Refuses (returns false) when the
        /// period has no staged reading or is already invoiced -- an invoiced period is changed through
        /// a credit note, never underneath its invoice.
        /// </summary>
        public static bool Save(SqlConnection cn, SqlTransaction tx, long itemMeterKey, int year, int month,
            string remark, decimal? pumsReading, string logSource)
        {
            string who = "";
            try
            {
                AutoCount.Authentication.UserSession s = AutoCount.Authentication.UserSession.CurrentUserSession;
                who = s != null ? (s.LoginUserID ?? "") : "";
            }
            catch { }
            decimal reading = 0m;
            using (SqlCommand c = new SqlCommand(
                "UPDATE dbo.zSCP2_MeterEntry SET " +
                "  EntryRemark = CASE WHEN @setR = 1 THEN @er ELSE EntryRemark END, " +
                "  PumsReading = CASE WHEN @setP = 1 THEN @pr ELSE PumsReading END, " +
                "  EditedBy = @eb, EditedAt = GETDATE(), LastModified = GETDATE() " +
                "WHERE ItemMeterKey=@imk AND PeriodYear=@yr AND PeriodMonth=@mo " +
                "  AND InvoicedDocKey IS NULL AND ISNULL(InvoicedDocNo,'') = ''; " +
                // No OUTPUT clause: it is refused on a table that ever gets a trigger.
                "IF @@ROWCOUNT = 0 SELECT CAST(NULL AS DECIMAL(20,2)) " +
                "ELSE SELECT CurrentReading FROM dbo.zSCP2_MeterEntry " +
                "     WHERE ItemMeterKey=@imk AND PeriodYear=@yr AND PeriodMonth=@mo", cn, tx))
            {
                c.Parameters.AddWithValue("@setR", remark != null ? 1 : 0);
                c.Parameters.AddWithValue("@er", Cut((remark ?? "").Trim(), 200));
                c.Parameters.AddWithValue("@setP", pumsReading.HasValue ? 1 : 0);
                c.Parameters.AddWithValue("@pr", pumsReading.HasValue && pumsReading.Value > 0m ? (object)pumsReading.Value : DBNull.Value);
                c.Parameters.AddWithValue("@eb", Cut(who, 40));
                c.Parameters.AddWithValue("@imk", itemMeterKey);
                c.Parameters.AddWithValue("@yr", year);
                c.Parameters.AddWithValue("@mo", month);
                object o = c.ExecuteScalar();
                if (o == null || o == DBNull.Value) return false;
                reading = Convert.ToDecimal(o);
            }
            ScpMeterReadingLog.Append(cn, tx, itemMeterKey, year, month, reading, DateTime.Now,
                string.IsNullOrEmpty(logSource) ? SOURCE_REMARK : logSource, "",
                null, null, null, null, null, null, null, null, null,
                null, null, remark, null, who);
            return true;
        }

        private static string Cut(string s, int n) { return s.Length <= n ? s : s.Substring(0, n); }
    }
}
