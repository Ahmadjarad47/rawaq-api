-- Big data set for load and paging tests on a DEVELOPMENT database (never production). Every row it adds is tagged so
-- tests/perf/clear-big-data.sql can take them out again:
--   customers.notes = 'bigdata', orders.order_no 'B-%', quotes.no 'QB-%', stock_moves.ref 'bigdata', activities.ref 'bigdata',
--   audit_log.trace_id 'bigdata', inspections.notes 'bigdata', jobs.notes 'bigdata'.
--   docker exec -i rawaq-postgres psql -U rawaq -d rawaq -v ON_ERROR_STOP=1 < tests/perf/seed-big-data.sql
-- Sizes (change below): 50k customers, 150k orders (~450k lines, ~110k payments), 60k quotes (~120k lines), 600k stock moves,
-- 250k activity lines, 400k audit rows, 30k inspections, 20k jobs, and one door unit (part 19) per door of the installed orders.
\timing on
set synchronous_commit = off;

begin;

create temp table _p as select id, row_number() over () as n from catalog.products;
create temp table _c as select code, row_number() over () as n from masterdata.lookups where kind = 'door-color';
create temp table _t as select code, row_number() over () as n from masterdata.lookups where kind = 'customer-type';
create temp table _u as select id, row_number() over () as n from identity.users where status = 'active';
create temp table _team as select id, row_number() over () as n from operations.teams;
create temp table _item as select id, row_number() over () as n from inventory.stock_items;

-- customers --------------------------------------------------------------------------------------------------------------
create temp table _cust as
select gen_random_uuid() as id, g as n from generate_series(1, 50000) g;
create index on _cust (n);

insert into crm.customers (id, name, type, phone, email, city, status, notes, created_at)
select c.id,
       (array['محمد','أحمد','فاطمة','نورة','خالد','سارة','عبدالله','مريم','يوسف','هيا'])[1 + c.n % 10] || ' ' ||
       (array['العنزي','المطيري','الرشيدي','العجمي','الهاجري','الشمري','الكندري','الصباح','الدوسري','الفضلي'])[1 + (c.n / 10) % 10] || ' ' || c.n,
       (select code from _t where n = 1 + c.n % (select count(*) from _t)),
       '+965 ' || lpad((50000000 + c.n)::text, 8, '0'),
       case when c.n % 3 = 0 then 'cust' || c.n || '@example.com' end,
       (array['حولي','الجهراء','الفروانية','مبارك الكبير','الأحمدي','العاصمة'])[1 + c.n % 6],
       case when c.n % 15 = 0 then 'inactive' else 'active' end,
       'bigdata',
       now() - (c.n % 900) * interval '1 day'
from _cust c;

-- orders + lines + payments ------------------------------------------------------------------------------------------------
create temp table _ord as
select gen_random_uuid() as id, g as n, (select id from _cust where n = 1 + (g * 7919) % 50000) as customer_id,
       (current_date - (g % 730))::date as order_date
from generate_series(1, 150000) g;
create index on _ord (id);

insert into sales.orders (id, order_no, customer_id, site, status, stage, order_date, due_date, notes, total, paid, door_count, stage_changed_at, completed_at, cancelled_at, created_at)
select o.id, 'B-' || lpad(o.n::text, 7, '0'), o.customer_id,
       (array['فيلا','شقة','مكتب','عمارة','فندق'])[1 + o.n % 5] || ' — قطعة ' || (o.n % 12 + 1),
       s.status, s.stage, o.order_date, o.order_date + 21, null, 0, 0, 0,
       o.order_date::timestamptz, case when s.status = 'completed' then o.order_date + 20 end,
       case when s.status = 'cancelled' then o.order_date + 2 end, o.order_date::timestamptz
from _ord o
cross join lateral (select case when o.n % 20 = 0 then 'cancelled' when o.order_date < current_date - 60 then 'completed'
                                when o.n % 4 = 0 then 'pending' else 'in-progress' end as status) st
