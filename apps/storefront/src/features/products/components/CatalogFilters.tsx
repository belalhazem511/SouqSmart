"use client";

import { useRef, useState, type ReactNode, type CSSProperties } from "react";
import { ChevronDown, Info } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import type { CatalogSort, ProductCategory } from "../data/products.data";
import styles from "../catalog-reference.module.css";

export type FacetCounts = Record<string, Record<string, number>>;
type Props = {
  brands: string[];
  sellers: string[];
  categories: ProductCategory[];
  sellerFilters: string[];
  protocolFilters: string[];
  hubFilters: string[];
  query: string;
  categoryFilters: ProductCategory[];
  brandFilters: string[];
  minPrice?: number;
  maxPrice?: number;
  inStockOnly: boolean;
  sort: CatalogSort;
  counts: FacetCounts;
  priceBounds: [number, number];
};

function FilterSection({
  title,
  children,
  help,
}: {
  title: string;
  children: ReactNode;
  help?: string;
}) {
  return (
    <details open className={styles.filterSection}>
      <summary>
        {title}
        {help && (
          <span title={help} className={styles.filterInfo}>
            <Info size={14} />
          </span>
        )}
        <ChevronDown size={15} className={styles.chevron} />
      </summary>
      <div className={styles.filterSectionBody}>{children}</div>
    </details>
  );
}

