import { test } from 'node:test';
import assert from 'node:assert/strict';
import { squarify } from '../src/lib/treemap.ts';

test('squarify keeps area shares, stays inside and never overlaps', () => {
  const r = { x: 10, y: 20, w: 600, h: 400 };
  const v = [6, 6, 4, 3, 2, 2, 1, 0];
  const out = squarify(v, r);
  const total = v.reduce((a, b) => a + b, 0);
  let ok = out.length === v.length;
  let area = 0;
  out.forEach((q, i) => {
    area += q.w * q.h;
    if (v[i] > 0 && Math.abs((q.w * q.h) / (r.w * r.h) - v[i] / total) > 1e-9) ok = false; // area matches share
    if (q.x < r.x - 1e-9 || q.y < r.y - 1e-9 || q.x + q.w > r.x + r.w + 1e-9 || q.y + q.h > r.y + r.h + 1e-9) ok = false; // inside
});
  for (let a = 0; a < out.length; a++) for (let b = a + 1; b < out.length; b++) {
    const p = out[a], q = out[b];
    const ox = Math.min(p.x + p.w, q.x + q.w) - Math.max(p.x, q.x), oy = Math.min(p.y + p.h, q.y + q.h) - Math.max(p.y, q.y);
    if (ox > 1e-9 && oy > 1e-9) ok = false; // no overlap
  }
  if (Math.abs(area - r.w * r.h) > 1e-6) ok = false;
  assert.ok(ok);
  assert.ok(Math.max(...out.filter((q) => q.w > 0).map((q) => Math.max(q.w / q.h, q.h / q.w))) < 3);
  assert.deepEqual(squarify([], r), []);
  assert.equal(squarify([0, 0], r).every((q) => q.w === 0), true);
});
