// Per-endpoint latency table from a k6 CSV output:
//   k6 run --out csv=k6.csv ... tests/perf/users.js && node tests/perf/breakdown.mjs k6.csv
import fs from 'node:fs';
import readline from 'node:readline';

const file = process.argv[2];
if (!file) { console.error('usage: node breakdown.mjs <k6.csv>'); process.exit(1); }
const rl = readline.createInterface({ input: fs.createReadStream(file) });
let head;
const by = new Map();
for await (const line of rl) {
  const cols = line.split(',');
  if (!head) { head = Object.fromEntries(cols.map((c, i) => [c, i])); continue; }
  if (cols[head.metric_name] !== 'http_req_duration') continue;
  const key = `${cols[head.method]} ${cols[head.name]}`;
  const v = Number(cols[head.metric_value]);
  (by.get(key) ?? by.set(key, []).get(key)).push(v);
}
const q = (a, p) => a[Math.min(a.length - 1, Math.floor(p * a.length))];
const rows = [...by].map(([k, a]) => { a.sort((x, y) => x - y); return { k, n: a.length, p50: q(a, 0.5), p95: q(a, 0.95), p99: q(a, 0.99), max: a[a.length - 1] }; })
  .sort((x, y) => y.p95 - x.p95);
console.log('endpoint'.padEnd(46), 'n'.padStart(6), 'p50'.padStart(8), 'p95'.padStart(8), 'p99'.padStart(8), 'max'.padStart(8));
for (const r of rows) console.log(r.k.slice(0, 46).padEnd(46), String(r.n).padStart(6), ...[r.p50, r.p95, r.p99, r.max].map((v) => v.toFixed(1).padStart(8)));
