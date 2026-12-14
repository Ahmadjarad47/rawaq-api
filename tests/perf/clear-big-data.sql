-- Takes out every row tests/perf/seed-big-data.sql added (DEVELOPMENT database only).
--   docker exec -i rawaq-postgres psql -U rawaq -d rawaq -v ON_ERROR_STOP=1 < tests/perf/clear-big-data.sql
begin;
delete from operations.jobs where notes = 'bigdata';
delete from operations.inspections where notes = 'bigdata';
delete from sales.quotes where no like 'QB-%';
delete from aftersales.door_units where code like 'B-%';
delete from sales.orders where order_no like 'B-%';
delete from crm.customers where notes = 'bigdata';
delete from inventory.stock_moves where ref = 'bigdata';
delete from crm.activities where ref = 'bigdata';
delete from public.audit_log where trace_id = 'bigdata';
commit;
vacuum analyze;
