# ATP 交接：搬到另一台电脑（02/12/2026）

这份文件在 GitHub 上（`PrismaTechTeam/ATPPlugin`，branch `main`）。密码、资料库备份和客户 Excel **不在 GitHub**，在交接包 `C:\Dev\AutoCountCapabilities\atp-plugin\` 里，要你自己复制过去。

---

## A. 给你：新电脑上照这个顺序做

1. **装软件**（版本照旧电脑，见 C 节表格）：
   - Visual Studio 2022 Community，要有 .NET Framework 4.8 开发包；
   - AutoCount Accounting 2.2 和 AutoCount AppBuilder 2.1；
   - SQL Server 2022 Developer，开 mixed mode，`sa` 的密码设成 `rs6663`（脚本和测试程序都用这个）；
   - ODBC Driver 17 for SQL Server；
   - Python 3.11，再装 `pip install pyodbc openpyxl pandas reportlab`；
   - MariaDB 10.11 client：要有 `C:\Program Files\MariaDB 10.11\bin\mysql.exe`，用来读 Master Accounting；
   - git、gh、AWS CLI、uv、Claude Code。
2. **拿代码**，路径一定要和旧电脑一样：
   `git clone https://github.com/PrismaTechTeam/ATPPlugin.git C:\Dev\Plugin\ATP`
