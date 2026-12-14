"use client";

import { useMemo, useState } from "react";
import {
  ArrowUpRight,
  ChevronDown,
  CircleHelp,
  CreditCard,
  FileText,
  Search,
  ShoppingCart,
  Truck,
  UserRound,
  RotateCcw,
  ShieldCheck,
} from "lucide-react";
import type { LucideIcon } from "lucide-react";
import { useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { helpCategories, helpFaqs, type HelpCategoryId } from "../data/customer-services.data";
import { CustomerPageHeader } from "@/components/customer/CustomerPageHeader";
import styles from "../customer-services.module.css";

const categoryIcons = {
  shopping: ShoppingCart,
  quotations: FileText,
  payments: CreditCard,
  account: UserRound,
} satisfies Record<HelpCategoryId, LucideIcon>;

export function HelpCenterPage() {
  const t = useTranslations("Help");
  const [search, setSearch] = useState("");
  const [activeCategory, setActiveCategory] = useState<HelpCategoryId | "all">("all");
  const [openFaq, setOpenFaq] = useState<string | null>("placingOrder");

  const filteredFaqs = useMemo(() => {
    const query = search.trim().toLowerCase();

    return helpFaqs.filter((faq) => {
      const matchesCategory = activeCategory === "all" || faq.category === activeCategory;
      const question = t(`faqs.${faq.id}.question`).toLowerCase();
      const answer = t(`faqs.${faq.id}.answer`).toLowerCase();
      const matchesSearch = !query || `${question} ${answer}`.includes(query);

      return matchesCategory && matchesSearch;
    });
  }, [activeCategory, search, t]);

  const policyItems = [
    { id: "shipping", icon: Truck },
    { id: "returns", icon: RotateCcw },
    { id: "privacy", icon: ShieldCheck },
    { id: "terms", icon: FileText },
  ] as const;

  return (
    <main className={styles.page}>
      <CustomerPageHeader
        eyebrow={t("eyebrow")}
        title={t("title")}
        description={t("description")}
      />

      <section className={styles.helpHero}>
        <div className={styles.helpHeroCopy}>
          <span className={styles.helpHeroIcon}>
            <CircleHelp size={25} />
          </span>
          <div>
            <h2>{t("searchTitle")}</h2>
            <p>{t("searchDescription")}</p>
          </div>
        </div>
        <label className={styles.helpSearch}>
          <Search size={19} />
          <input
            type="search"
            value={search}
            onChange={(event) => setSearch(event.target.value)}
            placeholder={t("searchPlaceholder")}
            aria-label={t("searchLabel")}
          />
        </label>
      </section>

      <section className={styles.page}>
        <div className={styles.panelHeading}>
          <div>
            <h2>{t("categories.title")}</h2>
            <p>{t("categories.description")}</p>
          </div>
        </div>
        <div className={styles.helpCategoryGrid}>
          {helpCategories.map((category) => {
            const Icon = categoryIcons[category.id];
            const active = activeCategory === category.id;

            return (
              <button
                type="button"
                key={category.id}
                className={`${styles.helpCategory} ${active ? styles.helpCategoryActive : ""}`}
                onClick={() => setActiveCategory(active ? "all" : category.id)}
                aria-pressed={active}
              >
                <span className={styles.helpCategoryTop}>
                  <span className={styles.helpCategoryIcon}>
                    <Icon size={20} />
                  </span>
                  <small className={styles.helpCategoryCount}>
                    {t("categories.questionCount", { count: category.faqIds.length })}
                  </small>
                </span>
                <strong>{t(`categories.items.${category.id}.title`)}</strong>
                <small>{t(`categories.items.${category.id}.description`)}</small>
              </button>
            );
          })}
        </div>
      </section>

      <div className={styles.helpContentGrid}>
        <section className={styles.panel}>
          <div className={styles.panelHeading}>
            <div>
              <h2>{t("faqsTitle")}</h2>
              <p>{t("faqsDescription", { count: filteredFaqs.length })}</p>
            </div>
            {activeCategory !== "all" && (
              <button
                type="button"
                className={styles.ghostButton}
                onClick={() => setActiveCategory("all")}
              >
                {t("showAll")}
              </button>
            )}
          </div>

          {filteredFaqs.length > 0 ? (
            <div className={styles.faqList}>
              {filteredFaqs.map((faq) => {
                const isOpen = openFaq === faq.id;

                return (
                  <article className={styles.faqItem} key={faq.id}>
                    <button
                      type="button"
                      className={styles.faqQuestion}
                      onClick={() => setOpenFaq(isOpen ? null : faq.id)}
                      aria-expanded={isOpen}
                    >
                      <span>{t(`faqs.${faq.id}.question`)}</span>
                      <ChevronDown size={17} />
                    </button>
                    {isOpen && <p className={styles.faqAnswer}>{t(`faqs.${faq.id}.answer`)}</p>}
                  </article>
                );
              })}
            </div>
          ) : (
            <div className={styles.emptyState}>
              <Search size={25} />
              <strong>{t("noResults.title")}</strong>
              <p>{t("noResults.description")}</p>
              <button
                type="button"
                className={styles.secondaryButton}
                onClick={() => {
                  setSearch("");
                  setActiveCategory("all");
                }}
              >
                {t("noResults.clear")}
              </button>
            </div>
          )}
        </section>

        <aside className={styles.panel}>
          <div className={styles.panelHeading}>
            <div>
              <h2>{t("policiesTitle")}</h2>
              <p>{t("policiesDescription")}</p>
            </div>
          </div>
          <div className={styles.policyLinks}>
            {policyItems.map((item) => {
              const Icon = item.icon;

              return (
                <Link
                  href={`/help/policies#${item.id}`}
                  className={styles.policyLink}
                  key={item.id}
                >
                  <span className={styles.policyLinkIcon}>
                    <Icon size={18} />
                  </span>
                  <span>
                    <strong>{t(`policyLinks.${item.id}.title`)}</strong>
                    <small>{t(`policyLinks.${item.id}.description`)}</small>
                  </span>
                  <ArrowUpRight size={16} />
                </Link>
              );
            })}
          </div>
          <p className={styles.fieldHint}>{t("policyPending")}</p>
        </aside>
      </div>

      <section className={styles.supportCallout}>
        <div>
          <strong>{t("supportCallout.title")}</strong>
          <p>{t("supportCallout.description")}</p>
        </div>
        <Link href="/support" className={styles.primaryButton}>
          {t("supportCallout.action")}
          <ArrowUpRight size={16} />
        </Link>
      </section>
    </main>
  );
}
