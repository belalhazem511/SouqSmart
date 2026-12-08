import { notFound } from "next/navigation";
import { ShipmentTrackingPage } from "@/features/customer-services/components/ShipmentTrackingPage";
import { getSampleOrderById, sampleOrders } from "@/features/customer-experience/data/customer-experience.data";
import { getSampleShipments } from "@/features/customer-services/data/customer-services.data";

type ShipmentTrackingRouteProps = {
  params: Promise<{ id: string }>;
};

export function generateStaticParams() {
  return sampleOrders.map((order) => ({ id: order.id }));
}

export default async function ShipmentTrackingRoute({
  params,
}: ShipmentTrackingRouteProps) {
  const { id } = await params;
  const order = getSampleOrderById(id);
  if (!order) notFound();

  return (
    <ShipmentTrackingPage
      order={order}
      shipments={getSampleShipments(order.id)}
    />
  );
}
