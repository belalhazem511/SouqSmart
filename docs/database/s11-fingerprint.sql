-- Read-only schema fingerprint for the seven S11 tables.
-- Part 1: summary row (parts count + md5). Ordering uses collate "C" so the result does not
-- depend on the database default collation (local Windows PostgreSQL vs Supabase).
with t(name) as (values ('return_requests'),('return_items'),('warranties'),('reviews'),('support_tickets'),('conversations'),('messages')),
parts as (
 select c.table_name||'.col.'||c.column_name||':'||c.data_type||':'||c.is_nullable||':'||coalesce(c.column_default,'') as x
 from information_schema.columns c join t on t.name=c.table_name where c.table_schema='public'
 union all
 select i.tablename||'.idx.'||i.indexdef from pg_indexes i join t on t.name=i.tablename where i.schemaname='public'
 union all
 select cl.relname||'.con.'||co.conname||':'||pg_get_constraintdef(co.oid)
 from pg_constraint co join pg_class cl on cl.oid=co.conrelid join pg_namespace n on n.oid=cl.relnamespace and n.nspname='public' join t on t.name=cl.relname
 union all
 select cl.relname||'.rls:'||cl.relrowsecurity from pg_class cl join pg_namespace n on n.oid=cl.relnamespace and n.nspname='public' join t on t.name=cl.relname
)
select count(*) as parts, md5(string_agg(x, '|' order by x collate "C")) as fingerprint from parts;

-- Part 2: the same parts one per row, ordered by collate "C", for diffing when the md5 differs.
with t(name) as (values ('return_requests'),('return_items'),('warranties'),('reviews'),('support_tickets'),('conversations'),('messages')),
parts as (
 select c.table_name||'.col.'||c.column_name||':'||c.data_type||':'||c.is_nullable||':'||coalesce(c.column_default,'') as x
 from information_schema.columns c join t on t.name=c.table_name where c.table_schema='public'
 union all
 select i.tablename||'.idx.'||i.indexdef from pg_indexes i join t on t.name=i.tablename where i.schemaname='public'
 union all
 select cl.relname||'.con.'||co.conname||':'||pg_get_constraintdef(co.oid)
 from pg_constraint co join pg_class cl on cl.oid=co.conrelid join pg_namespace n on n.oid=cl.relnamespace and n.nspname='public' join t on t.name=cl.relname
 union all
 select cl.relname||'.rls:'||cl.relrowsecurity from pg_class cl join pg_namespace n on n.oid=cl.relnamespace and n.nspname='public' join t on t.name=cl.relname
)
select row_number() over (order by x collate "C") as n, x as part from parts order by x collate "C";
