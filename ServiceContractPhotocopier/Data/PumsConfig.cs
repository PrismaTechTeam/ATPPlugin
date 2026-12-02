using System.Data.SqlClient;
using AutoCount.Data;

namespace ServiceContractPhotocopier.Data
{
    /// <summary>
    /// Tiny key/value config table for PUMS-related plugin settings.
    /// Schema: Z_PumsConfig(ConfigKey NVARCHAR(50) PK, ConfigValue NVARCHAR(MAX) NULL)
    /// </summary>
    public static class PumsConfig
    {
        public const string KEY_DEFAULT_FROM_LOCATION = "DEFAULT_FROM_LOCATION";
        public const string DEFAULT_FROM_LOCATION_VALUE = "HQ";

        /// <summary>
        /// FLAG_CONTROL — governs how the webhook handles a re-push of an already-open ID.
        /// false (default): drop the duplicate silently.
        /// true: delete the open prior row and insert the new payload as Update.
        /// </summary>
        public const string KEY_FLAG_CONTROL = "FLAG_CONTROL";

        // === ATPApi webhook/update service (used by the About dialog) ===

        /// <summary>Base URL of the local ATPApi service (used by the About dialog to read /api/ping
        /// for the API version and to point the updater's health-check). No trailing path.</summary>
        public const string KEY_ATP_API_BASE_URL = "ATP_API_BASE_URL";
        public const string DEFAULT_ATP_API_BASE_URL = "http://localhost:5007";

        /// <summary>Plug-in auto-update from S3 (ScpPluginUpdater). "Y" (default) = install a newer
        /// release into the book by itself and tell the user to log in again; "N" = off.</summary>
        public const string KEY_PLUGIN_AUTO_UPDATE = "PLUGIN_AUTO_UPDATE";

        /// <summary>The ATP API as the internet reaches it (PUMS webhooks). Inter-Billing Setup's footer
        /// pings {this}/api/ping and shows a green / amber / red light.</summary>
        public const string KEY_ATP_API_PUBLIC_URL = "ATP_API_PUBLIC_URL";
        public const string DEFAULT_ATP_API_PUBLIC_URL = "https://atpwebhook.prismatechnology.com.my";

        // === Meter Reading API integration (combined Service Contract module v2) ===

        /// <summary>Base URL of the PUMS meter-reading API (no trailing path). Default points to a local mock.</summary>
        public const string KEY_METER_API_BASE_URL = "METER_API_BASE_URL";
        public const string DEFAULT_METER_API_BASE_URL = "http://localhost:8090";

        /// <summary>Auth token appended as the ?token= query parameter on every meter-reading API call.</summary>
        public const string KEY_METER_API_KEY = "METER_API_KEY";

        /// <summary>"MOCK" (default) = deterministic local data; "LIVE" = call the real HTTP endpoints.</summary>
        public const string KEY_METER_API_MODE = "METER_API_MODE";
        public const string METER_API_MODE_MOCK = "MOCK";
        public const string METER_API_MODE_LIVE = "LIVE";

        /// <summary>HTTP timeout (milliseconds) for meter-reading API calls.</summary>
        public const string KEY_METER_API_TIMEOUT_MS = "METER_API_TIMEOUT_MS";
        public const int DEFAULT_METER_API_TIMEOUT_MS = 15000;

        /// <summary>Name of the active zSCP2_ApiProfile row (Plugin Option &gt; API tab). Applying a
        /// profile copies its BaseUrl/Token/Mode/Timeout into the four METER_API_* keys above.</summary>
        public const string KEY_METER_API_ACTIVE_PROFILE = "METER_API_ACTIVE_PROFILE";

        /// <summary>Default day-of-month (1..31) used when creating a new contract.</summary>
        public const string KEY_DEFAULT_BILLING_DAY = "DEFAULT_BILLING_DAY";
        public const int DEFAULT_BILLING_DAY_VALUE = 1;

        /// <summary>Default billing mode for a new contract: 'G' grouped one invoice, 'S' separate per item.</summary>
        public const string KEY_DEFAULT_BILLING_MODE = "DEFAULT_BILLING_MODE";
        public const string DEFAULT_BILLING_MODE_VALUE = "G";

