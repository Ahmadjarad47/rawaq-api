// Latency at a realistic steady load (200 reads/s + 5 writes/s), not saturation. Same env vars as load.js.
import { setup, adminReads, publicReads, writes } from './load.js';
export { setup, adminReads, publicReads, writes };
export const options = {
  scenarios: {
    admin_reads: { executor: 'constant-arrival-rate', rate: 200, timeUnit: '1s', duration: '40s', preAllocatedVUs: 50, exec: 'adminReads' },
    public_reads: { executor: 'constant-arrival-rate', rate: 4, timeUnit: '1s', duration: '40s', preAllocatedVUs: 5, exec: 'publicReads' },
    writes: { executor: 'constant-arrival-rate', rate: 5, timeUnit: '1s', duration: '40s', preAllocatedVUs: 10, exec: 'writes' },
  },
  thresholds: { 'http_req_duration{kind:read}': ['p(95)<50'], 'http_req_duration{kind:write}': ['p(95)<150'], checks: ['rate>0.99'] },
};
