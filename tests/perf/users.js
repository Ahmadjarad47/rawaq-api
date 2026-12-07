// Realistic multi-user load: anonymous site visitors + signed-in staff (each with their own account and role) at once,
// through the same origin the browser uses (nginx on :8080 proxying /api to the API).
//
//   docker compose -f docker-compose.yml -f docker-compose.full.yml -f docker-compose.loadtest.yml up -d --build
//   k6 run -e BASE=http://localhost:8080 -e PASSWORD=<Seed:DemoPassword> tests/perf/users.js
//
// docker-compose.loadtest.yml raises the per-IP rate limits: every virtual user here comes from one machine (one IP), while
// real visitors each have their own. Rate limiting itself is checked by ratelimit.js against the normal limits.
// Optional: -e PEAK_VISITORS=300 -e PEAK_STAFF=60 -e HOLD=2m
import http from 'k6/http';
import { check, group, sleep } from 'k6';
import { Counter, Trend } from 'k6/metrics';

const B = (__ENV.BASE || 'http://localhost:8080') + '/api/v1';
const PEAK_VISITORS = Number(__ENV.PEAK_VISITORS || 200);
const PEAK_STAFF = Number(__ENV.PEAK_STAFF || 40);
const HOLD = __ENV.HOLD || '90s';

const serverErrors = new Counter('server_errors');
const rateLimited = new Counter('rate_limited');
const pageTime = new Trend('page_load_ms', true);

const stages = (peak) => [
  { duration: '30s', target: Math.ceil(peak / 4) },
  { duration: '30s', target: peak },
  { duration: HOLD, target: peak },
  { duration: '20s', target: 0 },
];

export const options = {
  scenarios: {
    visitors: { executor: 'ramping-vus', startVUs: 0, stages: stages(PEAK_VISITORS), exec: 'visitor', gracefulRampDown: '10s' },
    staff: { executor: 'ramping-vus', startVUs: 0, stages: stages(PEAK_STAFF), exec: 'staff', gracefulRampDown: '10s' },
    // big lists: deep pages, search and filters the way the paged admin tables ask for them
    paging: { executor: 'constant-vus', vus: Number(__ENV.PAGING_VUS || 10), duration: '2m', startTime: '30s', exec: 'paging' },
  },
  thresholds: {
    http_req_failed: ['rate<0.01'],
    'http_req_duration{kind:paging}': ['p(95)<400'],
    'http_req_duration{kind:public}': ['p(95)<150'],
    'http_req_duration{kind:read}': ['p(95)<300'],
    'http_req_duration{kind:write}': ['p(95)<500'],
    server_errors: ['count==0'],
    checks: ['rate>0.99'],
  },
  summaryTrendStats: ['avg', 'med', 'p(90)', 'p(95)', 'p(99)', 'max'],
};

// active staff accounts of the development seed, by role (suspended/locked/invited ones are left out on purpose)
const ACCOUNTS = [
  { email: 'owner@rawaq.example', role: 'owner' },
  { email: 'fahad@rawaq.example', role: 'manager' },
  { email: 'noura@rawaq.example', role: 'sales' },
  { email: 'yousef@rawaq.example', role: 'sales' },
  { email: 'mariam@rawaq.example', role: 'accountant' },
  { email: 'khaled@rawaq.example', role: 'factory' },
  { email: 'salem@rawaq.example', role: 'factory' },
  { email: 'bader@rawaq.example', role: 'installer' },
  { email: 'dana@rawaq.example', role: 'viewer' },
];

