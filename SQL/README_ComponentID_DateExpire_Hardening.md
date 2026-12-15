# ComponentID DateExpire hardening

## Scope

- Standardize YYWW parsing to ISO week (Monday start), independent of SQL Server DATEFIRST and language.
- Reject invalid DateCode values. Never silently substitute the current date.
- Calculate Shelf Life using the exact UnigenPN + MfgPN row from WI.dbo.TblPNDetail.
- Audit manual expiry overrides and day adjustments in dbo.ComponentID_DateExpire_Log.
- Make UpdateMSLPure set-based and safe for multi-row INSERT statements.
- Repair only the 100 active-stock rows identified in the 2026-12-15 Production review.

## Execution order

1. Back up UnigenTrax and confirm the linked server [172.16.1.26\UGHNSQL1] is reachable from SQL Server 172.16.1.66.
2. Review and execute 20261215_ComponentID_DateExpire_Hardening.sql in a controlled change window. This changes SQL modules; it does not update inventory rows.
3. Execute 20261215_ComponentID_DateExpire_Validation.sql. All DateCode parser tests must PASS.
4. Execute 20261215_ComponentID_DateExpire_DataRepair_Preview.sql. Expected groups are 31 / 51 / 18 rows. If counts, Shelf Life, or proposed dates differ, stop and re-review.
5. Only after preview approval, execute 20261215_ComponentID_DateExpire_DataRepair_Apply.sql. It is transactional, checks the exact old values and expected row counts, and writes audit rows before updating.
6. Run the validation script again. Confirm no known bad pairs remain and inspect the new audit rows.
7. Build and regression-test the WinForms project. Deploy only after the SQL migration and application tests pass.

## Important behavior

- Manual overrides remain available, but the application now requires a reason and sends the signed-in Windows user to SQL.
- Bulk manual overrides are scoped to a single MfgPN. If a UGPN/DateCode resolves to multiple MfgPNs, the application blocks the bulk update.
- Legacy clients that omit audit parameters remain compatible; SQL records the SQL login and a reason indicating that the legacy client did not provide one.
- The repair script does not alter OriginQty, ComponentID, DateCode, MfgPN, FIFO rules, or other production fields.
- The SQL scripts have not been executed against Production by this change. Production execution and post-execution verification remain separate steps.
