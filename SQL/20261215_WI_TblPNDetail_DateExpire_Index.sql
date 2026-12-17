/*
    WI SYSTEM - SUPPORTING INDEX FOR COMPONENTID DATEEXPIRE LOOKUPS
    Server: UGHNSQL1
    Database: WI
    Table: dbo.TblPNDetail

    Read-only inspection found 19,507 rows / 19,396 distinct UnigenPN+MfgPN pairs
    and no existing index on this table. The ComponentID procedures query the
    latest row by UnigenPN + MfgPN ordered by DateLog DESC.
*/
USE [WI];
GO

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE object_id=OBJECT_ID(N'dbo.TblPNDetail')
      AND name=N'IX_TblPNDetail_UnigenPN_MfgPN_DateLog'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_TblPNDetail_UnigenPN_MfgPN_DateLog
    ON dbo.TblPNDetail
    (
        UnigenPN ASC,
        MfgPN ASC,
        DateLog DESC
    )
    INCLUDE
    (
        msllevel,
        shelflife,
        ESDS,
        None_InSpection
    );
END;
GO

SELECT
    i.name,
    i.type_desc,
    i.is_disabled
FROM sys.indexes i
WHERE i.object_id=OBJECT_ID(N'dbo.TblPNDetail')
  AND i.name=N'IX_TblPNDetail_UnigenPN_MfgPN_DateLog';
GO