// what each role opens in the admin (the pages' first requests), and the write it sometimes makes
const SCREENS = {
  owner: ['/insights/dashboard', '/insights/revenue/monthly', '/insights/profit', '/orders?pageSize=50&include=items,payments', '/orders/counts', '/customers?pageSize=50', '/stock/summary', '/activities?limit=20', '/users'],
  manager: ['/insights/dashboard', '/orders?pageSize=50', '/orders/counts', '/production/queue', '/production/load', '/jobs', '/quality/queue', '/insights/delivery'],
  sales: ['/quotes?pageSize=50', '/quotes/counts', '/customers?pageSize=50', '/customers/options', '/orders?pageSize=50', '/activities?limit=20', '/products?pageSize=50'],
  accountant: ['/vouchers', '/insights/receivables-aging', '/insights/profit', '/orders?pageSize=50&include=items,payments', '/insights/revenue/monthly'],
  factory: ['/production/queue', '/production/load', '/stock?pageSize=50', '/stock/low', '/stock-moves', '/boms', '/purchase-orders', '/quality/queue'],
  installer: ['/jobs', '/jobs/ready-to-schedule', '/site-projects', '/teams'],
  viewer: ['/purchase-orders', '/purchase-orders/summary', '/stock?pageSize=50', '/stock/suppliers'],
};

const json = { 'content-type': 'application/json' };

function note(r) {
  if (r.status >= 500 || r.status === 0) serverErrors.add(1, { url: r.request.url.split('?')[0].replace(B, '') });
  if (r.status === 429) rateLimited.add(1);
  return r;
}

export function setup() {
  const sessions = {};
  for (const a of ACCOUNTS) {
    const r = http.post(`${B}/auth/login`, JSON.stringify({ email: a.email, password: __ENV.PASSWORD }), { headers: json });
    if (r.status !== 200) throw new Error(`login ${a.email}: ${r.status} ${r.body}`);
    sessions[a.email] = r.json('accessToken');
  }
  const H = { Authorization: `Bearer ${sessions['owner@rawaq.example']}` };
  const stock = http.get(`${B}/stock?pageSize=50`, { headers: H }).json('items') || [];
  const products = http.get(`${B}/public/products`).json();
  const productList = Array.isArray(products) ? products : products.items || [];
  return {
    sessions,
    stockIds: stock.filter((i) => i.active).map((i) => i.id),
    slugs: productList.map((p) => p.slug || p.id).filter(Boolean),
  };
}

const pick = (a) => a[Math.floor(Math.random() * a.length)];
const uuid = () => 'xxxxxxxx-xxxx-4xxx-8xxx-xxxxxxxxxxxx'.replace(/x/g, () => ((Math.random() * 16) | 0).toString(16));

// A visitor: lands on the site, browses products, may open the configurator, leaves analytics beacons on the way.
export function visitor(d) {
  const sessionId = uuid();
  const device = Math.random() < 0.7 ? 'mobile' : 'desktop';
  const source = pick(['instagram', 'google', 'direct', 'whatsapp']);
  const beacon = (page, step) => note(http.post(`${B}/public/analytics/hits`, JSON.stringify({ sessionId, page, source, device, step }),
    { headers: { 'content-type': 'text/plain;charset=UTF-8' }, tags: { kind: 'public', name: '/public/analytics/hits' } }));
  const beaconOk = (r) => check(r, { 'beacon 204': (x) => x.status === 204 });

  group('landing', () => {
    const t0 = Date.now();
    const res = http.batch([
      ['GET', `${B}/public/master-data`, null, { tags: { kind: 'public', name: '/public/master-data' } }],
      ['GET', `${B}/public/products`, null, { tags: { kind: 'public', name: '/public/products' } }],
      ['GET', `${B}/public/eta-snapshot`, null, { tags: { kind: 'public', name: '/public/eta-snapshot' } }],
    ]);
    res.forEach(note);
    pageTime.add(Date.now() - t0, { page: 'landing' });
    check(res, { 'landing 200': (rs) => rs.every((x) => x.status === 200) });
    beaconOk(beacon('home', 'visit'));
  });
  sleep(1 + Math.random() * 3);

  if (d.slugs.length && Math.random() < 0.7) {
    group('product', () => {
      const slug = pick(d.slugs);
      const r = note(http.get(`${B}/public/products/${slug}`, { tags: { kind: 'public', name: '/public/products/{slug}' } }));
      check(r, { 'product 200': (x) => x.status === 200 });
      beaconOk(beacon('doors', 'catalog'));
    });
    sleep(2 + Math.random() * 4);
  }

  if (Math.random() < 0.3) {
    beaconOk(beacon('configurator', 'configurator'));
    sleep(3 + Math.random() * 5);
  }
}

