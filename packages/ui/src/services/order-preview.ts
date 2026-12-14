// Local demo only. A future server must identify the buyer, verify stock,
// calculate prices and authorize each transition before accepting an order.
export type Order = {
  id: string;
  seller: string;
  lines: string[];
  total: number;
  step: number;
};
export type DraftOrder = Omit<Order, "id" | "step">;
export interface PreviewOrderStore {
  list(): Order[];
  create(draft: DraftOrder): void;
  requestReturn(id: string): void;
}

const key = "souqsmart.demo.orders.v1";
const isText = (value: unknown): value is string =>
  typeof value === "string" && value.trim().length > 0 && value.length <= 512;

export function validOrders(value: unknown): value is Order[] {
  if (!Array.isArray(value) || value.length > 1000) return false;
  const ids = new Set<string>();
  for (const order of value) {
    if (
      !order ||
      typeof order !== "object" ||
      !isText(order.id) ||
      ids.has(order.id) ||
      !isText(order.seller) ||
      !Array.isArray(order.lines) ||
      !order.lines.length ||
      order.lines.length > 100 ||
      !order.lines.every(isText) ||
      !Number.isFinite(order.total) ||
      order.total < 0 ||
      !Number.isInteger(order.step) ||
      order.step < 0 ||
      order.step > 5
    )
      return false;
    ids.add(order.id);
  }
  return true;
}
function readOrders(): Order[] {
  const raw = localStorage.getItem(key) ?? "[]";
  if (raw.length > 2000000) throw Error("Order history too large");
  const records: unknown = JSON.parse(raw);
  if (!validOrders(records)) throw Error("Invalid order history");
  return records;
}
function writeOrders(orders: Order[]) {
  if (!validOrders(orders)) throw Error("Invalid preview order");
  const raw = JSON.stringify(orders);
  if (raw.length > 2000000) throw Error("Order history too large");
  localStorage.setItem(key, raw);
  window.dispatchEvent(new Event("demo-orders"));
}
export const previewOrders: PreviewOrderStore = {
  list: readOrders,
  create({ seller, lines, total }) {
    const id = "SS-" + crypto.randomUUID().slice(0, 8).toUpperCase();
    writeOrders([{ id, seller, lines, total, step: 0 }, ...readOrders()]);
  },
  requestReturn(id) {
    const orders = readOrders();
    const order = orders.find((row) => row.id === id);
    if (!order || order.step !== 2) return;
    order.step = 3;
    writeOrders(orders);
  },
};
