import { notFound } from "next/navigation";
import { OrderDetailsPage } from "@/features/customer-experience/components/OrderDetailsPage";
import { getSampleOrderById, sampleOrders } from "@/features/customer-experience/data/customer-experience.data";

type OrderRouteProps = { params: Promise<{ id: string }> };

export function generateStaticParams() {
  return sampleOrders.map((order) => ({ id: order.id }));
}

export default async function OrderDetailsRoute({ params }: OrderRouteProps) {
  const { id } = await params;
  const order = getSampleOrderById(id);
  if (!order) notFound();
  return <OrderDetailsPage order={order} />;
}
