import Image from "@/components/media/DemoImage";
import {
  ArrowUpRight,
  BadgeCheck,
  CheckCircle2,
  CircleHelp,
  RotateCcw,
  ShieldCheck,
  Star,
  Truck,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { getDefaultOffer, isProductInStock, type CatalogProduct } from "../data/products.data";
import { ProductPurchasePanel } from "./ProductPurchasePanel";
import styles from "../products.module.css";

type ProductDetailsPageProps = {
  product: CatalogProduct;
};

function formatPrice(price: number, locale: string): string {
  return new Intl.NumberFormat(locale === "ar" ? "ar-EG" : "en-EG", {
    style: "currency",
    currency: "EGP",
    maximumFractionDigits: 0,
  }).format(price);
}

export function ProductDetailsPage({ product }: ProductDetailsPageProps) {
  const t = useTranslations("Catalog.detail");
  const cardT = useTranslations("Catalog.card");
  const itemT = useTranslations("Catalog.items");
  const specT = useTranslations("Catalog.specs");
  const categoryT = useTranslations("Catalog.categories");
  const locale = useLocale();
  const defaultOffer = getDefaultOffer(product);
  const otherOffers = product.offers.filter((offer) => offer.id !== defaultOffer.id);
  const inStock = isProductInStock(product);
  const title = itemT(`${product.messageKey}.title`);
  const description = itemT(`${product.messageKey}.description`);

  return (
    <main className={styles.productDetailsPage}>
      <nav className={styles.breadcrumbs} aria-label={t("breadcrumbLabel")}>
        <Link href="/">{t("home")}</Link>
        <span aria-hidden="true">/</span>
        <Link href="/products">{t("products")}</Link>
        <span aria-hidden="true">/</span>
        <Link href={`/products?category=${product.category}`}>{categoryT(product.category)}</Link>
        <span aria-hidden="true">/</span>
        <span aria-current="page">{title}</span>
      </nav>

      <div className={styles.productDetailTop}>
        <section className={styles.productGallery} aria-label={t("productImage")}>
          <div className={styles.productMainImage}>
            <Image
              src={product.image}
              alt={title}
              width={520}
              height={380}
              priority
              className={styles.detailProductImage}
            />
            {product.badge && (
              <span className={styles.detailImageBadge}>
                {cardT(`badges.${product.badge}`)}
              </span>
            )}
          </div>
          <div className={styles.imageCaption}>
            <span><ShieldCheck size={16} /> {t("authenticProducts")}</span>
            <span><CheckCircle2 size={16} /> {t("qualityReviewed")}</span>
          </div>
        </section>

        <section className={styles.productSummary}>
          <div className={styles.productBrandLine}>
            <span>{product.brand}</span>
            <span className={styles.previewDataBadge}>{t("previewData")}</span>
            {product.badge === "officialBrand" && (
              <span className={styles.officialBrandBadge}>
                <BadgeCheck size={14} />
                {cardT("badges.officialBrand")}
              </span>
            )}
          </div>
          <h1>{title}</h1>
          <p className={styles.productDetailDescription}>{description}</p>

          <div className={styles.detailRatingLine}>
            <span className={styles.detailStars}>
              <Star size={15} fill="currentColor" />
              {product.rating.toFixed(1)}
            </span>
            <span>{t("reviewCount", { count: product.reviewCount })}</span>
            <span className={styles.ratingDivider} />
            <span>{t("soldCount", { count: product.soldCount.toLocaleString(locale) })}</span>
          </div>

          <div className={styles.productFeatureChips}>
            <span><CheckCircle2 size={15} /> {product.connectivity}</span>
            <span><ShieldCheck size={15} /> {product.hubRequired ? t("hubRequiredShort") : t("noHubRequiredShort")}</span>
          </div>

          <ProductPurchasePanel product={product} defaultOffer={defaultOffer} />
        </section>

        <aside className={styles.sellerPanel}>
          <div className={styles.sellerPanelHeading}>
            <span>{t("soldBy")}</span>
            {defaultOffer.trusted && <span className={styles.trustedSellerBadge}><BadgeCheck size={14} /> {t("trustedSeller")}</span>}
          </div>
          <div className={styles.defaultSellerRow}>
            <span className={styles.sellerAvatar}>{defaultOffer.sellerName.slice(0, 1)}</span>
            <div>
              <strong>{defaultOffer.sellerName}</strong>
              <span><Star size={13} fill="currentColor" /> {defaultOffer.sellerRating.toFixed(1)} · {t("sellerRating")}</span>
            </div>
          </div>
          <div className={styles.defaultSellerMeta}>
            <span>{t("defaultSellerNote")}</span>
            <strong>{formatPrice(defaultOffer.price, locale)}</strong>
          </div>

          <div className={styles.sellerOffers}>
            <h2>{t("otherOffers", { count: otherOffers.length })}</h2>
            {otherOffers.map((offer) => (
              <div className={styles.sellerOfferRow} key={offer.id}>
                <div>
                  <strong>{offer.sellerName}</strong>
                  <span>
                    <Star size={12} fill="currentColor" />
                    {offer.sellerRating.toFixed(1)} · {offer.inStock ? t("inStock") : t("outOfStock")}
                  </span>
                </div>
                <b>{formatPrice(offer.price, locale)}</b>
              </div>
            ))}
          </div>

          <div className={styles.hubNotice}>
            <span><CircleHelp size={17} /></span>
            <div>
              <strong>{t("hubRequirement")}</strong>
              <p>{product.hubRequired ? t("hubRequiredDescription") : t("noHubRequiredDescription")}</p>
            </div>
          </div>

          <div className={styles.serviceHighlights}>
            <div>
              <Truck size={19} />
              <strong>{t("delivery")}</strong>
              <span>{defaultOffer.deliveryDays} {t("businessDays")}</span>
            </div>
            <div>
              <RotateCcw size={19} />
              <strong>{t("returns")}</strong>
              <span>{t("returnWindow")}</span>
            </div>
            <div>
              <ShieldCheck size={19} />
              <strong>{t("warranty")}</strong>
              <span>{t("warrantyPeriod")}</span>
            </div>
          </div>
        </aside>
      </div>

      <div className={styles.productDetailLower}>
        <section className={styles.specificationPanel} aria-labelledby="product-specifications-title">
          <div className={styles.detailPanelHeading}>
            <h2 id="product-specifications-title">{t("specifications")}</h2>
            <span>{t("modelNumber", { model: product.model })}</span>
          </div>
          <dl className={styles.specificationList}>
            {product.specs.map((specification) => (
              <div key={specification.key}>
                <dt>{specT(specification.key)}</dt>
                <dd>{specification.value}</dd>
              </div>
            ))}
          </dl>
        </section>

        <section className={styles.reviewsPanel} aria-labelledby="product-reviews-title">
          <div className={styles.detailPanelHeading}>
            <h2 id="product-reviews-title">{t("customerReviews")}</h2>
            <span>{t("illustrativeReviews")}</span>
          </div>
          <div className={styles.reviewSummary}>
            <div className={styles.reviewScore}>
              <strong>{product.rating.toFixed(1)}</strong>
              <span className={styles.detailStars}><Star size={15} fill="currentColor" /> {t("outOfFive")}</span>
              <small>{t("reviewCount", { count: product.reviewCount })}</small>
            </div>
            <div className={styles.reviewBars}>
              {[5, 4, 3, 2, 1].map((score, index) => (
                <div className={styles.reviewBarRow} key={score}>
                  <span>{score} <Star size={11} fill="currentColor" /></span>
                  <span className={styles.reviewBarTrack}><span style={{ width: `${[78, 17, 4, 1, 0][index]}%` }} /></span>
                  <small>{[78, 17, 4, 1, 0][index]}%</small>
                </div>
              ))}
            </div>
          </div>
          <article className={styles.sampleReview}>
            <span className={styles.reviewAvatar}>A</span>
            <div>
              <div className={styles.reviewAuthorRow}><strong>{t("reviewOneName")}</strong><span><BadgeCheck size={13} /> {t("verifiedPurchase")}</span></div>
              <span className={styles.reviewStars}>★★★★★</span>
              <p>{t("reviewOneText")}</p>
            </div>
          </article>
          <article className={styles.sampleReview}>
            <span className={styles.reviewAvatar}>N</span>
            <div>
              <div className={styles.reviewAuthorRow}><strong>{t("reviewTwoName")}</strong><span><BadgeCheck size={13} /> {t("verifiedPurchase")}</span></div>
              <span className={styles.reviewStars}>★★★★☆</span>
              <p>{t("reviewTwoText")}</p>
            </div>
          </article>
          <Link href="/products" className={styles.allReviewsLink}>
            {t("browseMoreProducts")}
            <ArrowUpRight size={15} />
          </Link>
        </section>
      </div>

      {!inStock && <p className={styles.outOfStockNotice}>{t("allOffersUnavailable")}</p>}
    </main>
  );
}