        /// <summary>DEVELOPMENT SAFETY NET. While on, an invoice email is only sent when the
        /// recipient address is in <see cref="KEY_EMAIL_WHITELIST"/>; everyone else is skipped and
        /// says so on the send log. Exists so a test run against a live book full of real customer
        /// addresses cannot reach those customers.</summary>
        public const string KEY_EMAIL_WHITELIST_ON = "EMAIL_WHITELIST_ON";
        public const bool DEFAULT_EMAIL_WHITELIST_ON = true;

        /// <summary>Addresses allowed to receive mail while the whitelist is on — one per line or
        /// comma separated, matched case-insensitively on the whole address.</summary>
        public const string KEY_EMAIL_WHITELIST = "EMAIL_WHITELIST";
        public const string DEFAULT_EMAIL_WHITELIST =
            "admin@prismatechnology.com.my\r\ndhai@prismatechnology.com.my\r\naskjtmk@gmail.com";

        /// <summary>Write the legacy 17-field meter block into each invoice line's Further
        /// Description. It is machine-readable — the old V8 report design parses those lines BY
        /// POSITION — so on any other layout it prints as a wall of raw numbers. OFF by default:
        /// the human-readable reading rows are already on the invoice, and this is a second, coded
        /// copy. Turn it ON only when using a report design that reads those fields.</summary>
        public const string KEY_INVOICE_LEGACY_DATA_BLOCK = "INVOICE_LEGACY_DATA_BLOCK";
        public const bool DEFAULT_INVOICE_LEGACY_DATA_BLOCK = false;

        /// <summary>Feedback #6 "Group Rental": one invoice line per RENTAL METER TYPE carrying the
        /// number of units ("RA-32 UNIT ... 32 UNIT x 908.20"), instead of one line per machine.
        /// ON by default — it is what the customer's own invoice looks like. Merging is display-only:
        /// meter stamps, reading history and the Appendix A listing stay per machine.</summary>
        public const string KEY_GROUP_RENTAL_BY_METER = "GROUP_RENTAL_BY_METER";
        public const bool DEFAULT_GROUP_RENTAL_BY_METER = true;

        /// <summary>Customer feedback 07/08 "A": a service item created under a contract carries the
        /// CONTRACT's Reference No. On by default - it is what they asked for; untick to key each
        /// item's reference by hand. A reference typed on the item is never overwritten.</summary>
        public const string KEY_ITEM_REF_FROM_CONTRACT = "ITEM_REF_FROM_CONTRACT";
        public const bool DEFAULT_ITEM_REF_FROM_CONTRACT = true;

        /// <summary>Customer feedback 07/08 "B": Service Item No. is derived from the Contract No.
        /// with a running suffix (contract ABC -> ABC.1, ABC.2, ...) instead of its own DocNo format.
        /// OFF by default - switching it on changes how every new item is numbered, so the book's
        /// owner opts in.</summary>
        public const string KEY_ITEM_NO_FROM_CONTRACT = "ITEM_NO_FROM_CONTRACT";
        public const bool DEFAULT_ITEM_NO_FROM_CONTRACT = false;

        /// <summary>Companion to <see cref="KEY_ITEM_NO_FROM_CONTRACT"/>: when the Contract No. is
        /// edited, renumber the contract's service items to follow it. OFF by default - renaming
        /// items that already appear on invoices and meter history is not something to do silently.</summary>
        public const string KEY_ITEM_NO_FOLLOW_CONTRACT_RENAME = "ITEM_NO_FOLLOW_CONTRACT_RENAME";
        public const bool DEFAULT_ITEM_NO_FOLLOW_CONTRACT_RENAME = false;

        /// <summary>Whether the Meter Reading list includes expired service items. Default true = show
        /// them (billing unchanged); set false (Meter Reading &gt; Setting) to hide expired machines.</summary>
        /// <summary>A machine's Item Code (the contract's machine grid and the service item) lists
        /// only the stock items with Has Serial No ticked. ON by default -- a machine is one
        /// serial-numbered unit (user, 22/09); untick (Plugin Option) to list every item. Toner and
        /// spare parts always list every item.</summary>
        public const string KEY_MACHINE_SERIAL_ITEMS_ONLY = "MACHINE_SERIAL_ITEMS_ONLY";
        public const bool DEFAULT_MACHINE_SERIAL_ITEMS_ONLY = true;

