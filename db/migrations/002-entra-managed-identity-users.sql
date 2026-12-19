-- Create Azure SQL users for workload managed identities.
-- Run as the Microsoft Entra admin after Bicep deploy, on database `feeder`.
--
-- Prerequisites:
-- 1. SQL server system-assigned identity is enabled (infra/modules/sql.bicep).
-- 2. That identity is a member of Microsoft Entra Directory Readers
--    (or has equivalent Microsoft Graph permission). This grant is not in Bicep.
-- 3. Replace the placeholders with the Function App / Container App names
--    (system-assigned identity display name equals the Azure resource name).
--
-- Default names from infra/params:
--   dev:  feederdev-func-ingestion, feederdev-func-commands, feederdev-mcp
--   prod: feeder-func-ingestion,    feeder-func-commands,    feeder-mcp

DECLARE @ingestion sysname = N'$(INGESTION_APP_NAME)'; -- e.g. feederdev-func-ingestion
DECLARE @commands sysname = N'$(COMMANDS_APP_NAME)';   -- e.g. feederdev-func-commands
DECLARE @mcp sysname = N'$(MCP_APP_NAME)';             -- e.g. feederdev-mcp

IF @ingestion LIKE N'$(%' OR @commands LIKE N'$(%' OR @mcp LIKE N'$(%'
BEGIN
  THROW 50001, 'Replace INGESTION_APP_NAME, COMMANDS_APP_NAME, and MCP_APP_NAME before running this script.', 1;
END;

IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = @ingestion)
BEGIN
  DECLARE @sqlIngestion nvarchar(max) = N'CREATE USER ' + QUOTENAME(@ingestion) + N' FROM EXTERNAL PROVIDER;';
  EXEC sys.sp_executesql @sqlIngestion;
END;

IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = @commands)
BEGIN
  DECLARE @sqlCommands nvarchar(max) = N'CREATE USER ' + QUOTENAME(@commands) + N' FROM EXTERNAL PROVIDER;';
  EXEC sys.sp_executesql @sqlCommands;
END;

IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = @mcp)
BEGIN
  DECLARE @sqlMcp nvarchar(max) = N'CREATE USER ' + QUOTENAME(@mcp) + N' FROM EXTERNAL PROVIDER;';
  EXEC sys.sp_executesql @sqlMcp;
END;

-- Ingestion writes interpreted telemetry; Commands may persist tare request state; MCP is read-only.
DECLARE @grant nvarchar(max);

SET @grant = N'ALTER ROLE db_datareader ADD MEMBER ' + QUOTENAME(@ingestion) + N';';
EXEC sys.sp_executesql @grant;
SET @grant = N'ALTER ROLE db_datawriter ADD MEMBER ' + QUOTENAME(@ingestion) + N';';
EXEC sys.sp_executesql @grant;

SET @grant = N'ALTER ROLE db_datareader ADD MEMBER ' + QUOTENAME(@commands) + N';';
EXEC sys.sp_executesql @grant;
SET @grant = N'ALTER ROLE db_datawriter ADD MEMBER ' + QUOTENAME(@commands) + N';';
EXEC sys.sp_executesql @grant;

SET @grant = N'ALTER ROLE db_datareader ADD MEMBER ' + QUOTENAME(@mcp) + N';';
EXEC sys.sp_executesql @grant;
