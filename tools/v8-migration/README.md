# V8 → AED_ATPNEW migration tools

All of phase 1–2 writes only to the local staging database **ATP_MIG**. AED_ATPNEW is read, never written.
Python runs as `python -I <script>` (openpyxl + pyodbc); every script re-creates what it owns, so each can be re-run.

| Step | File | What it does |
|---|---|---|
| 1 | `01_load_raw.py` | V8 (192.168.1.92:3309, read-only), Jean's 18/11 workbook, the client's `ATP METER 20261119.xlsx`, our stock-code workbook (decision B), the Oct-2026 invoice-format workbook and read-only copies of AED_ATPNEW masters + the MR2610 invoices → `raw_*` |
| 1b | `01b_load_pums.py` | the client's "DATA PUMS OR MANUAL METER" sheet → `raw_cust_pums` (each machine's September / October PUMS reading). Needed by 02a. |
| 2a | `02a_stage.sql` | `stg_cssi` (Master's active service items: 2,258 on 04/12, + `stg_cssi_held` 102 new ones with no meters yet), `stg_cust`, the October line ↔ meter links (`stg_oct_line`, `stg_oct_link`), `stg_meter` (every Master meter on them, Jean's code where her row still matches, target machine; `stg_meter_gone` = Jean rows Master dropped), `stg_flag` |
| 2b | `02b_target.sql` | contract facts (Mode, basis, billing day, dept/proj, expiry option 4), prices (the side that reproduces October), duplicate-copy rule, `src_*` → `tgt_*` in AED_ATPNEW's exact column layout (via `usp_fill`, which logs too-long values and NULLs) |
| 2c | `02c_checks.sql` | every CHECK / UNIQUE rule of the real tables re-run on `tgt_*`, FKs and AutoCount references by query → `stg_check`; per-contract replay outlook → `stg_replay_risk` |
| — | `02_map.py` | runs 02a–02c and prints counts (`python -I 02_map.py 02b` runs only 02b…) |
| 4 | `04_report.py` | `reports\迁移试跑报告-<date>.xlsx` + `.md` |
| dry | `dry_run.py` | builds schema `dry` in ATP_MIG (clones with PK/FK/unique) and runs the generated phase-3 load into it twice |
| gen | `gen_load.py` | writes `phase3\03b_load_<target>.sql` |

