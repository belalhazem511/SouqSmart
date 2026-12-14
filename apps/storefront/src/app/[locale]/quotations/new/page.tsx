import { Suspense } from "react";
import { QuotationWizard } from "@/features/customer-experience/components/QuotationWizard";

type Props = {
  searchParams: Promise<{ company?: string | string[]; visualQA?: string | string[]; stage?: string | string[] }>;
};

async function QuotationWithSelection({ searchParams }: Props) {
  const { company, visualQA, stage } = await searchParams;
  // Deep links for screenshots are available only in explicit development QA.
  const qa = process.env.NODE_ENV === "development" && process.env.SOUQ_VISUAL_QA === "1" && visualQA === "1";
  const initialStep = qa && typeof stage === "string" && /^[0-6]$/.test(stage) ? Number(stage) : 0;
  return <QuotationWizard initialCompany={typeof company === "string" ? company : undefined} initialStep={initialStep} />;
}

export default function NewQuotationRoute(props: Props) {
  return (
    <Suspense fallback={null}>
      <QuotationWithSelection {...props} />
    </Suspense>
  );
}
