import { notFound } from "next/navigation";
import { OrderReviewPage } from "@/features/customer-experience/components/OrderReviewPage";
import { getSampleOrderById, sampleOrders } from "@/features/customer-experience/data/customer-experience.data";

type OrderReviewRouteProps = { params: Promise<{ id: string }> };

export function generateStaticParams() {
  return sampleOrders.map((order) => ({ id: order.id }));
}

export default async function OrderReviewRoute({ params }: OrderReviewRouteProps) {
  const { id } = await params;
  const order = getSampleOrderById(id);
  if (!order) notFound();
  return <OrderReviewPage order={order} />;
}
