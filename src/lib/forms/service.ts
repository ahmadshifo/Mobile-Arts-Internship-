import {
  serviceSchema,
  type ServiceFormInput,
  type ServiceFormValues,
} from "@/lib/validation/service";
import type { Service } from "@/types/service";

export const serviceDefaultValues: Omit<ServiceFormInput, "operatorId"> = {
  name: "",
  provider: "",
  category: "Games",
  description: "",
  price: 0,
  cycle: "Weekly",
  trialDays: 0,
  keyword: "",
  shortcode: "",
  notificationUrl: "",
  sendWelcomeSms: true,
  status: "Active",
};

export function serviceToFormValues(service: Service): ServiceFormValues {
  return {
    name: service.name,
    provider: service.provider,
    category: service.category,
    description: service.description ?? "",
    operatorId: service.operatorId,
    price: service.price,
    cycle: service.cycle,
    trialDays: service.trialDays,
    keyword: service.keyword,
    shortcode: service.shortcode,
    notificationUrl: service.notificationUrl,
    sendWelcomeSms: service.sendWelcomeSms,
    status: service.status,
  };
}

const checklistSections: {
  label: string;
  fields: (keyof ServiceFormInput)[];
}[] = [
  {
    label: "Service details",
    fields: ["name", "provider", "category", "description"],
  },
  {
    label: "Operator and pricing",
    fields: ["operatorId", "price", "cycle", "trialDays"],
  },
  {
    label: "Carrier billing settings",
    fields: [
      "keyword",
      "shortcode",
      "notificationUrl",
      "sendWelcomeSms",
    ],
  },
  {
    label: "Service status",
    fields: ["status"],
  },
];

export function getServiceChecklist(values: ServiceFormInput) {
  return checklistSections.map((section) => ({
    label: section.label,
    complete: section.fields.every(
      (field) =>
        serviceSchema.shape[field].safeParse(values[field]).success,
    ),
  }));
}
