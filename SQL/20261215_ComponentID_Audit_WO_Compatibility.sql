/* Compatibility upgrade: no business data changes. Deploy before new client. */
USE [UnigenTrax];
GO
CREATE OR ALTER PROCEDURE dbo.p_DeleteComponentIDWO_TRINITY_V2
    @ComponentID NVARCHAR(50),
    @WO NVARCHAR(10),
    @WOComPID INT,
    @Users NVARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Actor NVARCHAR(50)=COALESCE(NULLIF(LTRIM(RTRIM(@Users)),N''),ORIGINAL_LOGIN());
    DECLARE @RowsToDelete INT=0;

    BEGIN TRY
        BEGIN TRANSACTION;

        INSERT INTO dbo.tblHistoryDelete_WO_ComponentID
        (
            WOComPID,WO,ComponentID,Qty,[Date],Optr,EnableBOMCheck,Users,DateIn
        )
        SELECT
            WOComPID,WO,ComponentID,Qty,[Date],Optr,EnableBOMCheck,@Actor,GETDATE()
        FROM dbo.WO_ComponentID WITH (UPDLOCK,HOLDLOCK)
        WHERE ComponentID=@ComponentID
          AND WO=@WO
          AND WOComPID=@WOComPID;

        SET @RowsToDelete=@@ROWCOUNT;
        IF @RowsToDelete=0
            THROW 51110,N'Không tìm thấy bản ghi WO_ComponentID để xóa; không ghi lịch sử.',1;

        DELETE dbo.WO_ComponentID
        WHERE ComponentID=@ComponentID
          AND WO=@WO
          AND WOComPID=@WOComPID;

        IF @@ROWCOUNT<>@RowsToDelete
            THROW 51111,N'Số dòng xóa WO_ComponentID không khớp lịch sử; đã rollback.',1;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;
END;
GO

CREATE OR ALTER PROCEDURE dbo.p_DeleteComponentIDWO_TRINITY
    @ComponentID NVARCHAR(50),
    @WO NVARCHAR(10),
    @WOComPID INT,
    @Users NVARCHAR(50)=NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    -- Older clients wrote specialized history separately. Preserve the three-argument contract.
    -- Intermediate clients with @Users already expect atomic history and delete.
    IF @Users IS NOT NULL
    BEGIN
        EXEC dbo.p_DeleteComponentIDWO_TRINITY_V2 @ComponentID,@WO,@WOComPID,@Users;
        RETURN;
    END;
    DELETE dbo.WO_ComponentID
    WHERE ComponentID=@ComponentID AND WO=@WO AND WOComPID=@WOComPID;
END;
GO
