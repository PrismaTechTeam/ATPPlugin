/* Phase 4 comparison tables (ATP_MIG). {P} = rp_ (doc run) or rpf_ (fast run), {BOOK} = the replay copy
   (AED_ATPNEW_REPLAY17); compare.py fills both in.
   cmp_v8_line  every MR2610 line: which contract, and whether it bills a MIGRATED meter, a V8 meter that was
                not migrated (Jean-inactive), or no meter at all (typed by hand)
   cmp_contract one row per migrated contract: V8 vs plug-in, split by those three
   cmp_meter    one row per migrated meter: what V8 billed it in October vs what the plug-in charged
   {CONSOL}     the book's active Rental Consolidations as pseudo contracts (ContractKey = -ConsolKey, ContractNo =
                ConsolCode, DebtorCode), or an empty set for a book without them (compare.py fills it in).
                How a consolidated invoice is compared: replay.exe keeps it under -ConsolKey, and its code is the fake
                Master Accounting CSSI the rentals were typed on (CSSI 00002136 / CSSI 00002135) -- the CSSI that
                cmp_v8_line already attributes MR2610.0003 / 0002 to (by Remark1). So the consolidation REPLACES the
                fake contract of the same number: Master Accounting's invoice and the plug-in's consolidated invoice
                meet on that code, and the member contracts keep only their own copies on both sides. */
SET NOCOUNT ON;
IF DB_NAME() <> 'ATP_MIG' THROW 50000, 'Run in ATP_MIG', 1;

DROP TABLE IF EXISTS dbo.cmp_mig_meter;
-- A machine meter split off a combined .C (02a, PER_MACHINE_FOC) answers for the .C's V8 meter: its October line
-- is MIG, and only the first of the machines carries that line's amount in cmp_meter (v8_rn = 1).
SELECT k.new_key, m.meter_id AS old_key, COALESCE(m.v8_meter_key, m.split_v8_key) AS v8_meter_key, m.contract_no,
       CASE WHEN m.split_v8_key IS NULL THEN 1
            ELSE ROW_NUMBER() OVER (PARTITION BY m.split_v8_key ORDER BY m.meter_id) END AS v8_rn
INTO dbo.cmp_mig_meter
FROM dbo.stg_meter m JOIN dbo.map_keys_AED_ATPNEW k ON k.kind = 'M' AND k.old_key = m.meter_id;

DROP TABLE IF EXISTS dbo.cmp_v8_line;
WITH by_meter AS (SELECT DISTINCT oct_inv AS inv_no, contract_no FROM dbo.stg_meter WHERE oct_inv IS NOT NULL),
inv AS (SELECT inv_no, MAX(inv_remark1) AS remark1 FROM dbo.stg_oct_line GROUP BY inv_no),
inv_c AS (
    SELECT i.inv_no, COALESCE(m.contract_no, r.contract_no) AS contract_no,
           CASE WHEN m.contract_no IS NOT NULL THEN 'METER' WHEN r.contract_no IS NOT NULL THEN 'REMARK' ELSE 'NONE' END AS how
    FROM inv i
    LEFT JOIN by_meter m ON m.inv_no = i.inv_no
    OUTER APPLY (SELECT TOP 1 c.contract_no FROM dbo.stg_cssi c
                 WHERE m.contract_no IS NULL AND ISNULL(i.remark1,'') <> ''
                   AND (c.tag = LTRIM(RTRIM(i.remark1)) OR c.tag = LTRIM(RTRIM(i.remark1)) + '.')) r),
lk AS (SELECT inv_key, pos, MIN(v8_meter_key) AS v8k, COUNT(DISTINCT v8_meter_key) AS nmeters FROM dbo.stg_oct_link GROUP BY inv_key, pos)
SELECT l.inv_no, l.inv_key, l.pos, l.stock, l.descr, l.qty, l.unitprice, ISNULL(l.amount, 0) AS amount, l.tax, l.acc,
       ic.contract_no, ic.how, lk.v8k, lk.nmeters,
       CASE WHEN lk.inv_key IS NULL THEN 'MANUAL'
            WHEN EXISTS (SELECT 1 FROM dbo.cmp_mig_meter mm WHERE mm.v8_meter_key = lk.v8k) THEN 'MIG'
            ELSE 'NOTMIG' END AS cls
