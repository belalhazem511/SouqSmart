import { Suspense } from "react";
import { AccountQuotationsPage } from "@/features/customer-experience/components/AccountQuotationsPage";

type Props = { searchParams: Promise<{ visualQA?: string | string[] }> };

async function QuotationsQaPage({ searchParams }: Props) {
  const { visualQA } = await searchParams;
  return <AccountQuotationsPage referencePreview={visualQA === "1"} />;
}

export default function AccountQuotationsRoute(props: Props) {
  if (process.env.NODE_ENV === "development" && process.env.SOUQ_VISUAL_QA === "1") {
    return (
      <Suspense fallback={<AccountQuotationsPage referencePreview={false} />}>
        <QuotationsQaPage {...props} />
      </Suspense>
    );
  }

  return <AccountQuotationsPage referencePreview={false} />;
}