3. **复制交接包。** 把旧电脑整个 `C:\Dev\AutoCountCapabilities\` 复制到新电脑的同一个位置。
   - 大约 3.3 GB，里面有 8 个资料库备份。
   - 也可以复制 `C:\Dev\AutoCountCapabilities.zip`（147 MB，不含资料库备份），再另外复制 `atp-plugin\db\` 文件夹。
   - 用 USB 或公司内网复制。**不要放上网**，因为里面有全部密码。
4. **还原资料库**（在新电脑开 PowerShell）：
   `sqlcmd -S localhost -U sa -P rs6663 -I -i C:\Dev\AutoCountCapabilities\atp-plugin\db\restore-all.sql`
   还原以后有：AED_ATPNEW、ATP_MIG、AED_ATPTEST、AED_ASNDUMMY，以及 4 个对答案用的副本 AED_ATPNEW_REPLAY17 / RC / RN / RM。
5. **客户的 Excel：** 把 `atp-plugin\data\` 里的 4 个文件复制到新电脑的 `Downloads` 文件夹。
6. **凭证**（明细在 `atp-plugin\secrets\CREDENTIALS.md`）：
   - `gh auth login`，用 DhaiDev 帐号；
   - 把 `secrets\aws\` 两个文件复制到 `%USERPROFILE%\.aws\`，开 S3 发版要用；
   - Claude 的 MCP 设定在 `secrets\claude-mcpServers.json`，加法写在 `CREDENTIALS.md` 的「Claude Code MCP servers」那一段。
7. **Claude 的记忆：** 把 `atp-plugin\memory\*.md` 复制到
   `%USERPROFILE%\.claude\projects\C--Dev-Plugin-ATP\memory\`。
8. **新电脑要能连到 192.168.1.92。** Master Accounting（MySQL 3309）和客户的 UAT book AED_ATPCHECK 都在那台机器上，只有 192.168.1.x 网段的电脑能连。
9. 在 `C:\Dev\Plugin\ATP` 开 Claude Code，对它说：「读 HANDOVER.md 和 atp-plugin\ATP-PLUGIN-CAPABILITIES.md，照旧工作」。

---

## B. 现在做到哪里（02/12）

### Plug-in

| 版本 | 状态 |
|---|---|
| 1.5.0.16 | **已经发版**：25/11 上了 S3，客户会自己更新。AED_ATPNEW 和 AED_ATPNEW_REPLAYRM 装的都是 1.5.0.16 |
| 1.5.0.17 | 做好了，**还没发版**。内容：meter 读数除以 N、按日期免 copies、PUMS 改读数要写原因、lump-sum 0.00 修好 |
| Rental Consolidation | 做好了，**还没发版**，版本号还是 1.5.0.17 |
| Renew（同一个合约续约） | 做好了，**还没发版** |
| Replace Machine（换机） | 做好了，**还没发版**。还没做 Undo |

- 以上全部在 commit `cd546cd`。HEAD 的源码 = 换机那一版（旧电脑的 `bin\RM`）。
- 没有一个新画面是真人在 AutoCount 里点过的。
- 装进 AED_ATPNEW、上 S3 发版，**都要你说 OK 才做**。

### 迁移（Master Accounting → AED_ATPNEW）

- **AED_ATPNEW 里已经写进去的：** 1,139 个合约、2,119 台机器、4,978 个 meter，第 1～6 步。
  - 第 7～10 步（除以 8、合并开单、续约、换机）**只在副本上跑过**，AED_ATPNEW 还没有。
- **10 月对答案**（副本 AED_ATPNEW_REPLAYRM）：一样 1,109 个，有解释 30 个，没解释 0 个。
  报告是 `reports\POC对答案-2026-10-20261127-replace.*`。
- **工具和每一步的说明**在 `tools\v8-migration\README.md`。**每个决定和测试的记录**在 `NOTES.md`，最新的在最下面。

---

## C. For Claude on the new PC

### C1. Toolchain the old PC had (match it)

| Tool | Version / path |
|---|---|
| AutoCount Accounting | 2.2.26.36, `C:\Program Files\AutoCount\Accounting 2.2\`. The customer runs 2.2.29.41; methods can differ, see the memory `customer-newer-autocount`. |
| AppBuilderCmd | 2.1.0.2, `C:\Program Files (x86)\AutoCount\Development\AppBuilder 2.1\AppBuilderCmd.exe` (full paths for its arguments) |
| MSBuild | VS 2022 Community `MSBuild\Current\Bin\MSBuild.exe`; csc `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` |
| SQL Server | 2022 Developer (16.0.1000.6) at `localhost,1433`, `sa` / `rs6663`, collation `SQL_Latin1_General_CP1_CI_AS`. `sqlcmd` on PATH; **UPDATE/DDL needs `-I`**. |
| MariaDB client | `C:\Program Files\MariaDB 10.11\bin\mysql.exe` (used by `tools\v8-migration\common.py`) |
| Python | 3.11.3 with pyodbc 4.0.39, openpyxl 3.1.5, pandas, reportlab. Run the migration scripts as `python -I <script>`. |
| Other | git 2.43, gh 2.91 (DhaiDev, PrismaTechTeam org), aws-cli 1.44 (default profile, region ap-southeast-5), uv 0.10 |

### C2. Databases

- Restore them from `atp-plugin\db\`: COPY_ONLY backups taken 02/12/2026 17:10, checked with `RESTORE VERIFYONLY` and listed in `SHA256SUMS.txt`.
- `restore-all.sql` was tested on the old PC by restoring two of them under test names. Table and row counts were identical.
- If a .bak "cannot be read" (OS error 5), copy it into SQL Server's own Backup folder and set `@dir`.

| DB | What it is | Rule |
|---|---|---|
| `AED_ATPNEW` | Our local copy of the customer's book (24/11) with migration steps 1–6 written in. Plug-in 1.5.0.16. | **Never write without the user's OK.** Back it up (COPY_ONLY) before any approved write. |
| `ATP_MIG` | Staging (`raw_*`, `stg_*`, `tgt_*`, `map_keys_*`) and every replay result (`rpf*_`, `rp*_`, `rprc_`, `rprn_`, `rprm_`, …) | Free; the tools rebuild what they own. |
| `AED_ATPNEW_REPLAYRM` | Latest test copy: steps 1–8 + 9 (renew 00003208) + 10 (swap 00001292→00003208) | Copy: free, but `replacetest.exe` changes it, so back up first. |
| `AED_ATPNEW_REPLAYRN` / `REPLAYRC` / `REPLAY17` | Earlier copies (renew / consolidation / 1.5.0.17). `renewtest.exe` refuses any book but REPLAYRN, and `consoltest.exe` any book but REPLAYRC. | Copies. |
| `AED_ATPTEST` | Main plug-in test book (ShadowMain `bin\Debug`), 1.5.0.15 installed | Test data OK. AutoCount eval copy (500 transactions). |
| `AED_ASNDUMMY` | Inter-Billing branch test book (ShadowMain `bin\Debug-HQ`) | Test data OK |
| Master Accounting (V8) | MariaDB `192.168.1.92:3309`, db `v8_atp_main`, user `root` with **no password** (accepted from `192.168.1.%` only) | **READ-ONLY. Never write.** Call it "Master Accounting" with the user, not "V8". |
| `AED_ATPCHECK` | Customer's UAT book on `192.168.1.92` | Read-only unless the user approves. The `Debug-ATPCHECK` launcher installs the dev .app on start. |

**Eval-licence counter.** On a copy, a tool that SAVES invoices hits AutoCount's 500-transaction limit. Run a loop beside it that resets the counter: `UPDATE dbo.Registry SET RegValue='0' WHERE RegID=128 AND DB_NAME()='<copy>'`, every 0.2 s for the test's length.
- **Only on copies, always with the `DB_NAME()` guard.**
- Never run it on AED_ATPNEW, AED_ATPCHECK or any customer book.

### C3. Build, package, install, release

1. **Build the plug-in:** `MSBuild ATPShadowMain\ATPShadowMain.csproj /v:m`.
   - Build the launcher, not only the plug-in csproj. Otherwise a stale DLL beside the exe wins (see the memory `atp-run-loop-option-a`).
2. **Builds for the replay copies.** The tools look for these folders: `bin\RC` (consolidation), `bin\RN` (renew), `bin\RM` (replace), `bin\Debug` (1.5.0.17).
   - Git only has HEAD, which equals RM. The RC / RN / Debug builds match their copies' schema, so they cannot be rebuilt from git.
   - Their plug-in files are in `atp-plugin\builds\<name>\`. To use one:
     1. build HEAD once so `bin\Debug` has every dependency;
     2. copy `bin\Debug` to `bin\<name>`;
     3. overwrite `ServiceContractPhotocopier.dll/.pdb` and `VecTech.ACPluginBase.dll/.pdb` from the kit.
   - Or point the tool at the folder: `REPLAY_PLUGIN_DIR`, `RENEW_PLUGIN_DIR`, `REPLACE_PLUGIN_DIR`.
3. **Package:** `AppBuilderCmd.exe C:\Dev\Plugin\ATP\ServiceContractPhotocopier\ServiceContractPhotocopier.appp C:\Dev\Plugin\ATP\ServiceContractPhotocopier\ServiceContractPhotocopier.app`.
4. **Install into a book:**
   - by hand: double-click the `.app` (Plug-in Manager);
   - by SQL: `C:\Dev\AutoCountCapabilities\app2sql\`;
   - ShadowMain launchers install into their own book on start.
   - **AED_ATPNEW and AED_ATPCHECK only with the user's OK.**
   - After installing the new builds, grant the access rights RENTAL CONSOLIDATION, RENEW CONTRACT and REPLACE MACHINE.
5. **Release:** `release-plugin.ps1` builds, uploads the `.app` to `s3://prisma-atp-updates/atp/plugin/`, then uploads `latest.json`.
   - **Uploading latest.json releases the build to every customer within the hour.** Never run it without the user's explicit go-ahead.
   - `-NoUpload` is a dry run.
   - Before a release, bump the version in all four places (PluginMain.cs, AssemblyInfo.cs, .appp, PLUGIN_CONFIG.md).