INTO dbo.cmp_v8_line
FROM dbo.stg_oct_line l
LEFT JOIN inv_c ic ON ic.inv_no = l.inv_no
LEFT JOIN lk ON lk.inv_key = l.inv_key AND lk.pos = l.pos;

DROP TABLE IF EXISTS dbo.cmp_contract;
WITH consol AS ({CONSOL}),
mig AS (SELECT ContractKey, ContractNo, DebtorCode FROM {BOOK}.dbo.zSCP2_Contract WHERE CreatedBy = N'MIGRATION'
          AND ContractNo NOT IN (SELECT ContractNo FROM consol)
        UNION ALL SELECT ContractKey, ContractNo, DebtorCode FROM consol),
v8 AS (SELECT contract_no, COUNT(DISTINCT inv_no) AS v8_inv, SUM(amount) AS v8_amt,
              SUM(CASE WHEN cls = 'MIG' THEN amount ELSE 0 END) AS v8_mig,
              SUM(CASE WHEN cls = 'NOTMIG' THEN amount ELSE 0 END) AS v8_notmig,
              SUM(CASE WHEN cls = 'MANUAL' THEN amount ELSE 0 END) AS v8_manual,
              SUM(CASE WHEN acc = '5002' THEN amount ELSE 0 END) AS v8_5002,
              SUM(CASE WHEN acc = '5005' THEN amount ELSE 0 END) AS v8_5005,
              MAX(CASE WHEN how = 'REMARK' THEN 1 ELSE 0 END) AS v8_by_remark
       FROM dbo.cmp_v8_line WHERE contract_no IS NOT NULL GROUP BY contract_no),
pi AS (SELECT ContractKey, COUNT(*) AS pi_inv, SUM(Total) AS pi_amt FROM dbo.{P}inv GROUP BY ContractKey),
pil AS (SELECT ContractKey, SUM(CASE WHEN AccNo = '5002' THEN SubTotal ELSE 0 END) AS pi_5002,
               SUM(CASE WHEN AccNo = '5005' THEN SubTotal ELSE 0 END) AS pi_5005,
               SUM(CASE WHEN AccNo NOT IN ('5002','5005') THEN SubTotal ELSE 0 END) AS pi_other
        FROM dbo.{P}line GROUP BY ContractKey),
er AS (SELECT ContractKey, MIN(Message) AS err FROM dbo.{P}err GROUP BY ContractKey),
fl AS (SELECT contract_no, STRING_AGG(flag, ',') AS flags FROM (SELECT DISTINCT contract_no, flag FROM dbo.stg_flag WHERE contract_no IS NOT NULL) x GROUP BY contract_no)
SELECT m.ContractKey, m.ContractNo AS contract_no, m.DebtorCode AS debtor,
       ISNULL(s.ok629, 0) AS ok629,
       ISNULL(v8.v8_inv, 0) AS v8_inv, ISNULL(v8.v8_amt, 0) AS v8_amt, ISNULL(v8.v8_mig, 0) AS v8_mig,
       ISNULL(v8.v8_notmig, 0) AS v8_notmig, ISNULL(v8.v8_manual, 0) AS v8_manual,
       ISNULL(v8.v8_5002, 0) AS v8_5002, ISNULL(v8.v8_5005, 0) AS v8_5005, ISNULL(v8.v8_by_remark, 0) AS v8_by_remark,
       ISNULL(pi.pi_inv, 0) AS pi_inv, ISNULL(pi.pi_amt, 0) AS pi_amt,
       ISNULL(pil.pi_5002, 0) AS pi_5002, ISNULL(pil.pi_5005, 0) AS pi_5005, ISNULL(pil.pi_other, 0) AS pi_other,
       ROUND(ISNULL(pi.pi_amt, 0) - ISNULL(v8.v8_amt, 0), 2) AS diff,
       ROUND(ISNULL(pi.pi_amt, 0) - ISNULL(v8.v8_mig, 0), 2) AS core_diff,
       er.err, fl.flags
INTO dbo.cmp_contract
FROM mig m
LEFT JOIN dbo.ref_status1911 s ON s.contract_no = m.ContractNo
LEFT JOIN v8 ON v8.contract_no = m.ContractNo
LEFT JOIN pi ON pi.ContractKey = m.ContractKey
LEFT JOIN pil ON pil.ContractKey = m.ContractKey
LEFT JOIN er ON er.ContractKey = m.ContractKey
LEFT JOIN fl ON fl.contract_no = m.ContractNo;

