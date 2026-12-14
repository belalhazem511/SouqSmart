// Local demonstration only. This page has no public API and no server session.
(() => {
  const host = location.hostname;
  if (
    !["localhost", "127.0.0.1"].includes(host) ||
    location.port !== "3000" ||
    location.protocol !== "http:" ||
    parent === window
  )
    return;
  const admin = "http://" + host + ":3001";
  const seller = "http://" + host + ":3002";
  const orderKey = "souqsmart.demo.orders.v1";
  const menuKey = "souqsmart.departments.v1";
  let channel;
  let recipient;

  function send(message) {
    parent.postMessage(message, recipient);
  }
  function readOrders() {
    const raw = localStorage.getItem(orderKey) ?? "[]";
    if (raw.length > 2000000) throw Error("Invalid order history");
    const rows = JSON.parse(raw);
    if (!Array.isArray(rows) || rows.length > 1000) throw Error("Invalid history");
    // Transfer the presentation fields only, even if an old record has extra fields.
    return rows.map(({ id, seller, lines, total, step }) => ({ id, seller, lines, total, step }));
  }
  function sync() {
    if (!channel) return;
    try {
      if (channel === "menu") send({ menu: localStorage.getItem(menuKey) });
      else send({ orders: readOrders() });
    } catch {
      send({ unavailable: true, menuError: true });
    }
  }
  function updateMenu(data) {
    if (typeof data.menu !== "string") return;
    if (data.menu.length > 128000 || !Array.isArray(JSON.parse(data.menu)))
      throw Error("Invalid menu");
    if (localStorage.getItem(menuKey) !== data.previous) {
      send({ conflict: true });
      return;
    }
    localStorage.setItem(menuKey, data.menu);
  }
  function advanceOrder({ id, step }) {
    // The buyer requests a return in the storefront. Only admin completes a refund.
    if (
      typeof id !== "string" ||
      (![0, 1, 3].includes(step) && !(recipient === admin && step === 4))
    )
      return;
    const orders = readOrders();
    const order = orders.find((row) => row.id === id && row.step === step);
    if (!order) return;
    order.step++;
    localStorage.setItem(orderKey, JSON.stringify(orders));
  }
  addEventListener("storage", (event) => {
    if (event.key === null || event.key === (channel === "menu" ? menuKey : orderKey)) sync();
  });
  addEventListener("message", (event) => {
    if (event.source !== parent || ![admin, seller].includes(event.origin)) return;
    const data = event.data;
    if (!data || typeof data !== "object") return;
    const next = data.channel === "menu" ? "menu" : "orders";
    if (next === "menu" && event.origin !== admin) return;
    if (channel && (channel !== next || recipient !== event.origin)) return;
    channel = next;
    recipient = event.origin;
    try {
      if (channel === "menu") updateMenu(data);
      else advanceOrder(data);
      sync();
    } catch {
      send({ unavailable: true, menuError: true });
    }
  });
})();
