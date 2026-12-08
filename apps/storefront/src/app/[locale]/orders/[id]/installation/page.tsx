import { notFound } from "next/navigation";
import { OrderInstallationPage } from "@/features/customer-experience/components/OrderInstallationPage";
import { getSampleOrderById, sampleOrders } from "@/features/customer-experience/data/customer-experience.data";

type OrderInstallationRouteProps = { params: Promise<{ id: string }> };

export function generateStaticParams() {
  return sampleOrders.map((order) => ({ id: order.id }));
}

export default async function OrderInstallationRoute({ params }: OrderInstallationRouteProps) {
  const { id } = await params;
  const order = getSampleOrderById(id);
  if (!order) notFound();
  return <OrderInstallationPage order={order} />;
}
