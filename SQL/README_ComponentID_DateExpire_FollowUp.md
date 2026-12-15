# ComponentID DateExpire follow-up optimization

## New findings from the 2026-12-15 read-only review

- 88,616 active stock rows were checked.
- 60,701 valid ISO YYWW rows have Ex_DateCode exactly 7 days after ISO week Monday; none of those rows has a DateExpire audit record.
- 10 rows differ by 6 days.
- 36 rows have other offsets and remain in manual-review scope.
- 48 rows use week 53 values that are not valid ISO weeks for the encoded year. They must not be auto-corrected until the vendor DateCode convention is confirmed.
- Of the 60,701 +7-day rows, 54,402 also have UpdateBy and UpdateDate both NULL. This is the conservative auto-repair candidate set; 6,299 rows with update stamps are excluded.
- The candidate set contains 181,737,656 units of active inventory. Both date fields are shifted together by 7 days to preserve the existing shelf-life interval; no quantity or part identity fields are changed.
- WI.dbo.TblPNDetail has 19,507 rows / 19,396 distinct PN pairs and no existing index. Latest-row duplicates were found for 61 PN pairs; no ShelfLife or MSL conflicts were observed among those ties.
- The WI shelf-life column is already INT and the WI SQL Server compatibility level is 100. Do not use TRY_CONVERT against this remote column.
- The current p_Recalc_DateExpire_WH did not protect customer-request audit rows and performed remote lookups per stock row. The updated version skips any row with customer history and performs one indexed lookup per distinct UGPN+MfgPN pair.

## Deployment order

1. On UGHNSQL1, run SQL/20261215_WI_TblPNDetail_DateExpire_Index.sql.
2. On MES 172.16.1.66 / UnigenTrax, run the updated SQL/20261215_ComponentID_DateExpire_Hardening.sql.
3. Build and regression-test ComponentID; the FIFO recalculation message now displays both updated and customer-protected row counts.
4. Run SQL/20261215_ComponentID_LegacyIsoOffset_Preview.sql. Review all three result sets.
5. Do NOT run the Apply script until the Preview result matches the expected candidate count and business owners approve the ISO-week normalization.
6. Only then consider SQL/20261215_ComponentID_LegacyIsoOffset_Apply.sql. It requires exactly 54,402 unchanged candidates, excludes all audit-history rows and all rows with update stamps, writes audit first, and rolls back if any guard fails.

## No automatic action for week 53

The 48 active rows with DateCode 2153, 2253, 2453, and 2553 are ambiguous under strict ISO week rules. Some current values match ISO week 1 of the following year, while others differ. Do not invent a mapping; verify the supplier's date-code standard first.
