/* Step 1C: separate failure ledger. Application calls after failed operation,
   outside the failed transaction. No production business rows changed. */
USE [UnigenTrax];
GO
IF OBJECT_ID(N'dbo.ComponentID_AuditFailure',N'U') IS NULL
BEGIN
 CREATE TABLE dbo.ComponentID_AuditFailure(
  FailureID BIGINT IDENTITY PRIMARY KEY,
  EventTimeUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
  Actor NVARCHAR(128) NOT NULL, ModuleName NVARCHAR(128) NOT NULL,
  ActionName NVARCHAR(128) NOT NULL, Reason NVARCHAR(400) NULL,
  ErrorNumber INT NULL, SqlLogin SYSNAME NOT NULL DEFAULT ORIGINAL_LOGIN(),
  HostName SYSNAME NULL DEFAULT HOST_NAME()
 );
END;
GO
DENY UPDATE, DELETE ON dbo.ComponentID_AuditFailure TO public;
GO
CREATE OR ALTER PROCEDURE dbo.p_ComponentID_AuditFailure_Write
 @ActionName NVARCHAR(128), @Reason NVARCHAR(400)=NULL, @ErrorNumber INT=NULL
AS
BEGIN
 SET NOCOUNT ON;
 INSERT dbo.ComponentID_AuditFailure(Actor,ModuleName,ActionName,Reason,ErrorNumber)
 VALUES(COALESCE(NULLIF(CONVERT(NVARCHAR(128),SESSION_CONTEXT(N'ComponentID.Actor')),N''),ORIGINAL_LOGIN()),
 COALESCE(NULLIF(CONVERT(NVARCHAR(128),SESSION_CONTEXT(N'ComponentID.Module')),N''),N'Unknown'),
 @ActionName,@Reason,@ErrorNumber);
END;
GO