export function CatalogFilters(props: Props) {
  const {
    brands,
    sellers,
    categories,
    sellerFilters,
    protocolFilters,
    hubFilters,
    query,
    categoryFilters,
    brandFilters,
    minPrice,
    maxPrice,
    inStockOnly,
    sort,
    counts,
    priceBounds,
  } = props;
  const t = useTranslations("Catalog");
  const locale = useLocale();
  const [expanded, setExpanded] = useState(false);
  const form = useRef<HTMLFormElement>(null);
  const [showCategories, setShowCategories] = useState(false);
  const [showBrands, setShowBrands] = useState(false);
  const [showCompanies, setShowCompanies] = useState(false);
  const [floor, ceiling] = priceBounds;
  const [low, setLow] = useState(String(minPrice ?? floor));
  const [high, setHigh] = useState(String(maxPrice ?? ceiling));
  const numberLow = Math.max(floor, Math.min(ceiling, Number(low) || floor));
  const numberHigh = Math.max(numberLow, Math.min(ceiling, Number(high) || ceiling));
  const format = (n: number) =>
    `EGP ${new Intl.NumberFormat(locale === "ar" ? "ar-EG" : "en-EG").format(n)}`;
  function submit() {
    form.current?.requestSubmit();
  }
  function commitPrice() {
    if (
      low === "" ||
      high === "" ||
      !Number.isFinite(Number(low)) ||
      !Number.isFinite(Number(high)) ||
      Number(low) > Number(high)
    )
      return;
    submit();
  }
  function options(
    name: string,
    values: string[],
    selected: string[],
    label: (value: string) => string,
    limit: number,
    expanded: boolean,
    toggle: () => void,
  ) {
    const visible = expanded
      ? values
      : values.filter((value, index) => index < limit || selected.includes(value));
    return (
      <>
        <div className={styles.options}>
          {visible.map((value) => (
            <label key={value} className={styles.option}>
              <input
                type="checkbox"
                name={name}
                value={value}
                defaultChecked={selected.includes(value)}
                onChange={submit}
              />
              <span>
                {label(value)} <span className={styles.count}>({counts[name]?.[value] ?? 0})</span>
              </span>
            </label>
          ))}
        </div>
        {values.length > limit && (
          <button
            type="button"
            className={styles.showMore}
            onClick={toggle}
            aria-expanded={expanded}
          >
            {t(expanded ? "reference.showLess" : "reference.showMore")}
            <ChevronDown size={12} className={expanded ? styles.rotate : undefined} />
          </button>
        )}
      </>
    );
  }
  return (
    <aside className={styles.filters}>
      <h2>{t("reference.filters")}</h2>
      <button
        className={styles.mobileFilters}
        aria-expanded={expanded}
        aria-controls="catalog-filters"
        type="button"
        onClick={() => setExpanded(!expanded)}
      >
        {t("reference.filters")}
        <ChevronDown size={18} />
      </button>
      <form
        id="catalog-filters"
        ref={form}
        action={`/${locale}/products`}
        method="get"
        className={styles.filterForm}
      >
        <input type="hidden" name="sort" value={sort} />
        {query && <input type="hidden" name="q" value={query} />}
        <FilterSection title={t("filters.category")}>
          {options(
            "category",
            categories,
            categoryFilters,
            (value) => t(`reference.categories.${value}`),
            5,
            showCategories,
            () => setShowCategories((v) => !v),
          )}
        </FilterSection>
        <FilterSection title={t("filters.brand")}>
          {options(
            "brand",
            brands,
            brandFilters,
            (value) => value,
            5,
            showBrands,
            () => setShowBrands((v) => !v),
          )}
        </FilterSection>
        <FilterSection title={t("filters.company")}>
          {options(
            "seller",
            sellers,
            sellerFilters,
            (value) => value,
            3,
            showCompanies,
            () => setShowCompanies((v) => !v),
          )}
        </FilterSection>
        <FilterSection title={t("reference.price")}>
          <p className={styles.priceCaption}>
            {format(numberLow)} – {format(numberHigh)}
          </p>
          <div
            className={styles.range}
            style={
              {
                "--low": `${((numberLow - floor) / (ceiling - floor)) * 100}%`,
                "--high": `${((numberHigh - floor) / (ceiling - floor)) * 100}%`,
              } as CSSProperties
            }
          >
            <div className={styles.rangeTrack} />
            <input
              type="range"
              min={floor}
              max={ceiling}
              step="1"
              value={numberLow}
              aria-label={t("filters.minimum")}
              onChange={(event) => setLow(String(Math.min(Number(event.target.value), numberHigh)))}
              onPointerUp={commitPrice}
              onKeyUp={(event) => {
                if (
                  [
                    "ArrowLeft",
                    "ArrowRight",
                    "ArrowUp",
                    "ArrowDown",
                    "Home",
                    "End",
                    "PageUp",
                    "PageDown",
                  ].includes(event.key)
                )
                  commitPrice();
              }}
            />
            <input
              type="range"
              min={floor}
              max={ceiling}
              step="1"
              value={numberHigh}
              aria-label={t("filters.maximum")}
              onChange={(event) => setHigh(String(Math.max(Number(event.target.value), numberLow)))}
              onPointerUp={commitPrice}
              onKeyUp={(event) => {
                if (
                  [
                    "ArrowLeft",
                    "ArrowRight",
                    "ArrowUp",
                    "ArrowDown",
                    "Home",
                    "End",
                    "PageUp",
                    "PageDown",
                  ].includes(event.key)
                )
                  commitPrice();
              }}
            />
          </div>
          <div className={styles.priceFields}>
            <label>
              <span>EGP</span>
              <input
                type="number"
                name="minPrice"
                aria-label={t("filters.minimum")}
                min={0}
                max={Number(high)}
                value={low}
                onChange={(event) => setLow(event.target.value)}
                onBlur={(event) => {
                  if (event.target.value !== String(minPrice ?? floor)) commitPrice();
                }}
              />
            </label>
            <span aria-hidden="true">–</span>
            <label>
              <span>EGP</span>
              <input
                type="number"
                name="maxPrice"
                aria-label={t("filters.maximum")}
                min={Number(low)}
                value={high}
                onChange={(event) => setHigh(event.target.value)}
                onBlur={(event) => {
                  if (event.target.value !== String(maxPrice ?? ceiling)) commitPrice();
                }}
              />
            </label>
          </div>
        </FilterSection>
        <FilterSection title={t("filters.protocol")}>
          {options(
            "protocol",
            ["Zigbee", "Wi-Fi", "Bluetooth", "Ethernet", "Wired", "RFID"],
            protocolFilters,
            (value) => value,
            6,
            false,
            () => {},
          )}
        </FilterSection>
        <FilterSection title={t("filters.needsHub")} help={t("reference.hubHelp")}>
          {options(
            "hub",
            ["yes", "no"],
            hubFilters,
            (value) => t(`filters.${value}`),
            2,
            false,
            () => {},
          )}
        </FilterSection>
        <label className={styles.stock}>
          <span>
            <strong>{t("reference.inStock")}</strong>
            <small>{t("reference.stockHint")}</small>
          </span>
          <input
            type="checkbox"
            name="inStock"
            value="1"
            role="switch"
            defaultChecked={inStockOnly}
            onChange={submit}
          />
        </label>
      </form>
    </aside>
  );
}
