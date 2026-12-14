"use client";

import { useState } from "react";
import { Search } from "lucide-react";
import { useTranslations, useLocale } from "next-intl";
import { Link } from "@/i18n/navigation";
import Image from "@/components/media/DemoImage";
import { matchesQuery } from "@/features/products/data/search";
import { getDefaultOffer, productCatalog } from "@/features/products/data/products.data";
import { formatPrice } from "@/features/customer-experience/utils/format-price";
import styles from "./storefront-shell.module.css";

export function ProductSearch() {
  const t = useTranslations();
  const locale = useLocale();
  const [open, setOpen] = useState(false);
  const [query, setQuery] = useState("");
  const matches =
    open && query.trim()
      ? productCatalog.filter((product) => matchesQuery(product, query, t)).slice(0, 5)
      : [];
  return (
    <form
      className={styles.searchForm}
      action={"/" + locale + "/products"}
      method="get"
      role="search"
      onBlur={(event) => {
        if (!event.currentTarget.contains(event.relatedTarget)) setOpen(false);
      }}
      onKeyDown={(event) => {
        if (event.key === "Escape") setOpen(false);
      }}
    >
      <label className={styles.visuallyHidden} htmlFor="storefront-search">
        {t("Header.searchLabel")}
      </label>
      <input
        id="storefront-search"
        type="search"
        name="q"
        placeholder={t("Header.searchPlaceholder")}
        autoComplete="off"
        value={query}
        onChange={(event) => {
          setQuery(event.target.value);
          setOpen(true);
        }}
        onFocus={() => setOpen(true)}
      />
      <button type="submit" aria-label={t("Header.searchLabel")}>
        <Search size={19} />
      </button>
      {matches.length > 0 && (
        <nav aria-label={t("Market.results")} className={styles.suggestions}>
          {matches.map((product) => (
            <Link
              key={product.slug}
              href={"/products/" + product.slug}
              onClick={() => {
                setOpen(false);
                setQuery("");
              }}
            >
              <Image src={product.image} alt="" width={52} height={48} />
              <span>
                {t("Catalog.items." + product.messageKey + ".title")}
                <small>
                  {product.brand} · {product.model}
                </small>
              </span>
              <strong>{formatPrice(getDefaultOffer(product).price, locale)}</strong>
            </Link>
          ))}
        </nav>
      )}
    </form>
  );
}
