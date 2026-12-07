import { options as o, setup, writes } from './load.js';
export { setup, writes };
export const options = { scenarios: { writes: { executor: 'constant-arrival-rate', rate: 5, timeUnit: '1s', duration: '20s', preAllocatedVUs: 10, exec: 'writes' } } };
