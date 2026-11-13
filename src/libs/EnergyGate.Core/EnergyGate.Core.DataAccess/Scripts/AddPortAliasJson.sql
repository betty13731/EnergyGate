SET @has_alias_options_column = (
    SELECT COUNT(*)
    FROM information_schema.columns
    WHERE table_schema = DATABASE()
      AND table_name = 'coms'
      AND column_name = 'AliasOptions'
);

SET @add_alias_options_column = IF(
    @has_alias_options_column = 0,
    'ALTER TABLE `coms` ADD COLUMN `AliasOptions` JSON NULL',
    'SELECT 1'
);

PREPARE add_alias_options_column_statement FROM @add_alias_options_column;
EXECUTE add_alias_options_column_statement;
DEALLOCATE PREPARE add_alias_options_column_statement;

SET @has_alias_column = (
    SELECT COUNT(*)
    FROM information_schema.columns
    WHERE table_schema = DATABASE()
      AND table_name = 'coms'
      AND column_name = 'Alias'
);

SET @alias_column_type = (
    SELECT data_type
    FROM information_schema.columns
    WHERE table_schema = DATABASE()
      AND table_name = 'coms'
      AND column_name = 'Alias'
);

SET @migrate_alias = IF(
    @has_alias_column = 0,
    'SELECT 1',
    IF(
        @alias_column_type = 'json',
        'UPDATE `coms` SET `AliasOptions` = `Alias` WHERE `AliasOptions` IS NULL',
        'UPDATE `coms` SET `AliasOptions` = JSON_OBJECT(''alias'', `Alias`, ''alias1'', IF(`TypeVirtualPort` = ''MOXA'', ''966'', `Alias`)) WHERE `AliasOptions` IS NULL'
    )
);

PREPARE migrate_alias_statement FROM @migrate_alias;
EXECUTE migrate_alias_statement;
DEALLOCATE PREPARE migrate_alias_statement;
