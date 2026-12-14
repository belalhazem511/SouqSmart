import { Suspense } from "react";
import { notFound } from "next/navigation";
import { QuotationDetailsPage } from "@/features/customer-experience/components/QuotationDetailsPage";
import { normalQuotationRecords, referenceQuotationRecords } from "@/features/customer-experience/data/quotation-records.data";

type Props = {
  params: Promise<{ id: string }>;
  searchParams: Promise<{ visualQA?: string | string[] }>;
};

export function generateStaticParams() {
  return normalQuotationRecords.map(({ id }) => ({ id }));
}

function QuotationRecordView({ id, referencePreview }: { id: string; referencePreview: boolean }) {
  const quotation = (referencePreview ? referenceQuotationRecords : normalQuotationRecords).find((item) => item.id === id);
  if (!quotation) notFound();
  return <QuotationDetailsPage quotation={quotation} referencePreview={referencePreview} />;
}

async function QuotationDetailsContent({ params, searchParams }: Props) {
  const { id } = await params;

  if (process.env.NODE_ENV === "development" && process.env.SOUQ_VISUAL_QA === "1") {
    const { visualQA } = await searchParams;
    return <QuotationRecordView id={id} referencePreview={visualQA === "1"} />;
  }

  return <QuotationRecordView id={id} referencePreview={false} />;
}

export default function QuotationDetailsRoute(props: Props) {
  return (
    <Suspense fallback={null}>
      <QuotationDetailsContent {...props} />
    </Suspense>
  );
}
