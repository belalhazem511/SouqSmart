"use client";

import { useEffect, useState, useRef } from "react";

import { previewOrders, validOrders, type Order } from "./services/order-preview";
export const placeDemoOrder = previewOrders.create;
const english = {
  title: "Local demo orders",
  steps: ["Placed", "Shipped", "Delivered", "Return requested", "Return received", "Refunded"],
  actions: ["Dispatch", "Confirm delivery", "Request return", "Receive return", "Simulate refund"],
  hints: [
    "Awaiting dispatch",
    "Awaiting delivery",
    "Waiting for buyer",
    "Awaiting receipt",
    "Awaiting admin refund",
    "Demo complete",
  ],
  error: "Open the local storefront and allow browser storage to sync demo orders.",
  note: "Sample workflow only. No payment or refund is processed.",
};
const arabic = {
  title: "طلبات التجربة المحلية",
  steps: ["تم الطلب", "تم الشحن", "تم التوصيل", "طلب إرجاع", "تم استلام المرتجع", "تم رد المبلغ"],
  actions: ["شحن الطلب", "تأكيد التوصيل", "طلب إرجاع", "استلام المرتجع", "محاكاة رد المبلغ"],
  hints: [
    "بانتظار الشحن",
    "بانتظار التوصيل",
    "بانتظار المشتري",
    "بانتظار الاستلام",
    "بانتظار رد المبلغ من الإدارة",
    "اكتملت التجربة",
  ],
  error: "افتح المتجر محليًا واسمح بالتخزين في المتصفح لمزامنة الطلبات.",
  note: "للتجربة فقط. لا يتم دفع أو رد أي أموال.",
};

type Props = { locale: string; role: "buyer" | "seller" | "admin"; section: string };
export function DemoOrders({ role, locale, section }: Props) {
  if (!["orders", "shipments", "returns", "refunds"].includes(section)) return null;
  return <LocalOrders locale={locale} role={role} section={section} />;
}
function LocalOrders({ role, locale, section }: Props) {
  const copy = locale === "ar" ? arabic : english;
  const [orders, setOrders] = useState<Order[]>([]);
  const [origin, setOrigin] = useState("");
  const [failed, setFailed] = useState(false);
  const bridge = useRef<HTMLIFrameElement>(null);
  useEffect(() => {
    if (role === "buyer") {
      function refresh() {
        try {
          setOrders(previewOrders.list());
          setFailed(false);
        } catch {
          setFailed(true);
        }
      }
      refresh();
      window.addEventListener("storage", refresh);
      window.addEventListener("demo-orders", refresh);
      return () => {
        window.removeEventListener("storage", refresh);
        window.removeEventListener("demo-orders", refresh);
      };
    }
    if (!["localhost", "127.0.0.1"].includes(location.hostname)) return;
    const store = "http://" + location.hostname + ":3000";
    const timeout = setTimeout(() => setFailed(true), 6000);
    function receive(event: MessageEvent) {
      if (event.origin !== store || event.source !== bridge.current?.contentWindow) return;
      clearTimeout(timeout);
      const incoming: unknown = event.data?.orders;
      if (!validOrders(incoming)) {
        setFailed(true);
        setOrders([]);
        return;
      }
      setFailed(false);
      setOrders(incoming);
    }
    window.addEventListener("message", receive);
    setOrigin(store);
    return () => {
      clearTimeout(timeout);
      window.removeEventListener("message", receive);
    };
  }, [role]);
  function advance({ id, step }: Order) {
    if (role !== "buyer") {
      bridge.current?.contentWindow?.postMessage({ id, step }, origin);
      return;
    }
    try {
      previewOrders.requestReturn(id);
    } catch {
      setFailed(true);
    }
  }
  const visible = orders.filter((o) => {
    if (section === "returns") return o.step >= (role === "buyer" ? 2 : 3);
    if (section === "refunds") return o.step >= 4;
    if (section === "shipments") return o.step <= 2;
    return true;
  });
  return (
    <>
      {origin && (
        <iframe
          hidden
          title="Local demo sync"
          ref={bridge}
          src={origin + "/demo-orders.html"}
          onLoad={() => bridge.current?.contentWindow?.postMessage({ read: true }, origin)}
        />
      )}
      {failed && <p role="status">{copy.error}</p>}
      {visible.length > 0 && (
        <section className="ss-orders" aria-label={copy.title}>
          <h2>{copy.title}</h2>
          {visible.map((order) => {
            const canAct =
              role === "buyer"
                ? order.step === 2
                : [0, 1, 3].includes(order.step) || (role === "admin" && order.step === 4);
            return (
              <article key={order.id}>
                <div>
                  <b dir="ltr">{order.id}</b> · {order.seller}
                  <p dir="auto">{order.lines.join(" · ")}</p>
                  <strong>{order.total.toLocaleString(locale)} EGP</strong>
                </div>
                <ol>
                  {copy.steps.map((label, index) => (
                    <li
                      key={label}
                      data-done={index <= order.step}
                      aria-current={order.step === index ? "step" : undefined}
                    >
                      {label}
                    </li>
                  ))}
                </ol>
                {canAct ? (
                  <button onClick={() => advance(order)}>{copy.actions[order.step]}</button>
                ) : (
                  <strong>{copy.hints[order.step]}</strong>
                )}
              </article>
            );
          })}
          <small>{copy.note}</small>
        </section>
      )}
    </>
  );
}