DROP TABLE IF EXISTS dbo.cmp_meter;
WITH pm AS (SELECT ItemMeterKey, MAX(ContractKey) AS ContractKey, SUM(CASE WHEN Billable = 'Y' THEN Charge ELSE 0 END) AS pi_charge,
                   MAX(Usage) AS pi_usage, MAX(BillCopies) AS pi_copies, MAX(Rate) AS pi_rate, MAX(Last) AS pi_last, MAX(Curr) AS pi_curr,
                   MAX(ACItemCode) AS pi_item, MAX(MeterTypeName) AS pi_name, MAX(Note) AS pi_note, MAX(Billable) AS billable,
                   MAX(IsFlat) AS is_flat
            FROM dbo.{P}meter GROUP BY ItemMeterKey),
v8m AS (SELECT lk.v8_meter_key, SUM(ISNULL(l.amount, 0)) AS v8_line_amt, COUNT(*) AS v8_lines,
               MAX(l.qty) AS v8_qty, MAX(l.unitprice) AS v8_price, MAX(lk.printed_n) AS v8_n,
               MAX(lk.blk_usage) AS v8_blk_usage, MAX(lk.blk_rebate) AS v8_blk_rebate
        FROM (SELECT DISTINCT v8_meter_key, inv_key, pos, printed_n, blk_usage, blk_rebate FROM dbo.stg_oct_link) lk
        JOIN dbo.stg_oct_line l ON l.inv_key = lk.inv_key AND l.pos = lk.pos
        GROUP BY lk.v8_meter_key)
-- contract / tag / role come from stg_meter: stg_replay only holds the meters October touched, and a meter V8
-- did not bill must still be counted against its contract
SELECT mm.new_key AS ItemMeterKey, mm.old_key, mm.v8_meter_key, sm.contract_no, sm.target_tag AS tag, sm.role,
       sm.target_type, r.oct_inv, r.oct_link,
       r.prev_reading, r.curr_reading, r.oct_rate, r.oct_min, r.oct_foc, r.oct_rebate, r.oct_charge, r.oct_amount,
       r.oct_printed_n, r.oct_tax, r.oct_stock, r.prev_src, r.prev_inv, v8m.v8_line_amt, v8m.v8_qty, v8m.v8_price, v8m.v8_n,
       v8m.v8_blk_usage, v8m.v8_blk_rebate, sm.rebate AS cur_rebate,
       ISNULL(v8m.v8_line_amt, 0) AS v8_val,
       pm.pi_charge, pm.pi_usage, pm.pi_copies, pm.pi_rate, pm.pi_last, pm.pi_curr, pm.pi_item, pm.pi_name, pm.pi_note,
       pm.billable, pm.is_flat,
       ROUND(ISNULL(pm.pi_charge, 0) - ISNULL(v8m.v8_line_amt, 0), 2) AS diff
INTO dbo.cmp_meter
FROM dbo.cmp_mig_meter mm
JOIN dbo.stg_meter sm ON sm.meter_id = mm.old_key
LEFT JOIN dbo.stg_replay r ON r.ItemMeterKey = mm.old_key
LEFT JOIN v8m ON v8m.v8_meter_key = mm.v8_meter_key AND mm.v8_rn = 1
LEFT JOIN pm ON pm.ItemMeterKey = mm.new_key;

SELECT COUNT(*) AS contracts,
       SUM(CASE WHEN v8_inv > 0 THEN 1 ELSE 0 END) AS v8_billed,
       SUM(CASE WHEN v8_inv > 0 AND ABS(diff) < 0.005 THEN 1 ELSE 0 END) AS exact,
       SUM(CASE WHEN v8_inv > 0 AND ABS(core_diff) < 0.005 THEN 1 ELSE 0 END) AS core_exact,
       SUM(CASE WHEN ok629 = 1 THEN 1 ELSE 0 END) AS ok629,
       SUM(CASE WHEN ok629 = 1 AND v8_inv > 0 THEN 1 ELSE 0 END) AS ok629_billed,
       SUM(CASE WHEN ok629 = 1 AND v8_inv > 0 AND ABS(core_diff) < 0.005 THEN 1 ELSE 0 END) AS ok629_core_exact,
       SUM(v8_amt) AS v8_total, SUM(v8_mig) AS v8_mig, SUM(pi_amt) AS pi_total
FROM dbo.cmp_contract;
