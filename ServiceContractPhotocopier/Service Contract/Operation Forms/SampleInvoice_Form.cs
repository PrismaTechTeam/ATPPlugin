using System;
using System.Collections.Generic;
using System.Data;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using ServiceContractPhotocopier.Classes;
using ServiceContractPhotocopier.ServiceContract.OperationForms;

namespace ServiceContractPhotocopier
{
    /// <summary>
    /// What this contract's invoice will look like — before a single reading exists.
    ///
    /// <para>The settings that decide an invoice's shape are spread over three screens and none of
    /// them shows the result: the Billing Format says how lines merge, the machines carry the prices,
    /// and Lines &amp; Price can override the rental. Whether that adds up to one line or seven is
    /// only discoverable today by generating a real invoice, which needs a month of readings first.
    /// This answers the question at the moment the contract is being set up, which is when it is
    /// actually being asked.</para>
    ///
    /// <para><b>It is the same engine.</b> The lines are real <see cref="MeterBillLine"/>s put through
    /// <see cref="ScpInvoiceLayout.FoldWith"/>, <see cref="ScpInvoiceBuilder.ComputeCharge"/> and
    /// <see cref="ScpInvoiceBuilder.ComposeFoldedDescription"/> — the same three the billing run uses.
    /// A preview that computed its own answer would eventually promise something Generate does not
    /// produce, and would be worse than no preview at all.</para>
    ///
    /// <para>Only the READINGS are invented: every machine is given a month of usage, so the copies
    /// and the money are illustrative while the SHAPE — how many invoices, how many lines, what each
    /// line says and which machines it covers — is exactly what will come out.</para>
    ///
    /// <para>It renders as a printed document rather than a grid of rows, because a grid answers
    /// "how many lines" and the question actually being asked is "does this read like an invoice" —
    /// whether the wording, the units and the money on the page make sense to the person paying it.
    /// One sheet per invoice, and the printing system brings zoom, print and PDF export with it.</para>
    /// </summary>
    public partial class SampleInvoice_Form : XtraForm
    {
        private readonly AutoCount.Data.DBSetting _db;
        private readonly List<ItemEditData> _items;
        private readonly string _contractNo;
        private readonly string _debtor;
        private readonly char _rentalMode;
        private readonly char _meterMode;
        private readonly bool _hasFormat;
        /// <summary>What the machine line names -- model, duty label, or both. Read live from the
        /// format when the preview is opened, so it matches what Generate will do.</summary>
        private readonly char _machineLineShows = ScpBillingFormat.MACHINE_LINE_BOTH;

        /// <summary>What the line names under the charge. Set by the caller from the contract, so
        /// the picture shows the same thing the run will print.</summary>
        public bool ShowModel = true;
        public bool ShowSerial = true;
        public bool ShowUnits = true;
        public bool ShowReadings = true;
        private readonly string _formatName;
        private readonly bool _rentalSeparate;
        private readonly bool _perMachine;
        private readonly Dictionary<string, decimal> _groupPrices;
        /// <summary>The layout this contract names in Invoice Template ("" = the book's default).</summary>
        private readonly string _invoiceTemplate = "";
        /// <summary>Whether this book still folds rentals the old way — what a contract with no
        /// Billing Format is actually billed under.</summary>
        private bool _legacyRentalFold;
        private string _footer = "";
        // The customer block, read from the book so the sample carries the same "To:" the real
        // document does rather than a bare account code.
        private string _debtorName = "";
        private string _debtorAddress = "";
        private string _debtorAttn = "";
        private string _terms = "";

        public SampleInvoice_Form()
        {
            InitializeComponent();
        }

        public SampleInvoice_Form(AutoCount.Data.DBSetting db, List<ItemEditData> items,
            string contractNo, string debtor, string formatName, bool hasFormat,
            char rentalMode, char meterMode, bool rentalSeparate, bool perMachine,
            Dictionary<string, decimal> groupPrices, string invoiceTemplate,
            char machineLineShows) : this()
        {
            _db = db;
            _items = items ?? new List<ItemEditData>();
            _contractNo = contractNo ?? "";
            _debtor = debtor ?? "";
            _formatName = formatName ?? "";
            _hasFormat = hasFormat;
            _rentalMode = rentalMode;
            _meterMode = meterMode;
            _rentalSeparate = rentalSeparate;
            _perMachine = perMachine;
            _groupPrices = groupPrices ?? new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            _invoiceTemplate = invoiceTemplate ?? "";
            _machineLineShows = machineLineShows;
        }

