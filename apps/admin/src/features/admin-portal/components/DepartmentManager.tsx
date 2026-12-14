"use client";
import { useEffect, useRef, useState, type FormEvent } from "react";
import {
  categoryOptions,
  defaultDepartments,
  readDepartments,
  type CategoryId,
  type StoreDepartment,
} from "@souq-smart/ui";
import s from "./department-manager.module.css";

const categories = Object.keys(categoryOptions) as CategoryId[];
export function DepartmentManager({ ar, close }: { ar: boolean; close: () => void }) {
  const lang = ar ? "ar" : "en";
  const modal = useRef<HTMLDialogElement>(null);
  const frame = useRef<HTMLIFrameElement>(null);
  const [raw, setRaw] = useState<string | null | undefined>(undefined);
  const [problem, setProblem] = useState(false);
  const [notice, setNotice] = useState("");
  const [removeId, setRemoveId] = useState("");
  const [pending, setPending] = useState(false);
  const origin = "http://" + window.location.hostname + ":3000";
  const menu = readDepartments(raw ?? null);
  const missing = defaultDepartments.filter(
    (d) =>
      !menu.some(
        (row) => row.id === d.id || row.en.toLowerCase() === d.en.toLowerCase() || row.ar === d.ar,
      ),
  );
  const label = ar ? "أقسام المتجر" : "Store departments";

  useEffect(() => {
    modal.current?.showModal();
    const timeout = setTimeout(() => setProblem(true), 7000);
    function receive(event: MessageEvent) {
      if (event.origin !== origin || event.source !== frame.current?.contentWindow) return;
      if (event.data?.conflict)
        setNotice(
          ar
            ? "تغيرت القائمة في نافذة أخرى. راجعها وحاول مجددًا."
            : "Another tab changed the menu. Review it and retry.",
        );
      if (event.data?.menuError) {
        setProblem(true);
        setPending(false);
      }
      if (event.data?.menu === null || typeof event.data?.menu === "string") {
        clearTimeout(timeout);
        setProblem(false);
        setRaw(event.data.menu);
        setPending(false);
      }
    }
    window.addEventListener("message", receive);
    return () => {
      clearTimeout(timeout);
      window.removeEventListener("message", receive);
    };
  }, [origin, ar]);
  function save(next: StoreDepartment[]) {
    setNotice("");
    setPending(true);
    setRemoveId("");
    frame.current?.contentWindow?.postMessage(
      { channel: "menu", menu: JSON.stringify(next), previous: raw },
      origin,
    );
  }
  function add(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const data = new FormData(event.currentTarget);
    const en = String(data.get("en")).trim(),
      arabic = String(data.get("ar")).trim();
    const selected = categories.filter((key) => data.has(key));
    if (!en || !arabic || !selected.length) {
      setNotice(
        ar
          ? "أدخل الاسمين واختر فئة واحدة على الأقل."
          : "Enter both names and choose at least one category.",
      );
      return;
    }
    if (menu.some((row) => row.en.toLowerCase() === en.toLowerCase() || row.ar === arabic)) {
      setNotice(ar ? "اسم القسم موجود بالفعل." : "This department name is already in use.");
      return;
    }
    save([...menu, { id: crypto.randomUUID(), en, ar: arabic, categories: selected }]);
    event.currentTarget.reset();
  }
  return (
    <dialog
      ref={modal}
      className={s.modal}
      aria-label={label}
      onCancel={close}
      dir={ar ? "rtl" : "ltr"}
    >
      <iframe
        hidden
        ref={frame}
        src={origin + "/demo-orders.html"}
        title="Store menu sync"
        onLoad={() => frame.current?.contentWindow?.postMessage({ channel: "menu" }, origin)}
      />
      <header>
        <h2>{label}</h2>
        <button onClick={close} aria-label={ar ? "إغلاق" : "Close"}>
          ×
        </button>
      </header>
      <p>
        {ar
          ? "تظهر التغييرات مباشرة في المتجر على هذا المتصفح. حذف القسم لا يحذف المنتجات."
          : "Changes appear in this browser’s storefront. Removing a department keeps all its products."}
      </p>
      {problem ? (
        <p role="alert">
          {ar
            ? "شغّل المتجر على المنفذ 3000 واسمح بالتخزين المحلي ثم أعد فتح النافذة."
            : "Start the storefront on port 3000 and allow browser storage, then reopen this panel."}
        </p>
      ) : raw === undefined ? (
        <p>{ar ? "جار التحميل…" : "Loading…"}</p>
      ) : (
        <fieldset disabled={pending} className={s.columns}>
          <div>
            <h3>
              {ar ? "الأقسام المعروضة" : "On the homepage"} · {menu.length}
            </h3>
            {menu.map((entry, index) => (
              <div key={entry.id} className={s.row}>
                <span
                  aria-hidden="true"
                  style={{
                    backgroundImage:
                      "url(" + origin + categoryOptions[entry.categories[0]].image + ")",
                  }}
                />
                <div>
                  <b>{entry[lang]}</b>
                  <small>
                    {entry.categories
                      .map((key) => categoryOptions[key][lang])
                      .join(ar ? "، " : ", ")}
                  </small>
                </div>
                {removeId === entry.id ? (
                  <>
                    <button
                      className={s.remove}
                      onClick={() => save(menu.filter((item) => item.id !== entry.id))}
                    >
                      {ar ? "تأكيد" : "Confirm"}
                    </button>
                    <button onClick={() => setRemoveId("")}>{ar ? "إلغاء" : "Cancel"}</button>
                  </>
                ) : (
                  <>
                    {index > 0 && (
                      <button
                        aria-label={(ar ? "تقديم " : "Move up ") + entry[lang]}
                        onClick={() => {
                          const next = [...menu];
                          next.splice(index, 1);
                          next.splice(index - 1, 0, entry);
                          save(next);
                        }}
                      >
                        ↑
                      </button>
                    )}
                    <button
                      className={s.remove}
                      aria-label={(ar ? "إزالة " : "Remove ") + entry[lang]}
                      onClick={() => setRemoveId(entry.id)}
                    >
                      {ar ? "إزالة" : "Remove"}
                    </button>
                  </>
                )}
              </div>
            ))}
            {missing.length > 0 && (
              <button type="button" onClick={() => save([...menu, ...missing])}>
                {ar ? "استرجاع الأقسام الأصلية الناقصة" : "Restore missing defaults"}
              </button>
            )}
          </div>
          <form onSubmit={add}>
            <h3>{ar ? "قسم جديد" : "New department"}</h3>
            <label>
              {ar ? "الاسم بالإنجليزية" : "English name"}
              <input dir="ltr" name="en" required maxLength={34} />
            </label>
            <label>
              {ar ? "الاسم بالعربية" : "Arabic name"}
              <input dir="rtl" name="ar" required maxLength={34} />
            </label>
            <p>
              {ar
                ? "اختر فئات المنتجات. صورة أول فئة محددة ستظهر في الدائرة."
                : "Choose categories. The first checked category below supplies the circle image."}
            </p>
            <div className={s.options}>
              {categories.map((key) => (
                <label key={key}>
                  <input type="checkbox" name={key} />
                  {categoryOptions[key][lang]}
                </label>
              ))}
            </div>
            <button className={s.add} type="submit">
              {ar ? "إضافة قسم" : "Add department"}
            </button>
          </form>
        </fieldset>
      )}
      <p role="status">{notice}</p>
    </dialog>
  );
}