6. **Git:** commit and push only when the user asks. The user works on `main`.

### C4. Testing

- Migration and October replay: `tools\v8-migration\README.md` has every step and command.
  - The replay works only on `AED_ATPNEW_REPLAY*` copies; `compare.py --report` writes `reports\POC对答案-*`.
  - The small tool `.exe` files are committed beside their `.cs`, and the build line is in each file's header.
- Plug-in regression harnesses are in `tests\`, and probes follow the pattern in `atp-plugin\probe-template\`.
- For UI checks, prefer code or probes. Use the flaui MCP only to actually see the screen.

### C5. Open items: waiting on the USER (do not start any of these until they say so)

1. **(W) waive mapping bug**: our own mistake, explained to the user 02/12. They have not answered "要我开始修吗？" yet.
   - **What happens:** in Master Accounting, a fixed waive meter (`RA-MONTH(W)`, `RA-MONTH(W)-24`) stored as a positive amount is still printed as a deduction.
   - **Cause:** `02a_stage.sql` (~line 245–262, `waive_kind`) maps a positive (W) to 'RENT', so it became a second RA_60 rental meter.
   - CSSI 00003379 (contract 3761): RA_60 200 + RA_60 80 → the plug-in bills 280, Master Accounting 120 (MR2610.1620). Difference +160.
   - CSSI 00001817: RA_60 30 + RA_60 30 → plug-in 60, Master Accounting 0 (MR2610.0293). Difference +60.
   - **Proposed fix:** a (W) on a machine that already has a normal rental is always a deduction (a WAIVE meter). 00001817 gets WaiveFirstNMonths 24.
     - Then 3761 matches.
     - 00001817 still differs by 30, because Master Accounting still deducted in month 25/24. That is a question for Jean.
     - Fix on a copy first. Changing AED_ATPNEW needs the OK.
   - The other 13 (W) meters were migrated correctly.
   - Still to check: 00001211 (RA-MR(W)-300-36), 00003560 (RA-MONTH(W)-300), and 3957 (00003554 / 00001336, 10K waive, diff +150).
2. **Accrual rental n/N prints +1** when a month is billed after it ends. `ScpInvoiceLayout.RentalMonthNo` uses `ln.PeriodEnd ?? ln.AuditDate ?? Today`.
   - 734 lines on 168 contracts in the October replay. Prepaid rentals are right.
   - The user was angry when this was brushed off as "known". The fix waits for their decision.
3. Install the new builds into AED_ATPNEW, click through the new screens in AutoCount, and approve a release.
4. Undo for Replace Machine is not built.
5. Apply the swap list (`reports\换机清单-20261127.xlsx`, 417 pairs). Wait for the customer first; the user said so on 27/11.
6. The first plug-in billing month for the two consolidations. Master Accounting has already made the MR2611 / MR2612 .0002 / .0003 rental invoices.

### C6. Open items: waiting on JEAN / the customer

- **Segamat zones:** MR2610.0002 prints ZONE D 19 units and ZONE C 15 units × 131.0679, but no source says which machine is in which zone.
  - When the list arrives, add a consolidation line mode that groups machines by a label.
- **31 old machines from swaps** were migrated as active. 9 of the 10 "MACHINE_TERMINATED" contracts are these swaps:
  - 3713 ×6;
  - 3934, 3757, 3964, 3926, 3877, 3815, 3959.
- **Terminated or not?** 3912 (00003100) and 3886 (00003248).
- **00001430:** in October BK was 16,698, over 10,000, so the waive should apply. MR2610.0405 still charged 150.
- **3938:** machine 00003332 was re-dated to 1/12/2026, but the Excel says 1/1/2025. Is it a December renewal?
- **3712:** does colour get the 3% too? Master Accounting deducted only BK, on all 17 meters, −58.25 in total.
- **00001817:** does the waive go on after 24 months?
- **00003208:** confirm the renewal terms (RA_60 × 150 from 1/11/2026; provisional).
- **CSSI 00001833 colour:** waived by hand in Sep and Oct. Is that permanent?
- **BK rate 100** on Segamat 00002058 / 00002066 and Mersing 00002115; Mersing 00002112 has CL rate 0.
- **Not reviewed yet:**
  - PI_ONLY_V8_DORMANT: 3688, 00002623, "CSSI 0000" (G0016), 00002552, 00002619;
  - 3885; 00003530;
  - MACHINE_NOT_BILLED: 00000614, 3771, 3957;
  - 3670 (READING_RESET); 3749 (ROUNDING).

### C7. Before go-live

- Take a fresh Master Accounting backup on .92. Debtor 3000-P0103 / CSSI 00003595 is still missing in the book.
- Measure invoice speed on the client PC: 5–15 s per meter invoice here.
- `SampleInvoice_Form.cs:186` quote bug (`NULLIF(ACItemCode,)`).
- 100 opening readings are dated 2002/2006.
- .C meters vs PUMS.

### C8. How this user works (the memory files have the full text)

- **Language:** reply in **Chinese**, simple and step by step. Explain with a **story**: which machine, which invoice, what number. Avoid tables they can't follow.
- **Plan first:** for any change, present the plan and **wait for OK**. "等下你做什么我要方案啊大哥没有叫你做".
- **Answers:** answer directly from known facts. Offer long investigations, don't launch them; long work goes to background agents.
- **Data sources:** don't lean on AED_ATPTEST for the migration; the user changed it. Focus on October; September is already invoiced. Hand-edited invoices don't matter, as long as the accumulated reading is migrated.
- **Customer messages:** short. The customer contact is Jean.
- **Credentials:** the kit carries real passwords. The user's own PCs only; never commit it to git.