cross join lateral (select st.status, case st.status when 'completed' then 5 when 'pending' then 0 when 'cancelled' then o.n % 5
                                                     else 1 + o.n % 4 end::smallint as stage) s;

insert into sales.order_items (id, order_id, line_no, product_id, color, width, height, qty, unit_price)
select gen_random_uuid(), o.id, l, (select id from _p where n = 1 + (o.n + l) % (select count(*) from _p)),
       (select code from _c where n = 1 + (o.n * l) % (select count(*) from _c)),
       (80 + (o.n + l) % 40)::smallint, (200 + (o.n * l) % 40)::smallint, 1 + (o.n + l) % 6, 45 + ((o.n * 13 + l) % 120)
from _ord o cross join lateral generate_series(1, 1 + o.n % 5) l;

update sales.orders o set total = t.total, door_count = t.doors
from (select order_id, sum(line_total) as total, sum(qty)::int as doors from sales.order_items i
      where exists (select 1 from _ord x where x.id = i.order_id) group by order_id) t
where o.id = t.order_id;

update sales.orders o set paid = case when o.status = 'completed' then o.total
                                      when o.status = 'cancelled' then 0
                                      else round(o.total * ((o.order_no::text ~ '[02468]$')::int * 0.5), 3) end
where o.order_no like 'B-%';

insert into sales.order_payments (id, order_id, amount, paid_on, method, receipt_no, created_at)
select gen_random_uuid(), o.id, o.paid, o.order_date + 1, (array['cash','knet','transfer','cheque'])[1 + abs(hashtext(o.id::text)) % 4],
       'RB-' || substring(o.order_no from 3), (o.order_date + 1)::timestamptz
from sales.orders o where o.order_no like 'B-%' and o.paid > 0;

-- quotes + lines -----------------------------------------------------------------------------------------------------------
create temp table _q as select gen_random_uuid() as id, g as n from generate_series(1, 60000) g;
create index on _q (id);

insert into sales.quotes (id, no, customer_name, phone, city, source, status, eta, total, door_count, status_changed_at, created_at)
select q.id, 'QB-' || lpad(q.n::text, 7, '0'), 'زائر ' || q.n, '+965 ' || lpad((60000000 + q.n)::text, 8, '0'),
       (array['حولي','الجهراء','الفروانية'])[1 + q.n % 3], case when q.n % 4 = 0 then 'contact' else 'configurator' end,
       (array['new','contacted','lost'])[1 + q.n % 3], null, 0, 0,
       now() - (q.n % 365) * interval '1 day', now() - (q.n % 365) * interval '1 day'
from _q q;

insert into sales.quote_lines (id, quote_id, line_no, product_id, product_name, product_name_en, door_type, family, color, width, height, qty, unit_price, accessories_per_door, line_total)
select gen_random_uuid(), q.id, l, p.id, p.name_ar, p.name_en, p.door_type, p.family, 'white', 90, 210, 1 + q.n % 3, 60, 0, 60 * (1 + q.n % 3)
from _q q
cross join lateral generate_series(1, 2) l
cross join lateral (select pr.id, pr.name as name_ar, pr.name_en, pr.type as door_type, pr.family from catalog.products pr
                    join _p on _p.id = pr.id where _p.n = 1 + (q.n + l) % (select count(*) from _p)) p
where q.n % 4 <> 0;

update sales.quotes q set total = t.total, door_count = t.doors
from (select quote_id, sum(line_total) as total, sum(qty)::int as doors from sales.quote_lines l
      where exists (select 1 from _q x where x.id = l.quote_id) group by quote_id) t
where q.id = t.quote_id;

-- stock moves (history only: balances of the items are not changed) -------------------------------------------------------
insert into inventory.stock_moves (id, item_id, kind, qty, delta, balance_after, on_date, at, ref, note, source)
select gen_random_uuid(), (select id from _item where n = 1 + g % (select count(*) from _item)), 'in', 1, 1, 100 + g % 50,
       (now() - (g % 700) * interval '1 hour')::date, now() - (g % 700) * interval '1 hour' - g * interval '1 millisecond',
       'bigdata', null, 'manual'
