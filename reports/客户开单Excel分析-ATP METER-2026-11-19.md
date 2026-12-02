# 客户开单 Excel 分析：`ATP METER 20261119.xlsx`（2026-11-19）

客户说明：这个 Excel 是**辅助**。V8 master 算不了 marketing strategy，所以他们每个月用 Excel 手动算，再到 master 开单。master 算出来的和 Excel 常常不一样，现在想讨论怎么解决。

---

## 1. 文件里有什么

| Sheet | 内容 | 对我们的用处 |
|---|---|---|
| **CUSTOMER DETAIL** | 每台机器（原 CSSI）的条款：Agreement No、rental、合约月数、deposit、BK/CL 单价、FOC、rebate %、rental waive、MR target、committed print charge、Accrual/Prepayment、Dateline、抄表方式 | **合约和机器的 master 资料**，可以直接当 import 来源 |
| **DATA PUMS OR MANUAL METER** | 每台机器 2025-11 到 2026-10 每个月的读数（voucher、日期、BK/CL 总数、usage），来源注明 PUMS / TECHNICIAN / CUSTOMER | **历史读数**，可以 import 成上一期读数 |
| **METER** | 本月计算：usage → FOC → rebate → NET → 金额 → rental → waive → committed → 总额，以及合并发票（SPLIT TEXT）和 master 发票号 | **要对答案的计算表** |
| **CHECKING INV NO FROM MASTER** | 2026-11 master 开的发票（MR2611.xxxx）和 Excel 金额对比 | 对账的样本 |
| Sheet5 / Sheet1 / Sheet2 | 发票格式代码（Billing Type 0～9）的说明和示范 | 对应到我们的 Billing Mode |
| COLOR REMARK、SUMMARY、AREA、AGENT、TONER… | 抄表期限、地区、agent、碳粉 | 参考 |

## 2. 最重要的发现

### 2.1 读数是用「原 CSSI 号码」对的 → 机器编号问题有答案了
- DATA PUMS 里每一行都是**原本的 CSSI**（例如 `CSSI 00000005`），不是 Jean 新编的 `CSSI 3624.5`。
- 对照客户的 CSSI Detail：active 机器 2,087 台，**2,079 台**在这张读数表里，**1,925 台**有 10 月读数。
- serial 有 2,056 台可以对，**2,050 台一致**。不一致的 6 台：4 台只是格式不同，例如 `4LS02276` 和 `4LS00276`，或两个 serial 的顺序反过来；**CSSI 00002949.3 和 .4（Tangkak）的 serial 互相对调**，要确认哪一个才对。
- 之前说「没有自己 meter」的 227 台，**全部都在读数表里**，216 台有 10 月读数。

**结论**：机器的 Service Item No **一定要保留原 CSSI**。Jean 的新编号只用在**合约**上。

### 2.2 之前「36 台没有 meter」的机器，其实有读数
- 这 36 台在读数表里全部都有，31 台有 10 月读数，多数来源是 PUMS。
- 其中 23 台的 BK/CL 单价都是 0，rental 也是 0，**只抄表不收钱**（例如 FOC 机、dealer 机）。
- **处理**：照样建 BK/CL meter，单价设 0，每个月照样有读数，开单金额是 0。

## 3. Excel 的计算公式 vs plugin

| 步骤 | Excel 公式 | 用到的机器数 | Plugin |
|---|---|---|---|
| Usage | 本月读数 − 上月读数（有估计读数就减估计读数） | 全部 | ✅ 一样 |
| FOC | NET = usage − FOC | BK 589、CL 93 | ✅ 一样 |
| Rebate % | rebate 张数 = **ROUNDDOWN((usage − FOC) × %)**；NET = usage − FOC − rebate | BK 330、CL 246 | ✅ **完全一样**（新引擎：先扣 FOC、rebate 取整数张数、每台各自取整） |
| 金额 | ROUND(NET × 单价, 2)，负数当 0 | 全部 | ✅ 一样 |
| Rental | 每台固定金额 | 1,321 | ✅ |
| Accrual / Prepayment | Accrual 期数 −1 | 1,245 / 856 | ✅ 合约有 Rental Basis A/P |
| 免 rental 前 N 个月 | No. of Valid Mths rental waive | 4 | ✅ RENTAL-FREE-N |
| 达到金额免 rental | Waive rental - MR Target (RM) | 8 | ✅ WAIVE-TARGET（RM） |
| **达到张数免 rental** | Waive rental - MR BK Target (pcs)，XIN HWA 的 6 台机器，BK 10,000 张 | 6 | ⚠️ **plugin 只能用金额**。可以先换算成金额（10,000 × 0.026 = RM 260），或加一个「张数」选项 |
| Committed print charge | meter 金额不到 X → 补差额 | 17 | ✅ COMMIT-MIN（最低收费） |
| 合并发票 | SPLIT TEXT = CSSI 去掉「.」后面的部分，同一组合并成一张单 | 1,783 组，59 组多台机器 | ✅ = 合约，再加上 Billing Mode |

