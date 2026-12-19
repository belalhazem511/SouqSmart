with t(name) as (values ('service_providers'),('installation_requests'),('installation_appointments'),('consultation_requests')),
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
select count(*) as parts, md5(string_agg(x, '|' order by x)) as fingerprint from parts;