        public const string KEY_INCLUDE_EXPIRED_ITEMS = "INCLUDE_EXPIRED_ITEMS";
        public const bool DEFAULT_INCLUDE_EXPIRED_ITEMS = true;
        /// <summary>How Generate groups meter lines into invoices. FOLLOW (default) = each contract's
        /// own Billing Mode (G = one invoice per contract, S = one per machine); DEBTOR = legacy
        /// "group same debtor into one invoice"; MACHINE = force one invoice per machine.</summary>
        public const string KEY_METER_GROUPING = "METER_INVOICE_GROUPING";
        public const string METER_GROUPING_FOLLOW = "FOLLOW";
        public const string METER_GROUPING_DEBTOR = "DEBTOR";
        public const string METER_GROUPING_MACHINE = "MACHINE";
        public const string DEFAULT_METER_GROUPING = METER_GROUPING_FOLLOW;
        /// <summary>Block Generate when a group (customer / contract / Bill Group) is only partially
        /// ticked or keyed — the incomplete-group protection prompts. Default ON.</summary>
        public const string KEY_METER_GROUP_GUARD = "METER_GROUP_GUARD";
        public const bool DEFAULT_METER_GROUP_GUARD = true;

        // ===== Billing Format (contract RentalLineMode / MeterLineMode) company defaults =====

        /// <summary>What a MERGED BK/CL line prints beneath itself, when a contract's MeterLineMode
        /// folds several machines into one row. Only consulted for merged lines — a per-machine line
        /// always shows that machine's own readings.
        /// <para>SUM (default) = summed Current/Previous plus the serial list, which is what every
        /// issued invoice does today: Pontian's MR2607.0357 prints 2,086,590 / 2,010,346 across six
        /// machines and lists all six serials in the header. ROWS = one line per machine instead.
        /// Both render inside the charge row's FurtherDescription, so LHDN still sees ONE item.</para></summary>
        public const string KEY_MERGED_READING_TEXT = "MERGED_READING_TEXT";
        public const string MERGED_READING_SUM = "SUM";
        public const string MERGED_READING_ROWS = "ROWS";
        public const string DEFAULT_MERGED_READING_TEXT = MERGED_READING_SUM;

        /// <summary>Whether an invoice whose lines all come to zero is still issued.
        /// <para>OFF (default) is today's behaviour — MeterInvoiceGenerator drops zero lines and skips
        /// a job with nothing left. The customer's own book does the opposite: Tangkak's MR2607.1413,
        /// 1414 and 1415 are RM0.00 invoices, e-Invoiced, because usage fell under the 5,000 FOC
        /// allowance and the hospital still wants the reading on record. Turned on per book once the
        /// reconciliation harness confirms the rest of the layout matches.</para></summary>
        public const string KEY_ZERO_LINES = "ZERO_LINES";
        public const bool DEFAULT_ZERO_LINES = false;

        /// <summary>How the rebate percentage is applied. **Changes money — leave on PCT until the
        /// customer signs off.**
        /// <para>PCT (default) is today's engine: bill the gross copies and put the percentage in the
        /// line's Discount. QTY is what the customer's invoices actually do — deduct
        /// floor((usage − FOC) × pct) COPIES per machine, then bill the remainder, printing
        /// "Meter Rebate Qty (3%) : 58". The two disagree in cents and in the printed quantity:
        /// Tangkak MR2607.1416 bills qty 1,882 at 53.64, where PCT mode gives qty 1,940 at 53.63.
        /// Pontian proves the flooring is per machine and then summed — its merged line prints 1,522,
        /// where 2% of the merged 76,244 would be 1,524.</para></summary>
        public const string KEY_REBATE_MODE = "REBATE_MODE";
        public const string REBATE_MODE_PCT = "PCT";
        public const string REBATE_MODE_QTY = "QTY";
        public const string DEFAULT_REBATE_MODE = REBATE_MODE_PCT;
        // Show meters of INACTIVE contracts/items on the Meter Reading list (off by default) — used
        // to review, and if needed bill, the leftover un-invoiced readings of a stopped contract.
        /// <summary>Keep a row on the list after its billing day has gone, until something bills
        /// it. ON by default: a rental nobody invoiced does not stop being owed just because the day
        /// it was due has passed, and a list that drops it is the reason nobody notices for a month.
        /// OFF gives the older behaviour -- the chosen day and nothing else.</summary>
        /// <summary>Which Inter-Billing connection (zSCP2_InterBillBook.BookKey) is HQ. Chosen once in
        /// Inter-Billing Setup; the Inter-Billing board reads from that book and offers no choice.</summary>
        public const string KEY_INTERBILL_HQ_BOOK = "INTERBILL_HQ_BOOK";
        public const string KEY_SHOW_OVERDUE_ROWS = "SHOW_OVERDUE_ROWS";
        public const bool DEFAULT_SHOW_OVERDUE_ROWS = true;

