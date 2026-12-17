/*
    ComponentID - one-time repair for incorrect YYWW Ex_DateCode / DateExpire
    Database : UnigenTrax
    Scope    : active WH inventory only, exact 3 known mismatches
               2623: 2026-06-08 -> 2026-06-01
               2625: 2026-06-22 -> 2026-06-15
               2626: 2026-06-29 -> 2026-06-22

    Source of truth for ShelfLife:
      [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail]
      latest row by DateLog, exact UGPN + MfgPN

    Safety:
      - Preview summary is returned before any UPDATE.
      - Requires exactly 382 target rows and 382 unique ComponentIDs.
      - Aborts if WI mapping is missing, customer override history exists,
        target data changed since preview, or audit/update counts differ.
      - One transaction; all changes rollback on any error.
      - Writes before/after values to dbo.ComponentID_DateExpire_Log.
      - Does not modify MSL, OriginQty, ComponentID, or production workflow.
      - ShelfLife=999999 is preserved as configured in WI; this produces
        a far-future DateExpire (year 4764) under the existing business rule.
*/
USE [UnigenTrax];
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @ExpectedRows INT = 382;
DECLARE @UpdateBy NVARCHAR(100) =
    LEFT(COALESCE(NULLIF(SUSER_SNAME(), N''), N'ComponentID-DateCode-Repair'), 100);
DECLARE @Reason NVARCHAR(400) =
    N'One-time correction: normalize YYWW to ISO week Monday and recalculate DateExpire from latest WI ShelfLife.';
DECLARE @CorrelationId NVARCHAR(36) = CONVERT(NVARCHAR(36), NEWID());

IF OBJECT_ID('tempdb..#Target') IS NOT NULL DROP TABLE #Target;

SELECT
    c.ControlID,
    w.ComponentID,
    c.UGPN,
    c.MfgPN,
    c.DateCode,
    c.Ex_DateCode AS Old_ExDate,
    c.DateExpire AS Old_Expire,
    c.OriginQty AS Old_OriginQty,
    c.MSL AS Old_MSL,
    x.New_ExDate,
    wi.msllevel AS WI_MSL,
    wi.shelflife AS WI_ShelfLife,
    wi.DateLog AS WI_DateLog,
    CONVERT(INT,
        CASE
            WHEN wi.shelflife IS NULL OR wi.shelflife = 0
                 OR NULLIF(LTRIM(RTRIM(wi.msllevel)), N'') IS NULL
                THEN 3600
            ELSE wi.shelflife
        END
    ) AS DaysToExpire,
    DATEADD(DAY,
        CASE
            WHEN wi.shelflife IS NULL OR wi.shelflife = 0
                 OR NULLIF(LTRIM(RTRIM(wi.msllevel)), N'') IS NULL
                THEN 3600
            ELSE wi.shelflife
        END,
        x.New_ExDate
    ) AS New_Expire,
    CONVERT(BIT, CASE WHEN EXISTS
    (
        SELECT 1
        FROM dbo.ComponentID_DateExpire_Log l
        WHERE l.ControlID = TRY_CONVERT(INT, c.ControlID)
          AND l.Reason LIKE N'%customer%'
    ) THEN 1 ELSE 0 END) AS HasCustomerHistory
INTO #Target
FROM dbo.ComponentIDController_WH c
INNER JOIN dbo.ComponentID_tbl_WH w
    ON w.ControllID = c.ControlID
CROSS APPLY
(
    SELECT CASE c.DateCode
        WHEN N'2623' THEN CONVERT(DATE, '20260601', 112)
        WHEN N'2625' THEN CONVERT(DATE, '20260615', 112)
        WHEN N'2626' THEN CONVERT(DATE, '20260622', 112)
        ELSE NULL
    END AS New_ExDate
) x
OUTER APPLY
(
    SELECT TOP (1)
        d.msllevel,
        d.shelflife,
        d.DateLog
    FROM [172.16.1.26\UGHNSQL1].[WI].[dbo].[TblPNDetail] d
    WHERE d.UnigenPN = CONVERT(NCHAR(50), LTRIM(RTRIM(c.UGPN)))
      AND d.MfgPN = CONVERT(NCHAR(50), LTRIM(RTRIM(c.MfgPN)))
    ORDER BY d.DateLog DESC
) wi
WHERE ISNULL(c.OriginQty, 0) > 0
  AND
  (
      (c.DateCode = N'2623' AND c.Ex_DateCode = CONVERT(DATE, '20260608', 112))
   OR (c.DateCode = N'2625' AND c.Ex_DateCode = CONVERT(DATE, '20260622', 112))
   OR (c.DateCode = N'2626' AND c.Ex_DateCode = CONVERT(DATE, '20260629', 112))
  );

CREATE UNIQUE CLUSTERED INDEX IX_Target_ControlID ON #Target(ControlID);

