using System;
using System.Collections.Generic;
using System.Data;
using System.Windows.Forms;
using AutoCount.Data;
using DevExpress.XtraEditors;
using ServiceContractPhotocopier.Classes;

namespace ServiceContractPhotocopier
{
    /// <summary>
    /// Demo 28/07 #10: correct a wrongly-billed meter invoice with a REAL Sales Credit Note.
    /// The user keys the CORRECT reading per meter; Credit Copies = Billed - Correct, Credit
    /// Amount = copies x the invoice's effective rate (editable override). Generate creates the
    /// Sales CN (optionally knocked off against the invoice) and overrides the machine's LAST
    /// METER READING so later months bill from the corrected value.
    /// </summary>
    public partial class MeterCN_Form : XtraForm
    {
        private readonly DBSetting _db;
        private readonly long _invoiceDocKey;
        private readonly string _invoiceDocNo;
        private string _debtorCode = "";
        private DataTable _dt;
        private bool _recalc;   // guard against re-entrant CellValueChanged during recompute
        private Dictionary<string, List<decimal[]>> _ladders = new Dictionary<string, List<decimal[]>>();

        public MeterCN_Form()
        {
            InitializeComponent();
        }

        public MeterCN_Form(DBSetting db, long invoiceDocKey, string invoiceDocNo) : this()
        {
            _db = db;
            _invoiceDocKey = invoiceDocKey;
            _invoiceDocNo = invoiceDocNo ?? "";
        }