from generate_series(1, 600000) g;

-- activity feed and audit log ---------------------------------------------------------------------------------------------
insert into crm.activities (id, at, kind, text, ref, actor_id)
select gen_random_uuid(), now() - g * interval '7 seconds', (array['order','stage','payment','quote','customer','stock'])[1 + g % 6],
       'حركة تجريبية رقم ' || g, 'bigdata', (select id from _u where n = 1 + g % (select count(*) from _u))
from generate_series(1, 250000) g;

insert into public.audit_log (id, at, category, action, actor_id, actor_name, entity, details, trace_id)
select gen_random_uuid(), now() - g * interval '5 seconds', case when g % 10 = 0 then 'security' else 'data' end,
       (array['order.created','order.updated','customer.created','stock.moved','auth.login','quote.status'])[1 + g % 6],
       (select id from _u where n = 1 + g % (select count(*) from _u)), 'big data', 'Order', 'bulk test row ' || g, 'bigdata'
from generate_series(1, 400000) g;

-- inspections and jobs ----------------------------------------------------------------------------------------------------
insert into operations.inspections (id, order_id, inspection_date, inspector, outcome, defects_count, stage_before, stage_after, notes, created_at)
select gen_random_uuid(), o.id, o.order_date + 10, 'خالد الهاجري', (array['pass','pass','pass','rework','reject'])[1 + o.n % 5],
       (o.n % 3)::smallint, 3, 4, 'bigdata', (o.order_date + 10)::timestamptz
from _ord o where o.n % 5 = 0;

insert into operations.jobs (id, order_id, kind, team_id, job_date, time_window, status, address, notes, completed_at, created_at)
select gen_random_uuid(), o.id, 'delivery', (select id from _team where n = 1 + o.n % (select count(*) from _team)),
       o.order_date + 18, case when o.n % 2 = 0 then 'am' else 'pm' end,
       case when o.order_date + 18 < current_date then 'done' else 'planned' end, 'الكويت — قطعة ' || (o.n % 12 + 1), 'bigdata',
       case when o.order_date + 18 < current_date then (o.order_date + 18)::timestamptz end, o.order_date::timestamptz
from _ord o where o.n % 7 = 0;

commit;

-- door units (part 19) for the installed orders, one per door: the search of part 14 looks them up by code -------------------------
insert into aftersales.door_units (id, order_id, line_no, unit_no, code, public_token, product_id, product_name_ar, product_name_en, family, color, width, height,
                                   installed_on, warranty_months, warranty_ends_on, next_maintenance_on, created_at)
select gen_random_uuid(), i.order_id, i.line_no, u, o.order_no || '-' || i.line_no || '-' || u, replace(gen_random_uuid()::text, '-', ''), i.product_id,
       p.name, p.name_en, p.family, i.color, i.width, i.height, o.order_date + 20, 12, (o.order_date + 20 + interval '12 months')::date, null, o.order_date::timestamptz
from sales.order_items i join sales.orders o on o.id = i.order_id join catalog.products p on p.id = i.product_id
cross join lateral generate_series(1, i.qty) u
where o.order_no like 'B-%' and o.stage = 5;

analyze crm.customers; analyze sales.orders; analyze sales.order_items; analyze sales.order_payments; analyze sales.quotes;
analyze sales.quote_lines; analyze inventory.stock_moves; analyze crm.activities; analyze public.audit_log;
analyze operations.inspections; analyze operations.jobs; analyze aftersales.door_units;

select 'customers' t, count(*) from crm.customers union all select 'orders', count(*) from sales.orders
union all select 'order_items', count(*) from sales.order_items union all select 'quotes', count(*) from sales.quotes
union all select 'stock_moves', count(*) from inventory.stock_moves union all select 'activities', count(*) from crm.activities
union all select 'audit_log', count(*) from public.audit_log union all select 'inspections', count(*) from operations.inspections
union all select 'jobs', count(*) from operations.jobs union all select 'door_units', count(*) from aftersales.door_units;
