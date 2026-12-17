# ComponentID DateExpire follow-up optimization

## Hybrid DateCode policy (ISO 8601 + UHAN week-53 exception)

The shared parser is now a Hybrid policy:

1. YYWW weeks 01-52 use ISO 8601 week numbering (Monday start, week 01 contains January 4).
2. Week 53 uses ISO when the ISO week-year genuinely has week 53.
3. A week 53 that is invalid under ISO uses an exact UHAN override keyed by DateCode + MfgPN when one exists.
4. If no exact override exists, use the deterministic UHAN legacy fallback equivalent to the old DATEADD(WEEK, WeekNumber, Jan-01) calculation, normalized to Monday without relying on session DATEFIRST. If MfgPN is missing and the same DateCode has multiple configured dates, reject it as ambiguous instead of guessing.
5. Non-YYWW legacy date strings retain the explicit yyyy-MM-dd, yyyymmdd, MM/dd/yyyy, and dd/MM/yyyy parsing.
6. All insert, date-expire update, exchange lookup, and FIFO recalculation paths pass MfgPN to the shared parser where available.

### Why the UHAN override table exists

The old implementation used DATEPART(WEEKDAY), which changes with SET DATEFIRST. The live UHAN stock also shows that 2453 has two distinct current dates by MfgPN. Therefore, a single hard-coded week-53 date would be unsafe.

dbo.ComponentID_DateCode_Week53_UHAN stores explicit part-specific exceptions. The Hardening migration seeds the ten exact DateCode + MfgPN mappings observed in active stock on 2026-12-15. These entries preserve the existing part-specific values and do not update inventory rows. New MfgPN combinations use the deterministic UHAN fallback; mappings can be explicitly added later if an approved supplier convention requires a different date. For 2453, MfgPN is required because the current UHAN baseline has two different dates.

Seeded mappings:
- 2153 / 17-0123-01 -> 2022-01-03
- 2253 / EN6337QI -> 2023-01-02
- 2453 / 141-002694 -> 2024-12-30
- 2453 / 5W1.2511B-13100.102 -> 2025-01-06
- 2553 / 12105C106K4Z2A -> 2026-01-05
- 2553 / 1WF03-325006-00001 -> 2026-01-05
- 2553 / ERJ-2RKF3601X -> 2026-01-05
- 2553 / ERJ-2RKF6191X -> 2026-01-05
- 2553 / GRPB021VWVN-RC -> 2026-01-05
- 2553 / SML-D12U1WT86 -> 2026-01-05

The Hybrid migration changes SQL definitions and creates/seeds the exception configuration table only. It does not execute UPDATE statements against ComponentID inventory or change any existing stock dates.

## New findings from the 2026-12-15 read-only review

- 88,616 active stock rows were checked.
- 60,701 valid ISO YYWW rows have Ex_DateCode exactly 7 days after ISO week Monday and had no DateExpire audit record before the controlled repair.
- 10 rows differ by 6 days; 36 rows have other offsets and remain in manual-review scope.
- 48 active rows use week-53 DateCodes. After the Hybrid migration runs, they will resolve by exact MfgPN mappings or the deterministic UHAN fallback; existing stock dates are not automatically changed by the migration.
- Of the 60,701 +7-day rows, 54,402 met the conservative repair criteria; 6,299 rows with update stamps were excluded.
- The candidate set contained 181,737,656 units of active inventory. Both date fields were shifted together by 7 days to preserve the existing shelf-life interval.
- WI.dbo.TblPNDetail has 19,507 rows / 19,396 distinct PN pairs and no pre-existing index matching the latest-row lookup.
- Latest-row duplicates were found for 61 PN pairs; no ShelfLife or MSL conflicts were observed among those ties.
- WI ShelfLife is INT and WI SQL Server compatibility is 100; remote lookup predicates do not wrap remote key columns in LTRIM/RTRIM or use TRY_CONVERT on ShelfLife.
- p_Recalc_DateExpire_WH fetches WI data once per distinct UGPN+MfgPN pair and skips every row with customer-request history.