        /// <summary>The contract's agreed line terms, handed over so the preview can price a group
        /// ladder the way the billing run does. Set by the caller before ShowDialog; empty means the
        /// contract has agreed nothing and every machine keeps its own price.</summary>
        public Dictionary<string, ScpLineTerms> LineTerms;


        /// <summary>The rental billed a month ahead, as the contract screen has it (ATP-10): the sample's
        /// rental line then pays for NEXT month, "(14/36) OCT 2026". Set by the caller.</summary>
        public bool RentalInAdvance;

        /// <summary>Every rental as one lump-sum line, 1 MTH at the total, as the contract has it.</summary>
        public bool RentalLumpSum;

        private void OnFormLoad(object sender, EventArgs e)
        {
            _legacyRentalFold = ScpInvoiceLayout.LegacyRentalFold(_db);
            LoadDebtor();
            List<SampleInvoiceDoc> docs = Build();

            // The book's OWN invoice layout first -- the same design a real printed invoice uses,
            // and the one this contract names in Invoice Template. Nothing is created or posted to
            // get it: the report is handed a data set shaped like the one the print path loads.
            //
            // The hand-drawn report stays as the fallback, because a book with no invoice layout at
            // all, or a layout this data trips over, must still show the operator something. Which
            // one was used is said out loud in the header, so a fallback is never mistaken for the
            // real thing.
            string layoutName, why;
            DevExpress.XtraReports.UI.XtraReport real = ScpSampleInvoiceDocSource.Build(
                _db, AutoCount.Authentication.UserSession.CurrentUserSession, _invoiceTemplate,
                docs, out layoutName, out why);
            if (real != null)
            {
                PrintPreview.PrintingSystem = real.PrintingSystem;
                LblHeader.Text += "        layout: " + (layoutName.Length > 0 ? layoutName : "(book default)");
                return;
            }

            ScpSampleInvoiceReport rpt = ScpSampleInvoiceReport.Create(docs, _footer, SampleInvoiceCompany.Load(_db));
            rpt.CreateDocument();
            PrintPreview.PrintingSystem = rpt.PrintingSystem;
            LblHeader.Text += "        layout: built-in sample" +
                (why.Length > 0 ? "  (the book's own layout could not be used: " + why + ")" : "");
        }

        /// <summary>The customer's name, address and terms. Never throws — a debtor that cannot be
        /// read simply prints as its code, which is still a usable sample.</summary>
        private void LoadDebtor()
        {
            if (_debtor.Length == 0) return;
            try
            {
                DataTable t = _db.GetDataTable(
                    "SELECT TOP 1 ISNULL(CompanyName,'') AS CompanyName, ISNULL(Address1,'') AS A1, " +
                    "ISNULL(Address2,'') AS A2, ISNULL(Address3,'') AS A3, ISNULL(Address4,'') AS A4, " +
                    "ISNULL(Attention,'') AS Attn, ISNULL(TermCode,'') AS TermCode " +
                    "FROM dbo.Debtor WHERE AccNo = N'" + _debtor.Replace("'", "''") + "'", false);
                if (t.Rows.Count == 0) return;
                DataRow r = t.Rows[0];
                _debtorName = Convert.ToString(r["CompanyName"]).Trim();
                List<string> lines = new List<string>();
                foreach (string col in new string[] { "A1", "A2", "A3", "A4" })
                {
                    string v = Convert.ToString(r[col]).Trim();
                    if (v.Length > 0) lines.Add(v);
                }
                _debtorAddress = string.Join(Environment.NewLine, lines.ToArray());
                _debtorAttn = Convert.ToString(r["Attn"]).Trim();
                _terms = Convert.ToString(r["TermCode"]).Trim();
            }
            catch { }
        }

        // ---------- the sample fleet ----------