// A staff member: opens the screens of their role one after another, with think time; sometimes writes.
export function staff(d) {
  const acct = ACCOUNTS[(__VU - 1) % ACCOUNTS.length];
  const H = { Authorization: `Bearer ${d.sessions[acct.email]}` };
  const screens = SCREENS[acct.role];

  group(`screen:${acct.role}`, () => {
    const p = pick(screens);
    const t0 = Date.now();
    const r = note(http.get(B + p, { headers: H, tags: { kind: 'read', name: p.split('?')[0], role: acct.role } }));
    pageTime.add(Date.now() - t0, { page: 'admin' });
    check(r, { 'screen 200': (x) => x.status === 200 });
  });

  const roll = Math.random();
  if (acct.role === 'factory' && d.stockIds.length && roll < 0.15) {
    const r = note(http.post(`${B}/stock-moves`, JSON.stringify({ itemId: pick(d.stockIds), kind: 'in', qty: 1, date: new Date().toISOString().slice(0, 10), ref: 'k6-users' }),
      { headers: { ...H, ...json }, tags: { kind: 'write', name: '/stock-moves' } }));
    check(r, { 'stock move 201': (x) => x.status === 201 });
  } else if (acct.role === 'sales' && roll < 0.05) {
    const r = note(http.post(`${B}/customers`, JSON.stringify({ name: `عميل تجربة ${uuid().slice(0, 6)}`, type: 'individual', phone: `+965 9${String(Math.floor(Math.random() * 1e7)).padStart(7, '0')}`, city: 'حولي' }),
      { headers: { ...H, ...json }, tags: { kind: 'write', name: '/customers' } }));
    check(r, { 'customer 201': (x) => x.status === 201 });
  }
  sleep(1 + Math.random() * 3);
}

// Paged admin tables over big data: a random (deep) page, a search, a filter and a sort, as the server-paged lists send them.
const PAGED = [
  (pg) => `/orders?status=all&sort=newest&page=${pg}&pageSize=25`,
  (pg) => `/orders?status=in-progress&sort=due&page=${pg}&pageSize=25`,
  () => `/orders?q=B-00${Math.floor(Math.random() * 90 + 10)}&page=1&pageSize=25`,
  (pg) => `/customers?status=all&sort=name&page=${pg}&pageSize=25`,
  () => `/customers?q=${encodeURIComponent(pick(['محمد', 'العنزي', 'نورة', '5000']))}&page=1&pageSize=25`,
  (pg) => `/quotes?status=all&sort=newest&page=${pg}&pageSize=25`,
  () => `/quotes?q=QB-000${Math.floor(Math.random() * 900 + 100)}&page=1&pageSize=25`,
  () => '/stock-moves?limit=50',
  (pg) => `/inspections?page=${pg}&pageSize=25`,
  () => '/audit?limit=50',
  () => '/activities?limit=30',
  () => '/orders/counts',
  () => '/quotes/counts',
  () => '/insights/dashboard',
  () => '/insights/receivables-aging',
];

export function paging(d) {
  const H = { Authorization: `Bearer ${d.sessions['owner@rawaq.example']}` };
  const pg = 1 + Math.floor(Math.pow(Math.random(), 3) * 2000); // mostly early pages, sometimes very deep
  const path = pick(PAGED)(pg);
  const r = note(http.get(B + path, { headers: H, tags: { kind: 'paging', name: path.split('?')[0] } }));
  check(r, { 'paging 200': (x) => x.status === 200 });
  sleep(0.5 + Math.random());
}