## Deployment order

1. On UGHNSQL1, run SQL/20261215_WI_TblPNDetail_DateExpire_Index.sql if not already applied.
2. On MES 172.16.1.66 / UnigenTrax, run the updated SQL/20261215_ComponentID_DateExpire_Hardening.sql. It is rerunnable and now creates/seeds the UHAN week-53 mapping table and alters the shared parser plus all dependent procedures.
3. Run SQL/20261215_ComponentID_DateExpire_Validation.sql; confirm every parser test is PASS and every current week-53 stock group returns MappingResult PASS.
4. Build and regression-test ComponentID; FIFO recalculation must display both updated and customer-protected row counts.
5. Do not rerun historical data repair unless a separate Preview has been reviewed and approved.

## Legacy-offset repair

The controlled ISO offset repair script is separate from Hybrid parser deployment. Do not run it as part of the Hybrid rollout. It changes Ex_DateCode and DateExpire on historical stock rows and requires its own business approval, exact Preview comparison, and transaction guards.

## Verification status

- Hybrid implementation committed to fix/componentid-date-expire-hardening.
- Static checks must pass before SQL execution.
- The new mapping table, parser and procedure definitions have NOT yet been executed in Production as part of this Hybrid follow-up.
- Production inventory rows are not modified by the Hybrid migration.
- SQL Validation and application regression tests must pass before release.

## Global data-change audit (UPDATE / DELETE)

A separate migration, `SQL/20261215_ComponentID_Global_DataChange_Audit.sql`, adds a central audit ledger and AFTER UPDATE/DELETE triggers. Verify deployment with `SQL/20261215_ComponentID_Global_DataChange_Audit_Validation.sql` (read-only). for the ComponentID-owned tables:

- ComponentIDController_WH / ComponentID_tbl_WH
- ComponentIDController / ComponentID_tbl (legacy/BK)
- WO_ComponentID
- tblComponentID_Reduce
- tblBroker / tblAuthentic / tblUnAuthentic
- The UHAN week-53 mapping configuration, plus existing DateExpire, StorageLoc, Location Transfer, Delete and MRB history tables (UPDATE/DELETE tamper visibility)

Each DML statement writes one audit event with:
- Operation (U or D), table, UTC timestamp and affected row count.
- Authenticated ComponentID operator from SQL SESSION_CONTEXT, SQL login, host, application and client address.
- BeforeData and AfterData JSON rowsets, including NULL values, so every affected field can be compared.
- Correlation ID, module and reason context.

Audit insertion runs in the same transaction as the originating UPDATE/DELETE. If the audit write fails, the data change fails as well. The audit search procedure is `dbo.p_ComponentID_DataChangeAudit_Search`.

The VB.NET UnigenTrax connection factory now sets the operator context on connection open. Direct UnigenTrax connections used by Broker, Authentic, ComponentID delete, WO delete, MRB and Component Location Transfer were routed through that factory.

The WO ComponentID delete flow was consolidated: its business history insert and delete now execute in one transaction. The legacy Convert Material and single ComponentID delete procedures were also made atomic.

### Audit limitations / security prerequisite

- The triggers cover UPDATE and DELETE; INSERT events are intentionally not captured by this migration.
- TRUNCATE TABLE and DDL changes are not captured by DML triggers.
- BeforeData/AfterData are statement-level JSON arrays; bulk updates may create large audit records.
- The current application source contains a privileged SQL credential. Until it is moved to protected configuration and replaced with a dedicated least-privilege login, a sysadmin-capable application session could alter/delete audit records. Do not describe the ledger as tamper-proof until that credential migration and audit-table permission hardening are complete.
- Audit triggers and the new delete procedure definitions have been committed to source but have NOT yet been executed in Production.
