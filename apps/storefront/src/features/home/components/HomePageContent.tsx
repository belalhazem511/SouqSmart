import { ScrollReveal } from "@/animations/components/ScrollReveal";
import { BrandSection } from "./BrandSection";
import { CategorySection } from "./CategorySection";
import { CompanySection } from "./CompanySection";
import { FeaturedProductsSection } from "./FeaturedProductsSection";
import { HeroBanner } from "./HeroBanner";
import { AssistanceCard } from "./AssistanceCard";
import styles from "../home.module.css";

type HomePageContentProps = {
  searchTerm: string;
};

export function HomePageContent({ searchTerm }: HomePageContentProps) {
  return (
    <div id="top" className={styles.homePage}>
      <ScrollReveal>
        <HeroBanner />
      </ScrollReveal>

      <div className={styles.homeSections}>
        <ScrollReveal delay={0.04}>
          <CompanySection />
        </ScrollReveal>

        <ScrollReveal delay={0.06}>
          <BrandSection />
        </ScrollReveal>

        <ScrollReveal delay={0.08}>
          <CategorySection />
        </ScrollReveal>

        <div className={styles.featuredLayout}>
          <ScrollReveal className={styles.assistanceReveal} delay={0.04}>
            <AssistanceCard />
          </ScrollReveal>
          <ScrollReveal className={styles.productsReveal} delay={0.08}>
            <FeaturedProductsSection searchTerm={searchTerm} />
          </ScrollReveal>
        </div>
      </div>
    </div>
  );
}