### Excel 里写死的特殊情况（plugin 要另外设定）
1. **CSSI 00001554**：BK usage **除以 8**。可能是计数器单位不同，要问清楚原因。
2. **CSSI 00002904**：BK + CL 加起来**全部当 BK 收**，CL = 0。
3. **估计读数**（ESTIMATE BK 9 台、CL 6 台）：这个月先开估计的金额，下个月用「真实读数 − 估计读数」补回差额。11 月有 4 张单是这样，例如 MR2611.0007、MR2611.0011。plugin 要确认「估计 → 补差」的流程能做到同样效果。
4. **SUM RENTAL 和 waive 是手动输入的**，没有公式。所以「这个月免不免 rental」是人判断的。plugin 会自动算，答案可能不同，要她给规则。REMARKS 里写了一条：「meter>RM300 waive rental」。
5. **Committed print charge** 有算出来，但 GRAND TOTAL 公式里**没有加进去**。要问是另外开，还是手动加。
6. **Rental 期数**：安装日在 16 号以前，当月算一期；16 号以后从下个月开始算。plugin 要核对 n/N 的算法是不是一样。

## 4. 发票格式（Billing Type）

| Code | 意思 | 机器数 |
|---|---|---|
| 0 | 每个 CSSI 一张单 | 1,820 |
| 2 | COMBINE WITH DETAIL（meter + rental 合一张，列明细） | 184 |
| 3 | COMBINE METER（只合并 meter，没有 rental） | 14 |
| 4 | SIMPLIFY COMBINE WITH DETAIL | 35 |
| 6 | RENTAL（1 UNIT） | 32 |
| 8 | SIMPLIFY BY MODEL（按 model 合计） | 15 |

这些都可以对应到我们的 Billing Mode 1～15。逐个对应要用 10 月真实发票核对，之前分析的 Mode 结果可以直接拿来用。

## 5. 建议的解决方法（给讨论用）

**方向：plugin 取代 Excel，不是再跟着 Excel 手动算。** Excel 里的 strategy 计算 plugin 几乎全部已经有了，而且 rebate 的取整方式和 Excel 一模一样。

1. **用 CUSTOMER DETAIL 做 import**：单价、FOC、rebate %、rental、waive、committed、Accrual/Prepayment，一次带进机器和合约。这也就是 Jean 要的「service maintenance 可以 import 更新」。
2. **用 DATA PUMS 的 10 月读数当起点**：import 成每台机器的上一期读数，11 月起由 PUMS API 接上（用原 CSSI 和 serial 对）。
3. **平行跑一个月**：同一批 11 月读数，plugin 开 sample invoice，和 Excel 的 GRAND TOTAL、master 的 MR2611.xxxx 逐个 CSSI 比金额，列出差异表。
4. **差异只会落在第 3 节列出的特殊情况**（张数 target、÷8、BK+CL 合并、估计读数、手动 waive、committed 没加），逐条和 Jean 定规则：
   - plugin 能设定的就设定；
   - 不能的，加功能（例如张数 target）。

## 6. 要问 Jean 的（追加到会议）

1. CSSI 00001554 为什么要除以 8？CSSI 00002904 为什么 BK + CL 合并？
2. Rental waive 是手动判断的。规则是什么？是不是固定「meter 达到 RM X 就免」？
3. Committed print charge 的差额是怎么开的：和 meter 同一张单、另开一张，还是手动加？
4. XIN HWA 的张数 target（BK 10,000 张），可以改成金额吗？
5. 估计读数的流程：下个月补差额时，单上要怎么显示？
