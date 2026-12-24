#!/bin/sh
set -eu
MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot --default-character-set=utf8mb4 -N -B --raw <<'SQL'
SET SESSION TRANSACTION ISOLATION LEVEL REPEATABLE READ;
START TRANSACTION WITH CONSISTENT SNAPSHOT, READ ONLY;
SELECT JSON_OBJECT('database','askpe','id',id,'name',name,'type',type,'parent',parent,'sign',sign,'type_id',type_id,'type_id_t',type_id_t,'doc_id',doc_id,'koe',koe,'tag',tag,'chart',chart,'kod_1c',kod_1c) FROM askpe.tree_schema ORDER BY id;
SELECT JSON_OBJECT('database','askpe1','id',id,'name',name,'type',type,'parent',parent,'sign',sign,'type_id',type_id,'type_id_t',type_id_t,'doc_id',doc_id,'koe',koe,'tag',tag,'chart',chart,'kod_1c',kod_1c) FROM askpe1.tree_schema ORDER BY id;
COMMIT;
SQL
