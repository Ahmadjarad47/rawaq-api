// k6 load test for hot read paths + a write mix. Run against a dev stack:
//   k6 run -e BASE=http://localhost:5055 -e EMAIL=owner@rawaq.example -e PASSWORD=<dev seed password> tests/perf/load.js
// Public endpoints are rate limited per IP (public-read 300/min), so the public scenario stays under that limit.
import http from 'k6/http';
import { check } from 'k6';

const B = (__ENV.BASE || 'http://localhost:5055') + '/api/v1';

export const options = {
  scenarios: {
    admin_reads: { executor: 'constant-vus', vus: 30, duration: '40s', exec: 'adminReads' },
    public_reads: { executor: 'constant-arrival-rate', rate: 4, timeUnit: '1s', duration: '40s', preAllocatedVUs: 5, exec: 'publicReads' },
    writes: { executor: 'constant-arrival-rate', rate: 5, timeUnit: '1s', duration: '40s', preAllocatedVUs: 10, exec: 'writes' },
  },
  thresholds: {
    'http_req_duration{kind:read}': ['p(95)<50'],
    'http_req_duration{kind:write}': ['p(95)<150'],
    'checks': ['rate>0.99'],
  },
};

export function setup() {
  const r = http.post(`${B}/auth/login`, JSON.stringify({ email: __ENV.EMAIL, password: __ENV.PASSWORD }), { headers: { 'content-type': 'application/json' } });
  check(r, { 'login 200': (x) => x.status === 200 });
  const token = r.json('accessToken');
  const H = { Authorization: `Bearer ${token}` };
  const items = http.get(`${B}/stock?pageSize=50`, { headers: H }).json('items');
  return { token, stockIds: items.filter((i) => i.active).map((i) => i.id) };
}

const readPaths = ['/orders?pageSize=50&include=items,payments', '/orders/counts', '/customers?pageSize=50', '/insights/dashboard',
  '/insights/revenue/monthly', '/stock?pageSize=50', '/products?pageSize=50', '/activities?limit=20'];

export function adminReads(d) {
  const p = readPaths[Math.floor(Math.random() * readPaths.length)];
  const r = http.get(B + p, { headers: { Authorization: `Bearer ${d.token}` }, tags: { kind: 'read', name: p.split('?')[0] } });
  check(r, { 'read 200': (x) => x.status === 200 });
}

export function publicReads() {
  const p = ['/public/master-data', '/public/products', '/public/eta-snapshot'][Math.floor(Math.random() * 3)];
  const r = http.get(B + p, { tags: { kind: 'read', name: p } });
  check(r, { 'public 200': (x) => x.status === 200 });
}

// each write is a stock "in" move of 1 unit: a locked, transactional balance change + ledger row + outbox + cache invalidation
export function writes(d) {
  const itemId = d.stockIds[Math.floor(Math.random() * d.stockIds.length)];
  const today = new Date().toISOString().slice(0, 10);
  const r = http.post(`${B}/stock-moves`, JSON.stringify({ itemId, kind: 'in', qty: 1, date: today, ref: 'k6' }),
    { headers: { Authorization: `Bearer ${d.token}`, 'content-type': 'application/json' }, tags: { kind: 'write', name: '/stock-moves' } });
  check(r, { 'write 201': (x) => x.status === 201 });
}
