# Sao lưu thủ công đúng database phát triển vào thư mục Backup của SQL Server.
$ErrorActionPreference = 'Stop'
$query = @'
SET NOCOUNT ON;
IF DB_NAME() <> N'SmartParking_Local' OR ISNULL(CONVERT(nvarchar(128), SERVERPROPERTY('InstanceName')),N'') <> N'SQLEXPRESS'
    THROW 50001, 'Unexpected database or instance', 1;
DECLARE @dir nvarchar(4000) = CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath'));
IF NULLIF(@dir,N'') IS NULL THROW 50002, 'SQL backup folder unavailable', 1;
DECLARE @file nvarchar(4000) = @dir + CASE WHEN RIGHT(@dir,1)=N'\' THEN N'' ELSE N'\' END
    + N'SmartParking_Local_' + CONVERT(nvarchar(8),GETDATE(),112) + N'_' + CONVERT(nvarchar(36), NEWID()) + N'.bak';
BACKUP DATABASE [SmartParking_Local] TO DISK=@file WITH COPY_ONLY, CHECKSUM, STOP_ON_ERROR;
RESTORE VERIFYONLY FROM DISK=@file WITH CHECKSUM, STOP_ON_ERROR;
SELECT @file AS VerifiedBackup;
'@
& sqlcmd -S '.\SQLEXPRESS' -E -C -b -d SmartParking_Local -W -Q $query
if ($LASTEXITCODE -ne 0) { throw 'Backup or verification failed.' }
