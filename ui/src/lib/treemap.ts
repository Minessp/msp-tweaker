export type Rect = { x: number; y: number; w: number; h: number };

// worst aspect ratio of a row of areas laid along a side (Bruls, Huizing, van Wijk 2000)
const worst = (sum: number, max: number, min: number, side: number) =>
  Math.max((side * side * max) / (sum * sum), (sum * sum) / (side * side * min));

/// Squarified treemap: values sorted largest first; returns one rectangle per value, in the same order.
export function squarify(values: number[], r: Rect): Rect[] {
  const out: Rect[] = values.map(() => ({ x: r.x, y: r.y, w: 0, h: 0 }));
  const total = values.reduce((a, b) => a + Math.max(0, b), 0);
  if (total <= 0 || r.w <= 0 || r.h <= 0) return out;
  const scale = (r.w * r.h) / total;
  let { x, y, w, h } = r;
  let i = 0;
  while (i < values.length && values[i] > 0) {
    const side = Math.min(w, h);
    const max = values[i] * scale;
    let sum = max, best = worst(sum, max, max, side), j = i + 1;
    for (; j < values.length && values[j] > 0; j++) {
      const a = values[j] * scale, ratio = worst(sum + a, max, a, side);
      if (ratio > best) break;
      sum += a; best = ratio;
    }
    const thick = sum / side; // the row runs along the shorter side
    let off = 0;
    for (let k = i; k < j; k++) {
      const len = (values[k] * scale) / thick;
      out[k] = w >= h ? { x, y: y + off, w: thick, h: len } : { x: x + off, y, w: len, h: thick };
      off += len;
    }
    if (w >= h) { x += thick; w -= thick; } else { y += thick; h -= thick; }
    i = j;
  }
  return out;
}