        private void OnFormLoad(object sender, EventArgs e)
        {
            DataTable hdr = _db.GetDataTable(
                "SELECT iv.DocNo, iv.DocDate, iv.DebtorCode, ISNULL(iv.Cancelled,'F') AS Cancelled, " +
                "ISNULL(d.CompanyName,'') AS CompanyName " +
                "FROM dbo.IV iv LEFT JOIN dbo.Debtor d ON d.AccNo = iv.DebtorCode " +
                "WHERE iv.DocKey = " + _invoiceDocKey, false);
            if (hdr.Rows.Count == 0)
            {
                XtraMessageBox.Show("Invoice not found.", "Correct with CN", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                this.BeginInvoke(new MethodInvoker(this.Close));
                return;
            }
            DataRow h = hdr.Rows[0];
            if (Convert.ToString(h["Cancelled"]) == "T")
            {
                XtraMessageBox.Show("This invoice is cancelled - nothing to correct.", "Correct with CN",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                this.BeginInvoke(new MethodInvoker(this.Close));
                return;
            }
            _debtorCode = Convert.ToString(h["DebtorCode"]);
            this.LblInvoiceVal.Text = Convert.ToString(h["DocNo"]) + "    " +
                (h["DocDate"] == DBNull.Value ? "" : Convert.ToDateTime(h["DocDate"]).ToString("dd/MM/yyyy")) +
                "    " + _debtorCode + " — " + Convert.ToString(h["CompanyName"]);
            this.DtCNDate.EditValue = DateTime.Today;

            // Existing live CNs against this invoice — a new CN overrides again (latest wins).
            try
            {
                DataTable cns = _db.GetDataTable(
                    "SELECT DocNo FROM dbo.CN WHERE OurInvoiceNo = '" + _invoiceDocNo.Replace("'", "''") + "' " +
                    "AND ISNULL(Cancelled,'F') <> 'T' ORDER BY DocDate, DocNo", false);
                if (cns.Rows.Count > 0)
                {
                    List<string> nos = new List<string>();
                    foreach (DataRow r in cns.Rows) nos.Add(Convert.ToString(r["DocNo"]));
                    this.LblExistingCN.Text = "Already corrected by: " + string.Join(", ", nos.ToArray()) +
                        " — a new CN overrides again (latest wins).";
                    this.LblExistingCN.Visible = true;
                }
            }
            catch { }

            // The invoice's billed meter lines (flat/rental excluded — no reading to correct).
            _dt = _db.GetDataTable(
                "SELECT t.MeterTransKey, t.ServiceItemMeterTypeKey AS ItemMeterKey, t.ServiceItemKey AS ItemKey, " +
                "t.MeterTypeCode, t.MeterTransDate, t.MeterTransReading AS BilledReading, " +
                "i.ServiceItemNo, COALESCE(NULLIF(m.MachineSerialNo,''), i.SerialNumber) AS Serial, " +
                "ISNULL(mt.Description,'') AS MeterTypeName, " +
                "ISNULL(NULLIF(mt.ACItemCode,''), ISNULL(mt.StockCode,'')) AS ACItemCode, " +
                "ISNULL(c.DeptNo,'') AS DeptNo, ISNULL(c.ProjNo,'') AS ProjNo, " +
                "ISNULL(me.PeriodYear, YEAR(t.MeterTransDate)) AS PeriodYear, " +
                "ISNULL(me.PeriodMonth, MONTH(t.MeterTransDate)) AS PeriodMonth, " +
                "lg.LastReading, lg.[Usage] AS BilledUsage, lg.UnitPrice AS BilledRate, lg.Charge AS BilledCharge, " +
                // The rest of what the line was priced by, as it was priced. The credit is worked
                // out by re-running the billing engine, not by multiplying, so it needs all of it.
                "ISNULL(lg.FOCQty,0) AS BilledFoc, ISNULL(lg.RebatePct,0) AS BilledRebate, " +
                "ISNULL(lg.MinCharges,0) AS BilledMin, " +
                "ISNULL(c.FOCResetUnit,'M') AS FOCResetUnit, ISNULL(c.FOCResetN,0) AS FOCResetN, " +
                "ISNULL(m.TierMode,'T') AS TierMode, " +   // ATP-3: the meter's own tier rule
                // 1.5.0.17: the meter type's "divide usage by N", so the engine re-runs in the same
                // units the line was billed in (the log's Usage is the divided usage).
                "ISNULL(mt.UsageDivisor,0) AS UsageDivisor, ISNULL(mt.UsageDivisorRounding,'R') AS UsageDivisorRounding, " +
                // ...and the copies the invoice WAIVED, as billed (the log keeps them), so the engine
                // re-run reproduces the billed charge and a correction never re-bills waived copies.
                "ISNULL(lg.WaiveQty,0) AS WaiveQty, ISNULL(lg.WaiveReason,'') AS WaiveReason, " +
                // The ladder key, resolved exactly as ScpBillingRows resolves it: a per-meter
                // override beats the scheme code and is keyed '#<ItemMeterKey>'.
                "CASE WHEN pm.ItemMeterKey IS NOT NULL " +
                "     THEN '#' + CAST(m.ItemMeterKey AS varchar(20)) " +
                "     ELSE ISNULL(NULLIF(m.MeterMultiPriceCode,''), ISNULL(mt.MeterMultiPriceCode,'')) END AS MultiPriceCode, " +
                "ISNULL(m.ChargesRate,0) AS CurrentRate, ISNULL(m.FOCQty,0) AS CurrentFoc, pc.PrevCorrectReading, " +
                "ISNULL(pi.PrevInvNo,'') AS PrevInvNo, ISNULL(nn.NextInvNo,'') AS NextInvNo " +
                "FROM dbo.zSCP_MeterTrans t " +
                "JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = t.ServiceItemMeterTypeKey " +
                "JOIN dbo.zSCP2_Item i ON i.ItemKey = m.ItemKey " +
                "LEFT JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey " +
                "LEFT JOIN dbo.zSCP_MeterType mt ON mt.MeterTypeCode = t.MeterTypeCode " +
                "LEFT JOIN (SELECT DISTINCT ItemMeterKey FROM dbo.zSCP2_ItemMeterPrice) pm " +
                "       ON pm.ItemMeterKey = m.ItemMeterKey " +
                // TOP 1 per meter: an invoice spanning two stamped periods must not duplicate the line.
                "OUTER APPLY (SELECT TOP 1 e.PeriodYear, e.PeriodMonth FROM dbo.zSCP2_MeterEntry e " +
                "  WHERE e.InvoicedDocKey = t.SalesInvoiceDocKey AND e.ItemMeterKey = t.ServiceItemMeterTypeKey " +
                "  ORDER BY e.PeriodYear DESC, e.PeriodMonth DESC) me " +
                "OUTER APPLY (SELECT TOP 1 l.LastReading, l.[Usage], l.UnitPrice, l.Charge, " +
                "                    l.FOCQty, l.RebatePct, l.MinCharges, l.WaiveQty, l.WaiveReason " +
                "  FROM dbo.zSCP2_MeterReadingLog l " +
                "  WHERE l.ItemMeterKey = t.ServiceItemMeterTypeKey AND l.Source='INVOICE' " +
                "    AND l.DocNo='" + _invoiceDocNo.Replace("'", "''") + "' ORDER BY l.LogKey DESC) lg " +
                // A LATER CN's base = the machine's CURRENT corrected reading (the newest correction
                // on ANY invoice of this meter), never the raw billed value - otherwise a second CN
                // would re-credit copies an earlier CN already credited. Not scoped to this invoice:
                // the agreed scenario corrects a LATER invoice first and then an EARLIER one, and
                // that second CN must start from where the first one left the meter, not from the
                // older invoice's own billed figure.
                // The invoice that billed the range BELOW this one (its Max reading = our Min). Named
                // in the block message so the user is told exactly where the rest of the correction
                // belongs instead of just being stopped.
                "OUTER APPLY (SELECT TOP 1 pv.DocNo AS PrevInvNo FROM dbo.zSCP2_MeterReadingLog pv " +
                "  WHERE pv.ItemMeterKey = t.ServiceItemMeterTypeKey AND pv.Source = 'INVOICE' " +
                "    AND pv.Reading = lg.LastReading ORDER BY pv.LogKey DESC) pi " +
                // And the invoice that starts where this one ends — the one still holding the copies
                // ABOVE our Max, which must be corrected before this invoice can be touched.
                // t.MeterTransReading is this invoice's Max meter — the lg apply only carries
                // LastReading, so referencing lg.Reading was an invalid column.
                "OUTER APPLY (SELECT TOP 1 nx.DocNo AS NextInvNo FROM dbo.zSCP2_MeterReadingLog nx " +
                "  WHERE nx.ItemMeterKey = t.ServiceItemMeterTypeKey AND nx.Source = 'INVOICE' " +
                "    AND nx.LastReading = t.MeterTransReading ORDER BY nx.LogKey) nn " +
                "OUTER APPLY (SELECT TOP 1 p.MeterTransReading AS PrevCorrectReading FROM dbo.zSCP_MeterTrans p " +
                "  WHERE p.CNDocKey IS NOT NULL " +
                "    AND p.ServiceItemMeterTypeKey = t.ServiceItemMeterTypeKey ORDER BY p.MeterTransKey DESC) pc " +
                "WHERE t.SalesInvoiceDocKey = " + _invoiceDocKey + " AND t.CNDocKey IS NULL " +
                "AND ISNULL(mt.IsFlatCharge,'N') = 'N' " +
                "ORDER BY i.ServiceItemNo, t.MeterTypeCode", false);
            if (_dt.Rows.Count == 0)
            {
                XtraMessageBox.Show("No correctable meter lines on this invoice " +
                    "(rental / flat charges are corrected with a plain AutoCount credit note).",
                    "Correct with CN", MessageBoxButtons.OK, MessageBoxIcon.Information);
                this.BeginInvoke(new MethodInvoker(this.Close));
                return;
            }

            // Working columns: rate resolution + editable correction values. BaseReading = the value
            // the credit is measured FROM: the previous CN's corrected reading when one exists (a
            // second CN must not re-credit copies the first one already credited), else the billed.
            // The tier tables, loaded once. A rate can be a band rather than a number, and the
            // credit has to be worked out the way the invoice was.
            try { _ladders = ScpMultiPrice.LoadLadders(_db); }
            catch { _ladders = new Dictionary<string, List<decimal[]>>(); }

            _dt.Columns.Add("Rate", typeof(decimal));
            // Set when re-running the engine over the BILLED reading does not reproduce the
            // amount actually billed -- the pricing has been changed since, so nothing here can
            // honestly derive the credit and the figure has to be keyed by hand.
            _dt.Columns.Add("CannotDerive", typeof(bool));
            _dt.Columns.Add("BaseReading", typeof(decimal));
            _dt.Columns.Add("CorrectReading", typeof(decimal));
            _dt.Columns.Add("CreditCopies", typeof(decimal));
            _dt.Columns.Add("CreditAmount", typeof(decimal));
            _dt.Columns.Add("AmountOverridden", typeof(bool));
            // The ceiling a CN on THIS invoice may correct up to. Every invoice owns exactly the
            // range it billed, so the window can never reach into a neighbour's:
            //   MaxAllowed = MIN(this invoice's Max meter, the machine's current reading)
            // The Max term stops us crediting copies a LATER invoice charged for; the current-reading
            // term stops a second CN un-crediting what an earlier one already gave back.
            _dt.Columns.Add("MaxAllowed", typeof(decimal));
            _dt.Columns["BilledFoc"].ReadOnly = false;   // a pre-ATP-3 ladder line may take today's Free Qty below
            _dt.Columns["TierMode"].ReadOnly = false;    // ... or the tier rule the contract had when it was billed
            int cannot = 0;
            foreach (DataRow r in _dt.Rows)
            {
                // What the invoice CHARGED per copy, which is not always the number in the
                // meter's rate column. A metered line priced by a ladder bills the band -- the
                // rate column underneath it can be an older flat price nobody cleared, and
                // crediting at that price short-changes the customer on every corrected copy.
                decimal effRate;
                decimal rebuilt = ChargeAt(r, Dec(r["BilledReading"]), out effRate);
                // ATP-3: an invoice billed before free copies moved out of the ladders logged the
                // meter's Free Qty column, which a ladder then ignored -- its free copies were the
                // ladder's 0.00 band, and that band is the meter's Free Qty now. And a contract's tier
                // rule can be changed after an invoice was made. So a ladder line that does not
                // rebuild is tried with today's Free Qty, then with the other tier rule, and what is
                // tried is kept only if it reproduces the invoice to the cent.
                if (Math.Abs(rebuilt - Dec(r["BilledCharge"])) > 0.01m
                    && Convert.ToString(r["MultiPriceCode"]).Length > 0)
                {
                    object loggedFoc = r["BilledFoc"];
                    object loggedMode = r["TierMode"];
                    string otherMode = Convert.ToString(loggedMode).Trim().ToUpperInvariant() == "I" ? "T" : "I";
                    object[][] attempts = new object[][]
                    {
                        new object[] { Dec(r["CurrentFoc"]), loggedMode },
                        new object[] { loggedFoc, otherMode },
                        new object[] { Dec(r["CurrentFoc"]), otherMode }
                    };
                    bool rebuiltAlt = false;
                    foreach (object[] attempt in attempts)
                    {
                        r["BilledFoc"] = attempt[0];
                        r["TierMode"] = attempt[1];
                        decimal effAlt;
                        decimal alt = ChargeAt(r, Dec(r["BilledReading"]), out effAlt);
                        if (Math.Abs(alt - Dec(r["BilledCharge"])) <= 0.01m)
                        {
                            rebuilt = alt;
                            effRate = effAlt;
                            rebuiltAlt = true;
                            break;
                        }
                    }
                    if (!rebuiltAlt)
                    {
                        r["BilledFoc"] = loggedFoc;
                        r["TierMode"] = loggedMode;
                    }
                }
                bool derivable = Math.Abs(rebuilt - Dec(r["BilledCharge"])) <= 0.01m
                                 && Dec(r["BilledCharge"]) > 0m;
                r["CannotDerive"] = !derivable;
                if (!derivable) cannot++;
                r["Rate"] = derivable && effRate > 0m
                    ? effRate
                    : (r["BilledRate"] == DBNull.Value ? Dec(r["CurrentRate"]) : Dec(r["BilledRate"]));
                r["BaseReading"] = r["PrevCorrectReading"] == DBNull.Value
                    ? Dec(r["BilledReading"]) : Dec(r["PrevCorrectReading"]);
                decimal invMax = Dec(r["BilledReading"]), baseRd = Dec(r["BaseReading"]);
                r["MaxAllowed"] = baseRd < invMax ? baseRd : invMax;
                r["CorrectReading"] = Dec(r["BaseReading"]);   // credit 0 until edited
                r["CreditCopies"] = 0m;
                r["CreditAmount"] = 0m;
                r["AmountOverridden"] = false;
            }
            if (cannot > 0)
            {
                this.LblExistingCN.Text =
                    (this.LblExistingCN.Visible ? this.LblExistingCN.Text + "   " : "") +
                    cannot + " line" + (cannot == 1 ? " has" : "s have") + " been re-priced since this " +
                    "invoice -- their credit cannot be worked out and must be keyed by hand.";
                this.LblExistingCN.Visible = true;
            }
            this.GridLines.DataSource = _dt;
            this.GridViewLines.CellValueChanged +=
                new DevExpress.XtraGrid.Views.Base.CellValueChangedEventHandler(GridViewLines_CellValueChanged);
            this.GridViewLines.RowCellStyle +=
                new DevExpress.XtraGrid.Views.Grid.RowCellStyleEventHandler(GridViewLines_RowCellStyle);
            RefreshTotal();
        }

        private static decimal Dec(object v)
        {
            return v == null || v == DBNull.Value ? 0m : Convert.ToDecimal(v);
        }

        /// <summary>
        /// What this line would have been charged if the meter had read <paramref name="reading"/>.
        ///
        /// <para>The billing engine, run again over the pricing the log froze at invoice time. Not
        /// a multiplication: a metered line is a ladder band, a free allowance, a rebate and a
        /// minimum floor before it is a rate, and only three lines in four are actually
        /// <c>copies x rate</c>.</para>
        /// </summary>
        private decimal ChargeAt(DataRow r, decimal reading, out decimal effUnitPrice)
        {
            MeterBillLine ln = new MeterBillLine();
            ln.IsFlat = false;   // flat lines never reach this screen -- the query excludes them
            ln.Last = Dec(r["LastReading"]);
            ln.Current = reading;
            ln.Rate = r["BilledRate"] == DBNull.Value ? Dec(r["CurrentRate"]) : Dec(r["BilledRate"]);
            ln.MinCharges = Dec(r["BilledMin"]);
            ln.Foc = Dec(r["BilledFoc"]);
            ln.RebatePct = Dec(r["BilledRebate"]);
            ln.MultiPriceCode = r["MultiPriceCode"] == DBNull.Value ? "" : Convert.ToString(r["MultiPriceCode"]);
            ln.FocResetCount = ScpMultiPrice.FocResetCount(
                Convert.ToString(r["FOCResetUnit"]),
                r["FOCResetN"] == DBNull.Value ? 0 : Convert.ToInt32(r["FOCResetN"]),
                DaysInBilledMonth(r));
            // Band by band or threshold, as the contract prices its tiers (ATP-3).
            ln.TierIncremental = Convert.ToString(r["TierMode"]).Trim().ToUpperInvariant() == "I";
            ScpInvoiceBuilder.ReadDivisor(ln, r);   // 1.5.0.17
            ScpInvoiceBuilder.ReadWaive(ln, r);     // 1.5.0.17: the waive as billed
            ScpInvoiceBuilder.ComputeCharge(ln, _ladders);
            effUnitPrice = ln.EffUnitPrice;
            return ln.Charge;
        }

        private static int DaysInBilledMonth(DataRow r)
        {
            int y = r["PeriodYear"] == DBNull.Value ? 0 : Convert.ToInt32(r["PeriodYear"]);
            int mo = r["PeriodMonth"] == DBNull.Value ? 0 : Convert.ToInt32(r["PeriodMonth"]);
            if (y < 1 || mo < 1 || mo > 12) return 30;
            return DateTime.DaysInMonth(y, mo);
        }

        /// <summary>
        /// The credit for giving <paramref name="copies"/> copies back.
        ///
        /// <para>What the line billed, less what it would have billed at the corrected reading.
        /// Multiplying the copies by a rate answers a different question and gets it wrong a
        /// quarter of the time: a line sitting on its minimum charge does not get cheaper when
        /// copies come off it, copies that fall back inside a free allowance were never charged
        /// for, and a ladder charges the band, not the number in the rate column.</para>
        ///
        /// <para>A line whose pricing has changed since the invoice cannot be derived at all --
        /// there the old multiplication is kept, the row is flagged, and the amount is the
        /// operator's to key.</para>
        /// </summary>
        private decimal CreditFor(DataRow r, decimal copies)
        {
            if (copies <= 0m) return 0m;
            if (r["CannotDerive"] != DBNull.Value && Convert.ToBoolean(r["CannotDerive"]))
                return Math.Round(copies * Dec(r["Rate"]), 2);
            decimal ignored;
            decimal after = ChargeAt(r, Dec(r["CorrectReading"]), out ignored);
            decimal credit = Dec(r["BilledCharge"]) - after;
            return credit > 0m ? Math.Round(credit, 2) : 0m;
        }

        private void GridViewLines_CellValueChanged(object sender, DevExpress.XtraGrid.Views.Base.CellValueChangedEventArgs e)
        {
            if (_recalc || e.Column == null || e.RowHandle < 0) return;
            DataRow r = this.GridViewLines.GetDataRow(e.RowHandle);
            if (r == null) return;
            _recalc = true;
            try
            {
                if (e.Column.FieldName == "CorrectReading")
                {
                    decimal copies = Dec(r["BaseReading"]) - Dec(r["CorrectReading"]);
                    r["CreditCopies"] = copies;
                    r["CreditAmount"] = CreditFor(r, copies);
                    r["AmountOverridden"] = false;
                }
                else if (e.Column.FieldName == "CreditAmount")
                {
                    r["AmountOverridden"] = true;
                }
            }
            finally { _recalc = false; }
            RefreshTotal();
        }

        // Negative credit (correct reading HIGHER than billed) = red — blocked at Generate.
        private void GridViewLines_RowCellStyle(object sender, DevExpress.XtraGrid.Views.Grid.RowCellStyleEventArgs e)
        {
            if (e.Column == null) return;
            DataRow r = this.GridViewLines.GetDataRow(e.RowHandle);
            if (r == null) return;
            if (e.Column.FieldName == "CreditCopies" && Dec(r["CreditCopies"]) < 0m)
            {
                e.Appearance.ForeColor = System.Drawing.Color.White;
                e.Appearance.BackColor = System.Drawing.Color.FromArgb(198, 40, 40);
                return;
            }
            // Outside the allowed window, flagged AS THEY TYPE so both limits are obvious long
            // before Generate refuses. The blocks themselves live in the pre-pass.
            //   floor = this invoice's Min meter (going lower belongs to the earlier invoice)
            //   ceiling = the machine's current reading (a CN only gives copies BACK)
            if (e.Column.FieldName == "CorrectReading")
            {
                decimal keyed = Dec(r["CorrectReading"]);
                if (keyed < Dec(r["LastReading"]) || keyed > Dec(r["MaxAllowed"]))
                {
                    e.Appearance.ForeColor = System.Drawing.Color.White;
                    e.Appearance.BackColor = System.Drawing.Color.FromArgb(198, 40, 40);
                    e.Appearance.FontStyleDelta = System.Drawing.FontStyle.Bold;   // stays bold when it turns red
                }
            }
        }

        private void RefreshTotal()
        {
            decimal total = 0m;
            foreach (DataRow r in _dt.Rows)
                if (Dec(r["CreditCopies"]) > 0m) total += Dec(r["CreditAmount"]);
            this.LblTotal.Text = "Credit total:  " + total.ToString("n2");
        }

        private void BtnGenerate_Click(object sender, EventArgs e)
        {
            this.GridViewLines.PostEditor();
            this.GridViewLines.UpdateCurrentRow();

            // Pre-pass: every hard block surfaces BEFORE any confirmation prompt.
            foreach (DataRow r in _dt.Rows)
            {
                // The machine still stands ABOVE this invoice's range — a later invoice is holding
                // those copies and has to be corrected first. Correcting here would credit copies
                // this invoice never charged for, the mirror image of the Min-meter case.
                if (Dec(r["BaseReading"]) > Dec(r["BilledReading"]))
                {
                    string nextInv = Convert.ToString(r["NextInvNo"] == DBNull.Value ? "" : r["NextInvNo"]).Trim();
                    XtraMessageBox.Show(
                        "Machine " + Convert.ToString(r["ServiceItemNo"]) + " / " +
                        Convert.ToString(r["MeterTypeCode"]) + "\r\n\r\n" +
                        "This machine currently reads " + Dec(r["BaseReading"]).ToString("n0") +
                        ", which is above this invoice's range (" + Dec(r["LastReading"]).ToString("n0") +
                        " to " + Dec(r["BilledReading"]).ToString("n0") + ").\r\n\r\n" +
                        (nextInv.Length > 0
                            ? "Correct " + nextInv + " down to " + Dec(r["BilledReading"]).ToString("n0") +
                              " first — that invoice still holds the copies above this one."
                            : "Correct the LATER invoice down to " + Dec(r["BilledReading"]).ToString("n0") +
                              " first — it still holds the copies above this one."),
                        "Correct with CN", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                // HARD CEILING: MaxAllowed. A CN only gives copies BACK, and only the ones this
                // invoice charged for.
                if (Dec(r["CorrectReading"]) > Dec(r["MaxAllowed"]))
                {
                    XtraMessageBox.Show(
                        "Machine " + Convert.ToString(r["ServiceItemNo"]) + " / " +
                        Convert.ToString(r["MeterTypeCode"]) + "\r\n\r\n" +
                        "You keyed " + Dec(r["CorrectReading"]).ToString("n0") +
                        ", above the highest this invoice can be corrected to (" +
                        Dec(r["MaxAllowed"]).ToString("n0") + ").\r\n\r\n" +
                        "A credit note only gives copies back. Extra usage is billed with a " +
                        "supplementary invoice, not corrected here.",
                        "Correct with CN", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (Dec(r["CreditCopies"]) > 0m && Dec(r["CreditAmount"]) < 0m)
                {
                    XtraMessageBox.Show("Machine " + Convert.ToString(r["ServiceItemNo"]) + " / " +
                        Convert.ToString(r["MeterTypeCode"]) + ": the credit amount cannot be negative.",
                        "Correct with CN", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                // HARD FLOOR (customer 10/08): a CN may never credit more copies than THIS invoice
                // billed. The floor is the invoice's own Min meter — the reading it started from.
                // Their Q1 case: INV2609 billed 3,000 -> 4,500, so its CN can only bring the meter
                // back to 3,000; reaching 2,800 needs a SECOND CN on INV2608, which billed the
                // 1,000 -> 3,000 range. Letting one CN jump straight to 2,800 would credit copies
                // that invoice never charged for.
                decimal minRead = Dec(r["LastReading"]);
                if (Dec(r["CreditCopies"]) > 0m && Dec(r["CorrectReading"]) < minRead)
                {
                    string prevInv = Convert.ToString(r["PrevInvNo"] == DBNull.Value ? "" : r["PrevInvNo"]).Trim();
                    XtraMessageBox.Show(
                        "Machine " + Convert.ToString(r["ServiceItemNo"]) + " / " +
                        Convert.ToString(r["MeterTypeCode"]) + "\r\n\r\n" +
                        // The invoice's OWN range (Min meter -> Max meter), not the current base:
                        // after an earlier CN the base sits lower, and quoting that would misstate
                        // what this invoice charged for.
                        "This invoice billed from " + minRead.ToString("n0") + " to " +
                        Dec(r["BilledReading"]).ToString("n0") + ", so the lowest it can be corrected to is " +
                        minRead.ToString("n0") + ".\r\n" +
                        "You keyed " + Dec(r["CorrectReading"]).ToString("n0") +
                        " — that would credit copies this invoice never charged for.\r\n\r\n" +
                        (prevInv.Length > 0
                            ? "To go below " + minRead.ToString("n0") + ", correct " + prevInv +
                              " as well — that is the invoice which billed the range underneath."
                            : "To go below " + minRead.ToString("n0") + ", correct the EARLIER invoice " +
                              "that billed the range underneath."),
                        "Correct with CN", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }

            List<CnCorrectionLine> lines = new List<CnCorrectionLine>();
            decimal total = 0m;
            foreach (DataRow r in _dt.Rows)
            {
                decimal copies = Dec(r["CreditCopies"]);
                if (copies <= 0m) continue;
                // (The "more copies than this invoice billed" case is now a HARD block in the
                // pre-pass above — the Min-meter floor — not a prompt the user can click past.)
                CnCorrectionLine l = new CnCorrectionLine();
                l.ItemMeterKey = Convert.ToInt64(r["ItemMeterKey"]);
                l.ItemKey = Convert.ToInt64(r["ItemKey"]);
                l.MeterTypeCode = Convert.ToString(r["MeterTypeCode"]);
                l.MeterTypeName = Convert.ToString(r["MeterTypeName"]);
                l.ACItemCode = Convert.ToString(r["ACItemCode"]);
                l.ServiceItemNo = Convert.ToString(r["ServiceItemNo"]);
                l.Serial = Convert.ToString(r["Serial"]);
                l.DeptNo = Convert.ToString(r["DeptNo"]);
                l.ProjNo = Convert.ToString(r["ProjNo"]);
                // The credit is measured from the BASE (previous CN's corrected reading when one
                // exists) — the CN description and log then show "base -> correct" truthfully.
                l.BilledReading = Dec(r["BaseReading"]);
                l.BilledUsage = Dec(r["BilledUsage"]);
                l.CorrectReading = Dec(r["CorrectReading"]);
                l.CreditCopies = copies;
                l.Rate = Dec(r["Rate"]);
                l.CreditAmount = Dec(r["CreditAmount"]);
                l.AmountOverridden = r["AmountOverridden"] != DBNull.Value && Convert.ToBoolean(r["AmountOverridden"]);
                l.BilledTransDate = Convert.ToDateTime(r["MeterTransDate"]);
                l.PeriodYear = Convert.ToInt32(r["PeriodYear"]);
                l.PeriodMonth = Convert.ToInt32(r["PeriodMonth"]);
                lines.Add(l);
                total += l.CreditAmount;
            }
            if (lines.Count == 0)
            {
                XtraMessageBox.Show("Nothing to credit - key a lower Correct Reading on at least one meter.",
                    "Correct with CN", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            DateTime cnDate = this.DtCNDate.EditValue is DateTime ? (DateTime)this.DtCNDate.EditValue : DateTime.Today;
            if (XtraMessageBox.Show(
                    "Create a Sales Credit Note against " + _invoiceDocNo + "?\r\n\r\n" +
                    "   • " + lines.Count + " meter line(s), credit total " + total.ToString("n2") + "\r\n" +
                    "   • Each machine's LAST METER READING becomes the corrected value\r\n" +
                    "     (future billing starts from it; the latest CN always wins)\r\n" +
                    (this.ChkKnockOff.Checked ? "   • The CN will be knocked off against this invoice\r\n" : "") +
                    "\r\nContinue?",
                    "Correct with CN", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                long cnDocKey;
                string koWarn;
                string cnNo = ScpCreditNoteBuilder.CreateCorrectionCN(_db, _debtorCode, _invoiceDocKey,
                    _invoiceDocNo, cnDate, this.TxtReason.Text.Trim(), this.ChkKnockOff.Checked,
                    lines, out cnDocKey, out koWarn);
                DialogResult open = XtraMessageBox.Show("Credit Note " + cnNo + " created." +
                    (koWarn.Length > 0 ? "\r\n\r\n⚠ " + koWarn : "") +
                    "\r\n\r\nOpen it in the Credit Note module now?",
                    "Correct with CN", MessageBoxButtons.YesNo,
                    koWarn.Length > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
                if (open == DialogResult.Yes) OpenCreditNote(cnDocKey);
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            catch (Exception ex)
            {
                XtraMessageBox.Show("Credit note failed:\r\n" + ex.Message, "Correct with CN",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // Opens the created CN in AutoCount's own Credit Note entry form (amend/delete there —
        // the reconcile picks up whatever the user does to it).
        private void OpenCreditNote(long cnDocKey)
        {
            try
            {
                AutoCount.Invoicing.Sales.CreditNote.CreditNoteCommand cmd =
                    AutoCount.Invoicing.Sales.CreditNote.CreditNoteCommand.Create(
                        AutoCount.Authentication.UserSession.CurrentUserSession, _db);
                AutoCount.Invoicing.Sales.CreditNote.CreditNote doc = cmd.Edit(cnDocKey);
                if (doc == null)
                {
                    XtraMessageBox.Show("Credit note not found.", "Correct with CN");
                    return;
                }
                using (AutoCount.Invoicing.Sales.CreditNote.FormCreditNoteEntry f =
                    new AutoCount.Invoicing.Sales.CreditNote.FormCreditNoteEntry(doc))
                {
                    f.ShowDialog(this);
                }
            }
            catch (Exception ex)
            {
                XtraMessageBox.Show("Open credit note failed:\r\n" + ex.Message, "Correct with CN",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
