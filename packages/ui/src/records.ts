export type PortalRecord = {
  id: string;
  title: string;
  subtitle: string;
  status: string;
  date: string;
  value?: string;
} & ({ customer: string } | { owner: string });

export function recordOwner(record: PortalRecord) {
  return "customer" in record ? record.customer : record.owner;
}

export function filterRecords<T extends PortalRecord>(
  records: T[],
  search: string,
  localSearch: string,
  status: string,
) {
  const terms = [search, localSearch].map((term) => term.trim().toLowerCase()).filter(Boolean);
  return records.filter((record) => {
    if (status !== "all" && record.status !== status) return false;
    const fields = [record.id, record.title, record.subtitle, recordOwner(record)].map((field) =>
      field.toLowerCase(),
    );
    return terms.every((term) => fields.some((field) => field.includes(term)));
  });
}
