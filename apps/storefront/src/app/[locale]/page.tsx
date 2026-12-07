import { Suspense } from "react";
import { HomePageContent } from "@/features/home/components/HomePageContent";

type HomePageProps = {
  searchParams: Promise<{
    q?: string | string[];
  }>;
};

async function SearchableHomePage({ searchParams }: HomePageProps) {
  const { q } = await searchParams;
  const searchTerm = Array.isArray(q) ? (q[0] ?? "") : (q ?? "");

  return <HomePageContent searchTerm={searchTerm} />;
}

export default function HomePage({ searchParams }: HomePageProps) {
  return (
    <Suspense fallback={<HomePageContent searchTerm="" />}>
      <SearchableHomePage searchParams={searchParams} />
    </Suspense>
  );
}
