"use client";
import { useRef, useState } from "react";
import { Box, X, ShoppingCart, Check, ArrowRight } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { formatPrice } from "../../customer-experience/utils/format-price";
import { getDefaultOffer, type CatalogProduct } from "../../products/data/products.data";
import { Viewer } from "./Viewer";
import s from "./showroom.module.css";

type Props = { product: CatalogProduct; title: string; add: () => void; added: boolean };
export function DevicePreview({ product, title, add, added }: Props) {
  const dialog = useRef<HTMLDialogElement>(null);
  const [inCart, setInCart] = useState(false);
  const [open, setOpen] = useState(false);
  const t = useTranslations("Home.demo"),
    common = useTranslations("Common");
  const locale = useLocale();
  const offer = getDefaultOffer(product);
  return (
    <>
      <button
        className={s.try}
        type="button"
        aria-label={t("preview", { title })}
        onClick={() => {
          setOpen(true);
          dialog.current?.showModal();
        }}
      >
        <Box size={16} />
        3D
      </button>
      <dialog
        ref={dialog}
        aria-label={title}
        className={s.dialog}
        onClose={() => {
          setOpen(false);
          setInCart(false);
        }}
        onClick={(e) => {
          if (e.target === dialog.current) dialog.current?.close();
        }}
      >
        {open && (
          <div className={s.inside}>
            <button
              type="button"
              aria-label={t("close")}
              className={s.close}
              onClick={() => dialog.current?.close()}
            >
              <X size={20} />
            </button>
            <div className={s.studio}>
              <Viewer poster={product.image} product={product.slug} />
            </div>
            <div className={s.info}>
              <small>
                {product.brand} · {product.model}
              </small>
              <h2>{title}</h2>
              <p>{t("illustration")}</p>
              <strong>{formatPrice(offer.price, locale)}</strong>
              <button
                type="button"
                disabled={!offer.inStock || added}
                onClick={() => {
                  add();
                  setInCart(true);
                }}
              >
                {added ? <Check size={18} /> : <ShoppingCart size={18} />}
                {common(added ? "addedToCart" : "addToCart")}
              </button>
              <Link
                href={inCart ? "/cart" : `/products/${product.slug}`}
                onClick={() => dialog.current?.close()}
              >
                {t(inCart ? "cart" : "details")}
                <ArrowRight size={17} />
              </Link>
            </div>
          </div>
        )}
      </dialog>
    </>
  );
}