        /// <summary>Turns the contract's machines into the bill lines a month would produce. The
        /// prices are the contract's own; only the meter readings are invented.</summary>
        /// <summary>The stock item a meter's charges are billed under, read the same way Generate
        /// reads it -- the meter type's own ACItemCode, falling back to its StockCode. A type that
        /// names neither bills under nothing, which is what a real invoice from it would do.</summary>
        private string ChargeItemOf(string meterTypeCode)
        {
            if (_chargeItems == null)
            {
                _chargeItems = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    DataTable t = _db.GetDataTable(
                        "SELECT MeterTypeCode, ISNULL(NULLIF(ACItemCode,), ISNULL(StockCode,)) AS ChargeItem " +
                        "FROM dbo.zSCP_MeterType", false);
                    foreach (DataRow r in t.Rows)
                        _chargeItems[Convert.ToString(r["MeterTypeCode"]).Trim()] =
                            Convert.ToString(r["ChargeItem"]).Trim();
                }
                catch { }
            }
            string code;
            return _chargeItems.TryGetValue((meterTypeCode ?? "").Trim(), out code) ? code : "";
        }

        private Dictionary<string, string> _chargeItems;

        /// <summary>1.5.0.17: the meter type's "divide usage by N" and its rounding, so a plotter's
        /// sample line shows the same "678 (5423/8)" the invoice will.</summary>
        private void ApplyDivisorOf(string meterTypeCode, MeterBillLine l)
        {
            if (_divisors == null)
            {
                _divisors = new Dictionary<string, object[]>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    DataTable t = _db.GetDataTable(
                        "SELECT MeterTypeCode, ISNULL(UsageDivisor,0) AS UsageDivisor, " +
                        "ISNULL(UsageDivisorRounding,'R') AS UsageDivisorRounding FROM dbo.zSCP_MeterType", false);
                    foreach (DataRow r in t.Rows)
                        _divisors[Convert.ToString(r["MeterTypeCode"]).Trim()] =
                            new object[] { Convert.ToDecimal(r["UsageDivisor"]), Convert.ToString(r["UsageDivisorRounding"]) };
                }
                catch { }
            }
            object[] v;
            if (!_divisors.TryGetValue((meterTypeCode ?? "").Trim(), out v)) return;
            l.UsageDivisor = (decimal)v[0];
            string rd = ((string)v[1] ?? "").Trim().ToUpperInvariant();
            l.UsageDivisorRounding = rd.Length > 0 ? rd[0] : ScpInvoiceBuilder.DIVISOR_ROUND;
        }

        private Dictionary<string, object[]> _divisors;

        /// <summary>Every tier ladder in the book, plus the own-ladders the machines on THIS contract
        /// are carrying. Without it the preview priced tiered meters at their flat rate — which for a
        /// meter that has only a ladder is nothing, so the sample showed a black line at RM 0.00, and
        /// two machines on different ladders merged onto it because a line keys on the ladder and both
        /// were reading as "no ladder". Generate has always loaded this; the preview had not.</summary>
        private Dictionary<string, List<decimal[]>> _ladders;

        private List<MeterBillLine> BuildLines()
        {
            _ladders = ScpMultiPrice.LoadLadders(_db);
            List<MeterBillLine> lines = new List<MeterBillLine>();
            DateTime period = DateTime.Today;
            int seed = 0;

            foreach (ItemEditData d in _items)
            {
                if (d == null || d.IsGroupItem || d.Inactive || d.Meters == null) continue;
                seed++;
                foreach (DataRow mr in d.Meters.Rows)
                {
                    if (mr.RowState == DataRowState.Deleted) continue;
                    string type = Str(mr, "MeterTypeCode").Trim();
                    if (type.Length == 0) continue;
                    string role = Str(mr, "MeterRole").Trim().ToUpperInvariant();

                    MeterBillLine l = new MeterBillLine();
                    l.ContractKey = 1;
                    l.ContractNo = _contractNo;
                    l.ItemKey = seed;
                    l.ItemName = string.IsNullOrEmpty(d.ServiceItemNo) ? "<NEW>" : d.ServiceItemNo;
                    l.SerialNumber = d.SerialNumber ?? "";
                    l.ModelCode = d.ItemCode ?? "";
                    l.MergeGroupCode = d.MergeGroupCode ?? "";
                    l.MergeGroupCodeMeter = d.MergeGroupCodeMeter ?? "";
                    // Which INVOICE this machine goes on. Normalised the way the billing run
                    // normalises it, so the two agree about what counts as the same group.
                    l.BillGroupCode = ScpStrategy.SanitizeBillGroup(d.BillGroupCode);
                    l.LineGroupCode = d.LineGroupCode ?? "";
                    l.MeterTypeCode = type;
                    l.MeterTypeName = Str(mr, "Description");
                    l.ACItemCode = ChargeItemOf(type);
                    ApplyDivisorOf(type, l);   // 1.5.0.17
                    l.NewMoneyRules = _hasFormat;
                    l.TierIncremental = Str(mr, "TierMode").Trim().ToUpperInvariant() == "I";   // ATP-3: per meter
                    l.MachineLineShows = _machineLineShows;
                    l.ShowModel = ShowModel;
                    l.ShowSerial = ShowSerial;
                    l.ShowUnits = ShowUnits;
                    l.ShowReadings = ShowReadings;
                    l.AuditDate = period;
                    l.LastDate = period.AddMonths(-1);
                    l.PeriodEnd = period;
                    l.MinCharges = Dec(mr, "MinimumCharges");
                    l.Rate = Dec(mr, "ChargesRate");
                    l.Foc = Dec(mr, "FOCQty");
                    l.RebatePct = Dec(mr, "RebateQtyInPercent");
                    l.MultiPriceCode = Str(mr, "MeterMultiPriceCode");

                    // A meter may carry a ladder of its OWN instead of naming one off the master list.
                    // It is held on the row as a CSV, so it is read here without going near the database
                    // -- which also means a ladder typed a minute ago and not yet saved shows up in the
                    // sample. The key only has to be unique within this preview, and being per-meter is
                    // exactly what keeps such a machine off anybody else's line.
                    string ownCsv = Str(mr, "CustomTiers").Trim();
                    if (ownCsv.Length > 0)
                    {
                        string ownKey = "#S" + seed + ":" + type;
                        _ladders[ownKey] = ServiceContractPhotocopier.ServiceContract.OperationForms
                                             .zSCP2_Item_Form.ParseTiersCsv(ownCsv);
                        l.MultiPriceCode = ownKey;
                    }
                    l.WaiveScope = Str(mr, "WaiveScope");
                    l.CommitScope = Str(mr, "CommitScope");

                    bool isWaive = ScpStrategy.IsWaiveRole(role, false);
                    bool isCommit = ScpStrategy.IsCommittedMinRole(role, type, l.MinCharges);
                    bool isRental = !isWaive && !isCommit && ScpStrategy.IsRentalRole(role, type);

                    if (isRental || isWaive || isCommit)
                    {
                        l.IsFlat = true;
                        l.IsRental = isRental;
                        l.IsWaiveMeter = isWaive;
                        l.RentalMonths = 36;
                        l.RentalStartDate = period.AddMonths(-12);
                        l.RentalBasis = RentalInAdvance ? 'P' : 'A';
                        if (isRental && RentalInAdvance)
                        {
                            // This month's bill carries next month's rental (ATP-10).
                            int n = ScpStrategy.RentalPeriodN(l.RentalStartDate.Value, 'P', period.Year, period.Month);
                            l.RentalFromN = n;
                            l.RentalToN = n;
                        }
                        if (isCommit)
                        {
                            // The shortfall IS knowable here -- the copies on this preview are the
                            // ones being previewed. It used to say "worked out at Generate", which told
                            // the reader nothing and told the customer less; the arithmetic is done by
                            // the same class the invoice uses, at the end of BuildLines once every
                            // copy line has a charge.
                            l.IsCommittedMin = true;
                            l.CommittedAmount = l.MinCharges;
                            l.AlwaysBill = true;
                            l.Charge = 0m;
                        }
                        else if (isWaive)
                        {
                            // Shown for its SHAPE, priced 0 — the same treatment the committed minimum
                            // gets three lines up, and for the same reason: whether it fires is decided
                            // against a real month, and this month is invented.
                            //
                            // It used to print its full amount, which read as a promise. A contract whose
                            // deal is "reach 900 and the rental is free" showed −815.00 on a preview whose
                            // copies came to 429 — money the customer will never be credited, subtracted
                            // from a total that then did not match the invoice either.
                            // Priced 0 and saying WHY: a waive turns on what a real month does, and
                            // this month is invented. The terms are printed as figures rather than as
                            // a promise, so the reader can check the deal without being shown money
                            // that may never be credited.
                            l.Charge = 0m;
                            l.AlwaysBill = true;
                            decimal waiveAmt = Math.Abs(l.MinCharges != 0m ? l.MinCharges : l.Rate);
                            decimal waiveAt = Dec(mr, "WaiveTargetAmount");
                            int waiveN = (int)Dec(mr, "WaiveFirstNMonths");
                            string terms = waiveN > 0
                                ? "free for the first " + waiveN + " month" + (waiveN == 1 ? "" : "s")
                                : (waiveAt > 0m
                                    ? "when this month's copies reach " + waiveAt.ToString("n2")
                                    : "every month");
                            l.StrategyNote = "RENTAL WAIVE " + waiveAmt.ToString("n2") + " · " + terms;

                            // FREE MONTHS ARE NOT A WAIVE, and the preview has to show which deal
                            // this is. A free window costs nothing to picture: the rental is simply
                            // not charged, so the window is carried through and anchored at THIS
                            // month -- a deal that gives twelve free months should be pictured
                            // inside them, not after they ran out.
                            //
                            // A waive earned by COPIES is the opposite: it turns on what a real
                            // month does, and this month is invented. Its amount is cleared so the
                            // engine cannot price it here -- the terms print as figures above, not
                            // as money the customer may never be credited.
                            l.WaiveFirstNMonths = waiveN;
                            l.WaiveTargetAmount = 0m;
                            if (waiveN > 0) l.RentalStartDate = period;
                            else { l.MinCharges = 0m; l.Rate = 0m; }
                        }
                        else
                        {
                            ScpInvoiceBuilder.ComputeCharge(l, _ladders);
                        }
                    }
                    else
                    {
                        // A month of copies. Varied per machine so a merged line visibly sums them.
                        decimal usage = role == "CL" ? 900 + seed * 137 : 4200 + seed * 613;
                        l.ColorLabel = role == "CL" ? "Colour" : (role == "BK" ? "Black" : "Usage");
                        l.Last = 100000 + seed * 1000;
                        l.Current = l.Last + usage;
                        ScpInvoiceBuilder.ComputeCharge(l, _ladders);
                    }
                    lines.Add(l);
                }
            }
            ApplyGroupPrices(lines);
            // Tier pricing agreed over a group is priced over the group's copies, not machine by
            // machine -- the preview has to show the same money the run will bill.
            if (LineTerms != null && LineTerms.Count > 0)
            {
                Dictionary<long, Dictionary<string, ScpLineTerms>> termsByCt =
                    new Dictionary<long, Dictionary<string, ScpLineTerms>>();
                termsByCt[0L] = LineTerms;
                ScpGroupLadder.Apply(lines, termsByCt, _ladders);
            }
            // Waive first, minimum after — the order the billing run uses. A waive is decided by what
            // the copies came to, so it reads charges; a minimum then tops those charges up. Reverse
            // them and a machine topped up to its floor would earn a credit it did not print for.
            ServiceContractPhotocopier.Classes.ScpWaiveMeter.Apply(
                lines, DateTime.Today.Year, DateTime.Today.Month);
            lines.RemoveAll(delegate(MeterBillLine lx) { return lx.Suppressed; });
            // Last, because a minimum is measured against charges that have to exist first.
            ScpCommittedMin.ApplyMeterMinimums(lines);
            return lines;
        }

        /// <summary>The contract's agreed rental price, stamped onto every member of its group before
        /// anything is folded — the same order the billing run uses, and what makes a priced group
        /// merge into one line at all.</summary>
        private void ApplyGroupPrices(List<MeterBillLine> lines)
        {
            if (_groupPrices.Count == 0 || _rentalMode == ScpBillingFormat.LINE_PER_MACHINE) return;
            foreach (MeterBillLine l in lines)
            {
                if (!l.IsRental) continue;
                string key = ScpRentalGroupPrice.GroupKeyFor(_rentalMode, l.ModelCode, l.MergeGroupCode);
                decimal price;
                if (!_groupPrices.TryGetValue(key, out price) || price <= 0m) continue;
                l.Rate = price;
                l.MinCharges = 0m;
                ScpInvoiceBuilder.ComputeCharge(l, _ladders);
            }
        }

        // ---------- the invoices ----------

        /// <summary>Which invoice a line lands on. The two split flags are the contract's own, so a
        /// preview shows the same number of invoices Generate will create.</summary>
        private string InvoiceOf(MeterBillLine l)
        {
            string who = _perMachine ? l.ItemName : "this contract";
            string what = _rentalSeparate && (l.IsRental || l.IsWaiveMeter) ? "rental" : "";

            // A BILL GROUP is a separate invoice, and it outranks "one invoice" and "rental apart" --
            // the same rule ScpInvoiceJobs keys a job on. The preview did not ask about it at all, so
            // Rompin's library copier, which the run puts on a paper of its own, was drawn onto
            // the same invoice as the other four. A picture that shows one invoice where three
            // will print is worse than no picture. One invoice per machine outranks the bill group:
            // every machine is its own paper whatever group it is in.
            string bg = (l.BillGroupCode ?? "").Trim();
            if (bg.Length > 0 && !_perMachine)
                return what.Length > 0 ? "Invoice " + bg + " — rental" : "Invoice " + bg;

            if (!_perMachine && what.Length == 0) return "Invoice 1 — " + _debtor;
            if (!_perMachine) return "Invoice — rental";
            return what.Length > 0 ? "Invoice — " + who + " (rental)" : "Invoice — " + who;
        }

        private List<SampleInvoiceDoc> Build()
        {
            List<SampleInvoiceDoc> docs = new List<SampleInvoiceDoc>();
            List<MeterBillLine> lines = BuildLines();
            if (lines.Count == 0)
            {
                LblHeader.Text = "This contract has no machines with meters yet — nothing to bill.";
                return docs;
            }

            // Group into invoices first, then fold each one on its own, exactly as the billing run
            // does: folding across an invoice split would merge lines that never meet on paper.
            List<string> order = new List<string>();
            Dictionary<string, List<MeterBillLine>> byInvoice =
                new Dictionary<string, List<MeterBillLine>>(StringComparer.OrdinalIgnoreCase);
            foreach (MeterBillLine l in lines)
            {
                string inv = InvoiceOf(l);
                if (!byInvoice.ContainsKey(inv)) { order.Add(inv); byInvoice[inv] = new List<MeterBillLine>(); }
                byInvoice[inv].Add(l);
            }

            decimal grand = 0m;
            int totalLines = 0;
            int waiveHidden = 0;
            foreach (string inv in order)
            {
                List<ScpFoldedLine> rows = ScpInvoiceLayout.FoldWith(
                    byInvoice[inv], _rentalMode, _meterMode, _hasFormat, _legacyRentalFold,
                    RentalLumpSum && _hasFormat);

                SampleInvoiceDoc doc = new SampleInvoiceDoc();
                doc.Title = "TAX INVOICE";
                doc.DebtorCode = _debtor;
                doc.DebtorName = _debtorName;
                doc.DebtorAddress = _debtorAddress;
                doc.Attention = _debtorAttn;
                doc.ContractNo = _contractNo;
                doc.Note = inv;
                doc.Terms = _terms;
                doc.DocDate = DateTime.Today;
                docs.Add(doc);

                foreach (ScpFoldedLine row in rows)
                {
                    totalLines++;
                    // The description is composed by the SAME method the invoice builder uses, so the
                    // MODEL: / S/N: / n UNIT block and the (n/N) counter read exactly as they will
                    // print. Its second line is the sub-description on paper.
                    string composed = ScpInvoiceBuilder.ComposeFoldedDescription(row, DescriptionOf(row.Leader));
                    string head = composed, sub = "";
                    int br = composed.IndexOf("\r\n", StringComparison.Ordinal);
                    if (br >= 0) { head = composed.Substring(0, br); sub = composed.Substring(br + 2); }

                    SampleInvoiceLine sl = new SampleInvoiceLine();
                    // The reading breakdown under the charge -- the most recognisable thing about a
                    // meter invoice from this business, and the preview had none of it. Same method
                    // the posted document uses, so the two cannot say different things.
                    sl.TextRows.AddRange(ScpInvoiceBuilder.ComposeReadingRows(row, DateTime.Today));
                    sl.ItemCode = row.Leader.ACItemCode ?? "";
                    // A rental bills machines, a meter bills copies. Every line used to say UNIT,
                    // so a black line read "10,239 UNIT" -- ten thousand machines. The customer's
                    // own invoices print "pcs" there, and the posted document takes the UOM from the
                    // stock item rather than inventing one; this is the preview's stand-in for it.
                    sl.Uom = row.IsLumpSum ? ScpFoldedLine.LUMP_SUM_UOM
                        : (row.Leader.IsFlat || row.Leader.IsCommittedMin || row.Leader.IsWaiveMeter)
                        ? "UNIT" : "PCS";
                    sl.Description = head;
                    // The description says what the line is and which models it is for. It does
                    // NOT list the machines: "covers:  5 machines:  DEMO07-001, ..." was a way to
                    // check a contract's shape while this was still a grid, but an invoice is what
                    // the customer reads and no invoice explains itself that way. The MODEL line
                    // and the unit count already say how many machines are on the line.
                    sl.SubDescription = sub;
                    // A merged minimum has no single member sentence to quote -- the same method the
                    // posted invoice uses composes it, so the two cannot drift.
                    sl.Note = row.IsMerged && row.Leader.IsCommittedMin
                        ? ScpInvoiceBuilder.MergedMinimumNote(row)
                        : (row.Leader.StrategyNote ?? "");
                    // One line, or one per band on a contract priced band by band (ATP-3) -- the same
                    // parts the posted invoice prints. The readings go under the LAST band, as there.
                    List<decimal[]> parts = row.PrintParts;
                    sl.Qty = parts[0][0];
                    sl.UnitPrice = parts[0][1];
                    sl.Amount = parts[0][2];
                    // A rental, a waive and a committed minimum have no copies to print.
                    sl.ShowQty = !(row.Leader.IsFlat || row.Leader.IsCommittedMin || row.Leader.IsWaiveMeter);
                    if (parts.Count > 1) sl.Description = head + "  (Tier 1)";
                    doc.Lines.Add(sl);
                    SampleInvoiceLine lastLine = sl;
                    for (int pi = 1; pi < parts.Count; pi++)
                    {
                        SampleInvoiceLine bl = new SampleInvoiceLine();
                        bl.ItemCode = sl.ItemCode;
                        bl.Uom = sl.Uom;
                        bl.Description = head + "  (Tier " + (pi + 1) + ")";
                        bl.Qty = parts[pi][0];
                        bl.UnitPrice = parts[pi][1];
                        bl.Amount = parts[pi][2];
                        bl.ShowQty = true;
                        doc.Lines.Add(bl);
                        lastLine = bl;
                    }
                    if (lastLine != sl)
                    {
                        lastLine.TextRows.AddRange(sl.TextRows);
                        sl.TextRows.Clear();
                    }
                    grand += row.PrintTotal;
                }
            }

            LblHeader.Text =
                (_hasFormat ? "Format:  " + _formatName : "No Billing Format — billing the legacy way") +
                "        " + order.Count + (order.Count == 1 ? " invoice" : " invoices") +
                ",  " + totalLines + (totalLines == 1 ? " line" : " lines") +
                ",  " + grand.ToString("n2") + " a month";
            _footer =
                "The SHAPE is real — how many invoices, how many lines, what each line says and which " +
                "machines it covers all come from this contract's own settings, through the same engine " +
                "Generate uses. Only the meter READINGS are invented, so the copies and the money are " +
                "illustrative. A committed minimum prints 0.00 because its charge is the shortfall, " +
                "which cannot be known until the copies are in. A rental waive is left out " +
                "altogether: whether it fires, and for how much, is decided at Generate against the " +
                "real month, and a figure guessed here would be a credit the customer may never get.";
            return docs;
        }

        private static string DescriptionOf(MeterBillLine l)
        {
            string t = (l.MeterTypeName ?? "").Trim();
            if (t.Length > 0) return t;
            if (l.IsRental) return "MONTHLY RENTAL";
            if (l.IsCommittedMin) return "MINIMUM COMMITTED PRINT CHARGES";
            if (l.IsWaiveMeter) return "RENTAL WAIVE";
            return (l.ColorLabel ?? "").Length > 0 ? l.ColorLabel.ToUpperInvariant() + " COPIES" : l.MeterTypeCode;
        }

        private static string Str(DataRow r, string col)
        {
            return r.Table.Columns.Contains(col) && r[col] != DBNull.Value ? Convert.ToString(r[col]) : "";
        }

        private static decimal Dec(DataRow r, string col)
        {
            return r.Table.Columns.Contains(col) && r[col] != DBNull.Value ? Convert.ToDecimal(r[col]) : 0m;
        }

        private void BtnClose_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}
