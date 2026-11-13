SET @has_api_column = (
    SELECT COUNT(*)
    FROM information_schema.columns
    WHERE table_schema = DATABASE()
      AND table_name = 'coms'
      AND column_name = 'Api'
);

SET @add_api_column = IF(
    @has_api_column = 0,
    'ALTER TABLE `coms` ADD COLUMN `Api` JSON NULL',
    'SELECT 1'
);

PREPARE add_api_column_statement FROM @add_api_column;
EXECUTE add_api_column_statement;
DEALLOCATE PREPARE add_api_column_statement;

SET @has_legacy_api_columns = (
    SELECT COUNT(*)
    FROM information_schema.columns
    WHERE table_schema = DATABASE()
      AND table_name = 'coms'
      AND column_name IN ('ApiUser', 'ApiPassword', 'ApiPort')
);

SET @migrate_api = IF(
    @has_legacy_api_columns = 3,
    'UPDATE `coms` SET `Api` = JSON_SET(COALESCE(`Api`, JSON_OBJECT()), ''$.User'', IF(JSON_CONTAINS_PATH(`Api`, ''one'', ''$.User''), JSON_EXTRACT(`Api`, ''$.User''), `ApiUser`), ''$.Password'', IF(JSON_CONTAINS_PATH(`Api`, ''one'', ''$.Password''), JSON_EXTRACT(`Api`, ''$.Password''), `ApiPassword`), ''$.Port'', IF(JSON_CONTAINS_PATH(`Api`, ''one'', ''$.Port''), JSON_EXTRACT(`Api`, ''$.Port''), `ApiPort`)) WHERE `Api` IS NULL OR JSON_CONTAINS_PATH(`Api`, ''all'', ''$.User'', ''$.Password'', ''$.Port'') = 0',
    'SELECT 1'
);

PREPARE migrate_api_statement FROM @migrate_api;
EXECUTE migrate_api_statement;
DEALLOCATE PREPARE migrate_api_statement;

SET @has_port_number_column = (
    SELECT COUNT(*)
    FROM information_schema.columns
    WHERE table_schema = DATABASE()
      AND table_name = 'coms'
      AND column_name = 'PortNumber'
);

SET @migrate_port_number = IF(
    @has_port_number_column > 0,
    'UPDATE `coms` SET `Api` = JSON_SET(COALESCE(`Api`, JSON_OBJECT()), ''$.PortNumber'', IF(JSON_CONTAINS_PATH(`Api`, ''one'', ''$.PortNumber''), JSON_EXTRACT(`Api`, ''$.PortNumber''), `PortNumber`)) WHERE `Api` IS NULL OR JSON_CONTAINS_PATH(`Api`, ''one'', ''$.PortNumber'') = 0',
    'SELECT 1'
);

PREPARE migrate_port_number_statement FROM @migrate_port_number;
EXECUTE migrate_port_number_statement;
DEALLOCATE PREPARE migrate_port_number_statement;

SET @drop_port_number_column = IF(
    @has_port_number_column > 0,
    'ALTER TABLE `coms` DROP COLUMN `PortNumber`',
    'SELECT 1'
);

PREPARE drop_port_number_column_statement FROM @drop_port_number_column;
EXECUTE drop_port_number_column_statement;
DEALLOCATE PREPARE drop_port_number_column_statement;

SET @has_api_user_column = (
    SELECT COUNT(*)
    FROM information_schema.columns
    WHERE table_schema = DATABASE()
      AND table_name = 'coms'
      AND column_name = 'ApiUser'
);

SET @drop_api_user_column = IF(
    @has_api_user_column > 0,
    'ALTER TABLE `coms` DROP COLUMN `ApiUser`',
    'SELECT 1'
);

PREPARE drop_api_user_column_statement FROM @drop_api_user_column;
EXECUTE drop_api_user_column_statement;
DEALLOCATE PREPARE drop_api_user_column_statement;

SET @has_api_password_column = (
    SELECT COUNT(*)
    FROM information_schema.columns
    WHERE table_schema = DATABASE()
      AND table_name = 'coms'
      AND column_name = 'ApiPassword'
);

SET @drop_api_password_column = IF(
    @has_api_password_column > 0,
    'ALTER TABLE `coms` DROP COLUMN `ApiPassword`',
    'SELECT 1'
);

PREPARE drop_api_password_column_statement FROM @drop_api_password_column;
EXECUTE drop_api_password_column_statement;
DEALLOCATE PREPARE drop_api_password_column_statement;

SET @has_api_port_column = (
    SELECT COUNT(*)
    FROM information_schema.columns
    WHERE table_schema = DATABASE()
      AND table_name = 'coms'
      AND column_name = 'ApiPort'
);

SET @drop_api_port_column = IF(
    @has_api_port_column > 0,
    'ALTER TABLE `coms` DROP COLUMN `ApiPort`',
    'SELECT 1'
);

PREPARE drop_api_port_column_statement FROM @drop_api_port_column;
EXECUTE drop_api_port_column_statement;
DEALLOCATE PREPARE drop_api_port_column_statement;