        public const string KEY_INCLUDE_INACTIVE = "INCLUDE_INACTIVE";
        public const bool DEFAULT_INCLUDE_INACTIVE = false;

        /// <summary>Whether Fetch accepts readings audited AFTER the selected billing day (they show
        /// a RED Last Audit Date = invoice not created on time). Default true; set false (Meter
        /// Reading &gt; Setting) to only match readings on/before the billing day.</summary>
        public const string KEY_INCLUDE_LATE_READINGS = "INCLUDE_LATE_READINGS";
        public const bool DEFAULT_INCLUDE_LATE_READINGS = true;

        // === Billing-day AUTO-FETCH snapshot (background, Meter Reading > Setting) ===

        /// <summary>Enable the background auto-fetch: on each billing day the readings are snapshotted
        /// as of the cutoff and LOCKED (no later override).</summary>
        public const string KEY_AUTO_FETCH_ENABLED = "AUTO_FETCH_ENABLED";
        public const bool DEFAULT_AUTO_FETCH_ENABLED = false;

        /// <summary>Cutoff TIME (HH:mm) for the auto-fetch snapshot.</summary>
        public const string KEY_AUTO_FETCH_CUTOFF = "AUTO_FETCH_CUTOFF";
        public const string DEFAULT_AUTO_FETCH_CUTOFF = "23:59";

        /// <summary>Which day the cutoff falls on: "BEFORE" = day before the billing day (billing day
        /// 7 → readings up to the 6th 23:59), "ON" = the billing day itself (up to the 7th 23:59).</summary>
        public const string KEY_AUTO_FETCH_CUTOFF_DAY = "AUTO_FETCH_CUTOFF_DAY";
        public const string DEFAULT_AUTO_FETCH_CUTOFF_DAY = "BEFORE";

        /// <summary>Native Document Numbering Format (DocType IV) used by meter-billing invoices.
        /// Configurable in Service Option; the builder falls back to the IV default when the named
        /// format doesn't exist in dbo.DocNoFormat.</summary>
        public const string KEY_METER_INVOICE_DOCNO_FORMAT = "METER_INVOICE_DOCNO_FORMAT";
        public const string DEFAULT_METER_INVOICE_DOCNO_FORMAT = "MR FORMAT";
        /// <summary>DocNo format (DocType 'CN') for meter-correction credit notes (#10).
        /// Empty (default) = the book's default CN numbering.</summary>
        public const string KEY_METER_CN_DOCNO_FORMAT = "METER_CN_DOCNO_FORMAT";
        public const string DEFAULT_METER_CN_DOCNO_FORMAT = "";

        // Invoice line description source (user decision 2026-07-27): DEFAULT = the AutoCount stock
        // item's description (matches the customer's master invoices, e.g. "BK COPY + PRINT A4&A3");
        // OFF = the meter type name (the old plugin behavior).
        public const string KEY_INVOICE_DESC_FROM_ITEM = "INVOICE_DESC_FROM_ITEM";
        public const bool DEFAULT_INVOICE_DESC_FROM_ITEM = true;

