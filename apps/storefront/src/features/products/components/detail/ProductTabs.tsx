"use client";

import { ArrowRight, BadgeCheck, MoreHorizontal, Pencil, Star } from "lucide-react";
import { Link } from "@/i18n/navigation";
import styles from "../../product-detail-reference.module.css";

import { type ProductDetailsModel } from "./useProductDetails";
import { Stars } from "./Stars";
export function ProductTabs({ model }: { model: ProductDetailsModel }) {
  const {
    product,
    t,
    specT,
    tab,
    setTab,
    reviewPrompt,
    setReviewPrompt,
    reviewMenu,
    setReviewMenu,
    isSwitch,
    specs,
    reviews,
  } = model;
  return (
    <>
      <nav className={styles.tabs} aria-label={t("detailTabs")}>
        {(["specifications", "reviews", "questions"] as const).map((key) => (
          <button
            type="button"
            key={key}
            aria-pressed={tab === key}
            onClick={() => setTab(key)}
            className={tab === key ? styles.tabActive : ""}
          >
            {key === "reviews" ? t("reviewsTab", { count: product.reviewCount }) : t(key)}
          </button>
        ))}
      </nav>
      <div className={`${styles.lower} ${tab !== "specifications" ? styles.expanded : ""}`}>
        {tab === "specifications" && (
          <section className={styles.specifications}>
            <h2>{t("specifications")}</h2>
            <dl>
              {specs.map((spec) => (
                <div key={spec.key}>
                  <dt>
                    {spec.key === "brand"
                      ? t("brandLabel")
                      : spec.key === "model"
                        ? t("modelLabel")
                        : specT(spec.key)}
                  </dt>
                  <dd>{spec.value}</dd>
                </div>
              ))}
            </dl>
          </section>
        )}
        {tab !== "questions" && (
          <section className={styles.reviews}>
            <header>
              <h2>{t("customerReviews")}</h2>
              <button
                type="button"
                className={styles.writeReview}
                onClick={() => setReviewPrompt((v) => !v)}
              >
                <Pencil size={14} />
                {t("writeReview")}
              </button>
            </header>
            {reviewPrompt && (
              <div className={styles.reviewPrompt}>
                <Link href="/orders">
                  {t("reviewOrderPrompt")} <ArrowRight size={14} />
                </Link>
              </div>
            )}
            <div className={styles.reviewOverview}>
              <div className={styles.score}>
                <strong>{product.rating.toFixed(1)}</strong>
                <div>
                  <Stars />
                  <span>({t("reviewCount", { count: product.reviewCount })})</span>
                </div>
              </div>
              <div className={styles.bars}>
                {[78, 17, 4, 1, 0].map((percent, i) => (
                  <div key={i}>
                    <span>{5 - i}</span>
                    <Star size={13} fill="currentColor" className={styles.gold} />
                    <i>
                      <b style={{ width: `${percent}%` }} />
                    </i>
                    <span>{percent}%</span>
                  </div>
                ))}
              </div>
            </div>
            {product.department ? (
              <p>{t("illustrativeReviews")}</p>
            ) : (
              reviews.map((score, i) => (
                <article className={styles.review} key={score}>
                  <span className={styles.avatar}>{i === 0 ? "A" : "N"}</span>
                  <div className={styles.reviewBody}>
                    <div className={styles.author}>
                      <strong>{t(i === 0 ? "reviewOneName" : "reviewTwoName")}</strong>
                      <span>
                        <BadgeCheck size={14} />
                        {t("verifiedPurchase")}
                      </span>
                    </div>
                    <div className={styles.reviewRating}>
                      <Stars count={score} />
                      <strong>{score.toFixed(1)}</strong>
                      <span>·</span>
                      <span>{t(i === 0 ? "reviewOneDate" : "reviewTwoDate")}</span>
                    </div>
                    <p>
                      {t(
                        isSwitch
                          ? i === 0
                            ? "switchReviewOneText"
                            : "switchReviewTwoText"
                          : i === 0
                            ? "reviewOneText"
                            : "reviewTwoText",
                      )}
                    </p>
                  </div>
                  <button
                    type="button"
                    className={styles.reviewMore}
                    aria-label={t("reviewActions")}
                    aria-expanded={reviewMenu === i}
                    onClick={() => setReviewMenu(reviewMenu === i ? null : i)}
                  >
                    <MoreHorizontal size={19} />
                  </button>
                  {reviewMenu === i && (
                    <div className={styles.reviewMenu}>
                      <span>{t("illustrativeReviews")}</span>
                    </div>
                  )}
                </article>
              ))
            )}
            {!product.department && (
              <button type="button" className={styles.allReviews} onClick={() => setTab("reviews")}>
                {t("allReviews", { count: product.reviewCount })}
                <ArrowRight size={16} />
              </button>
            )}
          </section>
        )}
        {tab === "questions" && (
          <section className={styles.specifications}>
            <h2>{t("questions")}</h2>
            <p>{t("questionsEmpty")}</p>
            <Link href="/help">
              {t("questionSupport")} <ArrowRight size={16} />
            </Link>
          </section>
        )}
      </div>
    </>
  );
}
