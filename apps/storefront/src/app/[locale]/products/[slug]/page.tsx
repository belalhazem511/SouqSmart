import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";
import { notFound } from "next/navigation";
import { ProductDetailsPage } from "@/features/products/components/ProductDetailsPage";
import {
  getProductBySlug,
  productCatalog,
} from "@/features/products/data/products.data";

type ProductPageProps = {
  params: Promise<{ slug: string; locale: string }>;
};

export function generateStaticParams() {
  return productCatalog.map((product) => ({ slug: product.slug }));
}

export async function generateMetadata({ params }: ProductPageProps): Promise<Metadata> {
  const { slug } = await params;
  const product = getProductBySlug(slug);

  if (!product) {
    return {};
  }

  const itemT = await getTranslations("Catalog.items");
  const title = itemT(`${product.messageKey}.title`);

  return {
    title: `${title} | SouqSmart`,
    description: itemT(`${product.messageKey}.description`),
  };
}

export default async function ProductPage({ params }: ProductPageProps) {
  const { slug } = await params;
  const product = getProductBySlug(slug);

  if (!product) {
    notFound();
  }

  return <ProductDetailsPage key={product.slug} product={product} />;
}
