import { BrandSection } from "./BrandSection";
import { CategorySection } from "./CategorySection";
import { CompanySection } from "./CompanySection";
import { HeroBanner } from "./HeroBanner";

import styles from "../home.module.css";

type HomePageContentProps = {
  searchTerm: string;
};

export function HomePageContent({ searchTerm }: HomePageContentProps) {
  return (
    <div id="top" className={styles.homePage}>
      <HeroBanner />

      <CompanySection />
      <BrandSection />
      <CategorySection searchTerm={searchTerm} />
    </div>
  );
}
