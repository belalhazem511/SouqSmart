"use client";
import { useState } from "react";
import { useLocale, useTranslations } from "next-intl";
import { ArrowUpRight } from "lucide-react";
import { categoryOptions } from "@souq-smart/ui";
import { Link } from "@/i18n/navigation";
import Image from "@/components/media/DemoImage";
import { useDepartments, departmentUrl } from "../../products/data/departments";
import { FeaturedProductsSection } from "./FeaturedProductsSection";
import { AssistanceCard } from "./AssistanceCard";
import styles from "./departments.module.css";

export function CategorySection({ searchTerm }: { searchTerm: string }) {
  const t = useTranslations("Market");
  const labels = useTranslations("Catalog.categories");
  const lang = useLocale() === "ar" ? "ar" : "en";
  const menu = useDepartments();
  const [active, setActive] = useState("");
  const selected = menu.find((item) => item.id === active);
  return (
    <>
      {menu.length > 0 && (
        <section id="categories" aria-label={t("title")} className={styles.departments}>
          <div className={styles.tiles}>
            {menu.map((entry) => (
              <button
                type="button"
                key={entry.id}
                aria-pressed={entry === selected}
                onClick={() => setActive(entry === selected ? "" : entry.id)}
              >
                <span>
                  <Image
                    src={categoryOptions[entry.categories[0]].image}
                    alt=""
                    width={160}
                    height={160}
                  />
                </span>
                {entry[lang]}
              </button>
            ))}
          </div>
          {selected && (
            <nav className={styles.links} aria-label={selected[lang]}>
              {selected.categories.map((category) => (
                <Link key={category} href={"/products?category=" + category}>
                  {labels(category)}
                </Link>
              ))}
              <Link href={departmentUrl(selected)}>
                {t("browse")}
                <ArrowUpRight size={16} />
              </Link>
            </nav>
          )}
        </section>
      )}
      <div className={styles.shelf}>
        <AssistanceCard />
        <FeaturedProductsSection
          department={selected}
          searchTerm={searchTerm}
          key={selected?.id ?? "all"}
        />
      </div>
    </>
  );
}
