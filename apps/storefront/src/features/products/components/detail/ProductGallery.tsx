"use client";

import Image from "@/components/media/DemoImage";
import { ChevronLeft, ChevronRight, Heart } from "lucide-react";
import styles from "../../product-detail-reference.module.css";

import { type ProductDetailsModel } from "./useProductDetails";
export function ProductGallery({ model }: { model: ProductDetailsModel }) {
  const { product, t, toggleWishlist, photo, setPhoto, title, isSwitch, photos, wish, shiftPhoto } =
    model;
  return (
    <>
      <section className={styles.gallery} aria-label={t("productImage")}>
        <div className={styles.mainPhoto}>
          <Image
            src={photos[photo] ?? product.image}
            alt={title}
            width={294}
            height={256}
            priority
            className={styles.photo}
          />
          <button
            type="button"
            className={`${styles.heart} ${wish ? styles.selectedHeart : ""}`}
            aria-label={t("wishlistAction")}
            aria-pressed={wish}
            onClick={() => toggleWishlist(product.slug)}
          >
            <Heart size={24} fill={wish ? "currentColor" : "none"} />
          </button>
          {photos.length > 1 && (
            <>
              <button
                type="button"
                className={`${styles.galleryArrow} ${styles.previous}`}
                aria-label={t("previousImage")}
                onClick={() => shiftPhoto(-1)}
              >
                <ChevronLeft size={20} />
              </button>
              <button
                type="button"
                className={`${styles.galleryArrow} ${styles.next}`}
                aria-label={t("nextImage")}
                onClick={() => shiftPhoto(1)}
              >
                <ChevronRight size={20} />
              </button>
            </>
          )}
        </div>
        {photos.length > 1 && (
          <div className={styles.thumbnails}>
            {photos.map((src, i) => (
              <button
                type="button"
                key={src}
                className={`${styles.thumb} ${photo === i ? styles.thumbActive : ""}`}
                aria-pressed={photo === i}
                aria-label={`${t("productImage")} ${i + 1}`}
                onClick={() => setPhoto(i)}
              >
                <Image
                  src={isSwitch && i === 0 ? "/images/products/detail-switch/front.webp" : src}
                  alt=""
                  width={94}
                  height={85}
                />
              </button>
            ))}
          </div>
        )}
      </section>
    </>
  );
}
