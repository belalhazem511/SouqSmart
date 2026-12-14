import { Suspense } from "react";
import { CheckoutResultPage } from "@/features/customer-experience/components/CheckoutResultPage";

type Props = { searchParams: Promise<{ visualQA?: string | string[] }> };

async function CheckoutQaResult({ searchParams }: Props) {
  const { visualQA } = await searchParams;
  const referencePreview = visualQA === "1";
  return <CheckoutResultPage status={referencePreview ? "success" : "pending"} referencePreview={referencePreview} />;
}

export default function CheckoutSuccessRoute({ searchParams }: Props) {
  // Production must never use a query parameter as proof of payment.
  if (process.env.NODE_ENV==="development" && process.env.SOUQ_VISUAL_QA==="1") {
    return (
      <Suspense fallback={<CheckoutResultPage status="pending" />}>
        <CheckoutQaResult searchParams={searchParams} />
      </Suspense>
    );
  }

  return <CheckoutResultPage status="pending" />;
}
