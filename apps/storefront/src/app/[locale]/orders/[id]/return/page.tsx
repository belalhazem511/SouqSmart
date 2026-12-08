import { notFound } from "next/navigation";
import { OrderReturnPage } from "@/features/customer-experience/components/OrderReturnPage";
import { getSampleOrderById, sampleOrders } from "@/features/customer-experience/data/customer-experience.data";

type OrderReturnRouteProps = { params: Promise<{ id: string }> };

export function generateStaticParams() {
  return sampleOrders.map((order) => ({ id: order.id }));
}

export default async function OrderReturnRoute({ params }: OrderReturnRouteProps) {
  const { id } = await params;
  const order = getSampleOrderById(id);
  if (!order) notFound();
  return <OrderReturnPage order={order} />;
}