DECLARE @TargetRows INT = (SELECT COUNT(*) FROM #Target);

IF @TargetRows <> @ExpectedRows
BEGIN
    DECLARE @CountError NVARCHAR(2048) =
        CONCAT(N'ABORT: expected ', @ExpectedRows, N' target rows, found ', @TargetRows,
               N'. Re-run read-only validation before applying.');
    THROW 51100, @CountError, 1;
END;

IF (SELECT COUNT(DISTINCT ComponentID) FROM #Target) <> @ExpectedRows
   OR EXISTS (SELECT 1 FROM #Target WHERE ComponentID IS NULL OR LTRIM(RTRIM(ComponentID)) = N'')
    THROW 51101, N'ABORT: ComponentID is missing or not unique in the target set.', 1;

IF EXISTS (SELECT 1 FROM #Target WHERE TRY_CONVERT(INT, ControlID) IS NULL)
    THROW 51102, N'ABORT: ControlID exceeds the INT range required by the audit table.', 1;

IF EXISTS (SELECT 1 FROM #Target WHERE WI_DateLog IS NULL)
    THROW 51103, N'ABORT: latest WI row is missing for at least one UGPN + MfgPN pair.', 1;

IF EXISTS (SELECT 1 FROM #Target WHERE New_ExDate IS NULL OR New_Expire IS NULL)
    THROW 51104, N'ABORT: DateCode or DateExpire calculation is invalid.', 1;

IF EXISTS (SELECT 1 FROM #Target WHERE HasCustomerHistory = 1)
    THROW 51105, N'ABORT: customer override history exists in the target set; review manually.', 1;

IF EXISTS
(
    SELECT 1
    FROM #Target
    WHERE (DateCode = N'2623' AND New_ExDate <> CONVERT(DATE, '20260601', 112))
       OR (DateCode = N'2625' AND New_ExDate <> CONVERT(DATE, '20260615', 112))
       OR (DateCode = N'2626' AND New_ExDate <> CONVERT(DATE, '20260622', 112))
)
    THROW 51106, N'ABORT: YYWW to ISO week mapping validation failed.', 1;

/* Preview: these totals must match the reviewed production scope. */
SELECT
    DateCode,
    Old_ExDate,
    New_ExDate,
    WI_MSL,
    WI_ShelfLife,
    DaysToExpire,
    COUNT(*) AS Records,
    SUM(CONVERT(BIGINT, Old_OriginQty)) AS OriginQty,
    MIN(Old_Expire) AS MinOldExpire,
    MAX(Old_Expire) AS MaxOldExpire,
    MIN(New_Expire) AS MinNewExpire,
    MAX(New_Expire) AS MaxNewExpire
FROM #Target
GROUP BY DateCode, Old_ExDate, New_ExDate, WI_MSL, WI_ShelfLife, DaysToExpire
ORDER BY DateCode, DaysToExpire;

/* Explicitly list rows whose old DateExpire also differs from today's WI ShelfLife,
   even before correcting the seven-day Ex_DateCode offset. These are recalculated
   to the latest WI rule, matching dbo.p_Recalc_DateExpire_WH. */
SELECT
    ComponentID, UGPN, MfgPN, DateCode,
    Old_ExDate, Old_Expire,
    WI_MSL, WI_ShelfLife,
    DATEADD(DAY, DaysToExpire, Old_ExDate) AS ExpireUsingOldExDateAndCurrentWI,
    New_ExDate, New_Expire
FROM #Target
WHERE ISNULL(Old_Expire, CONVERT(DATE, '19000101', 112))
   <> DATEADD(DAY, DaysToExpire, Old_ExDate)
ORDER BY DateCode, UGPN, ComponentID;

DECLARE @CurrentRows INT;
DECLARE @RowsAudited INT = 0;
DECLARE @RowsUpdated INT = 0;

BEGIN TRY
    BEGIN TRANSACTION;

    /* Lock and revalidate the exact snapshot before writing. */
    SELECT @CurrentRows = COUNT(*)
    FROM dbo.ComponentIDController_WH c WITH (UPDLOCK, HOLDLOCK)
    INNER JOIN #Target t
        ON t.ControlID = c.ControlID
    WHERE c.DateCode = t.DateCode
      AND c.UGPN = t.UGPN
      AND c.MfgPN = t.MfgPN
      AND ISNULL(c.OriginQty, -2147483648) = ISNULL(t.Old_OriginQty, -2147483648)
      AND ISNULL(c.Ex_DateCode, CONVERT(DATE, '19000101', 112))
          = ISNULL(t.Old_ExDate, CONVERT(DATE, '19000101', 112))
      AND ISNULL(c.DateExpire, CONVERT(DATE, '19000101', 112))
          = ISNULL(t.Old_Expire, CONVERT(DATE, '19000101', 112));

    IF @CurrentRows <> @ExpectedRows
        THROW 51107, N'ABORT: production rows changed after preview. No update applied.', 1;

    IF EXISTS
    (
        SELECT 1
        FROM #Target t
        WHERE EXISTS
        (
            SELECT 1
            FROM dbo.ComponentID_DateExpire_Log l
            WHERE l.ControlID = TRY_CONVERT(INT, t.ControlID)
              AND l.Reason LIKE N'%customer%'
        )
    )
        THROW 51108, N'ABORT: customer override history appeared after preview. No update applied.', 1;

    /* Populate the existing table-audit trigger context for actor/module/reason/correlation. */
    EXEC sys.sp_set_session_context @key = N'ComponentID.Actor', @value = @UpdateBy;
    EXEC sys.sp_set_session_context @key = N'ComponentID.Module', @value = N'ComponentID YYWW DateExpire Repair';
    EXEC sys.sp_set_session_context @key = N'ComponentID.Reason', @value = @Reason;
    EXEC sys.sp_set_session_context @key = N'ComponentID.CorrelationId', @value = @CorrelationId;

    INSERT INTO dbo.ComponentID_DateExpire_Log
    (
        ControlID, ComponentID, UGPN, MfgPN,
        Old_ExDate, Old_Expire, New_ExDate, New_Expire,
        UpdateBy, Reason, Old_MSL, New_MSL
    )
    SELECT
        CONVERT(INT, t.ControlID), t.ComponentID, t.UGPN, t.MfgPN,
        t.Old_ExDate, t.Old_Expire, t.New_ExDate, t.New_Expire,
        @UpdateBy, @Reason, t.Old_MSL, t.Old_MSL
    FROM #Target t
    WHERE ISNULL(t.Old_ExDate, CONVERT(DATE, '19000101', 112)) <> t.New_ExDate
       OR ISNULL(t.Old_Expire, CONVERT(DATE, '19000101', 112)) <> t.New_Expire;

    SET @RowsAudited = @@ROWCOUNT;

    IF @RowsAudited <> @ExpectedRows
        THROW 51109, N'ABORT: audit row count is not 382. Entire transaction will roll back.', 1;

    UPDATE c
       SET c.Ex_DateCode = t.New_ExDate,
           c.DateExpire = t.New_Expire,
           c.UpdateBy = @UpdateBy,
           c.UpdateDate = SYSDATETIME()
    FROM dbo.ComponentIDController_WH c
    INNER JOIN #Target t
        ON t.ControlID = c.ControlID
    WHERE c.DateCode = t.DateCode
      AND c.UGPN = t.UGPN
      AND c.MfgPN = t.MfgPN
      AND ISNULL(c.OriginQty, 0) > 0
      AND ISNULL(c.Ex_DateCode, CONVERT(DATE, '19000101', 112)) = t.Old_ExDate
      AND ISNULL(c.DateExpire, CONVERT(DATE, '19000101', 112)) = t.Old_Expire;

    SET @RowsUpdated = @@ROWCOUNT;

    IF @RowsUpdated <> @RowsAudited
        THROW 51110, N'ABORT: audit and UPDATE row counts differ. Entire transaction will roll back.', 1;

    IF EXISTS
    (
        SELECT 1
        FROM dbo.ComponentIDController_WH c
        INNER JOIN #Target t ON t.ControlID = c.ControlID
        WHERE ISNULL(c.Ex_DateCode, CONVERT(DATE, '19000101', 112)) <> t.New_ExDate
           OR ISNULL(c.DateExpire, CONVERT(DATE, '19000101', 112)) <> t.New_Expire
    )
        THROW 51111, N'ABORT: post-update validation failed. Entire transaction will roll back.', 1;

    COMMIT TRANSACTION;

    EXEC sys.sp_set_session_context @key = N'ComponentID.Actor', @value = NULL;
    EXEC sys.sp_set_session_context @key = N'ComponentID.Module', @value = NULL;
    EXEC sys.sp_set_session_context @key = N'ComponentID.Reason', @value = NULL;
    EXEC sys.sp_set_session_context @key = N'ComponentID.CorrelationId', @value = NULL;

    SELECT
        N'SUCCESS' AS Result,
        @RowsUpdated AS RowsUpdated,
        @RowsAudited AS RowsAudited,
        @ExpectedRows AS ExpectedRows,
        @UpdateBy AS UpdateBy,
        @Reason AS Reason;

    SELECT
        DateCode,
        New_ExDate AS Ex_DateCode,
        WI_MSL AS CurrentWIMSL,
        WI_ShelfLife AS CurrentWIShelfLife,
        DaysToExpire,
        COUNT(*) AS Records,
        SUM(CONVERT(BIGINT, Old_OriginQty)) AS OriginQty,
        MIN(New_Expire) AS MinDateExpire,
        MAX(New_Expire) AS MaxDateExpire
    FROM #Target
    GROUP BY DateCode, New_ExDate, WI_MSL, WI_ShelfLife, DaysToExpire
    ORDER BY DateCode, DaysToExpire;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    EXEC sys.sp_set_session_context @key = N'ComponentID.Actor', @value = NULL;
    EXEC sys.sp_set_session_context @key = N'ComponentID.Module', @value = NULL;
    EXEC sys.sp_set_session_context @key = N'ComponentID.Reason', @value = NULL;
    EXEC sys.sp_set_session_context @key = N'ComponentID.CorrelationId', @value = NULL;
    THROW;
END CATCH;
GO