        // Bulk Email Invoice message template (demo 28/07 #9a) - set once, used on every run.
        public const string KEY_BULKMAIL_SUBJECT = "BULKMAIL_SUBJECT";
        public const string KEY_BULKMAIL_BODY = "BULKMAIL_BODY";
        /// <summary>"PLAIN" = send the text as typed; "STYLED" = wrap it in the professional HTML
        /// frame (ScpMailHtml) at send time — AutoCount's mail pipeline auto-detects HTML bodies.</summary>
        public const string KEY_BULKMAIL_STYLE = "BULKMAIL_STYLE";
        public const string BULKMAIL_STYLE_PLAIN = "PLAIN";
        public const string BULKMAIL_STYLE_STYLED = "STYLED";
        /// <summary>The template BODY is user-authored HTML, sent as-is (tokens substituted).</summary>
        public const string BULKMAIL_STYLE_HTML = "HTML";
        public const string DEFAULT_BULKMAIL_SUBJECT = "Invoice {DocNos}";
        public const string DEFAULT_BULKMAIL_BODY = "Dear {CompanyName},\r\n\r\nPlease find attached your invoice(s): {DocNos}.\r\n\r\nThank you.";

        // ADVANCED invoice numbering (user request 2026-07-27): pick a DIFFERENT IV Document
        // Numbering Format depending on the billed machines' API status — ONLINE machines get one
        // format, OFFLINE another; rows with no API status fall back to the default format above.
        public const string KEY_INV_FORMAT_ADVANCED = "INV_FORMAT_ADVANCED";
        public const string KEY_INV_FORMAT_ONLINE = "INV_FORMAT_ONLINE";
        public const string KEY_INV_FORMAT_OFFLINE = "INV_FORMAT_OFFLINE";

        /// <summary>Reads an int config value, falling back to <paramref name="defaultValue"/> on missing/invalid.</summary>
        public static int GetInt(DBSetting db, string key, int defaultValue)
        {
            string v = Get(db, key, null);
            int n;
            if (v != null && int.TryParse(v.Trim(), out n)) return n;
            return defaultValue;
        }

        public static bool GetBool(DBSetting db, string key, bool defaultValue)
        {
            string v = Get(db, key, defaultValue ? "1" : "0");
            if (v == null) return defaultValue;
            v = v.Trim();
            return v == "1" || string.Equals(v, "true", System.StringComparison.OrdinalIgnoreCase);
        }

        public static void SetBool(DBSetting db, string key, bool value)
        {
            Set(db, key, value ? "1" : "0");
        }

        public static void EnsureTable(DBSetting db)
        {
            using (SqlConnection conn = new SqlConnection(db.ConnectionString))
            {
                conn.Open();
                using (SqlCommand cmd = new SqlCommand(@"
                    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Z_PumsConfig')
                    BEGIN
                        CREATE TABLE Z_PumsConfig (
                            ConfigKey   NVARCHAR(50)  NOT NULL PRIMARY KEY,
                            ConfigValue NVARCHAR(MAX) NULL
                        )
                    END", conn))
                    cmd.ExecuteNonQuery();
            }
        }

        public static string Get(DBSetting db, string key, string defaultValue)
        {
            EnsureTable(db);
            using (SqlConnection conn = new SqlConnection(db.ConnectionString))
            using (SqlCommand cmd = new SqlCommand(
                "SELECT ConfigValue FROM Z_PumsConfig WHERE ConfigKey = @k", conn))
            {
                cmd.Parameters.AddWithValue("@k", key);
                conn.Open();
                object o = cmd.ExecuteScalar();
                if (o == null || o == System.DBNull.Value) return defaultValue;
                string s = o.ToString();
                return string.IsNullOrWhiteSpace(s) ? defaultValue : s;
            }
        }

        public static void Set(DBSetting db, string key, string value)
        {
            EnsureTable(db);
            using (SqlConnection conn = new SqlConnection(db.ConnectionString))
            using (SqlCommand cmd = new SqlCommand(@"
                MERGE Z_PumsConfig AS t
                USING (SELECT @k AS ConfigKey) AS s
                  ON t.ConfigKey = s.ConfigKey
                WHEN MATCHED THEN UPDATE SET ConfigValue = @v
                WHEN NOT MATCHED THEN INSERT (ConfigKey, ConfigValue) VALUES (@k, @v);", conn))
            {
                cmd.Parameters.AddWithValue("@k", key);
                cmd.Parameters.AddWithValue("@v", (object)(value ?? string.Empty));
                conn.Open();
                cmd.ExecuteNonQuery();
            }
        }
    }
}