### Combined .C meter, free copies per machine (26/11)
Most merged contracts keep one V8 meter per machine under the .C. A few keep ONE meter with the summed reading while
the FOC (and the rebate's flooring) is per machine; ATP keys the quantity from an Excel sum. 02a (`stg_split_c`)
replaces such a meter with one meter per machine (own PUMS reading + own FOC, the .C's rate and rebate) **only when
that reproduces the October quantity and the summed way does not**. Result 26/11: CSSI 3629, 3906, 3628 (flag
`PER_MACHINE_FOC`; the .C meter is dropped as `SPLIT_PER_MACHINE`). Their opening reading is the October PUMS reading.

### Master is the source of truth (04/12)
Jean's 18/11 list is out of date. Staging now takes every **active service item in Master** and every meter Master
has on it; Jean's list only supplies the contract grouping (Proposed_Contract_CSSI / Copier_Sequence) and the
decision-B code of the meters it lists. Snapshot 20261204_1146 against 24/11:
- 11 CSSI Master stopped on 2-3/12 are not migrated (flag `INACTIVE_IN_MASTER`; e.g. CSSI 3610, both machines).
- 67 CSSI new in Master are migrated (`MASTER_NEW`). Master has no contract grouping, so: same debtor + Ref No as a
  contract we have -> that contract; else the new ones with the same debtor + Ref No (no Ref No: same debtor + dates)
  form a contract numbered after the first CSSI. A new contract takes Mode / rental basis / billing days from the same
  customer's biggest contract billed in October (`CUSTOMER_DEFAULT`), else the usual defaults.
- 102 CSSI new in Master with no meters yet wait (`WAIT_MASTER_METERS`, A0381 x61, A0377 x36, A0382 x3, B0002, G0031).
- Meters: a type Master changed (00000096 MIN 30-12MTH -> MIN 300-12 MTH, 00003283-85 RA-12MTH_EB2B -> RA-12MTH_E) is
  migrated as Master has it (code from 'V8对照新code', else RA-<n> -> RA_<n>); the October line is found again by kind
  (`OCT_TYPE_RENAMED`). Jean rows Master no longer has go to `stg_meter_gone` (`METER_GONE_IN_MASTER`).
- BK / CL copies of one machine: the one Master billed LAST wins (CSSI 3800: 00001781.C re-created 16/11, billed on
  MR2611.0379). A MIN top-up keeps its October evidence when Master re-created the meter.
- Same machine (serial) on a new CSSI in Master while the old CSSI is still active there: the old one stops the day
  before the new one starts (`SERIAL_MOVED`, `stg_serial_move`; also for the held ones). A new CSSI whose initial
  reading is below what the old one last billed starts from that reading (`SERIAL_MOVED_OPENING`, 00003640: 0 -> 19,892).
- **Step 9 below is replaced**: Master opened CSSI 00003710 (RA-60 x 150 from 1/11/2026) for 00003208's renewal, so
  00003208 now ends 31/10/2026. Do not run `renewals.exe` for 00003208 (it also stops by itself: Master now says RA-36 x 180).
- 00003638 (RA-15MTH_EB2B 727.50) needs item RA_15, which is not in the book nor on the sheet: 02a adds it to
  `stg_newitem` (the sheet's 34 + any RA_n a Master meter needs, copied from the sheet's RA rows; `NEW_ITEM_ADDED`).
  `CreateItems.cs` reads `stg_newitem`, so step 4 below creates 35.
- Rental tax codes follow Master (agreed 05/12). 02b builds `stg_taxex`: the workbook's TaxExemption sheet with the
  code of each customer's latest Master monthly run (`raw_ac_rentaltax`, the last three months of MR rental lines).
  A0045 RA_18/24/36/60 and G0028 RA_12 SV-EB2B6 -> SV-E6, P0098 RA_24 blank -> SV-E6, AT0082 RA_14 SV-E6 ->
  SV-EB2B6, and three rows the sheet lacks: AT0082 RA_15, A0358 RA_36 (00003512), AT0084 RA_12 (3749), all SV-EB2B6
  (`TAX_FOLLOW_MASTER`). G0011 RA_60 has both codes in November (6 lines _E, 2 _EB2B): SV-E6 stays (`TAX_MASTER_MIXED`).
- Decisions of 05/12, written up in `reports/迁移决定-2026-12-05.md`: contract grouping = same debtor + Ref No;
  BEEANTAH 2KF01014 rents at RM150 (00003710); one machine is never billed on two CSSIs (old stops the day before).

## Phase 3 (run 25/11 and 26/11 on AED_ATPNEW; re-run after every mapping change)

05/12 12:06-12:15: steps 1-6 on AED_ATPNEW (plug-in 1.5.0.16), user's OK, write lock `owner: plugin`. Backup
`AED_ATPNEW_prePhase3_20261205.bak` (573 MB, verified); 1 item created (RA_15); TaxExemption 6 changed + 4 added = 187;
03b: 1,149 contracts / 2,176 machines / 5,144 meters / 3,467 opening readings / 13 rules, 92 ladder 0.00 bands added
(the plug-in's FreeBandToFreeQty migration moves them into the meters' Free Qty on its next load; ItemDebtorHistory is
backfilled on that load too). Steps 7-10 wait for the plug-in builds that add their columns.

1. `BACKUP DATABASE AED_ATPNEW TO DISK = N'...' WITH COPY_ONLY`
2. Debtor **3000-P0103** (CSSI 00003595) is not in the 24/11 book: 02b leaves any contract whose debtor is missing
   out of `tgt_*` (flag DEBTOR_NOT_IN_AC stays). Nothing is invented in the customer's book.
3. `phase3\01_itemgroups.sql` in AED_ATPNEW — groups M001 (SalesCode 5002) and R004 (SalesCode 5005).
4. `phase3\createitems.exe AED_ATPNEW --confirm` — the 35 items of `ATP_MIG.dbo.stg_newitem` (source `CreateItems.cs`).
5. `phase3\03_taxexemption.sql` in AED_ATPNEW — 187 rows from `ATP_MIG.dbo.stg_taxex` (24 SV-E6, 163 SV-EB2B6);
   a row an earlier run wrote on a migration item takes the code staging has now.
6. `phase3\03b_load_AED_ATPNEW.sql` in AED_ATPNEW — one transaction: removes earlier `CreatedBy='MIGRATION'` rows,
   adds grades / ladders / meter types (BK, CL get ACItemCode MR_BK / MR_CL), then contracts → items → meters →
   opening readings → waive rules with keys mapped; counts must equal staging or it rolls back. The key map is kept
   in `ATP_MIG.dbo.map_keys_AED_ATPNEW` for the replay harness.
7. **Only after plug-in 1.5.0.17 is installed in the book** (its migrations add `zSCP_MeterType.UsageDivisor`):
   `sqlcmd -S localhost -U sa -P ... -d AED_ATPNEW -v BOOK=AED_ATPNEW -b -i phase3\04_after_1_5_0_17.sql`.
   Machine CSSI 00001554 (CSSI 3752, BLESSPLUS plotter) is billed per A1 sheet while its meter counts A4; Master
   Accounting staff divided by 8 by hand (MR2610.1577 "678 (5423/8)"), and the customer agreed on 26/11 that the
   system does it. The step adds meter type **MR_PLO_A1** (a copy of MR_PLO: same item MR_PLO, UsageDivisor 8,
   rounding R) and moves that one meter onto it; its own ladder (COPY+PRINT FOC100: 100 free, then 3.00) stays.
   The other 19 plotter meters stay on MR_PLO. It refuses unless `DB_NAME()` = BOOK, BOOK is AED_ATPNEW or an
   `AED_ATPNEW_*` copy, and the 1.5.0.17 columns exist; re-running changes nothing. **Re-run it after every 03b
   reload** (03b puts the meter back on MR_PLO). Staging flags the machine `USAGE_DIVISOR` (02c).
   26/11: run on the copy AED_ATPNEW_REPLAY17 only; AED_ATPNEW does not have 1.5.0.17 yet.
8. **Only after the plug-in build with Rental Consolidation is installed** (its migrations add `zSCP2_RentalConsol` /
   `zSCP2_RentalConsolItem`), after step 7: `sqlcmd ... -d AED_ATPNEW -v BOOK=AED_ATPNEW -I -b -i phase3\05_rental_consolidation.sql`.
   Two CSSI in Master Accounting are not machines (serial "RENTAL" in the client Excel): CSSI 00002136 PPD MERSING
   (MR2610.0003, 26 x 240.78 to 3000-A0150) and CSSI 00002135 PPD SEGAMAT / ZONE C+D (MR2610.0002, 34 x 131.0679 to
   3000-A0113). The step gives each real machine its rental meter (RA_24 240.78 from 1/3/2025 x 24; RA_36 131.0679 from
   1/2/2025 x 36; accrual), deactivates the two fake contracts, and creates the consolidations (code = the fake CSSI,
   the agreement as Ref, billing day 20; Mersing one line per machine with Master Accounting's own line text, Segamat
   one total line). It stops unless the Tax Exemption gives SV-EB2B6. Same guards as step 7; re-running changes nothing.
   **Re-run it after every 03b reload.** 27/11: run on the copy AED_ATPNEW_REPLAYRC only. **15/12/2026: run on AED_ATPNEW_TEST
   and AED_ATPNEW** (user "please proceed" after report 09's serial check: the two fake CSSI carried real machines' serials and
   would have billed 240.78 instead of 6,260.28 / 4,456.31); undo `phase3\05_rental_consolidation_undo.sql` (keys in
   `ATP_MIG.dbo.fix20261215_rc`). Checked against Master's December bills: MR2612.0003 26 x 240.78 = 6,260.28 (22/24),
   MR2612.0002 34 x 131.0679 = 4,456.31 (23/36), SV-EB2B6.
9. **Only after the plug-in build with Renew is installed** (its migrations add `zSCP2_ContractRenewal`), after step 8:
   `phase3\renewals.exe AED_ATPNEW` (check + preview only), then `phase3\renewals.exe AED_ATPNEW --apply` ("06_renewals").
   Contracts Master Accounting renewed IN PLACE by hand, renewed with the plug-in's own `ScpContractRenewal` (the class the
   contract screen's "Renew..." uses), so the old terms are kept in `zSCP2_ContractRenewal` + the contract audit and the
   meter keeps its ItemMeterKey. The list is in `Renewals.cs`; today only CSSI 00003208 (BEEANTAH): RA_36 x 130 -> RA_60 x 150,
   60 months from 1/11/2026 (in advance: the October invoice pays November = 1/60), expiry 31/10/2031 -- **provisional until
   Jean confirms** (every master still says RA-36 x 130 to 30/9/2026; only MR2610.1033 says 150 (1/60)). Same guards as
   04 / 05 (BOOK = DB_NAME(), AED_ATPNEW or an AED_ATPNEW_* copy, the table exists); stops on a meter that has neither the
   old nor the new terms; re-running changes nothing. Build: see the header of `Renewals.cs` (plug-in dir `RENEW_PLUGIN_DIR`,
   default `bin\RN`). **Re-run it after every 03b reload.** 27/11: run on the copy AED_ATPNEW_REPLAYRN only, NOT on AED_ATPNEW.

10. **Only after the plug-in build with Replace Machine is installed** (its migrations add `zSCP2_Item.InactiveDate / InactiveReason /
   ReplacesItemKey / ReplacedDate / ReplaceFromPeriod`, `SQL\02_Update_zSCP2_Item_v15_Replace.sql`), after step 9:
   `phase3\replacements.exe AED_ATPNEW` (check only), then `phase3\replacements.exe AED_ATPNEW --apply` ("07_replacements").
   A machine swap Master Accounting made before go-live, recorded with the plug-in's own `ScpMachineReplace.RecordPast` (the class
   the contract screen's "Replace Machine..." uses): the OLD machine, which Jean's list left out because it is inactive, is created
   INACTIVE inside the contract of the machine that replaced it (right above it, "Replaced by CSSI ..."), with its own V8 terms
   (each V8 meter type mapped as 02a mapped the same type on the new machine) and its last billed V8 readings, and linked
   (`ReplacesItemKey` / `ReplacedDate` on the new machine). The new machine's meters are NOT touched (00003208 was renewed in step 9).
   The billing rule then keeps the old machine off every period from the new one's first (the month after the replace month when the date is on or before the billing day, else one later; 00003208: JUL 2026). The list is in `Replacements.cs` and is
   ONE pair until the user has reviewed `reports\换机清单-20261127.xlsx` (417 candidate pairs): CSSI 00001292 (WSR01810) ->
   CSSI 00003208 (2KF01014) on 19/6/2026. Same guards as 04 / 05 / 06 (BOOK = DB_NAME(), AED_ATPNEW or an AED_ATPNEW_* copy,
   the columns exist); stops on a V8 meter type the new machine does not have; re-running changes nothing. Build: see the header
   of `Replacements.cs` (plug-in dir `REPLACE_PLUGIN_DIR`, default `bin\RM`). **Re-run it after every 03b reload.**
   27/11: run on the copy AED_ATPNEW_REPLAYRM only, NOT on AED_ATPNEW.

11. Contract-number fix, after step 10: `sqlcmd -I -b ... -d AED_ATPNEW -i phase3\08_contract_cssi00002217.sql` (undo:
   `08_contract_cssi00002217_undo.sql`). User 15/12: "change the Contract No to CSSI 00002217, not 3643 ... this is together".
   Jean's list named the group CSSI 00002217.01-.13 (+ .C) "CSSI 3643" and gave CSSI 00002217.14 its own contract; Master bills
   all 14 on one invoice "Billing- [CSSI 00002217.C]". The step renames the contract to CSSI 00002217, moves .14 in (Pos = CSSI
   order), deletes the empty .14 contract, and writes MIGRATION-FIX audit rows; backups in `ATP_MIG.dbo.fix20261215_*`.
   Re-running prints "already done". **Re-run it after every 03b reload.** 15/12: run on AED_ATPNEW_TEST and AED_ATPNEW.

12. Machine moved, after step 11: `sqlcmd -I -b ... -d AED_ATPNEW -i phase3\09_serial_moved_2XP14061.sql` (undo `..._undo.sql`).
   Serial 2XP14061: CSSI 00001862 (UPPPJ, Master expiry 31/10/2026, last bill MR2611.0102) -> CSSI 00003579 (DIKABATAS from
   01/12/2026), checked on the live Master 15/12. The 02b rule (stg_serial_move) was not applied to this pair: the old one
   now ends and is inactive from 30/11/2026, the new one opens at BK 111,226 / CL 72,460 (03/11/2026) instead of Master's 0.
   Backup `ATP_MIG.dbo.fix20261215_2xp`. **Re-run after every 03b reload.** 15/12: run on AED_ATPNEW_TEST and AED_ATPNEW.

13. Reactivate the two auto-expired contracts Master still bills, after step 12: `phase3\10_reactivate_cssi3850_3906.sql` (undo
   `..._undo.sql`, backup `ATP_MIG.dbo.fix20261215_react`). User 15/12 "1 ok". CSSI 3850 (PUSAT JAGAAN, 1 machine) and CSSI 3906
   (SKY ACTIVE, 14 machines) have Master expiry 14/11/2026; the plug-in's expiry auto-retire stopped them on 01/12, but Master
   still has the service items active and billed November (MR2611.1171, MR2611.0142, MR2611.1731). Same as the migration's
   expiry option 4: contract + machines provisional expiry 28/02/2027, contract active again, original date in the Note.
   **Only on a book where they were auto-expired** (the script stops otherwise). 15/12: AED_ATPNEW_TEST, AED_ATPNEW.

14. Merge four split groups, after step 13: `phase3\11_merge_split_contracts.sql` (undo `..._undo.sql`, backups
   `ATP_MIG.dbo.fix20261215m_*`). User 15/12 "2 ok". Jean's list split four groups Master bills on one invoice:
   CSSI 00002165.2 -> CSSI 3882 ([CSSI 00002165.C]), CSSI 00002471.1 -> CSSI 3870 ([CSSI 00002471.C]), CSSI 3688 -> CSSI 3687
   ([CSSI 00002935.R] + [.C]), CSSI 3798 KENSINGTON 18 machines -> CSSI 3800 ([CSSI 00001781.C] on CSSI 00003506). Same method as
   step 11 (machines move, empty contract deleted, ownership follows, Pos = CSSI order, MIGRATION-FIX audit). Also deletes CSSI
   3688's 6 meters (RA_36 779 + BK + CL on .2 and .3, from the machines' own V8 meter types): Master never bills them (all its
   readings are on .C / .R since 04/2026) and CSSI 3687 already bills the same rental 2 x 779 + the 6 meters - left in, the
   rental would bill twice. **Re-run after every 03b reload.** 15/12: AED_ATPNEW_TEST, AED_ATPNEW.
   Not changed (user "3 ok" was for moving CSSI 00003447 to 3000-J0069): Master MR2612.0034 says "[CSSI 00003447] NINSO" but its
   readings are CSSI 00002012's (JMG, 3000-J0069) - a header typo; the machine stays with NINSO. Report 09 now checks Master's
   reading -> invoice link (28 such headers since 06/2026, all = the real machine's customer).

15. Dates of CSSI 00003655, after step 14: `phase3\12_dates_cssi00003655.sql` (undo `..._undo.sql`, backup
   `ATP_MIG.dbo.fix20261215_dates`). V.S. INDUSTRY 22U02092: Master changed it on 07/12 to the new agreement RAYK/2026/001,
   01/09/2026 - 31/08/2031 (the migration had the dates Master first copied from CSSI 00000946). Machine + contract follow.
   **Re-run after every 03b reload** (a reload from today's Master gives the same dates; the script then prints already done).

16. PPD SEGAMAT zones, after step 8 (05): `phase3\13_segamat_zones.sql` (undo `..._undo.sql`, backup `ATP_MIG.dbo.fix20261215_zone`).
   From the customer sheet `Pejabatan Pendidikan Daerah (PPD).xlsx` (15/12): each member's line text = ZONE D (19, incl. CSSI
   00003205 which replaced 00002053) / ZONE C (15), zone D first. Needs the plug-in build that folds a 'T' consolidation per
   line text (15/12/2026) to print Master's two lines (MR2612.0002); an older build prints one total line, same amount.
   **Re-run after every 03b reload + step 8.**

17. PPD ALOR GAJAH rental per machine, after step 16: `phase3\14_alor_gajah_rental.sql` (undo `..._undo.sql`, backup
   `ATP_MIG.dbo.fix20261215_ag`). Customer sheet: "PLS FOLLOW MR2611.0119.R METHOD BY ITEM". The one RA_36 12,693.90 meter of
   CSSI 00002504.01 becomes 609.90 and .02-.31 get RA_36 402.80 each; consolidation "CSSI 00002504.R" PPD ALOR GAJAH (one
   line per machine, Master's line texts, Ref RENTAL, day 1) = MR2612.0060. **Re-run after every 03b reload.**

18. New Master CSSI after the 05/12 load (16/12): re-stage (01_load_raw, 01b_load_pums, 02_map), then
   `python -I gen_load_new.py` writes `phase3\15_load_new_cssi.sql` + `_undo.sql` for the contracts listed in it (whole new
   contracts + new machines of existing ones). It only adds (MERGE ... OUTPUT from tgt_*, key map
   `ATP_MIG.dbo.map_keys_new_20261216`) and ends the old CSSI of machines that moved to them (stg_serial_move). 16/12:
   10 contracts, 433 machines (A0381 CSSI 00003656 377, A0377 +36 into CSSI 00003600, A0382 10, ...). To follow Master before
   the first bill: re-stage, undo, run again. After a full 03b reload this step is not needed (03b loads them).

## Phase 4: October 2026 replay (`replay\`)

Re-bills October with the plug-in's own path for every migrated contract and holds it against MR2610. Never on AED_ATPNEW:
copy it first (`BACKUP ... COPY_ONLY` → `RESTORE ... AED_ATPNEW_REPLAY17`, as for AED_ATPNEW_ACCTEST), after every reload.
`replay.exe` only runs on a book named `AED_ATPNEW_REPLAY*`.

With plug-in **1.5.0.17** the copy needs its schema first (`ServiceContractPhotocopier\SQL`, run in the copy:
`02_Update_zSCP_MeterType_v4_UsageDivisor.sql`, `02_Update_zSCP2_MeterEntry_v9_WaiveRemark.sql`,
`02_Update_zSCP2_MeterReadingLog_v5_Waive.sql`, `02_CreateTable_zSCP2_MeterWaive.sql`), then phase 3 step 7 with
`-v BOOK=<copy>`, then `replay\waive_replay.sql` (below). 1.5.0.17 does not load a book without those columns.

| File | What it does |
|---|---|
| `replay\Replay.cs` → `replay.exe <book> fast\|doc\|init all\|top:N\|slice:i/n\|list:No1,No2\|<ContractNo>` | per contract: `ScpBillingRows.ForContract`, previous = V8 Sep / current = Oct reading in memory, then (1.5.0.17) `ApplyOpenWaives` so the open waive entries are due by that reading's date (25/10) as on the Meter Reading screen, then `Recalc`, `ScpInvoiceJobs.Build`, the Generate billable filter. **fast** folds the lines and prices them as `BuildInvoice` does (seconds per 100 contracts); **doc** builds the real AutoCount invoice with `ScpInvoiceBuilder.BuildInvoice` and never saves it (5-15 s per invoice: AutoCount spends ~150 ms per detail row). Skips what the Meter Invoice Run would not bill: expiry month over (auto-retire), inactive, start after the period. Output `rpf_*` (fast) / `rp_*` (doc) in ATP_MIG; `*_meter` also keeps RawUsage / UsageDivisor / WaiveQty / WaivedQty, `rp_text` the document's text rows, `*_run` one row per run (book, plug-in version). `REPLAY_PLUGIN_DIR` picks another plug-in build (default `bin\Debug`). |
| `replay\waive_replay.sql` | **replay only, not a migration step**: the waives Master Accounting made by hand in October, entered on the copy as `zSCP2_MeterWaive` rows (CSSI 3856, machine 00001833 CL, 32 copies dated 15/10/2026, "Colour locked by customer - technician test prints"). After go-live admins enter waives themselves. `-v BOOK=<copy>`; copies only. |
| `replay\cmp.sql` | `cmp_v8_line` (every MR2610 line → contract, and MIG / NOTMIG / MANUAL), `cmp_contract`, `cmp_meter`; `{BOOK}` = the copy |
| `replay\compare.py [fast\|doc] [--report] [--book=] [--before=rpf16_] [--before-doc=rp16_] [--suffix=-v17]` | status + cause per contract, account / tax / item / n-N checks, fast vs doc on the contracts the doc run built; `--before` classifies an earlier version's fast run (kept under another prefix) and puts the customer-answer table and every changed contract at the top; `--report` writes `reports\POC对答案-2026-10-<date><suffix>.xlsx` + `.md` (`report.py`) |
| `replay\Prof.cs` | where an AutoCount invoice document's build time goes |

Compile: `csc /platform:x64 /r:<plug-in bin\Debug dll> /r:AutoCount.dll /r:AutoCount.Accounting.dll /r:AutoCount.Sales.dll /r:System.Data.dll`.
Compare amounts, not V8's "Mt Usage" (that is net of FOC and rebate). Fast takes the copies and money from the plug-in's
engine (`BillCopies`, `Charge`, `ScpFoldedLine.Print*`), so "divide by N" and waives come out the same as in doc.

**26/11, plug-in 1.5.0.17** on `AED_ATPNEW_REPLAY17` (fresh COPY_ONLY of AED_ATPNEW, schema + step 7 + `waive_replay.sql`):
1,105 same / 34 explained / 0 open (1.5.0.16 on the same copy before its schema: 1,103 / 35 / 1). CSSI 3752 and 3856 now
match; the lump-sum rentals CSSI 3664 / 3770 / 3882 bill 485.44 / 5,097.00 / 250.00 in the real document; no other
contract changed. Doc vs fast: 131 contracts, 297 invoices, 789 / 789 lines the same. The 1.5.0.16 baseline is kept in
ATP_MIG as `rpf16_*` / `rp16_*` (the 11:05 run as `bak1126_*`). Report: `reports\POC对答案-2026-10-20261126-v17.*`
(`compare.py fast --before=rpf16_ --before-doc=rp16_ --suffix=-v17 --report`).

**27/11, Rental Consolidation** (unreleased build on top of 1.5.0.17, `bin\RC`) on `AED_ATPNEW_REPLAYRC` (COPY_ONLY of
REPLAY17 + the two new tables + step 8). `replay.exe` bills the contracts of one consolidation TOGETHER (one Build, as the
Meter Invoice Run bills a day), every other contract alone as before; the consolidated invoice is kept under ContractKey
-ConsolKey, ContractNo = the consolidation code, `{prefix}inv.Consol`. `REPLAY_TAG=rc` writes `rprc_*` (fast) /
`rprcd_*` (doc); the 1.5.0.17 tables stay. `cmp.sql` replaces the fake contract of the same number by the consolidation
(`{CONSOL}`), so MR2610.0003 / 0002 and the consolidated invoice meet on the code. Report:
`compare.py fast --prefix=rprc_ --doc-prefix=rprcd_ --before=rpf_ --before-doc=rp_ --answers=consol --suffix=-consol --report`
(`consol_report.py`); the earlier run is classified against its own book (REPLAY17).
`replay\ConsolTest.cs` (consoltest.exe, compile like replay.exe; refuses any book but AED_ATPNEW_REPLAYRC): the Meter
Invoice Run's own load for 20/10/2026, the gap question, a REAL saved consolidated invoice (stamps, snapshots, Billing
History), deleting it, an inactive / expired member, Validate, and the copies-dependency guard. It saves invoices, so run
the eval-licence counter loop (DB_NAME() guard on the copy) beside it, and afterwards delete the uninvoiced October
MeterEntry rows a deleted invoice leaves on the rental meters, or the next replay prints those rentals' n/N one lower.

**27/11, Renew** (unreleased build on top of Rental Consolidation, `bin\RN`; `bin\RC` / `bin\Debug` untouched) on
`AED_ATPNEW_REPLAYRN` (COPY_ONLY of REPLAYRC + `zSCP2_ContractRenewal` + step 9). `REPLAY_TAG=rn` writes `rprn_*` (fast) /
`rprnd_*` (doc, CSSI 00003208 only); `rprc_*` stays. Report:
`compare.py fast --prefix=rprn_ --doc-prefix=rprnd_ --before=rprc_ --before-doc=rprcd_ --answers=renew --suffix=-renew --report`
(`renew_report.py`): 1,108 same / 31 explained / 0 open; only CSSI 00003208 changed (262.53 = MR2610.1033).
`replay\RenewTest.cs` (renewtest.exe `rules` | `doc`; refuses any book but AED_ATPNEW_REPLAYRN): the Renew button rules, the
RENEW CONTRACT right, the overlap refusal with test stamps, a stamp arriving after the dialog opened, an auto-retired contract
renewed and re-activated (then put back), the review's warnings; `doc` saves 00003208's REAL October invoice, checks it,
tries a second renewal against the real stamps, deletes it and removes the staged rows it left. Run the eval-licence
counter loop (DB_NAME() guard on the copy) beside `doc`. Note: compare.py's n/N check reads the run's meter name (right);
the PRINTED accrual rental lines still carry the known +1 when October is replayed in November -- `renew_report.py`
counts those from `{prefix}line`.

**27/11, replay pack fix (CSSI 00000601).** `stg_replay.prev_reading` is the last reading in the V8 data block of the October
line (02a `blk_last`). A line V8 billed at 0.00 carries no block: 00000601 BK on MR2610.0775 (812 copies under its FOC of 1,000)
had no previous reading, so the replay billed from InitialReading 96 (2,072.50). 02b now falls back, for a METERED meter without a
block, to the reading V8 billed on the invoice before October (latest meter trans, not cancelled, linked to an invoice that is not
cancelled and is dated before 1/10/2026; 00000601: 74,302 on MR2609.0917); `stg_replay.prev_src` says BLOCK / V8_TRANS and
`prev_inv` the invoice. Replay pack only: the go-live opening readings are untouched. It changed exactly one row (only that batch
of 02b was run). compare.py's FIRST_READING label was renamed `REPLAY_NO_PREV` with a correct text (Master Accounting did not treat
it as a first reading); it now labels only an earlier run that still billed from the initial reading. Result on
`AED_ATPNEW_REPLAYRM` before the Replace Machine changes (`REPLAY_TAG=rm0` -> `rprm0_*`, plug-in `bin\RN`): 1,109 same / 30
explained / 0 open (rprn_: 1,108 / 31 / 0); only 00000601 changed (2,192.50 -> 120.00 = MR2610.0775).

**27/11, Replace Machine** (unreleased build on top of Renew, `bin\RM`; `bin\RN` / `bin\RC` / `bin\Debug` untouched) on
`AED_ATPNEW_REPLAYRM` (COPY_ONLY of REPLAYRN + the v15 columns + the REPLACE MACHINE right for ADMIN + step 10).
`REPLAY_TAG=rm` writes `rprm_*` (fast) / `rprmd_*` (doc, CSSI 00003208). Report:
`compare.py fast --prefix=rprm_ --doc-prefix=rprmd_ --before=rprm0_ --before-doc=rprnd_ --answers=replace --suffix=-replace --report`
(`replace_report.py`). `replay\ReplaceTest.cs` (replacetest.exe `pair` | `mid` | `accrual` | `consol` | `form`; refuses any book but
AED_ATPNEW_REPLAYRM): the migrated pair month by month (ForContract, Meter Invoice Run, Meter Reading, the PUMS fetch rule, Renew),
the refusals; a mid-month replace through `ScpMachineReplace.Apply` with a REAL saved invoice for the replace month and the next
month built, then the invoice deleted; the same on an accrual contract with a NEW typed CSSI; a throw-away Rental Consolidation
carry-over (PPD SEGAMAT); the contract screen and the dialog offscreen. `mid` / `accrual` / `consol` / `form` change the copy: take a COPY_ONLY backup first and restore it after (done 27/11), and run
the eval-licence counter loop (DB_NAME() guard on the copy) beside `mid`.

`compare.py` counts an October MR invoice that a sales credit note reversed in full as gone (status `MATCH_AFTER_CN`,
e.g. MR2610.0378 by DCN 00001845). Partial CNs are not deducted. Report text calls V8 "Master Accounting" (the user's name for it).
