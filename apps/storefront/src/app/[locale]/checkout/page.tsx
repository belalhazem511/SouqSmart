import { Suspense } from "react";
import { CheckoutPage, type CheckoutPreviewSeed } from "@/features/customer-experience/components/CheckoutPage";

type Props = { searchParams: Promise<{ seller?: string | string[]; visualQA?: string | string[] }> };

async function SellerCheckout({ searchParams }: Props) {
  const { seller, visualQA } = await searchParams;
  const referenceSeed: CheckoutPreviewSeed | undefined =
    process.env.NODE_ENV === "development" && process.env.SOUQ_VISUAL_QA === "1" && visualQA === "1"
      ? { contact:{fullName:"Ahmed Hassan",phone:"+20 100 456 7890",email:"ahmed@example.test"},address:{governorate:"Cairo",city:"Maadi",address:"Street 8, Building 24, Apartment 12"},shipping:"seller" }
      : undefined;
  return <CheckoutPage seller={typeof seller === "string" ? seller : undefined} referenceSeed={referenceSeed}/>;
}

export default function CheckoutRoute(props: Props) {
  return <Suspense fallback={null}><SellerCheckout {...props}/></Suspense>;
}
